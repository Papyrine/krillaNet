/// <summary>
/// Where a line may break inside a word.
/// </summary>
static partial class InlineLayout
{
    /// <summary>
    /// Whether a line may break between two characters, by the rule for <c>break-all</c> where
    /// <paramref name="cuts"/> says so.
    /// </summary>
    static bool Breaks(bool cuts, char before, char after)
    {
        if (cuts)
        {
            return CutsBetween(before, after);
        }

        return BreaksBetween(before, after);
    }

    /// <summary>
    /// Whether a line may break between two characters with nothing between them.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Measured out of Chromium for every pair of the characters up to U+00FF and those from U+2000 to
    /// U+205F, rather than taken from UAX #14, which it follows only in part. There is no rule for numbers:
    /// <c>1234567890-1234567890</c> wraps at the dash. And there is none for a dash that starts a word, which
    /// can be left alone on the line above.
    /// </para>
    /// <para>
    /// U+002F SOLIDUS is the one to know about, because a URL is the obvious thing a reader would expect to
    /// wrap. It offers a break only before a letter that is not ASCII, so <c>and/or</c> stays together and the
    /// same in Russian does not. U+2011 NON-BREAKING HYPHEN and U+2007 FIGURE SPACE offer none, that being
    /// what they are for.
    /// </para>
    /// <para>
    /// A soft hyphen is not here, because it has to paint a hyphen where the break is taken. It is taken out
    /// of the text before this sees it.
    /// </para>
    /// </remarks>
    static bool BreaksBetween(char before, char after)
    {
        if (after == '\u200b')
        {
            return false;
        }

        switch (before)
        {
            case '\u200b':
                return after != '\u200f';

            // Of what no other lets go of, a hyphen lets go of these.
            case '-':
                return after != '$' && (!Clings(after) || after is '"' or '\'' or '-' or '|');

            case '?':
                return !IsGlue(after) && (!Clings(after) || after is '-' or '|');

            case '\u2014':
                return after != '\u2014' && !IsGlue(after) && !Clings(after);

            // The leaders and the ellipsis, and the marks that are two in one.
            case >= '\u2024' and <= '\u2026' or '\u203c' or '\u203d' or >= '\u2046' and <= '\u2049' or '\u22ef':
                return !IsGlue(after) && !Clings(after);
        }

        if (IsSpace(before) ||
            IsDivider(before) ||
            before is '\u2010' or '\u2012' or '\u2013' or '\u2027')
        {
            return !Clings(after);
        }

        if (after is '\u2014' or '\u00b4')
        {
            return !Holds(before);
        }

        if (after is '(' or '<' or '[' or '{')
        {
            return "!\"#%&)*+,.:;=>\\]|}~".Contains(before) ||
                   (after != '<' && IsUnit(before));
        }

        if (after is '$' or '%' or '+' or '\\')
        {
            return IsUnit(before);
        }

        if (IsUnit(after) || Opens(after))
        {
            return after != '\u2044' &&
                   ("!$%)+,./:;\\]|}".Contains(before) || IsUnit(before));
        }

        return after >= '\u00a0' &&
               before is '!' or '/' or '|' or '}' &&
               (before == '|' || !IsGlue(after)) &&
               !Clings(after);
    }

    /// <summary>
    /// Whether a line may break between two characters under <c>word-break: break-all</c>.
    /// </summary>
    /// <remarks>
    /// Measured the same way. It is not "anywhere": a line can be cut between letters, digits and most symbols,
    /// and not in front of a comma, a closing bracket or a space with a width of its own, nor after an opening
    /// bracket or a quote. What <see cref="BreaksBetween"/> has no break for is mostly what has none here. But it is
    /// not the same with more added, there being no break here between a dash and a letter that is not ASCII.
    /// </remarks>
    static bool CutsBetween(char before, char after)
    {
        // A line is not cut on either side of the mark on a letter, so one that is all such letters sticks out.
        if (IsMark(before) ||
            IsMark(after))
        {
            return false;
        }

        switch (before)
        {
            case '-' when after >= '\u00a6' && !IsUnit(after) && !IsGlue(after) && !Opens(after) && after is not ('\u00b4' or '\u2014'):
                return false;

            case '$' or '\\' or '\u00b1' or >= '\u00a3' and <= '\u00a5' when after == '%':
                return true;

            case '-' or '$' or '\\' or '\u00b1' or >= '\u00a3' and <= '\u00a5':
            case '\u200b' or '\u200f' or '\u202b' or '\u202e':
            case '\u2010' or >= '\u2012' and <= '\u2014' or >= '\u2024' and <= '\u2026':
            case '\u203c' or '\u203d' or >= '\u2047' and <= '\u2049' or '\u22ef':
            case ',' or '.' or ':' or ';' when after is '$' or '\\':
            case '|' when IsGlue(after):
                return BreaksBetween(before, after);
        }

        if (Holds(before) ||
            after == '\u200b')
        {
            return BreaksBetween(before, after);
        }

        if (IsSpace(before) ||
            IsDivider(before) ||
            before == '\u2027')
        {
            return !Clings(after) || after is '-' or '|';
        }

        // A percent sign stays with a number, and so do the units that are written after one.
        if (after == '%')
        {
            return before is '!' or '?' or '\u2044' or '\u2046' || IsAmount(before);
        }

        if (IsAmount(after))
        {
            return "!?),+./:;]|}".Contains(before) || before is '\u2044' or '\u2046' || IsAmount(before);
        }

        return !IsGlue(after) && (!Clings(after) || after is '-' or '|');
    }

    static bool IsMark(char character) =>
        character > '\u02ff' &&
        char.GetUnicodeCategory(character) is
            UnicodeCategory.NonSpacingMark or
            UnicodeCategory.SpacingCombiningMark or
            UnicodeCategory.EnclosingMark;

    /// <summary>
    /// The first character of each letter in <paramref name="text"/>, with the marks on it, or null where every
    /// character is one.
    /// </summary>
    static int[]? Letters(string text)
    {
        if (text.AsSpan().ContainsAnyExceptInRange('\0', '\u02ff'))
        {
            return StringInfo.ParseCombiningCharacters(text);
        }

        return null;
    }

    /// <summary>
    /// Whether a character is a space that has a width of its own and is no different from a letter to
    /// anything but a line looking for somewhere to break.
    /// </summary>
    /// <remarks>
    /// It is not dropped at either end of a line, does not hang off the end of one, and is not widened to
    /// justify it. U+2007 is not one, nor is U+202F, which are no-break spaces.
    /// </remarks>
    static bool IsSpace(char character) =>
        character is '\u1680' or >= '\u2000' and <= '\u2006' or >= '\u2008' and <= '\u200a' or '\u205f' or '\u3000';

    /// <summary>Whether a character stays with what is before it, whatever that is.</summary>
    static bool Clings(char character) =>
        "!\"'),-./:;?]|}\u00ab\u00bb".Contains(character) ||
        character is
            '\u2010' or '\u2012' or '\u2013' or
            '\u2018' or '\u2019' or >= '\u201b' and <= '\u201d' or '\u201f' or
            >= '\u2024' and <= '\u2027' or
            '\u2039' or '\u203a' or '\u203c' or '\u203d' or '\u2044' or >= '\u2046' and <= '\u2049' or
            '\u22ef' or
            >= '\u200c' and <= '\u200f' or >= '\u202a' and <= '\u202e' or '\u2060' or '\ufeff' ||
        IsSpace(character) ||
        IsDivider(character);

    /// <summary>Whether a character keeps what is after it, whatever that is.</summary>
    static bool Holds(char character) =>
        "\"'([{\u00a1\u00ab\u00b4\u00bb\u00bf\u200d".Contains(character) ||
        character is >= '\u2018' and <= '\u201f' or '\u2039' or '\u203a' or '\u2045' ||
        IsGlue(character);

    /// <summary>Whether a character opens a question, a quotation or a bracket, other than in ASCII.</summary>
    static bool Opens(char character) =>
        character is '\u00a1' or '\u00bf' or '\u201a' or '\u201e' or '\u2045';

    /// <summary>Whether a character is there to hold the two beside it together.</summary>
    static bool IsGlue(char character) =>
        character is '\u00a0' or '\u2007' or '\u2011' or '\u202f' or '\u2060' or '\ufeff';

    /// <summary>Whether a character is one of the rows of dots that divide words in old scripts.</summary>
    static bool IsDivider(char character) =>
        character is '\u2056' or >= '\u2058' and <= '\u205b' or '\u205d' or '\u205e';

    /// <summary>Whether a character is a currency sign, or a unit such as a degree or a prime.</summary>
    static bool IsUnit(char character) =>
        character is
            >= '\u00a2' and <= '\u00a5' or '\u00b0' or '\u00b1' or
            >= '\u2030' and <= '\u2037' or '\u2044' or '\u2057' or
            >= '\u20a0' and <= '\u20cf';

    /// <summary>Whether a character is a unit that is written after its number.</summary>
    static bool IsAmount(char character) =>
        character is '%' or '\u00a2' or '\u00b0' or >= '\u2030' and <= '\u2037' or '\u2057';
}
