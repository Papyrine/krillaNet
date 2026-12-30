/// <summary>
/// What an inline element leaves on a line other than text: an element with nothing in it, or the
/// room an image, an inline-block or a <c>&lt;br&gt;</c> takes in the elements round it.
/// </summary>
/// <remarks>
/// A browser reports a rectangle for such an element as for any other, the height of its own font
/// box, and paints its background behind the image. A line's runs reach neither, being text. An
/// element with nothing in it has no background to see, and an outline all the same.
/// </remarks>
/// <param name="Selector">The element's path, or the image's or the box's.</param>
/// <param name="Bounds">
/// Its font box, as wide as the margin box of what stands there, or empty for an element that is on
/// no line.
/// </param>
/// <param name="Baseline">The baseline of the line.</param>
/// <param name="Ancestors">The inline elements enclosing it, outermost first, or null.</param>
/// <param name="Empty">
/// The element this is of itself, which has nothing in it or a tab here, or null where it is the room of
/// something.
/// </param>
/// <param name="Apart">
/// The element painted apart that this is the room of, or null. The room stays where flow put it, and
/// the element may have been moved out of it.
/// </param>
readonly record struct InlineMark(
    string? Selector,
    Rect Bounds,
    float Baseline,
    IReadOnlyList<InlineBackdrop>? Ancestors,
    InlineBackdrop? Empty = null,
    LayoutBox? Apart = null);
