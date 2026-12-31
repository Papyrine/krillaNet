/// <summary>
/// Floats written among words.
/// </summary>
/// <remarks>
/// <para>
/// One goes beside the line it is written on where there is room for it next to what is on the line
/// already, and that then moves over for it. Otherwise it goes under the line, beside the next. One with
/// nothing before it on its line is there before the line is, and the line goes where there is room for it.
/// </para>
/// <para>
/// CSS 2.1 §9.5.1 says only that it may be no higher than the line box that holds what comes before it. The rest
/// was measured in Chromium, and <c>float/in_paragraph</c> has it.
/// </para>
/// </remarks>
static partial class InlineLayout
{
    /// <summary>
    /// The room one try at a line has, which gets less with every float placed beside it.
    /// </summary>
    /// <param name="floats">What the line is beside.</param>
    /// <param name="opening">The gap between those that it is tried in.</param>
    /// <param name="left">The left edge of the block's content.</param>
    /// <param name="right">The right edge.</param>
    /// <param name="indent">How far in the line starts.</param>
    sealed class LineRoom(FloatContext floats, Opening opening, float left, float right, float indent)
    {
        // Those met on the line, in order, with no rectangle for one that has to wait for it to end.
        readonly List<(Token Token, Rect? Margin)> met = [];

        /// <summary>Where the line starts, from the edge of the block's content.</summary>
        public float Left { get; private set; } = opening.Left - left + indent;

        /// <summary>How wide the line can be.</summary>
        public float Width { get; private set; } = Math.Max(0, opening.Width - indent);

        /// <summary>How many floats have been met, for <see cref="Rewind"/>.</summary>
        public int Count => met.Count;

        /// <summary>
        /// Places a float beside the line where there is room, <paramref name="used"/> being how much of it
        /// is taken, and returns whether there was.
        /// </summary>
        public bool Meet(Token token, float used)
        {
            var style = token.Box!.Style;

            // None goes higher than one before it.
            if (met.Exists(_ => _.Margin is null) ||
                floats.StartsBelow(opening.Top) ||
                floats.ClearTo(style.Clear, opening.Top) > opening.Top ||
                !Fits(used + Math.Max(0, token.Width), Width))
            {
                met.Add((token, null));
                return false;
            }

            var margin = floats.Put(
                token.Box,
                opening.Top,
                (token.Width, token.Height),
                left,
                right,
                style.MarginTop.Resolve(right - left));

            met.Add((token, margin));
            Measure();
            return true;
        }

        /// <summary>Forgets the floats met since there were <paramref name="count"/>.</summary>
        public void Rewind(int count)
        {
            if (count == met.Count)
            {
                return;
            }

            floats.Rewind(floats.Count - met.Skip(count).Count(_ => _.Margin is not null));
            met.RemoveRange(count, met.Count - count);
            Measure();
        }

        /// <summary>
        /// Moves the floats beside the line to where they are, or <paramref name="push"/> below that, and
        /// returns those that go under it.
        /// </summary>
        public List<Token> Settle(float contentWidth, float push)
        {
            var waiting = new List<Token>();

            foreach (var (token, margin) in met)
            {
                if (margin is {} placed)
                {
                    BlockLayout.MoveFloat(token.Box!, placed.Offset(0, push), contentWidth);
                    continue;
                }

                waiting.Add(token);
            }

            return waiting;
        }

        void Measure()
        {
            var bottom = opening.Bottom;

            // One that went to the next page is beside another line than this.
            foreach (var (_, margin) in met)
            {
                if (margin?.Y > opening.Top)
                {
                    bottom = Math.Min(bottom, margin.Value.Y);
                }
            }

            var (start, end) = floats.Band(opening.Top, bottom, left, right);

            Left = start - left + indent;
            Width = Math.Max(0, end - start - indent);
        }
    }

    /// <summary>
    /// The token of a float, as wide and as tall as its margin box.
    /// </summary>
    static Token Floated(
        InlineItem item,
        LayoutBox box,
        FontFace face,
        FontSet fonts,
        float contentWidth,
        bool measuring,
        float? containingHeight)
    {
        if (measuring)
        {
            var (min, max) = IntrinsicWidths.Measure(box, fonts, containingHeight);
            var margins = box.Style.MarginLeft.Resolve(contentWidth) + box.Style.MarginRight.Resolve(contentWidth);

            return new(item.Style, face, max + margins, TokenKind.Float, Box: box, MinWidth: min + margins);
        }

        var (width, height) = BlockLayout.SizeFloat(box, contentWidth, fonts, containingHeight);

        return new(item.Style, face, width, TokenKind.Float, Height: height, Box: box);
    }

    /// <summary>
    /// How far a line reaches with the edges that close elements straight after a float, which have to have
    /// room beside it as well.
    /// </summary>
    static float Closed(LineReach reached, List<Token> tokens, int index)
    {
        for (var next = index + 1; next < tokens.Count; next++)
        {
            var token = tokens[next];

            if (token.Edge == InlineEdgeKind.Trailing)
            {
                reached.Add(token);
                continue;
            }

            if (token.Kind is not (TokenKind.Float or TokenKind.Anchor))
            {
                break;
            }
        }

        return reached.Used;
    }
}
