/// <summary>
/// The sixty-fourths of a pixel a browser holds every position and size in.
/// </summary>
static class LayoutGrid
{
    /// <summary>The first of them at or above <paramref name="value"/>.</summary>
    /// <remarks>
    /// Less a hair, because a sum of advances that is on the grid may come out just over it.
    /// </remarks>
    public static float Up(float value) =>
        MathF.Ceiling(value * 64 - 0.01f) / 64;

    /// <summary>The last of them at or below <paramref name="value"/>.</summary>
    public static float Down(float value) =>
        MathF.Floor(value * 64 + 0.01f) / 64;
}
