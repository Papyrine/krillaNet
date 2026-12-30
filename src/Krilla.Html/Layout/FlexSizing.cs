/// <summary>
/// Everything a flex item is laid out with, and so everything what it comes to depends on.
/// </summary>
/// <param name="ContainingWidth">The container's content width, which its percentages are of.</param>
/// <param name="Width">The border-box width it is given.</param>
/// <param name="Height">The content height it is given, or null where its content decides.</param>
/// <param name="ContainingHeight">The container's content height, where that is definite.</param>
/// <param name="Loose">Whether <paramref name="Height"/> is not definite for what is in the item.</param>
/// <param name="Natural">Whether a height the item declares is left out.</param>
readonly record struct FlexSizing(
    float ContainingWidth,
    float Width,
    float? Height,
    float? ContainingHeight,
    bool Loose,
    bool Natural);
