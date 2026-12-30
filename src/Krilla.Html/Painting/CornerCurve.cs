/// <summary>
/// A rounded corner, cut into as many curves as a browser cuts it into.
/// </summary>
/// <remarks>
/// <para>
/// One curve is a good enough quarter of a circle, and still comes out up to 17 shades away from
/// Chromium's at the edge. PDFium draws a curve as straight lines and allows itself half a pixel, so a
/// corner made of four curves is drawn rounder than the same corner made of one.
/// </para>
/// <para>
/// The numbers are Skia's, read out of the PDFs Chromium prints. It halves a corner until what is left
/// is within a tolerance of a parabola. Of thirty radii measured, the count goes from 2 to 4 just over
/// 1.3px, to 8 just over 5.2px and to 16 just over 21px, and a clip has half as many.
/// </para>
/// </remarks>
static class CornerCurve
{
    /// <summary>
    /// What a clip is allowed: a quarter of a dot, where the printer has 300 to the inch.
    /// </summary>
    public const float Clipped = .25f * 96 / 300;

    /// <summary>What a shape is allowed when it is filled or stroked.</summary>
    public const float Drawn = Clipped / 4;

    /// <summary>
    /// Adds a quarter of an ellipse to <paramref name="builder"/>, from where the pen is.
    /// </summary>
    /// <param name="builder">The path.</param>
    /// <param name="from">Where the pen is.</param>
    /// <param name="corner">The corner that is rounded off.</param>
    /// <param name="to">Where the curve ends.</param>
    /// <param name="tolerance">One of the two above.</param>
    public static void Add(
        PathBuilder builder,
        (float X, float Y) from,
        (float X, float Y) corner,
        (float X, float Y) to,
        float tolerance)
    {
        var start = (X: from.X - corner.X, Y: from.Y - corner.Y);
        var end = (X: to.X - corner.X, Y: to.Y - corner.Y);
        var curves = Count(start, end, tolerance);
        var step = MathF.PI / 2 / curves;
        var before = from;

        for (var index = 0; index < curves; index++)
        {
            var after = to;

            if (index < curves - 1)
            {
                after = At((index + 1) * step, 1);
            }

            // Where the tangents at the two ends meet, which is what bends a curve of the second degree.
            var bend = At((index + .5f) * step, MathF.Cos(step / 2));

            builder.CubicTo(
                before.X + (bend.X - before.X) * 2 / 3,
                before.Y + (bend.Y - before.Y) * 2 / 3,
                after.X + (bend.X - after.X) * 2 / 3,
                after.Y + (bend.Y - after.Y) * 2 / 3,
                after.X,
                after.Y);

            before = after;
        }

        // The centre is the corner opposite the one rounded off.
        (float X, float Y) At(float angle, float inside)
        {
            var (sin, cos) = MathF.SinCos(angle);
            var (x, y) = (cos / inside, sin / inside);

            return (
                corner.X + start.X + end.X - end.X * x - start.X * y,
                corner.Y + start.Y + end.Y - end.Y * x - start.Y * y);
        }
    }

    static int Count((float X, float Y) start, (float X, float Y) end, float tolerance)
    {
        // How far one parabola is from a quarter of an ellipse, by Skia's reckoning. Halving the angle
        // divides it by four.
        var weight = MathF.Sqrt(.5f) - 1;
        var error = MathF.Abs(weight / (4 * (2 + weight))) * MathF.Sqrt(
            (start.X + end.X) * (start.X + end.X) +
            (start.Y + end.Y) * (start.Y + end.Y));
        var curves = 1;

        while (error > tolerance &&
               curves < 32)
        {
            error /= 4;
            curves *= 2;
        }

        return curves;
    }
}
