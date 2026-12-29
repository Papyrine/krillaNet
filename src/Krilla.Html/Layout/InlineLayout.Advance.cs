/// <summary>
/// How far along a line its content reaches.
/// </summary>
static partial class InlineLayout
{
    /// <summary>
    /// Adds up what is on a line, piece of text by piece of text.
    /// </summary>
    /// <remarks>
    /// A piece is what one element has on the line without a break in it, and it is as wide as its
    /// glyphs rounded UP to a whole 1/64 of a pixel, where the next one starts. Measured. So the words
    /// in a piece are added up as they are, and rounding each of them instead comes out too wide. A
    /// character drawn in another face is part of the piece it is written in.
    /// </remarks>
    struct LineAdvance(float start = 0)
    {
        float pieces = start;
        float piece = 0;
        Token? last = null;

        /// <summary>How far everything added reaches.</summary>
        public readonly float Width => pieces + Rounded();

        /// <summary>How far the glyphs added last themselves reach.</summary>
        public readonly float Unrounded => pieces + piece;

        /// <summary>Whether <paramref name="token"/> goes on with the piece added last.</summary>
        public readonly bool Continues(Token token) =>
            last is {} before &&
            token.Kind != TokenKind.Tab &&
            before.Kind != TokenKind.Tab &&
            (token.Marker == MarkerPlacement.Inside
                ? before.Kind == TokenKind.Marker
                : token.Item is not null &&
                  ReferenceEquals(before.Item, token.Item) &&
                  before.ItemStart + before.TextEnd == token.ItemStart + token.TextStart);

        public void Add(Token token) =>
            Add(token, token.Width);

        /// <summary>Adds a token that takes <paramref name="width"/>, whatever its own says.</summary>
        public void Add(Token token, float width)
        {
            if (!Continues(token))
            {
                pieces = Width;
                piece = 0;
            }

            piece += width;
            last = token;
        }

        // An image, a box or the edge of an element has a length for its width, and a length is cut down.
        readonly float Rounded()
        {
            if (last is {} token &&
                (token.Shaped is not null || token.Kind == TokenKind.Marker || token.Marker == MarkerPlacement.Inside))
            {
                return LayoutGrid.Up(piece);
            }

            return LayoutGrid.Down(piece);
        }
    }

    /// <summary>How wide what is on a line is.</summary>
    static float Measure(List<Token> tokens)
    {
        var advance = new LineAdvance();

        foreach (var token in tokens)
        {
            advance.Add(token);
        }

        return advance.Width;
    }
}
