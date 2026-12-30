/// <summary>
/// Builds the layout tree from the DOM.
/// </summary>
/// <remarks>
/// Three things happen here that make the result differ from the document: elements with
/// <c>display: none</c> generate nothing, text is put through white-space processing, and a block
/// that would otherwise hold both blocks and inline content has its inline content wrapped in
/// anonymous blocks. The last is what lets <see cref="BlockLayout"/> assume a block container is
/// either all-block or all-inline, which is an assumption worth a lot of simplicity downstream.
/// </remarks>
static class BoxBuilder
{
    /// <summary>
    /// Builds the tree rooted at <paramref name="root"/>.
    /// </summary>
    public static LayoutBox Build(IElement root, ComputedStyle initial, DocumentContext context)
    {
        var style = StyleResolver.Resolve(root, initial, context);
        var box = new LayoutBox
        {
            Style = style,
            Element = root,
            Selector = SelectorPath.For(root),
            IsRoot = true,
            Order = context.NextOrder()
        };

        AddChildren(box, root, style, context, link: null);
        GiveOverflowToPage(box);
        MarkNested(box, false, false);
        return box;
    }

    /// <summary>
    /// Settles <see cref="LayoutBox.IsNested"/> for <paramref name="box"/> and everything in it.
    /// </summary>
    /// <param name="box">The box to start from.</param>
    /// <param name="nested">Whether the box is nested where it is in flow.</param>
    /// <param name="placed">
    /// Whether an absolutely positioned one is, which is a matter of the nearest positioned box round it.
    /// </param>
    static void MarkNested(LayoutBox box, bool nested, bool placed)
    {
        box.IsNested = nested;
        nested |= box.Style.Display == DisplayKind.TableCell || box.Style.IsFlexContainer;

        if (box.Style.IsPositioned)
        {
            placed = nested;
        }

        foreach (var child in box.Children)
        {
            MarkNested(child, nested, placed);
        }

        foreach (var child in box.Floats)
        {
            MarkNested(child.Box, nested, placed);
        }

        foreach (var item in box.Inlines)
        {
            if (item.Box is {} atomic)
            {
                MarkNested(atomic, nested, placed);
            }
        }

        foreach (var child in box.Positioned)
        {
            MarkNested(child.Box, placed && child.Box.Style.Position != PositionKind.Fixed, placed);
        }
    }

    /// <summary>
    /// Marks the one box whose <c>overflow</c> the page takes: the root, or <c>body</c> when the
    /// root has none.
    /// </summary>
    static void GiveOverflowToPage(LayoutBox root)
    {
        if (root.Style.Overflow != OverflowKind.Visible)
        {
            root.GivesOverflowToPage = true;
            return;
        }

        foreach (var child in root.Children)
        {
            if (child.Element?.LocalName.Equals("body", StringComparison.OrdinalIgnoreCase) == true)
            {
                child.GivesOverflowToPage = true;
            }
        }
    }

    static void AddChildren(
        LayoutBox box,
        IElement element,
        ComputedStyle style,
        DocumentContext context,
        AnchorLink? link)
    {
        var blocks = new List<LayoutBox>();
        var inlines = new List<InlineItem>();
        var floats = new List<FloatChild>();
        var positioned = new List<FloatChild>();

        // Put back at the end, this box being content of whatever is round it.
        var holder = context.Holder;
        context.Holder = box;

        // One counter per element, whether or not it turns out to hold list items. It is the only
        // thing that knows how many items have been generated so far, which is what makes a
        // `display: none` item skip a number rather than consume one.
        var numbering = ListNumbering.For(element);

        // The CSS counters this element resets and increments, in that order — CSS's own, and
        // observable: resetting and incrementing the same counter here gives 1 rather than 0, which
        // is how a numbered heading restarts its own subsection numbering. Applied before the
        // ::before content is generated, so `counter()` there reads the incremented value.
        context.Counters.Enter(style);

        // After the counters this element resets and increments, and before its children, which is
        // the only moment `string-set: title counter(part) content()` reads the value the heading
        // itself carries: before the enter it is the previous section's, and after the subtree it
        // is whatever the subtree left behind.
        box.Strings = NamedStrings(element, context);

        // A table inside a cell has its own column definitions, so the outer table's are set aside
        // for the duration rather than shared — the alternative is one table's <col> widths sizing
        // another's columns.
        var outerColumns = context.PendingColumns;
        var outerColumnBoxes = context.PendingColumnBoxes;
        context.PendingColumns = [];
        context.PendingColumnBoxes = [];

        // An `inside` marker is the first thing on the item's first line, ahead of its `::before`,
        // and has a line of its own where a block comes next.
        if (style.ListStylePosition == ListStylePositionKind.Inside)
        {
            AddMarker(box, style, inlines);
        }

        Generated(element, "before", style, context, blocks, inlines, floats, positioned, link, inline: false);

        foreach (var node in element.ChildNodes)
        {
            Collect(node, style, context, blocks, inlines, floats, positioned, link, numbering);
        }

        Generated(element, "after", style, context, blocks, inlines, floats, positioned, link, inline: false);

        // The scopes made in here end here, which is what keeps a second list from continuing the first
        // one's numbering. One this element made itself goes on to what is after it.
        context.Counters.Leave();
        context.Holder = holder;

        var columns = context.PendingColumns;
        var columnBoxes = context.PendingColumnBoxes;

        if (style.Display == DisplayKind.Table)
        {
            box.Columns.AddRange(columns);
            box.ColumnBoxes.AddRange(columnBoxes);
        }

        context.PendingColumns = outerColumns;
        context.PendingColumnBoxes = outerColumnBoxes;

        box.Floats.AddRange(floats);
        box.Positioned.AddRange(positioned);

        Fill(box, style, blocks, inlines);

        // Column definitions with no table round them are for the one that has just been made.
        if (columns.Count > 0 &&
            style.Display != DisplayKind.Table &&
            box.Children.Find(_ => _ is {IsAnonymous: true, Style.Display: DisplayKind.Table}) is {} table)
        {
            table.Columns.AddRange(columns);
            table.ColumnBoxes.AddRange(columnBoxes);
        }

        // Here rather than in table layout, which can run more than once on one table and follows
        // the intrinsic pass that sizes whatever the table sits in. Both need the shared borders,
        // and resolving them is not repeatable.
        box.CollapsedBorders = CollapsedBorders.Resolve(box);
    }

    /// <summary>
    /// Gives a box what was collected for it, as its lines or as its children.
    /// </summary>
    static void Fill(LayoutBox box, ComputedStyle style, List<LayoutBox> blocks, List<InlineItem> inlines)
    {
        // A run with no block after it never met a boundary to be closed at. Only when a block
        // turned up at all: with none, the container is all-inline and the runs stay runs.
        //
        // A FLEX container is the exception, and has to be: every child of one is a flex item, so
        // a run of text in a flex container becomes an anonymous item rather than a line the
        // container lays out itself. Without this a flex container holding nothing but words is an
        // inline container, `FlexLayout` sees no children at all, and the text vanishes.
        //
        // So are a table, a row group and a row, whose words go in a cell.
        //
        // And a box with nothing to put on a line, which is empty and not a line of no height. A
        // list item is not, its marker needing one.
        var isInline = blocks.Count == 0 &&
                       !style.IsFlexContainer &&
                       Holds(style.Display) == DisplayKind.None;

        if (isInline &&
            (box.Marker is not null || style.HasOutsideImage) &&
            !inlines.Any(_ => HasContent(_, style)))
        {
            inlines.Add(new("", style, null, SoftBreak: true));
        }

        if (!isInline ||
            !inlines.Any(_ => HasContent(_, style)))
        {
            CloseRun(blocks, inlines, style);
        }

        // A block container is either all-block or all-inline. When both turned up, the runs
        // between block siblings became anonymous blocks as they were collected, so `blocks` is
        // already in source order and nothing here has to reorder it.
        if (blocks.Count == 0)
        {
            Keep(box, inlines);
            return;
        }

        var starts = new List<int>();
        var apart = box.Floats
            .Concat(box.Positioned)
            .Select(_ => _.Index)
            .ToHashSet();

        box.Children.AddRange(TableFixup(blocks, style, starts, apart));

        // Several children in one wrapper are one child, and what was declared after them is after
        // that.
        if (box.Children.Count < blocks.Count)
        {
            Renumber(box.Floats, starts);
            Renumber(box.Positioned, starts);
        }
    }

    /// <summary>
    /// Gives a box the content of its lines. A float among it is placed by the line it is on.
    /// </summary>
    static void Keep(LayoutBox box, List<InlineItem> inlines)
    {
        box.Inlines.AddRange(inlines);

        foreach (var item in inlines)
        {
            if (item.Floated is {} floated)
            {
                floated.IsOnLine = true;
            }
        }
    }

    /// <summary>Puts an item's <c>inside</c> marker on its first line.</summary>
    static void AddMarker(LayoutBox box, ComputedStyle style, List<InlineItem> inlines)
    {
        if (box.Marker is {} marker)
        {
            inlines.Add(new("", style, null, ListMarker: marker));
        }
        else if (style is {Display: DisplayKind.ListItem, MarkerImage: {} image})
        {
            inlines.Add(new("", style, null, Image: image, Marker: MarkerPlacement.Inside));
        }
    }

    /// <summary>
    /// Closes the run of inline content collected so far into an anonymous block, at the point a
    /// block-level sibling ends it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// One anonymous block per contiguous run, appended in source order. Gathering every run in a
    /// container into a SINGLE anonymous block and putting it first is a whole line cheaper and is
    /// right only while the mixed case is leading text before the first block child — text AFTER
    /// one is hoisted above it, which reorders the document. <c>block/anonymous</c> measures it.
    /// </para>
    /// <para>
    /// Inline content that is nothing but collapsible white space generates no box at all. Without
    /// that rule the newline between two block elements — which is to say, the formatting of every
    /// readable HTML document — becomes an anonymous block holding one space, and that block is a
    /// full line tall. A document indented for legibility would gain a blank line before each of
    /// its sections. The run is cleared either way: whether or not it earned a box, it is over.
    /// </para>
    /// <para>
    /// A float or an absolute box does NOT close a run, and must not: it is out of flow, so the
    /// text either side of it belongs to one paragraph that flows around it. The index each one
    /// recorded is for a run that comes to nothing. In one that does not, its line places it.
    /// </para>
    /// </remarks>
    static void CloseRun(List<LayoutBox> blocks, List<InlineItem> inlines, ComputedStyle parent)
    {
        if (inlines.Count == 0)
        {
            return;
        }

        if (inlines.Any(_ => HasContent(_, parent)))
        {
            // `text-indent` is for the first line of the container, which a run after a block does
            // not have. Every item of a flex container is a container of its own. Measured.
            var isIndented = blocks.Count == 0 || parent.IsFlexContainer;

            var anonymous = new LayoutBox
            {
                Style = Anonymous(parent) with
                {
                    TextIndent = isIndented ? parent.TextIndent : CssLength.Zero
                },
                IsAnonymous = true
            };
            Keep(anonymous, inlines);
            blocks.Add(anonymous);
        }
        else if (inlines.Any(_ => _.IsEmpty))
        {
            // Nothing here makes a line, and a browser still says where each empty element is.
            var anonymous = new LayoutBox
            {
                Style = Anonymous(parent),
                IsAnonymous = true
            };
            anonymous.Empties.AddRange(inlines.Where(_ => _.IsEmpty));
            blocks.Add(anonymous);
        }

        // In a table, what is out of flow is in a cell as much as the words beside it.
        if (Holds(parent.Display) != DisplayKind.None &&
            inlines.Exists(_ => _.Anchor is not null || _.Floated is not null))
        {
            if (inlines.TrueForAll(_ => !_.IsEmpty && !HasContent(_, parent)))
            {
                blocks.Add(new()
                {
                    Style = Anonymous(parent),
                    IsAnonymous = true
                });
            }

            foreach (var item in inlines)
            {
                if (item.Anchor is {} box)
                {
                    blocks[^1].Positioned.Add(new(box, 0));
                }
                else if (item.Floated is {} floated)
                {
                    blocks[^1].Floats.Add(new(floated, 0));
                }
            }
        }

        inlines.Clear();
    }

    /// <summary>
    /// Adds an <c>&lt;img&gt;</c>, as an atomic inline or as a block-level replaced box.
    /// </summary>
    /// <remarks>
    /// <para>
    /// An image whose source cannot be resolved generates NO box, matching what a browser does
    /// with a broken <c>src</c> and no <c>alt</c> text: the element collapses rather than leaving
    /// an empty frame. Returning early is therefore correct behaviour, not a failure path.
    /// </para>
    /// <para>
    /// The <c>width</c> and <c>height</c> content attributes are presentational hints — they act
    /// as author-origin declarations of lowest priority, so any stylesheet rule beats them. They
    /// are read here rather than in the cascade because AngleSharp does not surface them as
    /// declarations, and without them the very common
    /// <c>&lt;img width="100"&gt;</c> sizes to its intrinsic width instead.
    /// </para>
    /// </remarks>
    static void AddImage(
        IElement element,
        ComputedStyle style,
        ComputedStyle parentStyle,
        DocumentContext context,
        List<LayoutBox> blocks,
        List<InlineItem> inlines,
        List<FloatChild> floats,
        List<FloatChild> positioned,
        AnchorLink? link)
    {
        var source = element.GetAttribute("src");

        if (string.IsNullOrWhiteSpace(source))
        {
            Diagnostic.Image(context.OnDiagnostic, element.LocalName, source, "has no source to resolve");
            return;
        }

        if (context.Images.Resolve(source, out var reason) is not { } image)
        {
            // Worth reporting even though a browser with a broken src also draws nothing: here the
            // cause is as likely to be policy or the resolver as a genuinely missing file, and
            // those are indistinguishable from the output.
            Diagnostic.Image(context.OnDiagnostic, element.LocalName, source, reason);
            return;
        }

        PlaceImage(element, style, parentStyle, context, image, blocks, inlines, floats, positioned, link);
    }

    /// <summary>
    /// An inline <c>&lt;svg&gt;</c>: a replaced element whose content is the markup itself.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Serialised and handed to the same SVG path an <c>&lt;img src="x.svg"&gt;</c> takes, which is
    /// what makes it a replaced element rather than a subtree of boxes. Without this its children
    /// went through ordinary block layout, so a drawing became a stack of empty boxes and the
    /// picture never appeared.
    /// </para>
    /// <para>
    /// It returns before <c>AddChildren</c>, which is the point: nothing inside an
    /// <c>&lt;svg&gt;</c> is laid out by CSS here, and a <c>&lt;text&gt;</c> inside one is drawn by
    /// usvg rather than by this engine.
    /// </para>
    /// </remarks>
    static void AddInlineSvg(
        IElement element,
        ComputedStyle style,
        ComputedStyle parentStyle,
        DocumentContext context,
        List<LayoutBox> blocks,
        List<InlineItem> inlines,
        List<FloatChild> floats,
        List<FloatChild> positioned,
        AnchorLink? link)
    {
        if (context.Images.Inline(element) is not {} image)
        {
            Diagnostic.Image(context.OnDiagnostic, element.LocalName, null, "could not be read as a drawing");
            return;
        }

        PlaceImage(element, style, parentStyle, context, image, blocks, inlines, floats, positioned, link);
    }

    /// <summary>
    /// Puts a resolved replaced element where its display asks for.
    /// </summary>
    static void PlaceImage(
        IElement element,
        ComputedStyle style,
        ComputedStyle parentStyle,
        DocumentContext context,
        ImageData image,
        List<LayoutBox> blocks,
        List<InlineItem> inlines,
        List<FloatChild> floats,
        List<FloatChild> positioned,
        AnchorLink? link)
    {
        var sized = WithAttributeSize(element, style);
        var selector = SelectorPath.For(element);

        if (style.Display == DisplayKind.Block)
        {
            var box = new LayoutBox
            {
                Style = sized,
                Element = element,
                Selector = selector,
                Image = image,
                Within = context.Within,
                Order = context.NextOrder()
            };

            // A floated image is the commonest float in real documents, and it arrives here rather
            // than through the general element path because an <img> never has children to build.
            if (sized.IsFloating)
            {
                Float(box, parentStyle, blocks, inlines, floats);
                return;
            }

            if (sized.IsAbsolute)
            {
                Anchor(box, parentStyle, blocks, inlines, positioned);
                return;
            }

            CloseRun(blocks, inlines, parentStyle);
            blocks.Add(box);
            return;
        }

        var apart = PaintedApart(sized, element, selector, context) ?? context.Within;

        inlines.Add(new(
            "",
            sized,
            selector,
            Image: image,
            Link: link,
            Apart: apart,
            Order: context.NextOrder()));
    }

    /// <summary>
    /// The box standing for something inline that is painted apart, or null for one that is not.
    /// </summary>
    static LayoutBox? PaintedApart(
        ComputedStyle style,
        IElement? element,
        string? selector,
        DocumentContext context)
    {
        if (!style.PaintsApart)
        {
            return null;
        }

        var inline = new LayoutBox
        {
            Style = style,
            Element = element,
            Selector = selector,
            IsInline = true,
            Within = context.Within,
            Order = context.NextOrder()
        };

        context.Holder!.Apart.Add(inline);

        return inline;
    }

    /// <summary>
    /// Records an absolutely positioned box where it was written, which is where it goes when it has
    /// no offsets.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Twice, because it can be between two blocks or on a line, and which one is not known until the
    /// run it is in has been closed. A flex container puts its own where an item would go.
    /// </para>
    /// <para>
    /// A table and its parts can hold only each other, so there it is content of an anonymous cell, which
    /// <see cref="CloseRun"/> hands it to. That cell has no size and still a column, or a row, of its own,
    /// with the spacing beside it. Measured, and <c>table/absolute_parts</c> keeps it.
    /// </para>
    /// </remarks>
    static void Anchor(
        LayoutBox box,
        ComputedStyle parentStyle,
        List<LayoutBox> blocks,
        List<InlineItem> inlines,
        List<FloatChild> positioned)
    {
        if (Holds(parentStyle.Display) == DisplayKind.None)
        {
            positioned.Add(new(box, blocks.Count));
        }

        if (!parentStyle.IsFlexContainer)
        {
            inlines.Add(new("", parentStyle, null, Anchor: box, Apart: box.Within));
        }
    }

    /// <summary>
    /// Applies the <c>width</c> and <c>height</c> content attributes, where the stylesheet did not
    /// already set them.
    /// </summary>
    static ComputedStyle WithAttributeSize(IElement element, ComputedStyle style)
    {
        var width = style.Width;
        var height = style.Height;

        if (width.IsAuto &&
            Attribute(element, "width") is { } attributeWidth)
        {
            width = attributeWidth;
        }

        if (height.IsAuto &&
            Attribute(element, "height") is { } attributeHeight)
        {
            height = attributeHeight;
        }

        if (width == style.Width &&
            height == style.Height)
        {
            return style;
        }

        return style with
        {
            Width = width,
            Height = height
        };
    }

    static CssLength? Attribute(IElement element, string name)
    {
        var value = element.GetAttribute(name);
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        // A bare number is pixels, per the HTML standard's rules for dimension attributes; a
        // trailing percent sign is the one unit they accept.
        var text = value.AsSpan().Trim();

        if (text.EndsWith('%'))
        {
            if (CssValues.TryParseNumber(text[..^1], out var percent))
            {
                return CssLength.Percentage(percent);
            }

            return null;
        }

        if (CssValues.TryParseNumber(text, out var pixels))
        {
            return CssLength.Pixels(pixels);
        }

        return null;
    }

    /// <summary>
    /// Whether an inline item survives white-space collapsing.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A forced break always counts — <c>&lt;br&gt;</c> between two blocks is content even though
    /// it carries no characters. So do the other things that are not text: an image, an
    /// inline-block however small, and a <c>&lt;wbr&gt;</c>. Under a preserving white-space value,
    /// so does a space.
    /// </para>
    /// <para>
    /// An inline element with nothing in it counts where it takes up room ALONG the line, which is
    /// a horizontal margin, border or padding. Its vertical padding makes no line.
    /// </para>
    /// </remarks>
    static bool HasContent(InlineItem item, ComputedStyle style) =>
        !item.TakesNoRoom &&
        (item.ForcedBreak ||
         item.SoftBreak ||
         item.Image is not null ||
         item.ListMarker is not null ||
         item.Box is not null ||
         (item.Edge != InlineEdgeKind.None &&
          item.Style.HasHorizontalSurround) ||
         style.PreservesSpaces ||
         item.Text.AsSpan().TrimStart(" \n").Length > 0);

    static void Collect(
        INode node,
        ComputedStyle parentStyle,
        DocumentContext context,
        List<LayoutBox> blocks,
        List<InlineItem> inlines,
        List<FloatChild> floats,
        List<FloatChild> positioned,
        AnchorLink? link,
        ListNumbering numbering)
    {
        if (node is IText text)
        {
            // Cased after white-space processing and before anything measures it, so the
            // text that is shaped, broken into lines and painted is the same string throughout.
            var content = TextTransform.Apply(
                WhiteSpace.Process(text.Data, parentStyle),
                parentStyle);
            if (content.Length > 0)
            {
                // The one report with nothing in the cascade to hang it on. A script this engine
                // offers no line break inside, a script it cannot reorder, and a character no
                // registered face covers are all properties of the CHARACTERS, so the two audits
                // that compare CSS against CSS cannot see any of them — and a document in Arabic or
                // Japanese converted silently and wrongly. Here rather than in layout because this
                // is where a text node becomes content, and it runs only for a listening caller.
                if (context.Reports)
                {
                    UnsupportedText.Report(
                        context.OnDiagnostic,
                        context.Fonts,
                        text.ParentElement?.LocalName ?? "#text",
                        content);
                }

                inlines.Add(new(content, StyleResolver.ForText(parentStyle), null, Link: link, Apart: context.Within, Order: context.NextOrder()));
            }

            return;
        }

        if (node is not IElement element)
        {
            return;
        }

        var style = StyleResolver.Resolve(element, parentStyle, context);

        // A <col> or <colgroup> describes columns rather than generating one. Laying its (empty)
        // content out as a block would put a stray box in the middle of the table.
        if (style.Display is DisplayKind.None or DisplayKind.TableColumn)
        {
            // A <col> or <colgroup> describes columns rather than generating one, and its width DOES
            // reach column sizing — through `LayoutBox.Columns` on the table, since there is no box
            // of its own to hang it from. Recorded here rather than in the grid because this is
            // where the cascade has already been run over the element.
            if (style.Display == DisplayKind.TableColumn)
            {
                // A <colgroup> holding <col> children describes its columns through them, so it
                // contributes nothing of its own and the children are walked instead. Walked HERE
                // rather than through the ordinary child loop, which this branch returns before
                // reaching — missing that left every <col> in the document unread while a bare
                // <colgroup span> worked, and the two look alike enough that the difference was
                // only visible against a browser.
                var children = element.Children
                    .Where(_ => _.LocalName.Equals("col", StringComparison.OrdinalIgnoreCase))
                    .ToList();

                if (children.Count > 0)
                {
                    var before = context.PendingColumns.Count;

                    foreach (var child in children)
                    {
                        Collect(child, style, context, blocks, inlines, floats, positioned, link, numbering);
                    }

                    // The group covers whatever its children added, which is what a browser reports
                    // a rectangle for — one spanning all of them rather than nothing at all.
                    context.PendingColumnBoxes.Add(new(
                        SelectorPath.For(element),
                        before,
                        context.PendingColumns.Count - before));

                    return;
                }

                Columns(element, style, context);
            }

            return;
        }

        // After the display check, so an element a browser draws nothing for either reports
        // nothing: `display: none` is not a loss.
        if (context.Reports)
        {
            UnsupportedAttributes.Report(element, context);
        }

        style = Settle(style, parentStyle, out var isAtomic);

        // An anchor sets the link for its whole subtree. Nested anchors are invalid HTML and
        // AngleSharp's parser unnests them, so the innermost simply wins here.
        if (element.LocalName.Equals("a", StringComparison.OrdinalIgnoreCase) &&
            element.GetAttribute("href") is {Length: > 0} href)
        {
            link = new(href, SelectorPath.For(element));
        }

        // With nothing in them to read a counter, these have only what comes after them to change. A
        // <wbr> changes nothing in a browser.
        var isLeaf =
            UserAgentStyles.IsLineBreak(element.LocalName) ||
            element.LocalName.Equals("img", StringComparison.OrdinalIgnoreCase) ||
            element.NamespaceUri == NamespaceNames.SvgUri;

        if (isLeaf)
        {
            context.Counters.Enter(style);
            context.Counters.Leave();
        }

        // A line break carries no text and no box of its own; it ends the line it is on. Handled
        // ahead of the display switch because white-space processing would otherwise turn its
        // newline into a collapsible space and lose it.
        if (UserAgentStyles.IsLineBreak(element.LocalName))
        {
            inlines.Add(new("", style, SelectorPath.For(element), ForcedBreak: true, Apart: context.Within));
            return;
        }

        // A break OPPORTUNITY, handled beside the forced break for the same reason: it carries no
        // characters, so the white-space processing below would see an empty run and drop it.
        if (UserAgentStyles.IsWordBreak(element.LocalName))
        {
            inlines.Add(new("", style, SelectorPath.For(element), SoftBreak: true));
            return;
        }

        if (element.LocalName.Equals("img", StringComparison.OrdinalIgnoreCase))
        {
            AddImage(element, style, parentStyle, context, blocks, inlines, floats, positioned, link);
            return;
        }

        if (element.NamespaceUri == NamespaceNames.SvgUri &&
            element.LocalName.Equals("svg", StringComparison.OrdinalIgnoreCase))
        {
            AddInlineSvg(element, style, parentStyle, context, blocks, inlines, floats, positioned, link);
            return;
        }

        if (style.Display == DisplayKind.Inline)
        {
            // An inline element contributes its runs to the line being built rather than a box of
            // its own. Backgrounds and borders on inlines are not painted yet; the element still
            // carries a selector so its geometry becomes comparable once they are.
            var selector = SelectorPath.For(element);

            // Neither of the two applies to an inline element.
            if (style.Transform is not null ||
                style.Overflow != OverflowKind.Visible)
            {
                style = style with
                {
                    Transform = null,
                    Overflow = OverflowKind.Visible
                };
            }

            var holder = context.Holder;

            if (PaintedApart(style, element, selector, context) is {} apart)
            {
                context.Holder = apart;
            }

            // The element's opening edge, carrying its left padding and border. Emitted only when
            // there is a surround to carry, so a document full of plain <span>s produces none of
            // these and the tokeniser never sees the case.
            if (style.HasSurround)
            {
                inlines.Add(new("", style, selector, Edge: InlineEdgeKind.Leading, Apart: context.Within));
            }

            var before = inlines.Count;
            var closed = blocks.Count;
            var first = inlines.FirstOrDefault();

            // An inline element gets its generated content here rather than through `AddChildren`,
            // which it never reaches — it contributes runs to the line being built instead of a box
            // of its own. Missing this is what left `<q>` without its quotation marks, since
            // `q::before` is where those come from.
            //
            // Counters are entered here too, for the same reason: an inline element declaring
            // `counter-increment` has to affect the counters its own content reads.
            context.Counters.Enter(style);

            Generated(element, "before", style, context, blocks, inlines, floats, positioned, link, inline: true);

            foreach (var child in element.ChildNodes)
            {
                Collect(child, style, context, blocks, inlines, floats, positioned, link, numbering);
            }

            Generated(element, "after", style, context, blocks, inlines, floats, positioned, link, inline: true);
            context.Counters.Leave();

            // A <br> that an inline element ends with clears nothing in Chromium. Measured.
            var last = inlines.FindLastIndex(_ =>
                _.Text.Length == 0 ||
                _.Style.PreservesSpaces ||
                _.Text.AsSpan().TrimStart(' ').Length > 0);

            if (last >= 0 &&
                inlines[last] is {ForcedBreak: true, Style: {Clear: not ClearKind.None} broken} &&
                (last >= before || blocks.Count > closed))
            {
                inlines[last] = inlines[last] with
                {
                    Style = broken with {Clear = ClearKind.None}
                };
            }

            // A block inside the element has closed the run it was in, and begun another after it.
            for (var index = closed; index < blocks.Count; index++)
            {
                if (blocks[index].IsAnonymous)
                {
                    Claim(blocks[index].Inlines);
                }
            }

            Claim(inlines);

            if (style.HasSurround)
            {
                inlines.Add(new("", style, selector, Edge: InlineEdgeKind.Trailing, Apart: context.Within));
            }
            else if (blocks.Count == closed &&
                     inlines.Skip(before).All(_ => !_.IsEmpty && !HasContent(_, style)))
            {
                inlines.Add(new(
                    "",
                    style,
                    selector,
                    IsEmpty: true,
                    IsHollow: inlines.Count == before,
                    Link: link,
                    Apart: context.Within));
            }

            // One that begins with a block is still on the line before it, where there is one, and that
            // is where what is placed against it is measured from.
            if (context.Within is {} inline &&
                !ReferenceEquals(inline, holder) &&
                !style.HasSurround &&
                blocks.Count > closed &&
                before > 0 &&
                blocks[closed] is {IsAnonymous: true} preceding &&
                preceding.Inlines.Count == before)
            {
                preceding.Inlines.Add(new("", style, selector, IsEmpty: true, Apart: inline));
            }

            if (!style.HasSurround)
            {
                if (blocks.Count == closed)
                {
                    Open(inlines, before, style, selector);
                }
                else if (blocks[closed] is {IsAnonymous: true, Inlines: var begun} &&
                         (first is null || ReferenceEquals(begun.FirstOrDefault(), first)))
                {
                    Open(begun, before, style, selector);
                }
            }

            context.Holder = holder;
            return;

            // Only the runs this recursion added, and only those no nested inline has already
            // claimed. Rescanning the whole list would relabel a preceding sibling's runs.
            void Claim(List<InlineItem> items)
            {
                var start = first is not null &&
                            items.Count > 0 &&
                            ReferenceEquals(items[0], first)
                    ? before
                    : 0;

                for (var index = start; index < items.Count; index++)
                {
                    if (items[index].Selector is null)
                    {
                        // The table that stray cells were given is inside the element without being
                        // an element, so its path is one step further on that names nothing.
                        if (items[index].Box is {IsAnonymous: true, Children: [var table]})
                        {
                            table.CollapsedBorders = CollapsedBorders.Resolve(table);
                            items[index] = items[index] with
                            {
                                Selector = $"{selector} > ",
                                Backdrops = new(style, null)
                            };
                            continue;
                        }

                        // This element's own text, which carries this element's style already — so its
                        // background is painted from that rather than recorded as a backdrop.
                        items[index] = items[index] with {Selector = selector};
                        continue;
                    }

                    // A run belonging to a NESTED inline element. Its own style is the nested one's,
                    // so without recording this one there is nothing to paint its background from —
                    // which is what makes `<mark>a <b>b</b></mark>` lose its highlight behind the bold
                    // word — and nothing to report its geometry from either.
                    //
                    // Recorded whether or not it paints anything, because the box dump needs the chain
                    // regardless: a browser reports an enclosing inline at its OWN height, so a tall
                    // element wrapping a short one cannot be measured from the short one's runs.
                    items[index] = items[index] with
                    {
                        Backdrops = new(style, items[index].Backdrops)
                    };
                }
            }
        }

        var box = new LayoutBox
        {
            Style = style,
            Element = element,
            Selector = SelectorPath.For(element),
            Marker = Marker(element, style, numbering),
            Within = context.Within,
            Order = context.NextOrder()
        };

        AddChildren(box, element, style, context, link);

        Add(box, parentStyle, isAtomic, context, blocks, inlines, floats, positioned, link);
    }

    /// <summary>
    /// The style an element or a pseudo-element is laid out with, once where it is has had its say in
    /// what <c>display</c> and <c>float</c> come to.
    /// </summary>
    /// <param name="style">Its own style.</param>
    /// <param name="parent">The style of what it is in.</param>
    /// <param name="isAtomic">Whether it goes on a line as one thing.</param>
    static ComputedStyle Settle(ComputedStyle style, ComputedStyle parent, out bool isAtomic)
    {
        // Out of flow, a part of a table is a block, which is CSS 2.1 §9.7. Still in a table, a floated
        // one is in a cell made for it.
        if (style is {IsTablePart: true, Display: not DisplayKind.Table} &&
            (style.IsAbsolute || style.IsFloating))
        {
            style = style with {Display = DisplayKind.Block};
        }

        // CSS 2.1 §9.7: absolute positioning wins over floating outright, and both make a box
        // block-level whatever `display` asked for — so `float: left` or `position: absolute` on a
        // <span> generates a block box rather than runs in a line. Table and list-item displays are
        // already block-level and keep their own layout mode.
        if (style.IsAbsolute)
        {
            style = style with
            {
                Float = FloatKind.None,
                WasInline = style.Display is DisplayKind.Inline or DisplayKind.InlineTable || style.IsAtomicInline
            };
        }

        // Asked before the display is settled, because the box itself is an ordinary table.
        isAtomic = style is {IsFloating: false, IsAbsolute: false} &&
                       !parent.IsFlexContainer &&
                       (style.IsAtomicInline || style.Display == DisplayKind.InlineTable);

        if (style.Display == DisplayKind.InlineTable)
        {
            style = style with {Display = DisplayKind.Table};
        }

        if (style is {Display: DisplayKind.Inline or DisplayKind.InlineBlock} and
            ({IsFloating: true} or {IsAbsolute: true}))
        {
            style = style with {Display = DisplayKind.Block};
        }

        // A flex ITEM is blockified, and it does not float: CSS Flexbox §3 says `float` and
        // `clear` create neither floating nor clearance for one. Both matter for the same reason —
        // a flex container arranges its children itself, so a child that contributed runs to a
        // line or took itself out of flow would be arranged by nobody and would never be
        // positioned at all.
        //
        // An absolutely positioned child is NOT a flex item, so it keeps whatever the rule above
        // gave it and is placed by `AbsoluteLayout` as usual.
        if (parent.IsFlexContainer &&
            !style.IsAbsolute)
        {
            style = style with
            {
                Float = FloatKind.None,
                Clear = ClearKind.None,
                Display = Blockify(style.Display)
            };
        }

        return style;
    }

    /// <summary>
    /// Says where an inline element opens, where it has no edge to say so and what it begins with takes
    /// no room, so that a line breaking in front of the element takes that down with it. An element with
    /// only a float in it is not one.
    /// </summary>
    static void Open(List<InlineItem> items, int start, ComputedStyle style, string selector)
    {
        if (start < items.Count &&
            items[start] is {TakesNoRoom: true, IsOpening: false} &&
            (items[start].Anchor is not null || items.Skip(start).Any(_ => HasContent(_, style))))
        {
            items.Insert(start, new("", style, selector, IsOpening: true));
        }
    }

    /// <summary>
    /// Records a float where it was written.
    /// </summary>
    /// <remarks>
    /// Twice, as <see cref="Anchor"/> does, because it can be between two blocks or on a line. Between
    /// two blocks it goes by the number of in-flow siblings already collected, which is how far down the
    /// page it starts. In a table it is in a cell either way, and <see cref="CloseRun"/> puts it there.
    /// </remarks>
    static void Float(
        LayoutBox box,
        ComputedStyle parentStyle,
        List<LayoutBox> blocks,
        List<InlineItem> inlines,
        List<FloatChild> floats)
    {
        if (Holds(parentStyle.Display) == DisplayKind.None)
        {
            floats.Add(new(box, blocks.Count));
        }

        inlines.Add(new("", parentStyle, null, Floated: box));
    }

    /// <summary>
    /// Puts a finished box where its style has it: beside the flow, on the line, or among the blocks.
    /// </summary>
    static void Add(
        LayoutBox box,
        ComputedStyle parentStyle,
        bool isAtomic,
        DocumentContext context,
        List<LayoutBox> blocks,
        List<InlineItem> inlines,
        List<FloatChild> floats,
        List<FloatChild> positioned,
        AnchorLink? link)
    {
        var style = box.Style;

        if (style.IsFloating)
        {
            Float(box, parentStyle, blocks, inlines, floats);
            return;
        }

        if (style.IsAbsolute)
        {
            Anchor(box, parentStyle, blocks, inlines, positioned);
            return;
        }

        // An atomic inline joins the line rather than the flow, so it does NOT close the run: the
        // text before and after it belongs to the same paragraph, exactly as it does around an
        // image. Its own contents were collected the way a block's are, which is the whole of what
        // inline-block means.
        if (isAtomic)
        {
            inlines.Add(new("", style, box.Selector, Box: box, Link: link, Apart: context.Within));
            return;
        }

        // In an inline element the table that a stray cell gets is on the line, CSS 2.1 §17.2.1
        // making it an `inline-table`, and cells with only white space between them share one.
        if (parentStyle.Display == DisplayKind.Inline &&
            style is {IsTablePart: true, Display: not DisplayKind.Table})
        {
            if (inlines.FindLast(_ => _.Anchor is not null || HasContent(_, parentStyle)) is not
                {
                    Selector: null,
                    Box: {IsAnonymous: true} table
                })
            {
                table = Wrapper(parentStyle, DisplayKind.Table);
                inlines.Add(new("", table.Style, null, Box: table, Link: link, Apart: context.Within));
            }

            AddPart(table, box, parentStyle);
            return;
        }

        // The one thing that ends a run of inline content, which is why this is the only place
        // besides the end of the container that closes one.
        CloseRun(blocks, inlines, parentStyle);
        blocks.Add(box);
    }

    /// <summary>
    /// Wraps children in the anonymous boxes CSS 2.1 §17.2.1 requires: the parts of a table that
    /// have no table round them, and what a table, a row group or a row cannot hold.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A cell with only a block round it gets a row and a table, and cells next to each other share
    /// them. So such a cell is as wide as its content, where a block fills its container.
    /// <c>table/stray_cells</c> measures it.
    /// </para>
    /// <para>
    /// The other way round is unreachable from HTML, whose parser moves out of a table whatever is
    /// not one of its parts. But <c>display: table</c> in a stylesheet can put arbitrary blocks
    /// inside one, and a table lays out its children by role rather than in order, so a child with
    /// no role would simply never be positioned or painted.
    /// </para>
    /// </remarks>
    /// <param name="blocks">The children, in document order.</param>
    /// <param name="parent">The style of the box they are children of.</param>
    /// <param name="starts">
    /// Filled with the index in <paramref name="blocks"/> of the first child in each result.
    /// </param>
    /// <param name="apart">
    /// Which of <paramref name="blocks"/> have a float or an absolute box written just before them. Two
    /// cells with one between them do not share a table.
    /// </param>
    static List<LayoutBox> TableFixup(
        List<LayoutBox> blocks,
        ComputedStyle parent,
        List<int> starts,
        HashSet<int> apart)
    {
        var holds = Holds(parent.Display);
        var result = new List<LayoutBox>();
        LayoutBox? wrapper = null;

        for (var index = 0; index < blocks.Count; index++)
        {
            var child = blocks[index];

            if (Belongs(child.Style.Display, parent.Display))
            {
                wrapper = null;
                starts.Add(index);
                result.Add(child);
                continue;
            }

            if (wrapper is null || apart.Contains(index))
            {
                wrapper = Wrapper(parent, holds == DisplayKind.None ? DisplayKind.Table : holds);
                starts.Add(index);
                result.Add(wrapper);
            }

            AddPart(wrapper, child, parent);
        }

        foreach (var made in result)
        {
            if (made is {IsAnonymous: true, Style.Display: DisplayKind.Table})
            {
                made.CollapsedBorders = CollapsedBorders.Resolve(made);
            }
        }

        return result;
    }

    /// <summary>
    /// Adds <paramref name="child"/> to an anonymous part of a table, in as many more as it takes to
    /// hold it. One made for the child before it is used again.
    /// </summary>
    static void AddPart(LayoutBox part, LayoutBox child, ComputedStyle parent)
    {
        while (!Belongs(child.Style.Display, part.Style.Display))
        {
            var holds = Holds(part.Style.Display);

            if (part.Children is not [.., {IsAnonymous: true} last] ||
                last.Style.Display != holds)
            {
                last = Wrapper(parent, holds);
                part.Children.Add(last);
            }

            part = last;
        }

        part.Children.Add(child);
    }

    /// <summary>An anonymous box, with what it inherits from <paramref name="parent"/>.</summary>
    static LayoutBox Wrapper(ComputedStyle parent, DisplayKind display) =>
        new()
        {
            Style = Anonymous(parent) with
            {
                Display = display
            },
            IsAnonymous = true
        };

    /// <summary>
    /// Moves what was declared among children that now share a wrapper to the same place among the
    /// wrappers.
    /// </summary>
    static void Renumber(List<FloatChild> declared, List<int> starts)
    {
        for (var index = 0; index < declared.Count; index++)
        {
            declared[index] = declared[index] with
            {
                Index = starts.Count(_ => _ < declared[index].Index)
            };
        }
    }

    /// <summary>
    /// The block-level display an inline-level one becomes when its parent lays it out itself.
    /// </summary>
    /// <remarks>
    /// CSS Display §2.7. Only the OUTER half of the display changes: an <c>inline-flex</c> becomes
    /// a <c>flex</c> rather than a block, so a flex container nested in another still arranges its
    /// own children. A cell, a row or any other part of a table is a block, with no table made for
    /// it. Everything already block-level, <c>list-item</c> and <c>table</c> included, is left
    /// exactly as it is.
    /// </remarks>
    static DisplayKind Blockify(DisplayKind display) =>
        display switch
        {
            DisplayKind.Inline or DisplayKind.InlineBlock => DisplayKind.Block,
            DisplayKind.InlineFlex => DisplayKind.Flex,
            DisplayKind.Table => display,
            _ when ComputedStyle.IsTable(display) => DisplayKind.Block,
            _ => display
        };

    /// <summary>
    /// The display of the anonymous box that <paramref name="part"/> puts round what it cannot hold,
    /// or none when it is not a part of a table that holds others.
    /// </summary>
    static DisplayKind Holds(DisplayKind part) =>
        part switch
        {
            DisplayKind.Table or
                DisplayKind.TableHeaderGroup or
                DisplayKind.TableRowGroup or
                DisplayKind.TableFooterGroup => DisplayKind.TableRow,
            DisplayKind.TableRow => DisplayKind.TableCell,
            _ => DisplayKind.None
        };

    /// <summary>Whether a box with one display can be the child of a box with another.</summary>
    static bool Belongs(DisplayKind child, DisplayKind parent) =>
        parent switch
        {
            DisplayKind.Table => child is
                DisplayKind.TableCaption or
                DisplayKind.TableHeaderGroup or
                DisplayKind.TableRowGroup or
                DisplayKind.TableFooterGroup or
                DisplayKind.TableRow,
            DisplayKind.TableHeaderGroup or
                DisplayKind.TableRowGroup or
                DisplayKind.TableFooterGroup =>
                child == DisplayKind.TableRow,
            DisplayKind.TableRow => child == DisplayKind.TableCell,
            _ => child == DisplayKind.Table || !ComputedStyle.IsTable(child)
        };

    /// <summary>
    /// The marker a box shows, and null when it is not a list item or shows none.
    /// </summary>
    /// <remarks>
    /// The counter advances even for an item whose <c>list-style-type</c> is <c>none</c>, which is
    /// what CSS requires and what keeps a deliberately unmarked item from renumbering the ones
    /// after it.
    /// </remarks>
    static ListMarker? Marker(IElement element, ComputedStyle style, ListNumbering numbering)
    {
        if (style.Display != DisplayKind.ListItem)
        {
            return null;
        }

        var ordinal = numbering.Take(element);

        if (style.ListStyle == ListStyleKind.None)
        {
            return null;
        }

        // A marker image replaces the counter style entirely, and is drawn as inline content by
        // `AddChildren` rather than as a marker here. It falls back to this when the source did not
        // resolve — measured, and the reason the check is on the RESOLVED image rather than on the
        // declaration.
        if (style.MarkerImage is not null)
        {
            return null;
        }

        return new()
        {
            Kind = style.ListStyle,
            Ordinal = ordinal
        };
    }

    /// <summary>
    /// Adds the content of one of an element's pseudo-elements, if it has any.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Generated content is INLINE content of the host element rather than a box beside it, which
    /// is what makes <c>::before</c> sit on the host's first line and share its line box. It is
    /// added through the same list the host's own text goes into, so the run-closing that turns
    /// mixed content into anonymous blocks applies to it without knowing it is generated.
    /// </para>
    /// <para>
    /// A pseudo-element has no element and therefore no selector, so the geometry comparison cannot
    /// see it directly — a browser's <c>getBoundingClientRect()</c> cannot either. What it CAN see
    /// is the effect: generated content changes the host's own box, so a scenario measures it
    /// through the element it was added to.
    /// </para>
    /// <para>
    /// A pseudo that is anything but <c>inline</c> gets a box of its own instead, and so does one that
    /// floats or is absolutely positioned. The box is an ordinary one with the pseudo's own style, and
    /// goes where the box of an element in the same place would. A block closes the run it is in, so a
    /// <c>::before</c> lands above the host's own text and an <c>::after</c> below it. That is what makes
    /// the oldest idiom in CSS work: <c>content: ""; display: block; clear: both</c> on an
    /// <c>::after</c>, which is how a container was made to enclose its floats before <c>overflow</c> was
    /// used for it.
    /// </para>
    /// </remarks>
    static void Generated(
        IElement element,
        string pseudo,
        ComputedStyle host,
        DocumentContext context,
        List<LayoutBox> blocks,
        List<InlineItem> inlines,
        List<FloatChild> floats,
        List<FloatChild> positioned,
        AnchorLink? link,
        bool inline)
    {
        if (StyleResolver.ResolvePseudo(element, pseudo, host, context) is not var (style, content))
        {
            return;
        }

        style = Settle(style, host, out var isAtomic);

        // Where the content goes: the host's own line, or a box of the pseudo's own.
        //
        // A path one step further on says that it is something inside the element, which is also how a
        // reader is told whose text is in a box painted apart from it. On the line of a block it is the
        // block's own content, and has none.
        var path = SelectorPath.For(element, pseudo);
        var own = style.Display == DisplayKind.Inline
            ? null
            : new LayoutBox
            {
                Style = style,
                Selector = path,
                Within = context.Within,
                Order = context.NextOrder()
            };

        var target = own is null ? inlines : [];
        var selector = own is null && inline ? path : null;

        // A box of its own is what is in the element round it, and not what is in the box.
        var within = own is null ? context.Within : null;

        if (own is null)
        {
            within = PaintedApart(
                style with
                {
                    Transform = null,
                    Overflow = OverflowKind.Visible
                },
                null,
                selector,
                context) ?? within;
        }

        // The pseudo's own padding and border, exactly as an inline element's are.
        //
        // Not for a pseudo with a box, which carries the pseudo's style directly, so the surround is
        // already the box's own and adding it again would apply it twice.
        if (style.HasSurround &&
            own is null)
        {
            target.Add(new("", style, selector, Edge: InlineEdgeKind.Leading, Apart: within));
        }

        context.Counters.Enter(style);

        var before = target.Count;
        var text = new StringBuilder();

        foreach (var item in content)
        {
            switch (item.Kind)
            {
                case ContentKind.Text:
                    text.Append(item.Text);
                    break;

                case ContentKind.Attribute:
                    text.Append(element.GetAttribute(item.Text) ?? "");
                    break;

                case ContentKind.Counter:
                    text.Append(ListMarkers.Counter(item.Style, context.Counters.Value(item.Text)));
                    break;

                case ContentKind.Counters:
                    text.Append(string.Join(
                        item.Separator,
                        context.Counters.Values(item.Text)
                            .Select(_ => ListMarkers.Counter(item.Style, _))));
                    break;

                case ContentKind.Quote:
                    text.Append(Quote(item, style, context));
                    break;

                case ContentKind.Image:
                    Flush();

                    // Resolved through the same store an <img src> and a background url() go
                    // through, so a stylesheet naming an image is bound by the same policy. An
                    // image that does not resolve contributes nothing, as one in the markup does.
                    if (context.Images.Resolve(item.Text, out var reason) is { } image)
                    {
                        target.Add(new(
                            "",
                            style,
                            selector,
                            Image: image,
                            Link: link,
                            Apart: within,
                            Order: context.NextOrder()));
                    }
                    else if (context.Reports)
                    {
                        Diagnostic.Image(
                            context.OnDiagnostic,
                            $"{element.LocalName}::{pseudo}",
                            item.Text,
                            reason);
                    }

                    break;
            }
        }

        Flush();
        context.Counters.Leave();

        if (own is null)
        {
            if (style.HasSurround)
            {
                target.Add(new("", style, selector, Edge: InlineEdgeKind.Trailing, Apart: within));
            }
            else if (target.Count == before)
            {
                target.Add(new("", style, selector, IsEmpty: true, Apart: within));
            }

            return;
        }

        // Added even when it holds nothing. `content: ""` is the whole of the clearfix idiom, and a box
        // dropped for being empty is a box whose margins and `clear` are dropped with it — which is the
        // only thing that idiom asks for.
        Fill(own, style, [], target);
        Add(own, host, isAtomic, context, blocks, inlines, floats, positioned, link);

        void Flush()
        {
            if (text.Length == 0)
            {
                return;
            }

            var processed = TextTransform.Apply(WhiteSpace.Process(text.ToString(), style), style);
            text.Clear();

            if (processed.Length > 0)
            {
                // NOT generated when the pseudo took a box of its own. The flag exists to tell the
                // painter that a run has a background to fill even though it has no element to name
                // one — and the pseudo's box has already filled it, so the flag would fill it
                // twice and draw the box's border a second time inside its own padding.
                target.Add(new(
                    processed,
                    style,
                    selector,
                    Link: link,
                    Generated: own is null,
                    Apart: within,
                    Order: context.NextOrder()));
            }
        }
    }

    /// <summary>
    /// The quotation mark one quote keyword draws, and its effect on the nesting depth.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The depth is document-wide, which is CSS's rule: the marks depend on how many quotations are
    /// open anywhere above, so nesting one inside another changes its marks. An opening keyword
    /// reads the pair at the current depth and then descends; a closing one ascends first and reads
    /// the pair it arrives at, so a matched pair uses one pair of marks.
    /// </para>
    /// <para>
    /// A depth past the end of the <c>quotes</c> list reuses the LAST pair rather than running out,
    /// which is what keeps a deeply nested quotation from losing its marks. An empty list — from
    /// <c>quotes: none</c> — draws nothing while still tracking the depth.
    /// </para>
    /// </remarks>
    static string Quote(ContentItem item, ComputedStyle style, DocumentContext context)
    {
        var suppressed = item.Text == "\0";

        if (!item.Opening)
        {
            context.QuoteDepth = Math.Max(0, context.QuoteDepth - 1);
        }

        var mark = "";

        if (!suppressed &&
            style.Quotes.Length >= 2)
        {
            var pairs = style.Quotes.Length / 2;
            var pair = Math.Min(context.QuoteDepth, pairs - 1);

            mark = style.Quotes[pair * 2 + (item.Opening ? 0 : 1)];
        }

        if (item.Opening)
        {
            context.QuoteDepth++;
        }

        return mark;
    }

    /// <summary>
    /// Records the widths a <c>&lt;col&gt;</c> or <c>&lt;colgroup&gt;</c> declares.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A column definition generates no box, so its width has nowhere of its own to live and is
    /// appended to a list on the table it belongs to. The list is positional: one entry per column
    /// the definitions cover, in order, which is what lets the grid read the nth column's width
    /// without knowing anything about the elements that declared it.
    /// </para>
    /// <para>
    /// <c>span</c> repeats the width rather than sharing it out — <c>&lt;col span="3"&gt;</c> gives
    /// each of three columns that width, which is what the HTML Standard says and what a table
    /// author expects.
    /// </para>
    /// </remarks>
    static void Columns(IElement element, ComputedStyle style, DocumentContext context)
    {
        // HTML's own limit. Each of them is a column of the grid.
        const int most = 1000;

        int span;
        if (int.TryParse(
                element.GetAttribute("span"),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var declared) &&
            declared > 0)
        {
            span = Math.Min(declared, most);
        }
        else
        {
            span = 1;
        }

        // Appended to whatever this table has collected so far, and attached to the table box once
        // every child has been walked.
        context.PendingColumnBoxes
            .Add(
                new(
            SelectorPath.For(element),
            context.PendingColumns.Count,
            span));

        for (var index = 0; index < span; index++)
        {
            context.PendingColumns.Add(style.Width);
        }
    }

    /// <summary>
    /// The named strings this element sets, from <c>string-set</c>, or null when it sets none.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The value is resolved HERE rather than when a page asks for it, because it is a function of
    /// the element — its own text, or one of its attributes — and the element is what this walk
    /// has. Which page sees it is settled after layout, by <see cref="RunningStrings"/>.
    /// </para>
    /// <para>
    /// The property is read from the stylesheet's own source, because AngleSharp drops it: a
    /// declaration it cannot parse is gone from the rule and from the rule's text alike, so
    /// <c>string-set: title content()</c> comes back indistinguishable from one nobody wrote. See
    /// <see cref="CssSource"/>.
    /// </para>
    /// <para>
    /// The grammar is a comma-separated list of <c>name value…</c> pairs, and the values are the
    /// <c>content</c> grammar: a literal string, <c>attr()</c>, <c>counter()</c>, and
    /// <c>content()</c> for the element's own text. Several values concatenate, which is what makes
    /// <c>string-set: title counter(chapter) ". " content()</c> read as a numbered heading.
    /// </para>
    /// </remarks>
    static List<(string Name, string Value)>? NamedStrings(IElement element, DocumentContext context)
    {
        if (context.Declared(element, "string-set") is not {Length: > 0} declared ||
            declared.Equals("none", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var strings = new List<(string, string)>();

        foreach (var entry in CssValues.SplitLayers(declared))
        {
            var trimmed = entry.Trim();
            var space = trimmed.IndexOf(' ');

            if (space <= 0)
            {
                continue;
            }

            if (CssContent.Parse(trimmed[(space + 1)..]) is not {} content)
            {
                continue;
            }

            var text = new StringBuilder();

            foreach (var item in content)
            {
                switch (item.Kind)
                {
                    case ContentKind.Text:
                        text.Append(item.Text);
                        break;

                    case ContentKind.Element:
                        text.Append(element.TextContent);
                        break;

                    case ContentKind.Attribute:
                        text.Append(element.GetAttribute(item.Text) ?? "");
                        break;

                    case ContentKind.Counter:
                        text.Append(ListMarkers.Counter(item.Style, context.Counters.Value(item.Text)));
                        break;
                }
            }

            strings.Add((trimmed[..space].Trim(), Collapsed(text.ToString())));
        }

        if (strings.Count == 0)
        {
            return null;
        }

        return strings;
    }

    /// <summary>
    /// One named string's text, with its white space collapsed the way a browser collapses an
    /// element's own.
    /// </summary>
    /// <remarks>
    /// <c>content()</c> takes the element's <c>textContent</c>, which carries the newlines and
    /// indentation the markup was written with — a heading spread over three lines of source would
    /// otherwise arrive in the running header with all of it.
    /// </remarks>
    static string Collapsed(string text)
    {
        var collapsed = new StringBuilder(text.Length);
        var space = false;

        foreach (var character in text)
        {
            if (char.IsWhiteSpace(character))
            {
                space = collapsed.Length > 0;
                continue;
            }

            if (space)
            {
                collapsed.Append(' ');
                space = false;
            }

            collapsed.Append(character);
        }

        return collapsed.ToString();
    }

    /// <summary>
    /// The style for an anonymous block box: inherited properties only.
    /// </summary>
    /// <remarks>
    /// CSS says an anonymous box inherits from its parent and takes the initial value for every
    /// non-inherited property — so no margin, no padding, no border and no background, which is
    /// what stops a wrapper from painting a second copy of its parent's decoration.
    /// </remarks>
    static ComputedStyle Anonymous(ComputedStyle parent) =>
        new()
        {
            Display = DisplayKind.Block,
            Color = parent.Color,
            FontFamilies = parent.FontFamilies,
            FontSize = parent.FontSize,
            FontWeight = parent.FontWeight,
            Italic = parent.Italic,
            LineHeight = parent.LineHeight,
            LineHeightScale = parent.LineHeightScale,
            ListStyle = parent.ListStyle,
            BorderSpacingX = parent.BorderSpacingX,
            BorderSpacingY = parent.BorderSpacingY,
            TextAlign = parent.TextAlign,
            TextAlignLast = parent.TextAlignLast,
            TextIndent = parent.TextIndent,
            BlockAlign = parent.BlockAlign,
            BorderCollapse = parent.BorderCollapse,
            HideEmptyCells = parent.HideEmptyCells,
            Orphans = parent.Orphans,
            Widows = parent.Widows,
            Visibility = parent.Visibility,
            WhiteSpace = parent.WhiteSpace
        };
}
