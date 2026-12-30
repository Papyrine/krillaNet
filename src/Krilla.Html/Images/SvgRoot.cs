/// <summary>
/// What an SVG's root element says about its own size.
/// </summary>
/// <param name="Width">Its <c>width</c> in pixels, or null for a percentage, which is no size.</param>
/// <param name="Height">Its <c>height</c>, the same way.</param>
/// <param name="ViewBox">The extent of its <c>viewBox</c>, where it has a usable one.</param>
/// <param name="Stretches">Whether <c>preserveAspectRatio</c> is <c>none</c>.</param>
/// <param name="IsRelative">
/// Whether either size is a percentage, which usvg would take of the <c>viewBox</c>.
/// </param>
readonly record struct SvgRoot(
    float? Width,
    float? Height,
    (float Width, float Height)? ViewBox,
    bool Stretches,
    bool IsRelative);
