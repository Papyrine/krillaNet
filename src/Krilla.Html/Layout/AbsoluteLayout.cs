/// <summary>
/// Moves relatively positioned boxes and places absolutely positioned ones, once normal flow has
/// finished.
/// </summary>
/// <remarks>
/// <para>
/// A separate pass rather than part of <see cref="BlockLayout"/>, because the two need the tree in
/// opposite orders. An absolute box is positioned against its nearest positioned ancestor, so it
/// cannot be placed until that ancestor has been sized — and the ancestor is sized by flowing
/// children that may themselves declare absolute boxes. Running flow to completion first and
/// descending afterwards breaks that circle without any deferral machinery.
/// </para>
/// <para>
/// A relative box is moved here for a reason of its own: flow must not see the offset at all.
/// <see cref="BlockLayout.Relocate"/> works it out and says why it cannot be applied there. The
/// descent moves a box before it reads the padding box, so whatever is anchored to a relative box
/// is anchored to where it ended up.
/// </para>
/// <para>
/// The containing block is the ancestor's PADDING box, not its content box and not its border box.
/// Measured, not assumed: an absolute box with <c>top: 0; left: 0</c> inside a relatively
/// positioned parent with a 5px border and 10px padding lands on the inside of the border and the
/// outside of the padding.
/// </para>
/// <para>
/// A static ancestor between the box and its containing block is skipped entirely — its own
/// position, margins and padding contribute nothing. That is what makes
/// <c>position: relative</c> on an outer element the standard way to anchor something several
/// levels down.
/// </para>
/// <para>
/// A FIXED box skips every ancestor, positioned or not: its containing block is the initial one,
/// which in paged media is the page. That is the single thing distinguishing it from an absolute
/// box, so treating the two alike is wrong by exactly the offset of the nearest positioned
/// ancestor — invisible whenever there is none, which is most documents.
/// <c>position/fixed</c> measures it.
/// </para>
/// <para>
/// An AUTO margin means something here that it means nowhere else on an absolute box. With an
/// offset at each end and a definite size between them the box is over-constrained, and CSS 2.1
/// §10.3.7 makes the auto margins absorb the slack — which is what centres a box given
/// <c>left: 0; right: 0; margin: 0 auto</c>. Everywhere else an auto margin on such a box is zero.
/// </para>
/// </remarks>
static partial class AbsoluteLayout
{
    /// <summary>
    /// Puts every positioned box under <paramref name="root"/> where it belongs.
    /// </summary>
    /// <param name="root">The root box, already laid out.</param>
    /// <param name="initial">
    /// The initial containing block: what an absolute box with no positioned ancestor is placed
    /// against. In paged media that is the page's content area rather than a scrollable viewport.
    /// </param>
    /// <param name="fonts">The faces available for measuring text.</param>
    /// <param name="pages">
    /// Where the pages of the document end, or null where there are none. A block that a page ends in is
    /// taller on paper than in the document, and it is what it is there that a percentage is of. Measured.
    /// </param>
    public static void Place(LayoutBox root, Rect initial, FontSet fonts, PageEnds? pages = null) =>
        Descend(root, new(initial, initial, initial.Bottom, null, initial, initial, pages, 0), fonts);

    /// <summary>The rectangles a box is measured against on the way down.</summary>
    /// <param name="Initial">The first page's content area, which a fixed box is placed in.</param>
    /// <param name="Containing">The nearest positioned ancestor's padding box, as tall as it is on paper.</param>
    /// <param name="End">Where that ends in the document.</param>
    /// <param name="Holder">The box that is the padding box of, or null for the first page.</param>
    /// <param name="Block">
    /// The content box of the block this one is laid out in, which a sticky box stays inside. For
    /// every part of a table it is the table's: measured, a header cell can reach the last row.
    /// </param>
    /// <param name="Scroller">
    /// What a sticky box's offsets are measured in: the content box of the nearest ancestor that
    /// clips, and the first page when none does. Nothing scrolls on paper, so it is the first page
    /// for a box on any other one too.
    /// </param>
    /// <param name="Pages">Where the pages end, or null in what has pages of its own.</param>
    /// <param name="Moved">How far down everything here was moved.</param>
    readonly record struct Frame(
        Rect Initial,
        Rect Containing,
        float End,
        LayoutBox? Holder,
        Rect Block,
        Rect Scroller,
        PageEnds? Pages,
        float Moved)
    {
        /// <summary>The same with another box to be measured against.</summary>
        public Frame Against(LayoutBox holder, Rect area)
        {
            var height = area.Height;

            if (Pages is not null)
            {
                height = Math.Max(height, Pages.DownEnd(area.Bottom - Moved) - Pages.Down(area.Y - Moved));
            }

            return this with
            {
                Containing = area with {Height = height},
                End = area.Bottom,
                Holder = holder
            };
        }
    }

    static void Descend(LayoutBox box, Frame frame, FontSet fonts)
    {
        // The whole subtree goes, floats included, while the float context keeps the entries it had:
        // content outside flowed as though the offset never happened, and stays there.
        if (box.RelativeOffset is not (0, 0))
        {
            box.Translate(box.RelativeOffset.X, box.RelativeOffset.Y);
            frame = frame with {Moved = frame.Moved + box.RelativeOffset.Y};
        }

        if (box.Style.Position == PositionKind.Sticky)
        {
            var (dx, dy) = Stuck(box, frame);
            box.Translate(dx, dy);
            frame = frame with {Moved = frame.Moved + dy};
        }

        Gather(box);

        // A positioned box becomes the containing block for everything below it; a static one
        // passes its own containing block straight through.
        if (box.Style.IsPositioned)
        {
            frame = frame.Against(box, PaddingBox(box));
        }

        var inner = frame with
        {
            Block = HoldsTableParts(box) ? frame.Block : box.ContentBox,
            Scroller = box.ClipsOverflow ? box.ContentBox : frame.Scroller
        };

        Contents(box, inner, fonts);
    }

    /// <summary>
    /// Places everything in a box, or in an inline element that is painted apart, against what is
    /// round it.
    /// </summary>
    static void Contents(LayoutBox box, Frame inner, FontSet fonts)
    {
        foreach (var inline in box.Apart)
        {
            var (dx, dy) = inline.RelativeOffset;
            Move(inline, dx, dy);

            if (inline.Style.Position == PositionKind.Sticky)
            {
                inline.RelativeOffset = Stuck(inline, inner);
                Move(inline, inline.RelativeOffset.X, inline.RelativeOffset.Y);
            }

            var within = inner with {Moved = inner.Moved + inline.RelativeOffset.Y};

            if (inline.Style.IsPositioned)
            {
                within = within.Against(inline, inline.ContentBox);
            }

            Contents(inline, within, fonts);
        }

        foreach (var child in box.Children.Where(box.Paints))
        {
            Descend(child, child.IsPaged ? inner with {Pages = null} : inner, fonts);
        }

        foreach (var floated in box.Floats)
        {
            if (box.Paints(floated.Box))
            {
                Descend(floated.Box, inner with {Pages = null}, fonts);
            }
        }

        // An inline-block is reached through the line that holds it rather than through Children,
        // and an absolute box declared inside one still has to be placed.
        foreach (var line in box.Lines)
        {
            foreach (var atomic in line.Boxes)
            {
                Descend(atomic, inner with {Pages = null}, fonts);
            }
        }

        foreach (var positioned in box.Positioned)
        {
            if (!box.Paints(positioned.Box))
            {
                continue;
            }

            // A fixed box is anchored to the page rather than to whatever it happens to sit
            // inside, so the ancestor chain this walk has been accumulating does not apply to it.
            var against = positioned.Box.Style.Position == PositionKind.Fixed
                ? inner with
                {
                    Containing = inner.Initial,
                    End = inner.Initial.Bottom,
                    Holder = null,
                    Scroller = inner.Initial
                }
                : inner;

            // Placed before descending into it, because its own descendants are positioned against
            // the box it has just been given.
            Position(positioned.Box, against.Containing, fonts);
            positioned.Box.Against = (against.Holder, against.Containing, against.End);
            Descend(positioned.Box, against with {Pages = null}, fonts);
        }
    }

    static bool HoldsTableParts(LayoutBox box) =>
        box.Style.Display is
            DisplayKind.TableRow or
            DisplayKind.TableRowGroup or
            DisplayKind.TableHeaderGroup or
            DisplayKind.TableFooterGroup;

    /// <summary>
    /// How far a sticky box moves, which is as far as its offsets need and no further than its containing
    /// block.
    /// </summary>
    /// <remarks>
    /// <para>
    /// An offset is a limit here rather than a distance: <c>top: 56px</c> keeps the box 56px inside
    /// the scrolling area's top edge, and does nothing to one already further down. So most sticky
    /// boxes on paper do not move, a table header anywhere but the top of page one being the usual
    /// one, and a <c>bottom</c> limit can bring a box forward from a later page to the first.
    /// </para>
    /// <para>
    /// Run on the way down, so a sticky box inside another is measured from where that one went.
    /// </para>
    /// </remarks>
    static (float X, float Y) Stuck(LayoutBox box, Frame frame)
    {
        var style = box.Style;
        var (scroller, block) = (frame.Scroller, frame.Block);

        var dx = Limit(
            (box.BorderBox.X, box.BorderBox.Right),
            scroller.X + style.Left.ResolveOrNull(scroller.Width),
            scroller.Right - style.Right.ResolveOrNull(scroller.Width),
            block.X + style.MarginLeft.Resolve(block.Width),
            block.Right - style.MarginRight.Resolve(block.Width));

        var dy = Limit(
            (box.BorderBox.Y, box.BorderBox.Bottom),
            scroller.Y + style.Top.ResolveOrNull(scroller.Height),
            scroller.Bottom - style.Bottom.ResolveOrNull(scroller.Height),
            block.Y + style.MarginTop.Resolve(block.Width),
            block.Bottom - style.MarginBottom.Resolve(block.Width));

        return (dx, dy);
    }

    /// <summary>
    /// How far one axis of a sticky box moves.
    /// </summary>
    /// <param name="box">The two edges flow gave it.</param>
    /// <param name="least">What the start edge may not come before, or null for no limit.</param>
    /// <param name="most">What the end edge may not go past, or null for no limit.</param>
    /// <param name="from">The start of the containing block, inside the box's own margin.</param>
    /// <param name="until">Its end, likewise.</param>
    /// <remarks>
    /// The end limit first and the start limit after it, so the start wins where they disagree.
    /// </remarks>
    static float Limit((float Start, float End) box, float? least, float? most, float from, float until)
    {
        var moved = 0f;

        if (most is {} far)
        {
            moved = Math.Min(0, Math.Max(far - box.End, from - box.Start));
        }

        if (least is {} near)
        {
            moved += Math.Max(0, Math.Min(near - box.Start - moved, until - box.End - moved));
        }

        return moved;
    }

    /// <summary>
    /// Sizes and positions one absolute box against <paramref name="containing"/>.
    /// </summary>
    /// <remarks>
    /// Laid out at a provisional origin and moved afterwards, the same order floats use and for the
    /// same reason: a <c>bottom</c> or <c>right</c> offset is measured from the far edge, so the
    /// position cannot be computed until the size is known.
    /// </remarks>
    static void Position(LayoutBox box, Rect containing, FontSet fonts)
    {
        var style = box.Style;
        var width = containing.Width;
        var height = containing.Height;

        var left = style.Left.ResolveOrNull(width);
        var right = style.Right.ResolveOrNull(width);
        var top = style.Top.ResolveOrNull(height);
        var bottom = style.Bottom.ResolveOrNull(height);

        // An auto margin resolves to zero everywhere but the over-constrained case below, so the
        // width the box is given is computed from zeros — which is right, because the case below
        // only arises when the width is NOT auto and so does not depend on them.
        var marginLeft = style.MarginLeft.Resolve(width);
        var marginRight = style.MarginRight.Resolve(width);
        var marginTop = style.MarginTop.Resolve(width);

        var stretched = Height(
            box,
            containing,
            (left, right),
            top,
            bottom,
            marginTop,
            style.MarginBottom.Resolve(width));

        var assigned = Width(box, containing, left, right, marginLeft, marginRight, stretched, fonts);

        // The containing block's height goes down with its width: an absolute box's containing
        // block is a laid-out rectangle, so a percentage height on one always has something
        // definite to resolve against, where a box in flow frequently does not.
        var used = BlockLayout.Layout(
            box,
            0,
            0,
            width,
            fonts,
            assigned,
            assignedHeight: stretched,
            containingHeight: height);

        // CSS 2.1 §10.3.7 and §10.6.4. With an offset at each end AND a definite size between them
        // the equation is over-constrained, and it is the auto margins that absorb the slack: both
        // auto centres the box, one auto takes the whole of it. This is the only place an auto
        // margin on an absolute box means anything other than zero, and it is one of the two
        // standard ways to centre something — `left: 0; right: 0; margin: 0 auto` on a box with a
        // width.
        //
        // A definite size is the condition that matters, and BOTH axes now stretch when it is
        // absent — an auto width spans `left` to `right` and an auto height spans `top` to
        // `bottom`, so in either case the box already fills the gap and there is no slack for a
        // margin to absorb.
        if (left is not null &&
            right is not null &&
            (Definite(box, style.Width) || style is {AspectRatio: > 0, Height.IsAuto: false}))
        {
            (marginLeft, marginRight) = Share(
                width - left.Value - right.Value - box.BorderBox.Width,
                style.MarginLeft.IsAuto,
                style.MarginRight.IsAuto,
                marginLeft,
                marginRight);
        }

        if (top is not null &&
            bottom is not null &&
            Definite(box, style.Height))
        {
            (marginTop, _) = Share(
                height - top.Value - bottom.Value - used,
                style.MarginTop.IsAuto,
                style.MarginBottom.IsAuto,
                marginTop,
                style.MarginBottom.Resolve(width));
        }

        // The static position is where the MARGIN box would have been, so the margin counts there
        // as it does against an offset, and so it is the margin box that a flex container's
        // alignment puts some of before it.
        var x = left is {} fromLeft
            ? containing.X + fromLeft + marginLeft
            : right is {} fromRight
                ? containing.Right - fromRight - marginRight - box.BorderBox.Width
                : (box.StaticPosition?.X ?? containing.X) + marginLeft -
                  box.StaticShare.X * (marginLeft + box.BorderBox.Width + marginRight);

        var y = top is {} fromTop
            ? containing.Y + fromTop + marginTop
            : bottom is {} fromBottom
                ? containing.Bottom - fromBottom - style.MarginBottom.Resolve(width) - used
                : (box.StaticPosition?.Y ?? containing.Y) + marginTop -
                  box.StaticShare.Y * (marginTop + used + style.MarginBottom.Resolve(width));

        box.Translate(x - box.BorderBox.X, y - box.BorderBox.Y);
    }

    /// <summary>
    /// Whether the box has a size of its own on this axis, rather than one the offsets decide.
    /// </summary>
    /// <remarks>
    /// A replaced box always does — its intrinsic size or its aspect ratio supplies one even where
    /// nothing is declared — which is why the image is tested rather than the declaration alone. So
    /// does a table, which is as large as its rows and columns come to and is not stretched. Measured.
    /// </remarks>
    static bool Definite(LayoutBox box, CssLength size) =>
        box.Image is not null || box.Style.Display == DisplayKind.Table || !size.IsAuto;

    /// <summary>
    /// Shares <paramref name="slack"/> between the two margins on one axis.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Both auto splits it, which is the centring. One auto takes whatever the other leaves — so
    /// <c>margin-left: 20px; margin-right: auto</c> pins the box 20px from the start edge and lets
    /// the far margin grow, rather than the two fighting.
    /// </para>
    /// <para>
    /// NEGATIVE slack — a box wider than the gap its offsets leave — is not split. CSS gives the
    /// whole of the overflow to the end margin in a left-to-right box, so the box stays against the
    /// start edge and hangs out of the far one. Splitting it instead pulls the box half its
    /// overflow off the start edge, which looks like a centring bug in exactly the case where
    /// centring was impossible.
    /// </para>
    /// </remarks>
    static (float Start, float End) Share(
        float slack,
        bool autoStart,
        bool autoEnd,
        float start,
        float end)
    {
        if (autoStart &&
            autoEnd)
        {
            if (slack < 0)
            {
                return (0, slack);
            }

            return (slack / 2, slack / 2);
        }

        if (autoStart)
        {
            return (slack - end, end);
        }

        if (autoEnd)
        {
            return (start, slack - start);
        }

        // Over-constrained with nothing auto to absorb it. The end offset is ignored, which is
        // what preferring `left` and `top` below already does.
        return (start, end);
    }

    /// <summary>
    /// The content height to give the box, or null to let its own content decide.
    /// </summary>
    /// <remarks>
    /// <para>
    /// With <c>top</c> and <c>bottom</c> both given and an auto height, CSS 2.1 §10.6.4 solves the
    /// equation for the height rather than for a margin: the box fills the gap the offsets leave,
    /// and the auto margins that would otherwise have absorbed the slack resolve to zero because
    /// there is none. That is the vertical mirror of an auto width spanning <c>left</c> and
    /// <c>right</c>.
    /// </para>
    /// <para>
    /// A CONTENT height, so the surround comes off here. The gap between the offsets is a
    /// margin-box extent and the box's own padding and border sit inside it, which is true whatever
    /// <c>box-sizing</c> says — the number was never a declared one, so there is nothing for that
    /// property to reinterpret.
    /// </para>
    /// <para>
    /// The content itself is NOT stretched. It stays at the top of a box that is now taller than it
    /// needed to be, which is what a browser does and what makes this a sizing change rather than
    /// an alignment one.
    /// </para>
    /// <para>
    /// Nor is a box whose width is settled and whose height an <c>aspect-ratio</c> can take from it.
    /// The offsets give a height only where the ratio needs one to find the width.
    /// </para>
    /// </remarks>
    static float? Height(
        LayoutBox box,
        Rect containing,
        (float? Left, float? Right) sides,
        float? top,
        float? bottom,
        float marginTop,
        float marginBottom)
    {
        var style = box.Style;

        if (top is null ||
            bottom is null ||
            Definite(box, style.Height))
        {
            return null;
        }

        if (style.AspectRatio > 0 &&
            (!style.Width.IsAuto || sides is (not null, not null)))
        {
            return null;
        }

        var surround = style.PaddingTop.Resolve(containing.Width) +
                       style.PaddingBottom.Resolve(containing.Width) +
                       style.BorderWidthY;

        return Math.Max(
            0,
            containing.Height - top.Value - bottom.Value - marginTop - marginBottom - surround);
    }

    /// <summary>
    /// The border-box width to give the box, or null to let the ordinary rules decide.
    /// </summary>
    /// <remarks>
    /// With both <c>left</c> and <c>right</c> given and an auto width, the box stretches to span
    /// whatever is between them — the one case where an absolute box fills its containing block
    /// rather than shrinking to its content. Otherwise it shrinks to fit, as a float does.
    /// </remarks>
    static float? Width(
        LayoutBox box,
        Rect containing,
        float? left,
        float? right,
        float marginLeft,
        float marginRight,
        float? height,
        FontSet fonts)
    {
        if (box.Image is not null || box.Style.Width.Kind != LengthKind.Auto)
        {
            return null;
        }

        // The room the box has is what the offsets leave of the containing block, not the whole of
        // it. CSS 2.1 §10.3.7 subtracts both offsets — treating an auto one as zero — before the
        // shrink-to-fit minimum is taken, so a box at `left: 50%` may wrap where the same content
        // at `left: 0` would not. Passing the full width instead makes every offset box one line
        // too short and as much too wide.
        //
        // With neither offset it is what there is on the side of the static position the box goes, or
        // twice the lesser of the two where a flex container centres it there. Measured.
        var available = containing.Width - (left ?? 0) - (right ?? 0);

        if (left is null &&
            right is null &&
            box.StaticPosition is {} at)
        {
            var before = at.X - containing.X;
            var after = containing.Right - at.X;

            available = box.StaticShare.X switch
            {
                0 => after,
                1 => before,
                _ => 2 * Math.Min(before, after)
            };
        }

        if (left is not null &&
            right is not null &&
            box.Style.Display != DisplayKind.Table)
        {
            var filled = Math.Max(0, available - marginLeft - marginRight);
            return BlockLayout.Fill(box, filled, containing.Width, containing.Height, fonts);
        }

        return BlockLayout.ShrinkToFit(box, containing.Width, fonts, containing.Height, height, available);
    }

    /// <summary>
    /// The padding box: the border box less the border widths.
    /// </summary>
    static Rect PaddingBox(LayoutBox box)
    {
        var style = box.Style;
        return box.BorderBox.Deflate(
            style.BorderTop,
            style.BorderRight,
            style.BorderBottom,
            style.BorderLeft);
    }
}
