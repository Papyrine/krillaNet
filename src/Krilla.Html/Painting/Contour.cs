/// <summary>
/// One closed edge of a shape made of rectangles, with the shape on its right-hand side.
/// </summary>
/// <remarks>
/// An outline round an element on several lines is a ring between two of these. The inner one is the
/// outer one with every edge moved in by the outline's width, which is how Chromium makes it.
/// </remarks>
sealed class Contour
{
    readonly IReadOnlyList<(float X, float Y)> corners;

    Contour(IReadOnlyList<(float X, float Y)> corners) =>
        this.corners = corners;

    /// <summary>
    /// The edges of <paramref name="rects"/> taken together: one for each piece that touches no other,
    /// and one for each hole.
    /// </summary>
    public static IReadOnlyList<Contour> Round(IReadOnlyList<Rect> rects)
    {
        var columns = rects.SelectMany(_ => new[] {_.X, _.Right}).Distinct().Order().ToArray();
        var rows = rects.SelectMany(_ => new[] {_.Y, _.Bottom}).Distinct().Order().ToArray();
        var edges = new Dictionary<(int X, int Y), List<(int X, int Y)>>();

        for (var row = 0; row < rows.Length - 1; row++)
        {
            for (var column = 0; column < columns.Length - 1; column++)
            {
                if (!IsFilled(column, row))
                {
                    continue;
                }

                if (!IsFilled(column, row - 1))
                {
                    Edge(column, row, column + 1, row);
                }

                if (!IsFilled(column + 1, row))
                {
                    Edge(column + 1, row, column + 1, row + 1);
                }

                if (!IsFilled(column, row + 1))
                {
                    Edge(column + 1, row + 1, column, row + 1);
                }

                if (!IsFilled(column - 1, row))
                {
                    Edge(column, row + 1, column, row);
                }
            }
        }

        var contours = new List<Contour>();

        while (edges.Count > 0)
        {
            contours.Add(new(Follow()));
        }

        return contours;

        bool IsFilled(int column, int row) =>
            column >= 0 &&
            row >= 0 &&
            column < columns.Length - 1 &&
            row < rows.Length - 1 &&
            rects.Any(
                _ => _.X <= columns[column] &&
                     _.Right >= columns[column + 1] &&
                     _.Y <= rows[row] &&
                     _.Bottom >= rows[row + 1]);

        void Edge(int fromX, int fromY, int toX, int toY)
        {
            if (!edges.TryGetValue((fromX, fromY), out var from))
            {
                from = [];
                edges[(fromX, fromY)] = from;
            }

            from.Add((toX, toY));
        }

        List<(float X, float Y)> Follow()
        {
            var start = edges.Keys.First();
            var at = start;
            var heading = (X: 0, Y: 0);
            var points = new List<(float X, float Y)>();

            do
            {
                var ways = edges[at];

                // Two pieces that touch at a corner are two pieces, so the way to go there is right.
                var to = ways.Find(_ => (_.X - at.X, _.Y - at.Y) == (-heading.Y, heading.X));

                if (to == default)
                {
                    to = ways[0];
                }

                ways.Remove(to);

                if (ways.Count == 0)
                {
                    edges.Remove(at);
                }

                var next = (to.X - at.X, to.Y - at.Y);

                if (next != heading)
                {
                    points.Add((columns[at.X], rows[at.Y]));
                }

                heading = next;
                at = to;
            } while (at != start);

            // The first is a corner only where the last edge turns at it.
            if (points.Count % 2 == 1)
            {
                points.RemoveAt(0);
            }

            return points;
        }
    }

    /// <summary>This with every edge moved towards the shape.</summary>
    public Contour Shrink(float by)
    {
        var moved = new (float X, float Y)[corners.Count];

        for (var index = 0; index < corners.Count; index++)
        {
            var (x, y) = corners[index];
            var into = Heading(index - 1);
            var outOf = Heading(index);

            // One of the two is along each axis, and an edge moves across its own.
            moved[index] = (x - (into.Y + outOf.Y) * by, y + (into.X + outOf.X) * by);
        }

        return new(moved);
    }

    /// <summary>
    /// Adds this to a path.
    /// </summary>
    /// <param name="builder">The path.</param>
    /// <param name="forwards">
    /// Which way round. A ring is one contour each way, so that the non-zero rule leaves the middle out.
    /// </param>
    /// <param name="convex">How far to round a corner that sticks out.</param>
    /// <param name="concave">How far to round one that goes in.</param>
    public void Trace(PathBuilder builder, bool forwards, float convex, float concave)
    {
        for (var step = 0; step < corners.Count; step++)
        {
            var index = forwards ? step : corners.Count - 1 - step;
            var (x, y) = corners[index];
            var into = Heading(index - 1);
            var outOf = Heading(index);

            // Clockwise, with Y down, a turn to the right is round the outside of the shape.
            var isConvex = into.X * outOf.Y - into.Y * outOf.X > 0;
            var radius = Math.Min(
                isConvex ? convex : concave,
                Math.Min(Length(index - 1), Length(index)) / 2);

            var before = (X: x - into.X * radius, Y: y - into.Y * radius);
            var after = (X: x + outOf.X * radius, Y: y + outOf.Y * radius);

            if (!forwards)
            {
                (before, after) = (after, before);
            }

            if (step == 0)
            {
                builder.MoveTo(before.X, before.Y);
            }
            else
            {
                builder.LineTo(before.X, before.Y);
            }

            if (radius > 0)
            {
                CornerCurve.Add(builder, before, (x, y), after, CornerCurve.Clipped);
            }
        }

        builder.Close();
    }

    (float X, float Y) Heading(int index)
    {
        var (from, to) = Edge(index);

        return (Math.Sign(to.X - from.X), Math.Sign(to.Y - from.Y));
    }

    float Length(int index)
    {
        var (from, to) = Edge(index);

        return Math.Abs(to.X - from.X) + Math.Abs(to.Y - from.Y);
    }

    ((float X, float Y) From, (float X, float Y) To) Edge(int index)
    {
        var from = (index + corners.Count) % corners.Count;

        return (corners[from], corners[(from + 1) % corners.Count]);
    }
}
