namespace Krilla.Html.Styling;

/// <summary>
/// Puts back a <c>text-decoration</c> that has a thickness in it.
/// </summary>
/// <remarks>
/// AngleSharp drops the declaration whole, so <c>underline 4px</c> came back as no line at all. It is
/// taken from the source and written into the cascaded declaration as the four properties it stands
/// for, each of them unless the document has one of its own that beats it.
/// </remarks>
static class DecorationShorthand
{
    public static void Restore(
        IElement element,
        ICssStyleDeclaration declaration,
        DocumentContext context,
        string? pseudo = null)
    {
        if (context.Source(element, "text-decoration", pseudo) is not {} shorthand ||
            Read(shorthand.Value) is not {} parts)
        {
            return;
        }

        Set("text-decoration-line", parts.Line);
        Set("text-decoration-style", parts.Style);
        Set("text-decoration-color", parts.Color);
        Set("text-decoration-thickness", parts.Thickness);

        void Set(string property, string value)
        {
            if (context.Source(element, property, pseudo) is not {} own ||
                shorthand.Beats(own))
            {
                // Removed first, since a value that is refused leaves the one before it.
                declaration.RemoveProperty(property);
                declaration.SetProperty(property, value);
            }
        }
    }

    /// <summary>
    /// The four parts, or null where there is no thickness among them, and so nothing to put back, or
    /// where CSS has no such value.
    /// </summary>
    static (string Line, string Style, string Color, string Thickness)? Read(string value)
    {
        var lines = new List<string>();
        string? style = null;
        string? color = null;
        string? thickness = null;

        foreach (var part in CssValues.SplitArguments(value))
        {
            var word = part.ToLowerInvariant();

            if (word is "none" or "underline" or "overline" or "line-through" or "blink")
            {
                lines.Add(word);
            }
            else if (word is "solid" or "double" or "dotted" or "dashed" or "wavy" &&
                     style is null)
            {
                style = word;
            }
            else if (IsThickness(word) &&
                     thickness is null)
            {
                thickness = word;
            }
            else if (IsColor(word) &&
                     color is null)
            {
                color = word;
            }
            else
            {
                return null;
            }
        }

        if (thickness is null)
        {
            return null;
        }

        return (
            lines.Count == 0 ? "none" : string.Join(' ', lines),
            style ?? "solid",
            color ?? "currentcolor",
            thickness);
    }

    static bool IsThickness(string word) =>
        word is "auto" or "from-font" ||
        char.IsAsciiDigit(word[0]) ||
        word[0] is '.' or '+' or '-' ||
        word.StartsWith("calc(", StringComparison.Ordinal);

    static bool IsColor(string word) =>
        word is "currentcolor" or "transparent" ||
        word.EndsWith(')') ||
        CssValues.ParseColor(word) is not null ||
        AngleSharp.Css.Values.CssColorValue.FromName(word) is not null;
}
