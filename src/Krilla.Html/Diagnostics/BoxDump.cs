namespace Krilla.Html.Diagnostics;

/// <summary>
/// Extracts element geometry from a laid-out tree, for comparison against a browser.
/// </summary>
/// <remarks>
/// <para>
/// This is the primary fidelity signal, and it earns that place by being exact. A pixel diff of a
/// page of text plateaus somewhere short of identical however correct the layout is, because two
/// rasterisers do not antialias a glyph edge the same way; a box comparison has no such floor. It
/// also localises: "this paragraph is 3px too low" is something to act on, where "the page is 4%
/// different" is not.
/// </para>
/// <para>
/// Border boxes, because that is what <c>getBoundingClientRect()</c> returns. Anonymous boxes are
/// omitted — they correspond to no element, so the browser has nothing to compare them against.
/// </para>
/// </remarks>
public static class BoxDump
{
    /// <summary>
    /// Every element box in <paramref name="root"/>, in document order.
    /// </summary>
    /// <remarks>
    /// Includes images laid out on a line, which have no <see cref="LayoutBox"/> of their own
    /// because they are inline-level. Their geometry is known exactly all the same, so reporting it
    /// is what lets the corpus measure a replaced element in flow rather than recording it as
    /// something the engine did not produce.
    /// </remarks>
    internal static List<BoxGeometry> Collect(LayoutBox root)
    {
        var boxes = new List<BoxGeometry>();

        // Inline elements have no box of their own, so their geometry is accumulated from the text
        // runs they produced and added once the whole tree is walked. Keyed by selector because an
        // inline that wraps has one fragment per line and the browser reports their union.
        var inlines = new Dictionary<string, Rect>();

        // The blocks in flow, any of which may be inside an inline element.
        var blocks = new List<BoxGeometry>();

        Walk(root, null);

        // Anything that also produced a real box is dropped rather than reported twice: an
        // inline-block, a float and a table cell all generate text runs AND a LayoutBox, and the
        // box is the better answer — it carries the borders and padding the runs do not.
        var placed = boxes.Select(_ => _.Selector).ToHashSet(StringComparer.Ordinal);

        // One that is reaches round it in a browser's answer, and as far as the block that holds
        // them both every element between is inline.
        foreach (var block in blocks)
        {
            var path = block.Selector;

            while (path.LastIndexOf(" > ", StringComparison.Ordinal) is var cut and >= 0 &&
                   !placed.Contains(path[..cut]))
            {
                path = path[..cut];
                Reach(path, new(block.X, block.Y, block.Width, block.Height));
            }
        }

        foreach (var (selector, rect) in inlines)
        {
            if (!placed.Contains(selector))
            {
                boxes.Add(Geometry(selector, rect));
            }
        }

        return boxes;

        // Recursive rather than over `Descendants()`, because a transform has to accumulate down
        // the tree: a transformed box inside a transformed one carries both, and a flat walk has
        // nowhere to keep the matrix that says so.
        void Walk(LayoutBox box, Matrix3x2? inherited)
        {
            var matrix = Transformed(box, inherited);

            if (box.Selector is {} selector &&
                SelectorPath.IsElement(selector))
            {
                boxes.Add(Geometry(selector, Visual(box.BorderBox, matrix)));
            }

            // A <wbr> generates no box, and a browser says so by returning an empty rectangle at
            // the origin rather than one where the element sits. Reported from the INLINE ITEMS
            // rather than from a line, because it produces no token to hang off one — and it has to
            // be reported at all, or every document containing one has an element the geometry
            // comparison counts as unmatched.
            foreach (var item in box.Inlines)
            {
                if (item is {SoftBreak: true, Selector: {} empty})
                {
                    boxes.Add(Geometry(empty, default));
                }
            }

            foreach (var line in box.Lines)
            {
                OnLine(line, matrix);
            }

            // A column definition generates no box, and a browser reports a rectangle for it all the
            // same — its columns' extent by the height of the row area. Without these the geometry
            // comparison counts every <col> in the document as an element this engine did not
            // produce.
            foreach (var column in box.ColumnBoxes)
            {
                boxes.Add(Geometry(column.Selector, Visual(column.Bounds, matrix)));
            }

            // Elements with nothing in them, and no line to be on, are where one would have started.
            foreach (var empty in box.Empties)
            {
                var content = box.ContentBox;
                var x = content.X + InlineLayout.Slack(box.Style.TextAlign, content.Width);
                var y = content.Y;

                for (var inline = empty.Apart; inline is not null; inline = inline.Within)
                {
                    x += inline.RelativeOffset.X;
                    y += inline.RelativeOffset.Y;
                }

                var path = empty.Selector;

                for (var around = empty.Backdrops?.Count ?? 0; around >= 0 && path is not null; around--)
                {
                    Reach(path, Visual(new(x, y, 0, 0), matrix));
                    path = SelectorPath.Parent(path);
                }
            }

            foreach (var child in box.Children)
            {
                Walk(child, matrix);

                if (child is {Selector: {} inFlow, Style.Display: not (DisplayKind.TableCell or DisplayKind.TableRow)} &&
                    !child.Style.IsRowGroup)
                {
                    // An element round it is round the room it takes, and not round where an offset of
                    // its own has put it.
                    var (dx, dy) = child.RelativeOffset;
                    blocks.Add(Geometry(inFlow, Visual(child.BorderBox.Offset(-dx, -dy), matrix)));
                }
            }

            foreach (var floated in box.Floats)
            {
                Walk(floated.Box, matrix);
            }

            foreach (var positioned in box.Positioned)
            {
                Walk(positioned.Box, matrix);
            }
        }

        void OnLine(LineBox line, Matrix3x2? matrix)
        {
            foreach (var run in line.Runs)
            {
                // As tall as its element, border and padding included. An element with those above and
                // below only has edges of no width, which say nothing about how tall it is.
                var bounds = InlineMetrics.Bounds(run);

                if (run.Selector is not null)
                {
                    bounds = InlineMetrics.Reframe(bounds, run.Style, run.Measured, run.Y);
                }

                Fragment(run.Selector, bounds, run.Backdrops, run.Y, matrix);
            }

            // An inline element's padding and border are part of the rectangle a browser
            // reports for it, and no text run reaches them — so without these an element with
            // `padding: 1px 4px` measures 8px narrow and 2px short.
            foreach (var edge in line.Edges)
            {
                Fragment(edge.Selector, edge.Bounds, edge.Ancestors, edge.Baseline, matrix);
            }

            foreach (var image in line.Images)
            {
                if (image.Selector is {} selector &&
                    SelectorPath.IsElement(selector))
                {
                    boxes.Add(Geometry(selector, Visual(image.Bounds, matrix)));
                }
            }

            foreach (var ended in line.Breaks)
            {
                boxes.Add(Geometry(ended.Selector, Visual(ended.Bounds, matrix)));
            }

            foreach (var mark in line.Marks)
            {
                if (mark.Apart is {} apart)
                {
                    Room(mark, apart, matrix);
                    continue;
                }

                Fragment(mark.Selector, mark.Bounds, mark.Ancestors, mark.Baseline, matrix);
            }

            foreach (var atomic in line.Boxes)
            {
                Walk(atomic, matrix);
            }

            foreach (var (inline, part) in line.Parts)
            {
                OnLine(part, Transformed(inline, matrix));
            }
        }

        // The room an element painted apart left behind, which is part of whatever is round it. A
        // browser keeps no box for an element that paints nothing, though, and says instead where its
        // content is, wherever that has been moved to. Measured, and so is that content in another size
        // is enough to make it keep one.
        void Room(InlineMark mark, LayoutBox apart, Matrix3x2? matrix)
        {
            var follows = true;
            var size = apart.Style.FontSize;

            foreach (var (identity, style, face, _, offset) in
                     InlineFragments.Enclosing(mark.Selector, mark.Ancestors).Reverse())
            {
                follows &= style is
                           {
                               HasSurround: false,
                               IsPositioned: false,
                               OutlineWidth: 0,
                               BackgroundColor: null,
                               BackgroundImage: null
                           } &&
                           style.FontSize == size;

                var rect = InlineMetrics.Reframe(mark.Bounds, style, face, mark.Baseline + offset);

                if (follows)
                {
                    rect = rect.Offset(apart.RelativeOffset.X, apart.RelativeOffset.Y);
                }

                Reach((string) identity, Visual(rect, matrix));
            }
        }

        // Unions one run into the element that produced it AND into every inline ancestor of that
        // element, because a browser's rectangle for `<em>` covers the `<b>` nested inside it. A
        // selector path is its own ancestry, so every prefix of it names one.
        void Fragment(
            string? selector,
            Rect bounds,
            IReadOnlyList<InlineBackdrop>? ancestors,
            float baseline,
            Matrix3x2? matrix)
        {
            if (selector is null)
            {
                return;
            }

            if (SelectorPath.IsElement(selector))
            {
                Reach(selector, Visual(bounds, matrix));
            }

            foreach (var (identity, style, face, _, offset) in InlineFragments.Enclosing(selector, ancestors))
            {
                // An enclosing inline element is reported at ITS OWN height rather than at the
                // height of whatever is nested inside it: a browser's rectangle for a highlighted
                // <span> holding a bordered one stops at the span's own text box, and taking the
                // union of the two vertically is two pixels too tall at each end. Horizontally the
                // union is right, which is why only the vertical span is replaced. Where there is no
                // height at all, on no line, there is none for what is round it either.
                var rect = bounds.Height > 0
                    ? InlineMetrics.Reframe(bounds, style, face, baseline + offset)
                    : bounds;

                Reach((string) identity, Visual(rect, matrix));
            }
        }

        void Reach(string selector, Rect rect) =>
            inlines[selector] = inlines.TryGetValue(selector, out var existing)
                ? Rect.Union(existing, rect)
                : rect;
    }

    /// <summary>The transform that applies inside a box, given the one that applies round it.</summary>
    static Matrix3x2? Transformed(LayoutBox box, Matrix3x2? inherited)
    {
        if (box.Style.Transform is not {} transform)
        {
            return inherited;
        }

        var own = transform.Resolve(box.BorderBox);

        if (inherited is {} outer)
        {
            return CssTransform.Combine(outer, own);
        }

        return own;
    }

    /// <summary>
    /// A box's rectangle as a browser reports it: transformed, when a transform applies.
    /// </summary>
    /// <remarks>
    /// <c>getBoundingClientRect()</c> returns the VISUAL rectangle, so a rotated 60x40 tile comes
    /// back as the 71.96x64.6 box that encloses it. Reporting the untransformed layout box instead
    /// would make every transformed element in the corpus look like a defect, and would leave the
    /// transform arithmetic measured by nothing but pixels.
    /// </remarks>
    static Rect Visual(Rect rect, Matrix3x2? matrix)
    {
        if (matrix is {} applied)
        {
            return CssTransform.Bounds(applied, rect);
        }

        return rect;
    }

    static BoxGeometry Geometry(string selector, Rect rect) =>
        new(selector, Round(rect.X), Round(rect.Y), Round(rect.Width), Round(rect.Height));

    /// <summary>
    /// Lays out <paramref name="html"/> and returns its element geometry, without producing a PDF.
    /// </summary>
    public static async Task<IReadOnlyList<BoxGeometry>> MeasureAsync(
        string html,
        HtmlOptions options,
        Cancel cancel = default)
    {
        using var document = await HtmlConverter
            .ParseAsync(html, options, cancel);

        return Nesting.Run(
            document,
            () =>
            {
                // Through the same `@page` fold the conversion goes through, or a document declaring its
                // own paper would be measured against one rectangle and painted against another.
                using var layout = HtmlConverter.LayoutDocument(
                    document,
                    HtmlConverter.Paged(document, options, out _));

                return Collect(layout.Root);
            });
    }

    /// <summary>
    /// Rounds to two decimals.
    /// </summary>
    /// <remarks>
    /// Layout is float arithmetic and a browser's rects are doubles, so the last bits will never
    /// agree and comparing them raw would report differences of 1e-5 as though they meant
    /// something. Two decimals is finer than any real layout error and coarser than the noise.
    /// </remarks>
    static float Round(float value) =>
        MathF.Round(value, 2);
}
