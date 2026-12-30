/// <summary>
/// Where <c>vertical-align</c> puts what is on a line.
/// </summary>
static partial class InlineLayout
{
    /// <summary>
    /// One inline box on a line: the block's own, an element's, or an image or inline-block.
    /// </summary>
    /// <remarks>
    /// <para>
    /// These nest, and a box that is moved off its parent's baseline takes with it everything
    /// inside it: the link in <c>&lt;sup&gt;&lt;a&gt;</c> is as high as the <c>sup</c>. Every one of
    /// them counts towards the line's height, with nothing but another element in it or not, being
    /// as tall as its own <c>line-height</c>.
    /// </para>
    /// <para>
    /// How far a box reaches takes in what it holds, and it is that whole which <c>middle</c>,
    /// <c>text-top</c> and the like align. Measured, and not what CSS 2.1 §10.8.1 says, which is the
    /// box's own <c>line-height</c> alone.
    /// </para>
    /// </remarks>
    sealed class InlineLevel(ComputedStyle style, FontFace face, VerticalAlignKind align, InlineLevel? parent)
    {
        public ComputedStyle Style { get; } = style;
        public FontFace Face { get; } = face;
        public VerticalAlignKind Align { get; } = align;
        public InlineLevel? Parent { get; } = parent;
        public List<InlineLevel> Children { get; } = [];

        /// <summary>How far it reaches above its own baseline, and everything in it.</summary>
        public float Above { get; private set; } = float.NegativeInfinity;

        /// <summary>How far it reaches below, the same way.</summary>
        public float Below { get; private set; } = float.NegativeInfinity;

        /// <summary>How far down its parent's baseline it is moved.</summary>
        public float Shift { get; set; }

        /// <summary>
        /// The boxes in it that are placed by how far it reaches, once that is known.
        /// </summary>
        public List<InlineLevel> Waiting { get; } = [];

        /// <summary>
        /// How far down the line's own baseline it is, which is asked once the whole line is settled.
        /// </summary>
        public float Offset => offset ??= Shift + (Parent?.Offset ?? 0);

        float? offset;

        public void Reach((float Above, float Below) extents)
        {
            Above = Math.Max(Above, extents.Above);
            Below = Math.Max(Below, extents.Below);
        }

        /// <summary>Takes in a box inside it, wherever that has been moved to.</summary>
        public void Hold(InlineLevel child) =>
            Reach((child.Above - child.Shift, child.Below + child.Shift));
    }

    /// <summary>
    /// The inline boxes on one line, settled.
    /// </summary>
    /// <param name="Root">The block's own, which is as tall as the line.</param>
    /// <param name="Levels">The box each token is in, or the token's own.</param>
    /// <param name="Ended">The box the <c>&lt;br&gt;</c> that ended the line is in.</param>
    sealed record LineLevels(InlineLevel Root, InlineLevel[] Levels, InlineLevel Ended);

    /// <summary>
    /// Works out how far the line reaches above and below its baseline, and how far each thing on it
    /// is moved off that.
    /// </summary>
    /// <remarks>
    /// Every line starts from the strut: the zero-width inline box the block's own font and
    /// line-height would produce. It is why an empty line still has height, and why a line holding
    /// only small text is not shorter than the block's line-height.
    /// </remarks>
    static LineLevels Align(LayoutBox box, List<Token> tokens, Token? endedBy, FontSet fonts)
    {
        var strut = fonts.Resolve(box.Style.FontFamilies, box.Style.FontWeight, box.Style.Italic);
        var root = new InlineLevel(box.Style, strut, VerticalAlignKind.Baseline, null);
        root.Reach(Extents(box.Style, strut));

        var levels = new InlineLevel[tokens.Count];

        for (var index = 0; index < tokens.Count; index++)
        {
            var token = tokens[index];

            if (token.Kind == TokenKind.Anchor)
            {
                levels[index] = root;
                continue;
            }

            var level = Enclosing(root, token);

            if (IsAtomic(token.Kind))
            {
                level = Add(level, token.Style, token.Face);
            }
            else if (IsElement(token, box.Style))
            {
                level = Element(level, token.Style, null);
            }

            level.Reach(BaseExtents(token));

            // The face it is drawn in counts too where the element's has no glyph for it, but only for
            // a `line-height` of `normal`. Measured.
            if (token.Drawn is {} drawn &&
                !ReferenceEquals(drawn, token.Face) &&
                token.Style is {LineHeight: null, LineHeightScale: null})
            {
                level.Reach(Extents(token.Style, drawn));
            }

            levels[index] = level;
        }

        var ended = root;

        if (endedBy is {} last)
        {
            ended = Enclosing(root, last);
        }

        Settle(root);

        return new(root, levels, ended);

        InlineLevel Enclosing(InlineLevel level, Token token)
        {
            foreach (var ancestor in token.Backdrops ?? [])
            {
                level = Element(level, ancestor.Style, ancestor.Face);
            }

            return level;
        }

        // What is in an element is together on a line, so only the last box can be the same one.
        InlineLevel Element(InlineLevel parent, ComputedStyle style, FontFace? face)
        {
            if (parent.Children is [.., var latest] &&
                ReferenceEquals(latest.Style, style))
            {
                return latest;
            }

            face ??= fonts.Resolve(style.FontFamilies, style.FontWeight, style.Italic);

            var level = Add(parent, style, face);
            level.Reach(Extents(style, face));
            return level;
        }

        // A list marker's image has the style of the block itself, whose own alignment is of that block
        // on a line further out, or in a row.
        InlineLevel Add(InlineLevel parent, ComputedStyle style, FontFace face)
        {
            var isOwn = !ReferenceEquals(style, box.Style);
            var level = new InlineLevel(
                style,
                face,
                isOwn ? style.VerticalAlign : VerticalAlignKind.Baseline,
                parent);

            parent.Children.Add(level);
            return level;
        }
    }

    /// <summary>
    /// Whether a token is in an inline box of its own, rather than being the block's own text.
    /// </summary>
    /// <remarks>
    /// Text naming no element is a block's own, where an anonymous box has come between the two as
    /// much as where none has. Generated text names none either, and is not.
    /// </remarks>
    static bool IsElement(Token token, ComputedStyle block) =>
        !ReferenceEquals(token.Style, block) &&
        (token.Kind is TokenKind.Edge or TokenKind.Empty ||
         token.Generated ||
         token.Selector is not null);

    /// <summary>
    /// Moves what is in <paramref name="level"/> to where <c>vertical-align</c> puts it, from the
    /// inside out.
    /// </summary>
    /// <remarks>
    /// <c>top</c> and <c>bottom</c> are aligned with the line, or with the nearest box round them that
    /// has one of the two itself, and so wait until everything else in that is known. One that waits
    /// is still moved along with whatever is round it, so a <c>top</c> inside a <c>sup</c> comes out
    /// ABOVE the top of the line. Measured.
    /// </remarks>
    static void Settle(InlineLevel level)
    {
        foreach (var child in level.Children)
        {
            Settle(child);

            if (child.Align is
                VerticalAlignKind.Top or
                VerticalAlignKind.Bottom or
                VerticalAlignKind.TextTop or
                VerticalAlignKind.TextBottom)
            {
                level.Waiting.Add(child);
                continue;
            }

            child.Shift = Shift(child, level);
            level.Hold(child);
        }

        var pinned = level.Waiting.FindAll(_ => _.Align is VerticalAlignKind.Top or VerticalAlignKind.Bottom);

        foreach (var child in level.Waiting.Except(pinned))
        {
            child.Shift = Shift(child, level);
            level.Hold(child);
        }

        if (level.Parent is {} parent &&
            level.Align is not (VerticalAlignKind.Top or VerticalAlignKind.Bottom))
        {
            parent.Waiting.AddRange(pinned);
            return;
        }

        // The tallest is what the line has to be as tall as, and it grows away from the edge that one is
        // pinned to: downward for `top` and upward for `bottom`.
        if (pinned.MaxBy(_ => _.Above + _.Below) is {} tallest)
        {
            var height = tallest.Above + tallest.Below;

            level.Reach(tallest.Align == VerticalAlignKind.Top
                ? (level.Above, height - level.Above)
                : (height - level.Below, level.Below));
        }

        foreach (var child in pinned)
        {
            child.Shift = child.Align == VerticalAlignKind.Top
                ? child.Above - level.Above
                : level.Below - child.Below;
        }
    }

    /// <summary>
    /// How far a token reaches above and below its own alignment point, before
    /// <c>vertical-align</c> moves it.
    /// </summary>
    /// <remarks>
    /// A replaced inline sits its bottom margin edge on the baseline, which is what
    /// <c>vertical-align: baseline</c> means for one. So it reaches its whole height above the
    /// baseline and nothing below — and a tall image consequently pushes the line's top up rather
    /// than growing it downward.
    ///
    /// An inline-block is the case that shows why that is a special rule rather than the general
    /// one: it has a baseline of its own, taken from its last line, so part of it sits BELOW the
    /// line's baseline and the text beside it lines up with its text.
    /// </remarks>
    static (float Above, float Below) BaseExtents(Token token) =>
        token.Kind switch
        {
            TokenKind.Replaced => (token.Height, 0f),
            TokenKind.Box => (token.Baseline, token.Height - token.Baseline),
            _ => Extents(token.Style, token.Face)
        };

    /// <summary>
    /// How far <c>vertical-align</c> moves a box off its parent's baseline, down-positive.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Every keyword measures against the PARENT's font rather than the aligned box's own, which
    /// is what CSS says for <c>middle</c> and what measurement confirms for the rest: giving the
    /// aligned box its own <c>font-size: 10px</c> inside a 32px paragraph moves it not at all.
    /// </para>
    /// <para>
    /// The superscript and subscript offsets are user-agent defined, so — as with list markers and
    /// <c>line-height: normal</c> — there is no correct value to compute and agreeing with the
    /// reference browser is the useful target. Measured across three sizes: the offset is linear
    /// in the font size with an intercept of exactly one pixel, giving <c>size / 3 + 1</c> for
    /// <c>super</c> and <c>size / 5 + 1</c> for <c>sub</c>. Neither is a font metric — the OS/2
    /// table's own superscript offset for this face is 7.63px at 16px where the browser uses 6.33.
    /// </para>
    /// <para>
    /// <c>middle</c> is the only one that reads a metric, and it reads the x-height unrounded:
    /// the ratio holds at 0.5283 of the size at 16, 24 and 32 pixels, which is this face's
    /// <c>sxHeight</c> over its em.
    /// </para>
    /// </remarks>
    static float Shift(InlineLevel level, InlineLevel parent)
    {
        var size = parent.Style.FontSize;

        return level.Align switch
        {
            VerticalAlignKind.Super => -Quantise(size / 3 + 1),
            VerticalAlignKind.Sub => Quantise(size / 5 + 1),
            VerticalAlignKind.TextTop => level.Above - parent.Face.Ascent(size),
            VerticalAlignKind.TextBottom => parent.Face.Descent(size) - level.Below,
            VerticalAlignKind.Middle =>
                (level.Above - level.Below) / 2 - parent.Face.XHeight(size) / 2,
            VerticalAlignKind.BaselineMiddle =>
                (level.Above - level.Below) / 2,
            // The exception to the paragraph above: a length is the box's OWN, because `em` and a
            // percentage are ordinary CSS value resolution against the element that declared them
            // rather than the user-agent arithmetic the keywords are. Negated because a positive
            // `vertical-align` raises and this is down-positive.
            VerticalAlignKind.Length => -Quantise(
                level.Style.VerticalAlignOffset.Resolve(level.Style.ResolveLineHeight(level.Face))),
            _ => 0
        };
    }

    /// <summary>
    /// The inline elements round something on the line, each with how far its baseline is below that
    /// thing's own.
    /// </summary>
    static IReadOnlyList<InlineBackdrop>? Around(Token token, InlineLevel level)
    {
        if (token.Backdrops is not {Count: > 0} ancestors)
        {
            return token.Backdrops;
        }

        // The innermost is last, and is the token's own box where that is in no box of its own.
        var enclosing = level;

        while (!ReferenceEquals(enclosing.Style, ancestors[^1].Style))
        {
            enclosing = enclosing.Parent!;
        }

        var moved = new InlineBackdrop[ancestors.Count];
        var isMoved = false;

        for (var index = ancestors.Count - 1; index >= 0; index--)
        {
            var offset = enclosing.Offset - level.Offset;
            moved[index] = ancestors[index] with {Offset = offset};
            isMoved |= offset != 0;
            enclosing = enclosing.Parent!;
        }

        if (isMoved)
        {
            return moved;
        }

        return ancestors;
    }

    /// <summary>
    /// Snaps a length onto the 1/64 pixel grid a browser lays out on, towards nothing.
    /// </summary>
    /// <remarks>
    /// Blink holds every layout length as a fixed-point <c>LayoutUnit</c> of 1/64 pixel and
    /// truncates toward it, so a superscript offset of 16/3 + 1 is stored as 6.328125 rather than
    /// 6.3333. That is a fortieth of a pixel and it is still visible: the line box it sizes ends
    /// on a fractional row, and the paragraph background painted to that row comes out a different
    /// shade from the browser's. Applied only where a browser's own arithmetic lands off the grid
    /// — everything else here is already whole pixels or comes from the font.
    /// </remarks>
    static float Quantise(float value) =>
        MathF.Truncate(value * 64) / 64;

    /// <summary>
    /// How far an inline box reaches above and below the baseline.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Half-leading: the gap between the declared line height and the font's own content height is
    /// split evenly above and below. That is what centres a generous <c>line-height</c> around the
    /// text rather than letting it hang underneath, and it is also why a line-height smaller than
    /// the font's natural height makes lines overlap rather than clip.
    /// </para>
    /// <para>
    /// The half is FLOORED, which matters more than it looks. With integer ascent and descent an
    /// exact half regularly lands on .5 — 16px text in a 24px line gives 3.5 — and a baseline at
    /// 17.5 rasterises a whole pixel lower than one at 17. Browsers floor, so text sits a pixel
    /// higher than the arithmetic alone suggests; measured against Chrome, flooring here is the
    /// difference between a page of text matching to a handful of pixels and matching exactly.
    /// </para>
    /// <para>
    /// <c>Below</c> is then derived by subtraction rather than computed symmetrically, so the two
    /// still sum to exactly the line height. Flooring both would lose a pixel per line, and a
    /// pixel per line compounds into a wrong page count.
    /// </para>
    /// </remarks>
    static (float Above, float Below) Extents(ComputedStyle style, FontFace face)
    {
        var lineHeight = style.ResolveLineHeight(face);
        var ascent = face.Ascent(style.FontSize);
        var descent = face.Descent(style.FontSize);

        var above = MathF.Floor((lineHeight - (ascent + descent)) / 2) + ascent;
        return (above, lineHeight - above);
    }
}
