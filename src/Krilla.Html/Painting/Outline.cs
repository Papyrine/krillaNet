/// <summary>An outline to draw, once everything else in its layer has been.</summary>
/// <param name="Style">What it looks like.</param>
/// <param name="Rects">
/// What it goes round, which is one rectangle for a box and can be several for an inline element.
/// </param>
/// <param name="Box">The box, or the one whose lines the element is on.</param>
/// <param name="Reach">Where that is, for what is repeated over the top of the page.</param>
/// <param name="Clips">What clips it.</param>
readonly record struct Outline(
    ComputedStyle Style,
    IReadOnlyList<Rect> Rects,
    LayoutBox Box,
    Rect Reach,
    PdfPainter.ClipChain? Clips);
