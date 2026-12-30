/// <summary>
/// What a flex item came to when it was laid out with one <see cref="FlexSizing"/>.
/// </summary>
/// <param name="Width">Its border-box width.</param>
/// <param name="Height">Its border-box height.</param>
/// <param name="Baseline">
/// How far its first baseline is below its top edge. With no line in it that is its bottom edge.
/// </param>
readonly record struct FlexExtent(float Width, float Height, float Baseline);
