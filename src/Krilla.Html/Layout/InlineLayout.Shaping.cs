/// <summary>
/// Turning the text of a block into glyphs.
/// </summary>
/// <remarks>
/// <para>
/// Text is kerned with the text beside it, in the next element as much as in its own, as long as the
/// two are in one font. A margin, a border or padding between them ends that, and so do a
/// <c>vertical-align</c>, an image or a box, a <c>&lt;wbr&gt;</c>, a <c>&lt;br&gt;</c>, a float and an
/// absolute box. An empty element does not.
/// </para>
/// <para>
/// A space at the end of the block or before a <c>&lt;br&gt;</c> is gone before any of that, so the
/// letter before it is not kerned with it. The space a line breaks at is still there, and the letter
/// before it stays kerned with it, unless how wide the line is matters: under any alignment but
/// <c>left</c>, and in an element with a background, a border, a shadow or a decoration. The element is
/// the one the letter is in and not one round it. A letter with a break after it that is not at a space
/// is never kerned with what comes next, and one whose space is in the next element always is.
/// </para>
/// <para>
/// All of it is measured, by <c>text/line_end_kerning</c> and <c>text/element_kerning</c>.
/// </para>
/// </remarks>
static partial class InlineLayout
{
    /// <summary>
    /// Shapes the text of the item at <paramref name="first"/> together with what it is kerned with
    /// after it.
    /// </summary>
    /// <param name="items">The block's content.</param>
    /// <param name="first">The item to start at, which is text.</param>
    /// <param name="spaced">Whether a space has just been collapsed into.</param>
    /// <param name="face">The face the text is in.</param>
    /// <param name="fonts">The faces for what that one lacks.</param>
    /// <param name="into">What has been shaped already, by item.</param>
    static ShapedItem?[] Shape(
        List<InlineItem> items,
        int first,
        bool spaced,
        FontFace face,
        FontSet fonts,
        ShapedItem?[] into)
    {
        if (into.Length == 0)
        {
            into = new ShapedItem?[items.Count];
        }

        var joined = new StringBuilder();
        var parts = new List<(int Index, string Text, HashSet<int>? Hyphens, int Offset)>();
        var before = items[first];

        for (var index = first; index < items.Count; index++)
        {
            var item = items[index];

            if (index > first &&
                items[index - 1].IsBeforeFloat)
            {
                break;
            }

            if (item.IsEmpty ||
                item is {Edge: not InlineEdgeKind.None} && !HoldsApart(item))
            {
                continue;
            }

            if (!IsText(item) ||
                !AreKerned(before, item))
            {
                break;
            }

            var text = SoftHyphens(item.Text, out var hyphens);

            // A space that collapses into the one before it is not between the two words.
            var gone = spaced && !item.Style.PreservesSpaces && text.StartsWith(' ') ? 1 : 0;

            parts.Add((index, text, hyphens, joined.Length - gone));
            joined.Append(text, gone, text.Length - gone);

            if (text.Length > gone)
            {
                spaced = !item.Style.PreservesSpaces && text.EndsWith(' ');
            }

            before = item;
        }

        var runs = ShapedRuns(joined.ToString(), items[first].Style, face, fonts);

        foreach (var (index, text, hyphens, offset) in parts)
        {
            into[index] = new(text, hyphens, runs, offset);
        }

        return into;
    }

    static bool IsText(InlineItem item) =>
        item is
        {
            IsEmpty: false,
            Edge: InlineEdgeKind.None,
            ForcedBreak: false,
            SoftBreak: false,
            Image: null,
            Box: null,
            Anchor: null,
            ListMarker: null
        };

    /// <summary>Whether the edge of an element takes any room.</summary>
    static bool HoldsApart(InlineItem edge)
    {
        var style = edge.Style;

        if (edge.Edge == InlineEdgeKind.Leading)
        {
            return style.BorderLeft != 0 || style.PaddingLeft.Value != 0 || style.MarginLeft.Value != 0;
        }

        return style.BorderRight != 0 || style.PaddingRight.Value != 0 || style.MarginRight.Value != 0;
    }

    /// <summary>
    /// Whether the text of two items with nothing between them is one text to a shaper.
    /// </summary>
    static bool AreKerned(InlineItem before, InlineItem after)
    {
        if (ReferenceEquals(before, after))
        {
            return true;
        }

        var (one, two) = (before.Style, after.Style);

        return one.FontSize == two.FontSize &&
               one.FontWeight == two.FontWeight &&
               one.Italic == two.Italic &&
               one.LetterSpacing == two.LetterSpacing &&
               one.WordSpacing == two.WordSpacing &&
               one.Ligatures == two.Ligatures &&
               one.FontFamilies.SequenceEqual(two.FontFamilies) &&
               !IsMoved(before, after) &&
               !IsMoved(after, before);

        // Whether an element round the one and not the other has a `vertical-align`.
        static bool IsMoved(InlineItem item, InlineItem other) =>
            Around(item).Except(Around(other)).Any(_ => _.VerticalAlign != VerticalAlignKind.Baseline);

        static IEnumerable<ComputedStyle> Around(InlineItem item)
        {
            var around = item.Backdrops ?? Enumerable.Empty<ComputedStyle>();

            if (item.Selector is null &&
                !item.Generated)
            {
                return around;
            }

            return around.Append(item.Style);
        }
    }

    /// <summary>
    /// Whether a token is kerned with what comes after it, and would not be with a line ending between
    /// the two.
    /// </summary>
    static bool IsKernedPast(Token token, bool isExact) =>
        token is {Kind: TokenKind.Word, Shaped: {} shaped, Item: {} item} &&
        token.TextEnd < shaped.Text.Length &&
        token.ItemStart + token.TextEnd < item.End &&
        (shaped.Text[token.TextEnd] != ' ' || isExact || IsMarked(token.Style));

    /// <summary>
    /// Whether every letter before a space at the end of its text is kerned with the next one, back to
    /// where the text or the line starts.
    /// </summary>
    /// <remarks>
    /// Chromium shapes the end of a line again from the last place where that changes nothing, and leaves
    /// it as it is where there is no such place. One letter in an element of its own is the usual case.
    /// </remarks>
    static bool IsKernedThroughout(List<Token> line, int last)
    {
        var token = line[last];

        if (token is not {Shaped: {} shaped, Item: {} item} ||
            shaped.Text[token.TextEnd] != ' ' ||
            token.ItemStart + token.TextEnd + 1 != item.End)
        {
            return false;
        }

        var first = last;

        while (first > 0 &&
               ReferenceEquals(line[first - 1].Item, item) &&
               ReferenceEquals(line[first - 1].Shaped, shaped))
        {
            first--;
        }

        for (var position = line[first].TextStart + 1; position < token.TextEnd; position++)
        {
            if (shaped.Kerning(position) == 0)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Whether an element draws something as wide as its text is.</summary>
    static bool IsMarked(ComputedStyle style) =>
        style.BackgroundColor is not null ||
        style.BackgroundImage is not null ||
        style.BackgroundPicture is not null ||
        style.HasBorder ||
        style.BoxShadows.Length > 0 ||
        style.Decorations.Count > 0;

    /// <summary>
    /// A token shaped with nothing after it, or as it was where that comes to the same.
    /// </summary>
    static Token Alone(Token token)
    {
        if (token.Shaped is not {} shaped ||
            shaped.Kerning(token.TextEnd) == 0)
        {
            return token;
        }

        // From where the ligature it starts inside does, or its first letters would be drawn twice.
        var from = token.TextStart;

        while (shaped.IsJoined(from))
        {
            from--;
        }

        var alone = shaped.Alone(from, token.TextEnd);

        return token with
        {
            Shaped = alone,
            Width = alone.Width(token.TextStart - from, token.TextEnd - from),
            ItemStart = token.ItemStart + from,
            TextStart = token.TextStart - from,
            TextEnd = token.TextEnd - from
        };
    }

    /// <summary>
    /// A token shaped with nothing before it where it starts inside a ligature, or as it was.
    /// </summary>
    static Token Parted(Token token)
    {
        if (token is not {Kind: TokenKind.Word, Shaped: {} shaped} ||
            !shaped.IsJoined(token.TextStart))
        {
            return token;
        }

        // With what comes after it, which it is still kerned with.
        var parted = shaped.Alone(token.TextStart, shaped.Text.Length);
        var length = token.TextEnd - token.TextStart;

        return token with
        {
            Shaped = parted,
            Width = parted.Width(0, length),
            ItemStart = token.ItemStart + token.TextStart,
            TextStart = 0,
            TextEnd = length
        };
    }

    /// <summary>
    /// Undoes the kerning with the spaces at the ends of the block and of what is before a forced break,
    /// which are on no line.
    /// </summary>
    static void LeaveLastSpace(List<Token> tokens)
    {
        var isLast = true;

        for (var index = tokens.Count - 1; index >= 0; index--)
        {
            var token = tokens[index];

            if (token.Kind == TokenKind.Break)
            {
                isLast = true;
                continue;
            }

            if (!isLast ||
                token.Kind == TokenKind.Edge ||
                TakesNoRoom(token) ||
                (token.Kind == TokenKind.Space && Collapses(token)))
            {
                continue;
            }

            if (token.Kind == TokenKind.Word)
            {
                tokens[index] = Alone(token);
            }

            isLast = false;
        }
    }

    /// <summary>
    /// Splits a text where the resolved face stops covering it, and shapes each piece.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <see cref="FontSet.Resolve"/> answers a font-family list and nothing else, so a character
    /// the resolved face lacks was drawn as <c>.notdef</c>: a document in Greek set in a face with
    /// no Greek came out as a row of boxes, silently, with the family resolution having done
    /// exactly what it was asked. Coverage is the other half of the question and it is asked per
    /// CHARACTER, so the answer is a list of runs rather than one face.
    /// </para>
    /// <para>
    /// Each run is shaped over its OWN substring rather than sliced out of one shaping of the
    /// whole. It has to be: a shaper works in one face, and the kerning it would find across a
    /// boundary where the face changes is not kerning any face defines. The cost is that a
    /// document needing fallback shapes once per run, which is the price of drawing the character
    /// at all.
    /// </para>
    /// <para>
    /// The common case is one run over the whole text, which is every document whose text its own face
    /// covers.
    /// </para>
    /// </remarks>
    /// <param name="text">The text.</param>
    /// <param name="style">The style of the element it is in.</param>
    /// <param name="primary">The face it is in.</param>
    /// <param name="fonts">The faces for what that one lacks.</param>
    static List<ShapedRun> ShapedRuns(
        string text,
        ComputedStyle style,
        FontFace primary,
        FontSet fonts)
    {
        FontFace[]? chosen = null;

        for (var index = 0; index < text.Length; index++)
        {
            var codepoint = char.ConvertToUtf32(text, index);
            var length = char.IsSurrogatePair(text, index) ? 2 : 1;

            if (!primary.Covers(codepoint))
            {
                if (chosen is null)
                {
                    chosen = new FontFace[text.Length];
                    Array.Fill(chosen, primary, 0, index);
                }

                var face = fonts.Covering(
                    style.FontFamilies,
                    style.FontWeight,
                    style.Italic,
                    codepoint,
                    primary);

                for (var offset = 0; offset < length; offset++)
                {
                    chosen[index + offset] = face;
                }
            }
            else if (chosen is not null)
            {
                for (var offset = 0; offset < length; offset++)
                {
                    chosen[index + offset] = primary;
                }
            }

            index += length - 1;
        }

        var runs = new List<ShapedRun>();
        var start = 0;

        for (var index = 1; index <= text.Length; index++)
        {
            if (index < text.Length &&
                (chosen is null || ReferenceEquals(chosen[index], chosen[start])))
            {
                continue;
            }

            Add(start, index, chosen?[start] ?? primary);
            start = index;
        }

        if (runs.Count == 0)
        {
            Add(0, 0, primary);
        }

        return runs;

        void Add(int from, int to, FontFace face) =>
            runs.Add(
                new(
                    from,
                    to,
                    face,
                    ShapedText.Create(
                        face,
                        text[from..to],
                        style.FontSize,
                        style.LetterSpacing,
                        style.WordSpacing,
                        style.Features)));
    }

    /// <summary>The run holding <paramref name="position"/>.</summary>
    /// <remarks>
    /// A linear walk, because the list is one entry for every document that needs no fallback and
    /// a handful for one that does.
    /// </remarks>
    static ShapedRun At(List<ShapedRun> runs, int position)
    {
        foreach (var run in runs)
        {
            if (position < run.End)
            {
                return run;
            }
        }

        return runs[^1];
    }

    /// <summary>
    /// Removes the soft hyphens from <paramref name="text"/>, returning the offsets they stood at.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The offsets are into the RETURNED string, and each names the position a break may fall at —
    /// so a soft hyphen between "hy" and "phen" comes back as the offset of the "p".
    /// </para>
    /// <para>
    /// Null when there were none, which is the overwhelmingly common case and worth not allocating
    /// a set for.
    /// </para>
    /// </remarks>
    static string SoftHyphens(string text, out HashSet<int>? offsets)
    {
        offsets = null;

        if (!text.Contains('­'))
        {
            return text;
        }

        var builder = new StringBuilder(text.Length);
        offsets = [];

        foreach (var character in text)
        {
            if (character == '­')
            {
                offsets.Add(builder.Length);
                continue;
            }

            builder.Append(character);
        }

        return builder.ToString();
    }
}
