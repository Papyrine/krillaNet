/// <summary>One line of a flex container that is a row.</summary>
/// <param name="Top">Where it begins.</param>
/// <param name="Bottom">Where it ends.</param>
/// <param name="Items">What is on it.</param>
readonly record struct FlexRow(float Top, float Bottom, List<LayoutBox> Items);
