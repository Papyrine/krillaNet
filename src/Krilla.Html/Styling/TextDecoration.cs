namespace Krilla.Html.Styling;

/// <summary>
/// The rules one element's <c>text-decoration</c> draws, through its own text and all the text inside
/// it.
/// </summary>
/// <remarks>
/// <para>
/// A decoration is not inherited. It belongs to the element that declares it, which draws it across its
/// descendants, so the colour, the thickness and the font it goes by are that element's however the text
/// it crosses is styled. Nothing further in can take it away, <c>text-decoration: none</c> included.
/// </para>
/// <para>
/// Told apart by reference, because which declaration this is matters and not what it says: of two
/// <c>&lt;u&gt;</c>, one in the other, each draws a line at its own baseline.
/// </para>
/// </remarks>
sealed record TextDecoration
{
    /// <summary>Which rules.</summary>
    public required TextDecorations Lines { get; init; }

    /// <summary>The colour of all of them.</summary>
    public required Color Color { get; init; }

    /// <summary>How opaque they are.</summary>
    public required float Alpha { get; init; }

    /// <summary>How each is drawn.</summary>
    /// <remarks>
    /// Reuses the border enumeration because the four values that matter here are four of its own,
    /// and every one of them means the same thing. <c>wavy</c> has no border counterpart and is
    /// reported rather than approximated.
    /// </remarks>
    public required BorderStyleKind Style { get; init; }

    /// <summary>
    /// The size of the font it goes by, which is the element's until it reaches a block inside that.
    /// </summary>
    public required float FontSize { get; init; }

    /// <summary>The face of that font, or null to take that of the text.</summary>
    public required FontFace? Face { get; init; }

    /// <summary>The thickness of a rule in whole pixels, or null for a tenth of the font size.</summary>
    public required float? Thickness { get; init; }

    /// <summary>
    /// How far below the baseline the top of an underline is, or null to go by the thickness.
    /// </summary>
    public required float? UnderlineOffset { get; init; }
}
