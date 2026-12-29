/// <summary>What an inline element that is painted apart has on one line.</summary>
/// <param name="Inline">The element.</param>
/// <param name="Line">
/// A line of the same height in the same place, holding only what is in the element.
/// </param>
readonly record struct LinePart(LayoutBox Inline, LineBox Line);
