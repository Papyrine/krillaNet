namespace Krilla.Html.Styling;

/// <summary>
/// One declaration as the document has it, and where it stands in the cascade.
/// </summary>
/// <param name="Value">Its value, without an <c>!important</c>.</param>
/// <param name="IsImportant">Whether it had one.</param>
/// <param name="Specificity">That of its selector, or the one an inline <c>style</c> has.</param>
/// <param name="Sheet">Which stylesheet it is in.</param>
/// <param name="Index">Where in that stylesheet.</param>
sealed record SourceDeclaration(string Value, bool IsImportant, Priority Specificity, int Sheet, int Index)
{
    public static SourceDeclaration Create(string value, Priority specificity, int sheet, int index)
    {
        var mark = value.LastIndexOf('!');

        if (mark >= 0 &&
            value[(mark + 1)..].Trim().Equals("important", StringComparison.OrdinalIgnoreCase))
        {
            return new(value[..mark].Trim(), true, specificity, sheet, index);
        }

        return new(value, false, specificity, sheet, index);
    }

    /// <summary>Whether this one is used and the other is not.</summary>
    public bool Beats(SourceDeclaration other)
    {
        if (IsImportant != other.IsImportant)
        {
            return IsImportant;
        }

        if (Specificity != other.Specificity)
        {
            return Specificity > other.Specificity;
        }

        if (Sheet != other.Sheet)
        {
            return Sheet > other.Sheet;
        }

        return Index > other.Index;
    }
}
