/// <summary>
/// Lays out a block formatting context: block boxes stacked vertically, with collapsing margins.
/// </summary>
/// <remarks>
/// <para>
/// The contract every method here shares is that <b>a box never applies its own vertical
/// margins</b>. <see cref="Layout"/> is handed the top of the border box and positions from there;
/// whoever calls it is responsible for having consulted <see cref="LeadingMargin"/> first. That
/// split exists because a margin does not belong to one box — it collapses through nesting, so the
/// margin above a box may have come from a grandchild, and only the ancestor placing the box can
/// know the final value.
/// </para>
/// <para>
/// Floats take part, through a <see cref="FloatContext"/> threaded down the tree. A float is
/// removed from the stacking that this class does — it neither advances the flow position nor
/// counts toward the height — and reappears only in the band <see cref="InlineLayout"/> asks for
/// when placing each line. Block boxes beside a float are deliberately NOT narrowed or moved:
/// CSS gives them their full width and lets them overlap, and only the line boxes inside them
/// wrap.
/// </para>
/// <para>
/// Positioned boxes: a relative one is laid out in flow where it would have been without its
/// offset, and an absolute one is skipped by flow entirely. This class records how far the first is
/// to move and where flow WOULD have put the second, which is where it goes when its offsets are
/// auto, and <see cref="AbsoluteLayout"/> moves both afterwards.
/// </para>
/// </remarks>
static class BlockLayout
{
    /// <summary>
    /// Lays out <paramref name="box"/> with its border box starting at
    /// (<paramref name="x"/>, <paramref name="y"/>), and returns the border box height.
    /// </summary>
    /// <param name="box">The box to lay out.</param>
    /// <param name="x">Left edge of the containing block's content box.</param>
    /// <param name="y">Top edge of this box's border box. Margins are the caller's business.</param>
    /// <param name="containingWidth">The containing block's content width.</param>
    /// <param name="fonts">The faces available for measuring text.</param>
    /// <param name="containingHeight">
    /// The containing block's CONTENT height, when that is definite, and null when it is not.
    /// What a percentage <c>height</c>, <c>min-height</c> or <c>max-height</c> resolves against —
    /// CSS 2.1 §10.5 makes such a percentage behave as <c>auto</c> when there is nothing definite
    /// to resolve it against, which is why this is nullable rather than defaulted.
    /// </param>
    /// <param name="assignedHeight">
    /// A content height to use in place of the one the content came to, for a caller that has
    /// already decided how tall the box is: a box stretched between <c>top</c> and <c>bottom</c>, a
    /// stretched flex item, or a table cell once its rows are settled. It is the vertical mirror of
    /// <paramref name="assignedWidth"/>. A DECLARED height still wins, except on a cell, where it is
    /// only the least the cell may be.
    /// </param>
    /// <param name="assignedWidth">
    /// A width to use instead of resolving one, for a box whose width its container decided. A
    /// table cell has one, its column having settled the width before the cell was reached; so
    /// does a float, whose shrink-to-fit width is computed before it is positioned. Resolving
    /// either here from <c>width: auto</c> would fill the containing block instead.
    /// </param>
    /// <param name="floats">
    /// The floats in the enclosing block formatting context, which lines are placed around and new
    /// floats are placed clear of. Null starts a fresh context, which is what a box establishing
    /// its own formatting context wants.
    /// </param>
    /// <param name="align">
    /// The CONTAINER's <see cref="ComputedStyle.BlockAlign"/>, which places this box when it is
    /// narrower than the container and both its horizontal margins were given. Only
    /// <see cref="Place"/> passes it, because only an in-flow block child is aligned: a float, an
    /// absolute box, a flex item and a table cell are each placed by a rule of their own, and
    /// measured, none of them moves.
    /// </param>
    /// <param name="loose">
    /// Whether <paramref name="assignedHeight"/> only says how tall the box is, and is not a height
    /// a percentage inside it can be a part of. A column flex item with no definite basis is given
    /// one of those.
    /// </param>
    /// <param name="pages">
    /// Where the pages of the document end, for a box with floats of its own that is laid out where it
    /// belongs. For any other in flow <paramref name="floats"/> knows.
    /// </param>
    /// <param name="natural">
    /// Whether to leave a declared height out, for a caller asking how tall the content would be, or
    /// one that has flexed the box away from what it declared.
    /// </param>
    public static float Layout(
        LayoutBox box,
        float x,
        float y,
        float containingWidth,
        FontSet fonts,
        float? assignedWidth = null,
        FloatContext? floats = null,
        float? assignedHeight = null,
        float? containingHeight = null,
        TextAlignKind? align = null,
        bool loose = false,
        bool natural = false,
        PageEnds? pages = null)
    {
        var style = box.Style;

        // A box that establishes its own formatting context sees no float from outside it and
        // leaks none outward. Everything else shares its parent's, which is what lets a float
        // declared in one block shorten the lines of a later sibling.
        var ownsFloats = floats is null;
        floats ??= new(pages);
        pages = floats.Pages;
        var outside = floats.Count;

        pages?.Enter(style, y);

        // A table sizes its columns before it can size anything in them, so it takes over from
        // here rather than being a block with unusual children.
        if (style.Display == DisplayKind.Table)
        {
            var tableHeight = TableLayout.Layout(box, x, y, containingWidth, fonts, align, containingHeight, assignedWidth, assignedHeight);

            // The one step of what follows that a table shares: it is moved after it is laid out
            // like any other box, and returning without this left it where flow had put it.
            Relocate(box, containingWidth, containingHeight);
            pages?.Take(box);
            pages?.Leave(style, y);

            return tableHeight;
        }

        var paddingLeft = style.PaddingLeft.Resolve(containingWidth);
        var paddingRight = style.PaddingRight.Resolve(containingWidth);
        var paddingTop = style.PaddingTop.Resolve(containingWidth);
        var paddingBottom = style.PaddingBottom.Resolve(containingWidth);

        var surround = paddingLeft + paddingRight + style.BorderWidthX;
        var surroundY = paddingTop + paddingBottom + style.BorderWidthY;

        // Settled BEFORE the subtree, which is the whole reason a percentage height works at all:
        // a child resolves its own percentage against this box's content height, and that answer
        // has to exist before the child is laid out. It can, because a definite height is one this
        // box was TOLD — declared, resolved against its own containing block, or handed down by an
        // absolute box's offsets — rather than one its content came to. And before the width, which
        // an `aspect-ratio` may take from it.
        var asked = natural ? null : Definite(style.Height, containingHeight, style, surroundY);

        // A replaced box sizes from its own content rather than from its container: an auto width
        // takes the image's intrinsic width instead of filling the line, and the two dimensions
        // are tied by the aspect ratio. Margins are still resolved the ordinary way afterwards, so
        // `margin: 0 auto` centres an image exactly as it centres a div.
        float? replacedWidth = null;
        float? replacedHeight = null;

        if (box.Image is { } replaced)
        {
            var size = ReplacedSizing.Resolve(
                style,
                replaced,
                containingWidth,
                surround,
                surroundY,
                containingHeight,
                assignedWidth - surround,
                assignedHeight);
            replacedWidth = size.Width;
            replacedHeight = size.Height;
        }

        var (marginLeft, contentWidth) = (assignedWidth, replacedWidth) switch
        {
            ({ } given, _) => (0f, Math.Max(0, given - surround)),
            (_, { } fixedWidth) => (ResolveReplacedMargin(style, containingWidth, surround, fixedWidth, align), fixedWidth),
            _ => ResolveHorizontal(
                style,
                containingWidth,
                surround,
                align,
                RatioSizing.Widths(box, fonts, asked, containingHeight, surround, surroundY))
        };

        var borderBoxWidth = contentWidth + paddingLeft + paddingRight + style.BorderWidthX;
        var borderBoxX = x + marginLeft;
        var contentX = borderBoxX + style.BorderLeft + paddingLeft;
        var contentY = y + style.BorderTop + paddingTop;

        var isCell = style.Display == DisplayKind.TableCell;
        var declared = replacedHeight ?? asked ?? assignedHeight;

        // A cell is the exception. Its own height is the least it may be, so nothing in it can be a
        // part of that, and `TableLayout` lays it out again once its rows say how tall it is. A
        // `min-height` and a `max-height` do nothing to one, which CSS 2.1 §10.7 leaves undefined.
        if (isCell)
        {
            declared = assignedHeight;
        }

        var ratio = isCell ? null : RatioSizing.Height(style, contentWidth, surround, surroundY);

        // And what the children see. Clamped, because the used height is what they resolve
        // against; null when this box has no definite height of its own, which stops the
        // percentage in its tracks exactly as CSS asks. A height out of an `aspect-ratio` is
        // definite, and stays so where the content then makes the box taller.
        var inner = declared ?? ratio;

        if (inner is { } settled)
        {
            inner = Limit(settled);
        }

        // What a flex container arranges its items in where it has no definite height, which is
        // anything its limits allow. A loose height leaves it no choice and still is not definite.
        var (least, most) = (Limit(0), Limit(float.PositiveInfinity));

        if (loose &&
            asked is null &&
            inner is { } taken)
        {
            (least, most) = (taken, taken);
            inner = null;
        }

        // Nothing in it is on another page than the rest of it, whatever that comes to.
        var isWhole = Paginator.IsWhole(box);

        if (isWhole)
        {
            pages?.Hold();
        }

        float contentHeight;

        if (replacedHeight is { } imageHeight)
        {
            contentHeight = imageHeight;
        }
        else if (style.IsFlexContainer)
        {
            // A flex container's own box is an ordinary block box, so everything above and below
            // this branch applies to it unchanged — the width resolution, the margins, the
            // `min-height` clamp, the relative offset. Only the arrangement of the children is
            // different, which is why this replaces one step rather than taking over the way a
            // table does.
            //
            // Its floats are placed by nobody, because it has none: `float` does not apply to a
            // flex item, and `BoxBuilder` keeps them out of `Floats` rather than leaving them for
            // this to ignore.
            contentHeight = FlexLayout.Layout(
                box,
                contentX,
                contentY,
                contentWidth,
                fonts,
                declared is null ? null : inner,
                least,
                most,
                declared is null && inner is not null);

            // With only a ratio to go by, how tall the items come to is asked first, because the
            // container may not be shorter than that, and then they are arranged in what it gets.
            if (declared is null &&
                inner is { } proportioned)
            {
                FlexLayout.Layout(
                    box,
                    contentX,
                    contentY,
                    contentWidth,
                    fonts,
                    KeepsContent(style) ? Math.Max(proportioned, contentHeight) : proportioned,
                    0,
                    float.PositiveInfinity);
            }

            if (pages is not null)
            {
                contentHeight = pages.Break(box, contentWidth, contentHeight);
            }
        }
        else if (box.IsInlineContainer)
        {
            NoteStatic(box, 0, box.Positioned.Count, contentX, contentY, contentWidth, floats);

            contentHeight = LayoutLines(box, contentX, contentY, contentWidth, fonts, floats, inner);
        }
        else
        {
            contentHeight = LayoutChildren(box, contentX, contentY, contentWidth, fonts, floats, inner, ownsFloats);
        }

        // A box that established this formatting context grows to contain the floats in it; every
        // other box lets them overflow. That asymmetry is CSS 2.1 §10.6.7 and it is measurable:
        // in `float/basic` the root reaches 304px to enclose a float that hangs out of a wrapper
        // ending at 260px, and the wrapper stays 260px. Getting it backwards either clips a
        // trailing float off the last page or pads every block that holds one.
        if (ownsFloats)
        {
            contentHeight = Math.Max(contentHeight, floats.Bottom(contentY) - contentY);
        }

        box.FlowHeight = contentHeight;

        var height = Limit(declared ?? Undeclared(style, contentHeight, isCell ? asked : ratio));

        box.HeightSource = Source(height);

        var borderBoxHeight = height + surroundY;

        box.BorderBox = new(borderBoxX, y, borderBoxWidth, borderBoxHeight);
        box.ContentBox = new(contentX, contentY, contentWidth, height);

        if (pages is not null)
        {
            if (isWhole)
            {
                pages.Release();
                pages.Take(box);
            }
            else
            {
                if (style.IsFlexContainer)
                {
                    pages.Take(box);
                }
                else if (box is {Children: [], Inlines: []})
                {
                    pages.TakeEmpty(y);
                }

                borderBoxHeight = Fold(box, pages);
            }

            pages.Leave(style, y);
        }

        if (style.IsFlexContainer)
        {
            FlexLayout.NoteStatic(box);
        }

        // After the box's own geometry, and after its subtree's: a marker hangs off the item's
        // border edge and sits on the item's FIRST LINE, and that line may be several blocks down
        // and below a margin that collapsed through. Neither is known any earlier than here.
        ListMarkers.Place(box, fonts, _ => floats.Intrusion(outside, _, contentX));

        Relocate(box, containingWidth, containingHeight);
        RelocateInline(box, contentWidth, inner);

        return borderBoxHeight;

        HeightSource Source(float used)
        {
            if (declared is not null ||
                used < contentHeight)
            {
                return HeightSource.Given;
            }

            if (used > contentHeight)
            {
                return HeightSource.Least;
            }

            return HeightSource.Content;
        }

        float Limit(float value)
        {
            if (isCell)
            {
                return value;
            }

            return ClampHeight(value, style, surroundY, containingHeight);
        }
    }

    /// <summary>
    /// Takes what is left empty at the end of a page out of the height of a box that has one of its own, and
    /// returns the height of its border box.
    /// </summary>
    static float Fold(LayoutBox box, PageEnds pages)
    {
        var border = box.BorderBox;

        if (box.HeightSource == HeightSource.Content)
        {
            return border.Height;
        }

        var bottom = pages.Reach(border.Y, border.Bottom, out var under);
        var content = border.Bottom - box.ContentBox.Height + box.FlowHeight;

        if (box.HeightSource == HeightSource.Least &&
            content > bottom)
        {
            bottom = content;
            under = 0;
        }

        box.Under = under;

        if (bottom < border.Bottom)
        {
            box.ContentBox = box.ContentBox with {Height = Math.Max(0, box.ContentBox.Height - border.Bottom + bottom)};
            box.BorderBox = border with {Height = bottom - border.Y};
        }

        return box.BorderBox.Height;
    }

    /// <summary>
    /// Lays out the lines of a block where they belong, and returns how tall they are together.
    /// </summary>
    /// <remarks>
    /// Where a page ends among them and a float goes on from it, less of that is beside the lines overleaf than
    /// there was. So they are laid out again with the page ending there, those above it coming out as they
    /// were. That can end the page at another line, for <c>widows</c>, or leave the next one to end elsewhere.
    /// </remarks>
    static float LayoutLines(
        LayoutBox box,
        float x,
        float y,
        float width,
        FontSet fonts,
        FloatContext floats,
        float? inner)
    {
        if (floats.Pages is not {IsHeld: false} pages)
        {
            return Lines();
        }

        var state = pages.Save();
        var declared = floats.Count;
        List<PageStart> known = [];

        // All the page ends that were found are taken for right at once, which most often they are. Each is
        // found again with those before it known, so one more of them is right every time.
        var ahead = true;

        for (var tries = 0; ; tries++)
        {
            var height = Lines();

            pages.Restore(state);
            pages.TakeLines(box);

            var found = pages.Since(state);
            var same = 0;

            while (same < known.Count &&
                   same < found.Count &&
                   known[same].Top == found[same].Top)
            {
                same++;
            }

            if (same == found.Count)
            {
                if (same + 1 < known.Count)
                {
                    ahead = false;
                    known = known[..same];
                    Again();
                    continue;
                }

                // With more room there can be too few left to end the page there, which it does all the same.
                if (same < known.Count)
                {
                    pages.Restore(state);
                    pages.Begin(known);
                    pages.TakeLines(box);
                }

                return height;
            }

            var top = found[same].Top;

            if (same < known.Count)
            {
                top = Math.Min(top, known[same].Top);
            }

            if (tries > 2 * found.Count + 4 ||
                !floats.Reaches(top, declared))
            {
                return height;
            }

            known = found[..(ahead ? found.Count : same + 1)];
            Again();
        }

        void Again()
        {
            floats.Rewind(declared);
            pages.Restore(state);
            pages.Begin(known);
        }

        // Inline layout works from a zero origin so it never has to know where the block
        // ended up; the lines are moved into place once, here.
        float Lines()
        {
            var height = InlineLayout.Layout(box, x, y, width, fonts, floats, inner);

            foreach (var line in box.Lines)
            {
                line.Translate(x, y);
            }

            return height;
        }
    }

    /// <summary>
    /// Lays out <paramref name="parent"/>'s block children, collapsing margins between them, and
    /// returns the content height.
    /// </summary>
    /// <remarks>
    /// <paramref name="contains"/> says that <paramref name="parent"/> established the formatting
    /// context, which keeps its children's margins inside it at both ends. Passed rather than asked
    /// of the box, because a float, an inline-block, an absolute box, a flex item and a table cell
    /// are told apart from an ordinary block by how they are laid out and by nothing else.
    /// </remarks>
    static float LayoutChildren(
        LayoutBox parent,
        float contentX,
        float contentY,
        float contentWidth,
        FontSet fonts,
        FloatContext floats,
        float? contentHeight,
        bool contains)
    {
        var y = 0f;
        var pending = CollapsedMargin.Empty;

        // Whether the margin collapsing out through the parent's top edge is still being skipped.
        // It covers a RUN of self-collapsing children rather than only the first, because
        // `LeadingMargin` walks that whole run when the ancestor applies the margin — so every
        // margin in the run has already been applied by the time this gets here.
        var escaping = !contains && IsTopOpen(parent, contentWidth);

        var placed = 0;
        var noted = 0;
        var marked = !parent.Style.HasOutsideImage;
        var pages = floats.Pages;

        for (var index = 0; index < parent.Children.Count; index++)
        {
            var child = parent.Children[index];

            // Floats declared ahead of this child go down first, at the flow position reached so
            // far. A float written after two paragraphs starts below them, and one written before
            // any of them starts at the top.
            //
            // Below the last one's MARGIN too, which has not been added yet because it may still
            // collapse with this child's. That is between the two of them: a float is not part of
            // the collapse, and starts below the margin as it stands.
            var reached = contentY + y + pending.Value;

            placed = PlaceFloats(parent, placed, index, contentX, reached, contentWidth, fonts, floats, contentHeight);

            // The same position, recorded rather than used. An absolutely positioned box takes no
            // space, so this is the only moment where "the place flow would have given it" exists —
            // and that is where it goes when its offsets are auto.
            noted = NoteStatic(parent, noted, index, contentX, reached, contentWidth, floats);

            // The guard is only needed while the margin is still escaping through the parent's top
            // edge, because that is the only case where the same question was already asked, by
            // whoever positioned the parent, against a float context that did not yet hold this
            // parent's own floats. Once the run has ended the context is fully up to date and the
            // answer is used here and nowhere else.
            var asks = !escaping || !DeclaresFloat(parent, index);

            // Where the flow stood before the margin was applied, which is what a self-collapsing
            // child has to be able to return to, and what is above it without its own margin.
            var open = y;
            var above = pending;
            var state = pages?.Save();
            var isMoved = false;
            float clearance;

            while (true)
            {
                y = open;

                var leading = LeadingMargin(child, contentWidth, contentHeight, floats, contentY + y, asks);

                pending = above.Merge(leading);

                // Its margin did NOT collapse out through the parent's top edge, because clearance
                // separates the two — so whoever positioned the parent left it out, and it belongs
                // here. The same guard and the same question `LeadingMargin` asks, which is what
                // keeps the two from disagreeing and applying the margin twice or not at all.
                if (escaping &&
                    asks &&
                    TakesClearance(child, floats, contentY + y + pending.Value))
                {
                    escaping = false;
                }

                // Nor did it where the child has turned out not to fit beside a float, and then it
                // does nothing at all. The parent was positioned without it the second time round.
                if (escaping &&
                    floats.WasPushed(child))
                {
                    escaping = false;
                    pending = above;
                }

                if (escaping)
                {
                    // This margin collapsed out through the parent's top edge, so it was already
                    // applied by whoever positioned the parent. Applying it again would double it.
                    pending = CollapsedMargin.Empty;
                }

                y += pending.Value;

                // Clearance, applied after the collapsed margin has been added rather than instead
                // of it: `clear` moves the box down to the bottom of the floats it names, and a
                // margin that already carried it further stands.
                var start = floats.ClearTo(child.Style.Clear, contentY + y);
                clearance = start - contentY - y;
                y = start - contentY;

                var declared = floats.Count;
                var height = Place(child, contentX, start, contentWidth, fonts, floats, contentHeight, parent.Style.BlockAlign);

                // A box inside the child was moved below a float, and its margin was in what has
                // just been applied. Chromium starts again without it, floats included, those
                // declared in the child having been placed by the same margin.
                if (floats.Unsettled &&
                    !escaping)
                {
                    floats.Unsettled = false;
                    floats.Rewind(declared);
                    pages?.Restore(state!.Value);
                    continue;
                }

                // The child itself was. Its margin adjoins nothing now, so the search starts where
                // the flow stands without it, or the ancestor that applied it is told to.
                if (child.AvoidsFloats &&
                    child.BorderBox.Y > start)
                {
                    if (escaping)
                    {
                        if (leading != CollapsedMargin.Empty)
                        {
                            floats.Push(child);
                        }
                    }
                    else if (pending != above)
                    {
                        pages?.Restore(state!.Value);
                        y = open + above.Value;
                        start = floats.ClearTo(child.Style.Clear, contentY + y);
                        height = Place(child, contentX, start, contentWidth, fonts, floats, contentHeight, parent.Style.BlockAlign);
                    }

                    y = child.BorderBox.Y - contentY;
                }

                // What it begins with had no room, so all of it goes to the next page. The floats in it go
                // with it, and fewer of those outside are beside it there.
                if (!isMoved &&
                    pages?.Moved(state!.Value, child.BorderBox.Y) is {} known &&
                    (pages.Floats > state!.Value.Floats ||
                     ((child.AvoidsFloats || Paginator.IsWhole(child)) && floats.Reaches(known[^1].Top, declared))))
                {
                    isMoved = true;
                    floats.Rewind(declared);
                    pages.Restore(state.Value);
                    pages.Begin(known);
                    state = pages.Save();
                    continue;
                }

                y += height;
                break;
            }

            // The first child with a baseline is the one the marker stands beside, and what comes
            // before it stays where it is.
            if (!marked &&
                BoxBaseline.First(child) is {} baseline)
            {
                (parent.MarkerImage, var push) = ListMarkers.ImageBeside(
                    parent.Style,
                    fonts,
                    child.BorderBox.Y,
                    baseline);

                child.Translate(0, push);

                // What is out of flow in a run of words belongs to the item and not to the run.
                if (child.IsAnonymous)
                {
                    InlineLayout.Push(child.Inlines, push);
                }

                y += push;
                marked = true;
            }

            // A self-collapsing box does not SEPARATE the margin above it from the margin below:
            // the two join one collapsed set, which is applied once — to whatever comes after it
            // rather than to the box itself. So the flow position goes back to where the margin
            // started and the box keeps the position the partial collapse gave it, which is what a
            // browser reports for such a box.
            //
            // Applying it twice is what an empty `<div>` between two paragraphs used to do: with a
            // 40px margin above and a 50px margin of its own, everything after it sat 90px down
            // where 50 belongs. CSS 2.1 §8.3.1's collapse-through, and nothing in the corpus held
            // an empty box between two boxes with margins until `float/clearance` did.
            //
            // CLEARANCE takes it out of that rule, which is §8.3.1's own wording: two margins are
            // adjoining only when no clearance separates them, so a box that took any keeps its
            // margins apart like a box with a border.
            if (clearance == 0 &&
                IsSelfCollapsing(child, contentWidth, contentHeight))
            {
                y = open;

                if (!escaping)
                {
                    pending = pending.Merge(TrailingMargin(child, contentWidth, contentHeight));
                }

                continue;
            }

            pending = TrailingMargin(child, contentWidth, contentHeight);
            escaping = false;
        }

        // Out-of-flow boxes declared after the last in-flow child, which is where a trailing float
        // lands and where a trailing absolute box would have gone.
        var end = contentY + y + pending.Value;

        PlaceFloats(parent, placed, parent.Children.Count, contentX, end, contentWidth, fonts, floats, contentHeight);
        NoteStatic(parent, noted, parent.Children.Count, contentX, end, contentWidth, floats);

        // A trailing margin escapes downward only when nothing stops it: no formatting context, no
        // bottom border, no bottom padding, and an auto height. Otherwise it is trapped inside and
        // counts toward the content height.
        if (contains || !IsBottomOpen(parent, contentWidth))
        {
            y += pending.Value;
        }

        // With nothing to stand beside, the marker is at the top of the item, which is at least as
        // tall as the line it would have been on.
        if (!marked)
        {
            (parent.MarkerImage, var line) = ListMarkers.ImageAlone(parent.Style, fonts, contentY);
            y = Math.Max(y, line);
        }

        return y;
    }

    /// <summary>
    /// Lays out one in-flow block child, against the floats beside it when it establishes a
    /// formatting context of its own.
    /// </summary>
    /// <remarks>
    /// <para>
    /// An ordinary block keeps its full width and simply overlaps a float, with only the lines
    /// inside it shortened — the single most surprising rule about floats, and the one
    /// <c>float/basic</c> exists to pin. A box that establishes a block formatting context is the
    /// exception: its border box is narrowed and shifted so it sits BESIDE the float instead.
    /// </para>
    /// <para>
    /// It goes into the first of <see cref="FloatContext.Openings"/> that it fits in once laid out
    /// there, so it is laid out in each until it does. The width it gets in one it keeps for its
    /// whole height, even where the float ends above its bottom: in <c>float/overflow_bfc</c> the
    /// container is 60px tall beside a 90px float and stays 696px wide.
    /// </para>
    /// <para>
    /// Only an AUTO width is narrowed. A box with any other is moved sideways as it is, and below
    /// the float where that is too narrow for it. <c>float/beside</c> measures both. Where it ended
    /// up is read off the box, which the caller needs for more than the height returned.
    /// </para>
    /// </remarks>
    static float Place(
        LayoutBox child,
        float contentX,
        float top,
        float contentWidth,
        FontSet fonts,
        FloatContext floats,
        float? contentHeight,
        TextAlignKind? align)
    {
        if (!child.AvoidsFloats)
        {
            return Layout(
                child,
                contentX,
                top,
                contentWidth,
                fonts,
                floats: floats,
                containingHeight: contentHeight,
                align: align);
        }

        var pages = floats.Pages;
        var state = pages?.Save();

        foreach (var opening in floats.Openings(top, contentX, contentX + contentWidth))
        {
            float height;

            pages?.Restore(state!.Value);

            if (opening.IsFree)
            {
                height = Layout(
                    child,
                    contentX,
                    opening.Top,
                    contentWidth,
                    fonts,
                    containingHeight: contentHeight,
                    align: align,
                    pages: pages);
            }
            else
            {
                height = PlaceBeside(child, opening, contentX, contentWidth, fonts, contentHeight, align, pages);
            }

            // With no float on either side a box too wide for its container hangs out of it as it
            // would anywhere else.
            if (opening.IsTallEnough(height) &&
                opening.IsWideEnough(child.BorderBox.Width))
            {
                return height;
            }
        }

        throw new UnreachableException("Below the last float there is always room.");
    }

    /// <summary>
    /// Lays out a box with a formatting context of its own in the room beside a float.
    /// </summary>
    /// <remarks>
    /// A margin is measured from the container, with the float inside it, so it does nothing until
    /// it reaches past the float. An auto one, and the container's block alignment, share what the
    /// box leaves of the room.
    /// </remarks>
    static float PlaceBeside(
        LayoutBox child,
        Opening opening,
        float contentX,
        float contentWidth,
        FontSet fonts,
        float? contentHeight,
        TextAlignKind? align,
        PageEnds? pages)
    {
        var style = child.Style;
        var left = Math.Max(opening.Left, contentX + style.MarginLeft.Resolve(contentWidth));
        var right = Math.Min(opening.Right, contentX + contentWidth - style.MarginRight.Resolve(contentWidth));
        var room = Math.Max(0, right - left);

        if (style.Display == DisplayKind.Table)
        {
            pages?.Enter(style, opening.Top);

            var height = TableLayout.Layout(child, left, opening.Top, contentWidth, fonts, align, contentHeight, room: room);

            Relocate(child, contentWidth, contentHeight);
            pages?.Take(child);
            pages?.Leave(style, opening.Top);

            return height;
        }

        var surround = style.SurroundX(contentWidth);
        float width;

        if (child.Image is {} image)
        {
            width = surround + ReplacedSizing.Resolve(
                style,
                image,
                contentWidth,
                surround,
                style.SurroundY(contentWidth),
                contentHeight).Width;
        }
        else
        {
            var wanted = style.ContentSize(style.Width.ResolveOrNull(contentWidth), surround) ??
                         Fill(child, room, contentWidth, contentHeight, fonts) - surround;

            width = surround + Clamp(wanted, style, contentWidth, surround);
        }

        return Layout(
            child,
            left + Spare(style, room - width, align),
            opening.Top,
            contentWidth,
            fonts,
            assignedWidth: width,
            containingHeight: contentHeight,
            pages: pages);
    }

    /// <summary>
    /// How far in from the left of the room beside a float a box goes, for having
    /// <paramref name="room"/> to spare in it.
    /// </summary>
    public static float Spare(ComputedStyle style, float room, TextAlignKind? align)
    {
        if (room <= 0)
        {
            return 0;
        }

        return (style.MarginLeft.IsAuto, style.MarginRight.IsAuto) switch
        {
            (true, true) => room / 2,
            (true, false) => room,
            (false, false) => AlignedMargin(0, 0, room, align),
            _ => 0
        };
    }

    /// <summary>
    /// Works out how far a relatively positioned box moves, for <see cref="AbsoluteLayout"/> to
    /// move it once flow has finished.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Recorded rather than applied, because flow has not finished with the box. A float, a table
    /// cell and an inline-block are laid out at the origin and then moved to where they belong, by
    /// the difference between that and where they are, which cancelled an offset already applied.
    /// And a line, a row or a flex item reads baselines and extents out of the subtree, which the
    /// offset must not reach: the box keeps the space it was given and nothing outside it moves.
    /// </para>
    /// <para>
    /// CSS 2.1 §9.4.3: <c>top</c> wins over <c>bottom</c> and <c>left</c> over <c>right</c> when
    /// both are given, and a lone <c>bottom</c> or <c>right</c> moves the box the other way — the
    /// offsets name the direction the box moves AWAY from that edge, so `bottom: 5px` lifts it.
    /// </para>
    /// <para>
    /// A percentage resolves against the containing block's side of the same axis, so <c>top</c>
    /// and <c>bottom</c> take its HEIGHT, unlike a margin or a padding. A null
    /// <paramref name="containingHeight"/> is one that depends on the content, and against that a
    /// percentage is <c>auto</c>: the box stays where it is, or follows the offset opposite.
    /// </para>
    /// </remarks>
    public static void Relocate(LayoutBox box, float containingWidth, float? containingHeight)
    {
        if (box.Style.Position != PositionKind.Relative)
        {
            return;
        }

        var style = box.Style;

        var dx = style.Left.ResolveOrNull(containingWidth) ??
                 -style.Right.ResolveOrNull(containingWidth) ??
                 0;

        var dy = Vertical(style.Top) ??
                 -Vertical(style.Bottom) ??
                 0;

        box.RelativeOffset = (dx, dy);

        float? Vertical(CssLength offset)
        {
            if (offset.IsProportional &&
                containingHeight is null)
            {
                return null;
            }

            return offset.ResolveOrNull(containingHeight ?? 0);
        }
    }

    /// <summary>
    /// The same for the inline elements in <paramref name="box"/>, whose percentages are of it.
    /// </summary>
    static void RelocateInline(LayoutBox box, float containingWidth, float? containingHeight)
    {
        foreach (var inline in box.Apart)
        {
            Relocate(inline, containingWidth, containingHeight);
            RelocateInline(inline, containingWidth, containingHeight);
        }
    }

    /// <summary>
    /// Records the static position of the absolutely positioned boxes declared between two in-flow
    /// positions, and returns how many have now been recorded.
    /// </summary>
    /// <remarks>
    /// One that was inline-level goes where a line with nothing on it would start, so an alignment,
    /// an indent and a float all move it. <see cref="InlineLayout"/> says where one on a line goes,
    /// after this has.
    /// </remarks>
    static int NoteStatic(
        LayoutBox parent,
        int from,
        int until,
        float x,
        float y,
        float width,
        FloatContext floats)
    {
        while (from < parent.Positioned.Count &&
               parent.Positioned[from].Index <= until)
        {
            var box = parent.Positioned[from].Box;
            box.StaticPosition = (x, y);

            if (box.Style.WasInline)
            {
                var opening = floats.Openings(y, x, x + width).First();
                var indent = parent.Style.TextIndent.Resolve(width);
                var left = opening.Left + indent + InlineLayout.Slack(parent.Style.TextAlign, opening.Width - indent);

                box.StaticPosition = (left, y);
            }

            from++;
        }

        return from;
    }

    /// <summary>
    /// Places the floats declared between two in-flow positions, and returns how many have now
    /// been placed.
    /// </summary>
    /// <remarks>
    /// Called as the flow advances rather than once up front, because a float starts at the
    /// position it was declared at. <paramref name="top"/> is that position in absolute
    /// coordinates.
    /// </remarks>
    static int PlaceFloats(
        LayoutBox parent,
        int from,
        int until,
        float contentX,
        float top,
        float contentWidth,
        FontSet fonts,
        FloatContext floats,
        float? contentHeight)
    {
        while (from < parent.Floats.Count &&
               parent.Floats[from].Index <= until)
        {
            var box = parent.Floats[from].Box;
            from++;

            // One written among words is placed with them.
            if (!box.IsOnLine)
            {
                PlaceFloat(box, SizeFloat(box, contentWidth, fonts, contentHeight), contentX, top, contentWidth, floats);
            }
        }

        return from;
    }

    /// <summary>
    /// Lays out one float at a provisional origin, and returns the size of its margin box.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Laid out first and positioned second, which is the only order available: the height decides
    /// which vertical positions it fits in, and the height is not known until its contents have
    /// been flowed. So it is laid out at a provisional origin, measured, placed, and translated by
    /// the difference.
    /// </para>
    /// <para>
    /// A float establishes its own formatting context, so its contents are flowed against a fresh
    /// <see cref="FloatContext"/> — the floats outside it are not in its way, and its own do not
    /// reach out.
    /// </para>
    /// <para>
    /// Auto margins on a float compute to zero rather than centring it (CSS 2.1 §9.5), which is
    /// why they are resolved directly here instead of through
    /// <see cref="ResolveHorizontal"/>.
    /// </para>
    /// </remarks>
    public static (float Width, float Height) SizeFloat(
        LayoutBox box,
        float contentWidth,
        FontSet fonts,
        float? contentHeight)
    {
        var style = box.Style;

        var height = Layout(
            box,
            0,
            0,
            contentWidth,
            fonts,
            ShrinkToFit(box, contentWidth, fonts, contentHeight),
            containingHeight: contentHeight);

        return (
            box.BorderBox.Width + style.MarginLeft.Resolve(contentWidth) + style.MarginRight.Resolve(contentWidth),
            height + style.MarginTop.Resolve(contentWidth) + style.MarginBottom.Resolve(contentWidth));
    }

    /// <summary>
    /// Finds a position for a float of a known size, and moves it there.
    /// </summary>
    /// <remarks>
    /// Clearance first, then the sideways search: a float carrying <c>clear</c> starts below what it
    /// clears and is only then pushed as far to its side as it will go.
    ///
    /// The flow position is where the MARGIN box goes, not the border box. Adding the top margin here as
    /// well as in <see cref="MoveFloat"/> would apply it twice, and a float with <c>margin-top: 10px</c>
    /// would sit 20px down.
    /// </remarks>
    public static void PlaceFloat(
        LayoutBox box,
        (float Width, float Height) size,
        float contentX,
        float top,
        float contentWidth,
        FloatContext floats) =>
        MoveFloat(
            box,
            floats.Place(
                box,
                floats.ClearTo(box.Style.Clear, top),
                size,
                contentX,
                contentX + contentWidth,
                box.Style.MarginTop.Resolve(contentWidth)),
            contentWidth);

    /// <summary>Moves a float to where its margin box goes.</summary>
    public static void MoveFloat(LayoutBox box, Rect margin, float contentWidth) =>
        box.Translate(
            margin.X + box.Style.MarginLeft.Resolve(contentWidth) - box.BorderBox.X,
            margin.Y + box.Style.MarginTop.Resolve(contentWidth) - box.BorderBox.Y);

    /// <summary>
    /// The border-box width a float takes, or null to let the ordinary rules decide.
    /// </summary>
    /// <remarks>
    /// CSS 2.1 §10.3.5 gives a float with an auto width its shrink-to-fit width:
    /// <c>min(max(min-content, available), max-content)</c>. In words, it takes what it wants
    /// unless that will not fit, in which case it takes what is left — but never squeezes below
    /// its longest unbreakable word, which is why a narrow container leaves a float overflowing
    /// rather than mangled.
    /// </remarks>
    /// <param name="box">The box to size.</param>
    /// <param name="contentWidth">The width of the containing block, which percentages are of.</param>
    /// <param name="fonts">The fonts to measure with.</param>
    /// <param name="contentHeight">The height of the containing block, where it has one.</param>
    /// <param name="height">The height the box is given, where its own style does not say.</param>
    /// <param name="room">What the box may take, where that is not the whole containing block.</param>
    public static float? ShrinkToFit(
        LayoutBox box,
        float contentWidth,
        FontSet fonts,
        float? contentHeight,
        float? height = null,
        float? room = null)
    {
        // A replaced float sizes from its image, and a declared width needs no help. Both are
        // handled by the ordinary path, which also applies the aspect ratio. A table works its own
        // width out, unless the room for it is not what it would take it to be.
        if (box.Image is not null ||
            box.Style.Width.Kind != LengthKind.Auto ||
            (box.Style.Display == DisplayKind.Table && room is null))
        {
            return null;
        }

        var available = Math.Max(
            0,
            (room ?? contentWidth) -
            box.Style.MarginLeft.Resolve(contentWidth) -
            box.Style.MarginRight.Resolve(contentWidth));

        var (min, max) = IntrinsicWidths.Measure(box, fonts, contentHeight, height, contentWidth);
        var surround = box.Style.SurroundX(contentWidth);

        // Again, for the limits that are percentages, which measuring took no notice of.
        return surround + Clamp(
            Math.Min(Math.Max(min, available), max) - surround,
            box.Style,
            contentWidth,
            surround);
    }

    /// <summary>
    /// The border-box width of a box that takes all of <paramref name="room"/>, unless its
    /// <c>aspect-ratio</c> and a height say otherwise.
    /// </summary>
    public static float Fill(LayoutBox box, float room, float contentWidth, float? contentHeight, FontSet fonts)
    {
        var style = box.Style;
        var surround = style.SurroundX(contentWidth);
        var surroundY = style.SurroundY(contentWidth);
        var height = Definite(style.Height, contentHeight, style, surroundY);
        var (least, most) = RatioSizing.Widths(box, fonts, height, contentHeight, surround, surroundY);

        var width = Math.Clamp(Math.Max(0, room), least + surround, most + surround);

        return surround + Clamp(width - surround, style, contentWidth, surround);
    }

    /// <summary>
    /// Resolves the horizontal box model, returning the used left margin and content width.
    /// </summary>
    /// <remarks>
    /// CSS 2.1 §10.3.3: the margins, borders, padding and width of a block-level box in normal
    /// flow must sum to the containing block's width. The equation is over-determined, so
    /// something has to give, and which one depends on what was left <c>auto</c> — an auto width
    /// absorbs everything, two auto margins centre the box, and if nothing is auto the right
    /// margin is overridden to make the sum work out.
    ///
    /// <paramref name="proportioned"/> is what an <c>aspect-ratio</c> allows an auto width to be. A
    /// box it stops from filling its container is placed like one a <c>max-width</c> stopped.
    /// </remarks>
    static (float MarginLeft, float ContentWidth) ResolveHorizontal(
        ComputedStyle style,
        float containingWidth,
        float surround,
        TextAlignKind? align,
        (float Least, float Most) proportioned)
    {
        var available = Math.Max(0, containingWidth - surround);
        var marginLeft = style.MarginLeft.ResolveOrNull(containingWidth);
        var marginRight = style.MarginRight.ResolveOrNull(containingWidth);

        // Under `border-box` the declared width is the border box, so the padding and border come
        // out of it here and everything below this line is a content width as before.
        var width = style.ContentSize(style.Width.ResolveOrNull(containingWidth), surround);

        var tentative = width ?? Math.Max(0, available - (marginLeft ?? 0) - (marginRight ?? 0));
        var used = Clamp(
            Math.Clamp(tentative, proportioned.Least, proportioned.Most),
            style,
            containingWidth,
            surround);

        // An auto width that survived clamping absorbs the remaining space, and auto margins
        // become zero rather than competing with it. But if min/max-width overrode it, the
        // specification says to re-run the algorithm treating the clamped value as a specified
        // width — which hands the leftover space back to the margins. That is the whole mechanism
        // behind `max-width` with `margin: 0 auto`, the most common centring idiom there is.
        if (width is null &&
            used == tentative)
        {
            return (marginLeft ?? 0, used);
        }

        var slack = available - used;

        return (marginLeft, marginRight) switch
        {
            (null, null) => (Math.Max(0, slack / 2), used),
            (null, not null) => (Math.Max(0, slack - marginRight.Value), used),
            // Both specified is the over-constrained case. For left-to-right text CSS 2.1 §10.3.3
            // honours the left margin and lets the right absorb the difference, unless the
            // container asked for its blocks aligned.
            (not null, not null) => (AlignedMargin(marginLeft.Value, marginRight.Value, slack, align), used),
            // An auto right margin absorbs the difference, and is what switches block alignment
            // OFF — measured, `margin-right: auto` keeps a child of a centred div at the left edge.
            _ => (marginLeft.Value, used)
        };
    }

    /// <summary>
    /// The left margin of a box whose two horizontal margins were both given, in a container whose
    /// <see cref="ComputedStyle.BlockAlign"/> may place it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <paramref name="room"/> is what the container's content width leaves beside the box's
    /// border box, before either margin is taken out of it.
    /// </para>
    /// <para>
    /// Chromium's rule, measured rather than read off a specification — the HTML Standard words
    /// "align descendants" loosely enough to admit several readings. What is left after BOTH
    /// margins is ADDED to the left one: half of it to centre, all of it to align right. So the
    /// author's margins are kept rather than overridden, and it is the MARGIN box that is aligned:
    /// <c>margin-left: 20px</c> on a 200px child of an 800px centred container puts the border
    /// box at 310, where centring the border box would give 300 and honouring the margin alone 20.
    /// The right margin survives the same way, so a right-aligned child with
    /// <c>margin-right: 20px</c> ends twenty pixels short of the edge.
    /// </para>
    /// <para>
    /// Only what is left OVER is shared. A box wider than its container stays at its left margin,
    /// which is the rule an over-constrained box follows everywhere else.
    /// </para>
    /// </remarks>
    internal static float AlignedMargin(float marginLeft, float marginRight, float room, TextAlignKind? align)
    {
        var leftover = room - marginLeft - marginRight;

        if (leftover <= 0)
        {
            return marginLeft;
        }

        return align switch
        {
            TextAlignKind.Center => marginLeft + leftover / 2,
            TextAlignKind.Right => marginLeft + leftover,
            _ => marginLeft
        };
    }

    /// <summary>
    /// The left margin for a block-level replaced box, whose width is already settled.
    /// </summary>
    /// <remarks>
    /// The same auto-margin rules as an ordinary block — two autos centre, one absorbs — applied
    /// to a width that came from the image rather than from the container. That is what makes
    /// <c>img { display: block; margin: 0 auto }</c> centre a picture.
    /// </remarks>
    static float ResolveReplacedMargin(
        ComputedStyle style,
        float containingWidth,
        float surround,
        float width,
        TextAlignKind? align)
    {
        var room = containingWidth - surround - width;
        var slack = Math.Max(0, room);
        var marginLeft = style.MarginLeft.ResolveOrNull(containingWidth);
        var marginRight = style.MarginRight.ResolveOrNull(containingWidth);

        return (marginLeft, marginRight) switch
        {
            (null, null) => slack / 2,
            (null, not null) => Math.Max(0, slack - marginRight.Value),
            (not null, not null) => AlignedMargin(marginLeft.Value, marginRight.Value, room, align),
            _ => marginLeft.Value
        };
    }

    /// <summary>Applies <c>min-width</c> and <c>max-width</c>, in that precedence.</summary>
    /// <remarks>
    /// Both measure whatever <c>box-sizing</c> says, as <c>width</c> does, so they are deflated to
    /// content widths before being compared against one. A <c>max-width</c> under
    /// <c>border-box</c> that is narrower than the box's own padding clamps the content to zero
    /// rather than to a negative width.
    /// </remarks>
    public static float Clamp(float width, ComputedStyle style, float containingWidth, float surround)
    {
        if (style.ContentSize(style.MaxWidth.ResolveOrNull(containingWidth), surround) is { } max)
        {
            width = Math.Min(width, max);
        }

        // After max-width, so a min wider than the max wins — which is the order CSS specifies.
        if (style.ContentSize(style.MinWidth.ResolveOrNull(containingWidth), surround) is { } min)
        {
            width = Math.Max(width, min);
        }

        return width;
    }

    /// <summary>
    /// The content height of a box nothing gave one, from what its content came to and what else it
    /// has to go by: an <c>aspect-ratio</c>, or the height a cell declared.
    /// </summary>
    static float Undeclared(ComputedStyle style, float content, float? suggested)
    {
        if (suggested is not { } height)
        {
            return content;
        }

        if (style.Display == DisplayKind.TableCell ||
            KeepsContent(style))
        {
            return Math.Max(height, content);
        }

        return height;
    }

    /// <summary>
    /// Whether an <c>aspect-ratio</c> may make the box no shorter than its content.
    /// </summary>
    /// <remarks>
    /// CSS Sizing 4 §5.1: it may not where <c>min-height</c> is <c>auto</c>, which is the initial
    /// value and so the ordinary case, and the box does not scroll. Any <c>min-height</c> an author
    /// writes turns that off, zero included, and so does a percentage that comes to nothing. A
    /// <c>height</c> that comes to nothing does the same.
    /// </remarks>
    static bool KeepsContent(ComputedStyle style) =>
        style is {Height.IsAuto: true, MinHeight.IsAuto: true, Overflow: OverflowKind.Visible};

    /// <summary>Applies <c>min-height</c> and <c>max-height</c>, in that precedence.</summary>
    /// <remarks>
    /// A percentage resolves against <paramref name="containing"/> and is SKIPPED when there is
    /// none, which is CSS 2.1 §10.7's rule: a percentage against an indefinite containing height
    /// behaves as though the property were not there.
    ///
    /// Shortening a box here does not by itself hide what it holds: content keeps drawing past the
    /// bottom edge, which is what <c>overflow: visible</c> asks for. A box that clips is the one
    /// declaring <c>overflow</c>, and it clips in the painter rather than here.
    /// </remarks>
    public static float ClampHeight(float height, ComputedStyle style, float surround, float? containing)
    {
        if (Definite(style.MaxHeight, containing, style, surround) is { } max)
        {
            height = Math.Min(height, max);
        }

        // After max-height, so a minimum taller than the maximum wins — the order CSS specifies,
        // and the one `Clamp` uses for the horizontal pair.
        if (Definite(style.MinHeight, containing, style, surround) is { } min)
        {
            height = Math.Max(height, min);
        }

        return height;
    }

    /// <summary>
    /// One of the three height properties as a CONTENT height, or null when it settles nothing.
    /// </summary>
    /// <remarks>
    /// The one place a vertical percentage is resolved. It goes through <c>box-sizing</c> like
    /// every other declared size, because the property means the same thing however it was written
    /// — <c>height: 50%</c> under <c>border-box</c> names half the containing block's height as a
    /// BORDER box, and the surround comes out of it the same way an absolute length's would.
    /// </remarks>
    public static float? Definite(CssLength length, float? containing, ComputedStyle style, float surround) =>
        length.Kind switch
        {
            LengthKind.Absolute => style.ContentSize(length.Value, surround),
            LengthKind.Percent or LengthKind.Calc when containing is { } basis =>
                style.ContentSize(Math.Max(0, length.Resolve(basis)), surround),
            _ => null
        };

    /// <summary>
    /// The margin that collapses out through <paramref name="box"/>'s top edge.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Its own top margin, plus every descendant top margin that reaches the edge unobstructed. A
    /// border or padding on the top edge stops the collapse, and so does inline content, because
    /// both put something between the margin and the edge.
    /// </para>
    /// <para>
    /// So does CLEARANCE, which is why the float context is threaded in: CSS 2.1 §8.3.1 collapses a
    /// box's top margin with its first child's only when that child has none. Given no context the
    /// question cannot be asked and the collapse happens, which is what every caller outside flow
    /// wants — an absolute box, a table cell and an inline-block are all measured without one.
    /// </para>
    /// </remarks>
    /// <param name="box">The box whose top edge the margin escapes through.</param>
    /// <param name="containingWidth">What a percentage margin resolves against.</param>
    /// <param name="containingHeight">
    /// What a percentage height resolves against, or null when that is not definite. A box with a
    /// height holds its margins apart, and a percentage of something is a height.
    /// </param>
    /// <param name="floats">
    /// The floats in scope, or null when there is nothing to clear past.
    /// </param>
    /// <param name="top">
    /// Where <paramref name="box"/>'s top edge is, in the float context's own coordinates. Only
    /// read when <paramref name="floats"/> is given.
    /// </param>
    /// <param name="asks">
    /// Whether every float that a box in here could clear has been placed.
    /// </param>
    static CollapsedMargin LeadingMargin(
        LayoutBox box,
        float containingWidth,
        float? containingHeight,
        FloatContext? floats = null,
        float top = 0,
        bool asks = true)
    {
        var margin = CollapsedMargin.Of(box.Style.MarginTop.Resolve(containingWidth));

        if (!IsTopOpen(box, containingWidth) || box.IsInlineContainer)
        {
            return margin;
        }

        var inner = Definite(box.Style.Height, containingHeight, box.Style, box.Style.SurroundY(containingWidth));

        for (var index = 0; index < box.Children.Count; index++)
        {
            var child = box.Children[index];

            // A float DECLARED BEFORE this child has not been placed yet. It will be, at the
            // box's content top, which is the position this method is being asked to help decide.
            // So the clearance question is only asked where the answer cannot change underneath
            // it, and `LayoutChildren` applies the same guard so the two always agree.
            var settled = asks && !DeclaresFloat(box, index);

            // Nor can whether the child fits beside such a float be asked in advance. That is found
            // out by laying it out, and remembered for the second time this is asked.
            if (floats?.WasPushed(child) == true)
            {
                break;
            }

            var merged = margin.Merge(LeadingMargin(child, containingWidth, inner, floats, top, settled));

            if (settled &&
                TakesClearance(child, floats, top + merged.Value))
            {
                break;
            }

            margin = merged;

            if (!IsSelfCollapsing(child, containingWidth, inner))
            {
                break;
            }

            // A box with no height and no boundaries does not separate its own margins, so its
            // bottom margin joins the same collapsed set and the walk continues past it.
            margin = margin.Merge(TrailingMargin(child, containingWidth, inner));
        }

        return margin;
    }

    /// <summary>
    /// Whether <paramref name="child"/> would be moved down by <c>clear</c> from
    /// <paramref name="hypothetical"/>, which is where it would sit with <c>clear: none</c>.
    /// </summary>
    /// <remarks>
    /// The test CSS 2.1 §8.3.1 asks for is on the clearance actually TAKEN, not on the declaration:
    /// a box that clears nothing collapses through like any other. §9.5.2 is written in terms of a
    /// hypothetical position for exactly this reason — the answer has to be known before the box is
    /// placed, and placing it is what the answer changes.
    /// </remarks>
    static bool TakesClearance(LayoutBox child, FloatContext? floats, float hypothetical) =>
        floats != null &&
        child.Style.Clear != ClearKind.None &&
        floats.ClearTo(child.Style.Clear, hypothetical) > hypothetical;

    /// <summary>
    /// Whether a float is declared in <paramref name="parent"/> ahead of its child at
    /// <paramref name="index"/>, or just before it.
    /// </summary>
    static bool DeclaresFloat(LayoutBox parent, int index) =>
        parent.Floats.Any(_ => _.Index <= index);

    /// <summary>
    /// The margin that collapses out through <paramref name="box"/>'s bottom edge.
    /// </summary>
    /// <remarks>
    /// A child's margin leaves only from where the content ends. A box that <c>min-height</c> or
    /// <c>max-height</c> has made a different height ends somewhere else, and one with an
    /// <c>aspect-ratio</c> has its height from the ratio, so the margin is dropped: it is neither in
    /// the box nor below it. Read off the finished box, because either limit may be there and change
    /// nothing.
    /// </remarks>
    static CollapsedMargin TrailingMargin(LayoutBox box, float containingWidth, float? containingHeight)
    {
        var margin = CollapsedMargin.Of(box.Style.MarginBottom.Resolve(containingWidth));

        if (!IsBottomOpen(box, containingWidth) ||
            box.IsInlineContainer ||
            box.Style.AspectRatio > 0 ||
            box.FlowHeight != box.ContentBox.Height)
        {
            return margin;
        }

        var inner = Definite(box.Style.Height, containingHeight, box.Style, box.Style.SurroundY(containingWidth));

        for (var index = box.Children.Count - 1; index >= 0; index--)
        {
            var child = box.Children[index];

            if (!IsSelfCollapsing(child, containingWidth, inner))
            {
                return margin.Merge(TrailingMargin(child, containingWidth, inner));
            }

            margin = margin.Merge(WholeMargin(child, containingWidth));
        }

        return margin;
    }

    /// <summary>
    /// Every margin in a box that collapses through itself, which is what comes out of both its ends
    /// together.
    /// </summary>
    /// <remarks>
    /// Its leading and its trailing margin merged come to the same, and each of those goes through the
    /// whole box. Asked for one after the other they doubled the work with every empty box inside
    /// another, and 30 of them took minutes.
    /// </remarks>
    static CollapsedMargin WholeMargin(LayoutBox box, float containingWidth)
    {
        var margin = CollapsedMargin
            .Of(box.Style.MarginTop.Resolve(containingWidth))
            .Merge(CollapsedMargin.Of(box.Style.MarginBottom.Resolve(containingWidth)));

        foreach (var child in box.Children)
        {
            margin = margin.Merge(WholeMargin(child, containingWidth));
        }

        return margin;
    }

    /// <summary>
    /// Whether a margin can collapse through the box's top edge.
    /// </summary>
    /// <remarks>
    /// Never for the root. CSS 2.1 §8.3.1 exempts the root element's margins from collapsing, and
    /// the rule is not a technicality here: a margin that escapes the root has no ancestor left to
    /// apply it, so it would simply be lost and the document would start flush against the page.
    ///
    /// Nor for a box establishing a formatting context, by the same section. A margin belonging to a
    /// flex item would otherwise be applied twice, once inside the container and once outside it.
    /// </remarks>
    static bool IsTopOpen(LayoutBox box, float containingWidth) =>
        !box.IsRoot &&
        !box.EstablishesContext &&
        box.Style.Display != DisplayKind.Table &&
        box.Style.BorderTop == 0 &&
        box.Style.PaddingTop.Resolve(containingWidth) == 0;

    /// <summary>
    /// Whether a margin can collapse through the box's bottom edge.
    /// </summary>
    /// <remarks>
    /// A definite height closes the edge as surely as a border does: the box's own bottom is fixed
    /// by the height, so a child's bottom margin has nowhere to escape to.
    /// </remarks>
    static bool IsBottomOpen(LayoutBox box, float containingWidth) =>
        !box.IsRoot &&
        !box.EstablishesContext &&
        box.Style.Display != DisplayKind.Table &&
        box.Style.BorderBottom == 0 &&
        box.Style.PaddingBottom.Resolve(containingWidth) == 0 &&
        box.Style.Height.Kind != LengthKind.Absolute;

    /// <summary>
    /// Whether the box's own top and bottom margins adjoin each other — a box with nothing in it
    /// to hold them apart.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A replaced box never is, however its height was arrived at. Its content holds the margins
    /// apart exactly as a declared height would, and the height test below cannot see that: an
    /// image sized from its aspect ratio has <c>height: auto</c>, which reads as zero here. Without
    /// this an image's own bottom margin collapses through it and pushes the image down by that
    /// margin.
    /// </para>
    /// <para>
    /// Nor is a box sized by <c>aspect-ratio</c>, which is the same trap reached by a second route
    /// and cost the same debugging round. Its <c>height</c> is auto and its content is empty, so
    /// every test below passes and the box reads as having nothing in it — while it is in fact
    /// fifty pixels tall. `block/aspect_ratio` had its whole page six pixels low from the first
    /// box's own bottom margin collapsing through it and becoming a leading margin for the run.
    /// </para>
    /// </remarks>
    static bool IsSelfCollapsing(LayoutBox box, float containingWidth, float? containingHeight)
    {
        if (box.SelfCollapsing is {} known &&
            known.ContainingWidth == containingWidth &&
            known.ContainingHeight == containingHeight)
        {
            return known.Collapses;
        }

        var collapses = CollapsesThrough(box, containingWidth, containingHeight);
        box.SelfCollapsing = (containingWidth, containingHeight, collapses);
        return collapses;
    }

    static bool CollapsesThrough(LayoutBox box, float containingWidth, float? containingHeight)
    {
        if (box.Image is not null)
        {
            return false;
        }

        var style = box.Style;
        return style.AspectRatio <= 0 &&
               style.Display != DisplayKind.Table &&
               // Nor a box establishing a formatting context, however empty: CSS 2.1 §8.3.1 lets
               // only a box that does not have one collapse through itself. A flex container shows
               // why, two empty items in one being as tall as their margins.
               !box.EstablishesContext &&
               !style.HasOutsideImage &&
               style.BorderWidthY == 0 &&
               style.PaddingTop.Resolve(containingWidth) == 0 &&
               style.PaddingBottom.Resolve(containingWidth) == 0 &&
               Definite(style.Height, containingHeight, style, 0) is null or 0 &&
               Definite(style.MinHeight, containingHeight, style, 0) is null or 0 &&
               !box.IsInlineContainer &&
               box.Children.All(_ => IsSelfCollapsing(_, containingWidth, null));
    }
}
