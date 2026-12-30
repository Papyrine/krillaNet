/// <summary>
/// Moves the inline elements that are painted apart, and anchors to them what is positioned inside.
/// </summary>
static partial class AbsoluteLayout
{
    /// <summary>
    /// Fills in the boxes standing for the inline elements in <paramref name="box"/> that are painted
    /// apart, from what flow left on its lines and between them.
    /// </summary>
    /// <remarks>
    /// A block inside such an element ends one run of content and begins another, so the element can be
    /// on the lines of several anonymous blocks and round the blocks between them.
    /// </remarks>
    static void Gather(LayoutBox box)
    {
        if (box.Apart.Count == 0)
        {
            return;
        }

        var extents = new Dictionary<LayoutBox, (Rect First, Rect Last, Rect All)>();
        var empties = new List<(LayoutBox Inline, Rect Bounds)>();

        Walk(box);

        // One with nothing in it that makes a line is where a line would have started.
        foreach (var (inline, bounds) in empties)
        {
            if (!extents.ContainsKey(inline))
            {
                Reach(inline, bounds);
            }
        }

        foreach (var (inline, (first, last, all)) in extents)
        {
            // From the start of the first piece to the end of the last, CSS 2.1 §10.1, which is nothing
            // across where the last ends further left than the first starts.
            var style = inline.Style;
            var left = first.X + style.BorderLeft;
            var top = first.Y + style.BorderTop;

            inline.BorderBox = all;
            inline.ContentBox = new(
                left,
                top,
                Math.Max(0, last.Right - style.BorderRight - left),
                Math.Max(0, last.Bottom - style.BorderBottom - top));
        }

        void Walk(LayoutBox holder)
        {
            foreach (var line in holder.Lines)
            {
                Share(line);
            }

            foreach (var empty in holder.Empties)
            {
                for (var inline = empty.Apart; inline is not null; inline = inline.Within)
                {
                    var content = holder.ContentBox;
                    var x = content.X + InlineLayout.Slack(holder.Style.TextAlign, content.Width);
                    empties.Add((inline, new(x, content.Y, 0, 0)));
                }
            }

            foreach (var child in holder.Children)
            {
                if (child.Within is {} inline)
                {
                    inline.Children.Add(child);

                    for (var around = inline; around is not null; around = around.Within)
                    {
                        Reach(around, child.BorderBox);
                    }
                }
                else if (child.IsAnonymous)
                {
                    Walk(child);
                }
            }

            foreach (var floated in holder.Floats)
            {
                floated.Box.Within?.Floats.Add(floated);
            }

            foreach (var positioned in holder.Positioned)
            {
                positioned.Box.Within?.Positioned.Add(positioned);
            }
        }

        void Share(LineBox line)
        {
            foreach (var (inline, part) in line.Parts)
            {
                inline.Lines.Add(part);

                if (Extent(part) is {} bounds)
                {
                    Reach(inline, bounds);
                }

                Share(part);
            }
        }

        void Reach(LayoutBox inline, Rect bounds)
        {
            if (extents.TryGetValue(inline, out var extent))
            {
                extents[inline] = (extent.First, bounds, Rect.Union(extent.All, bounds));
                return;
            }

            extents[inline] = (bounds, bounds, bounds);
        }
    }

    /// <summary>
    /// The border box an inline element has on one line, from its own share of that line.
    /// </summary>
    public static Rect? Extent(LineBox line)
    {
        Rect? extent = null;

        foreach (var run in line.Runs)
        {
            Reach(InlineMetrics.Bounds(run), run.Y, run.Backdrops);
        }

        foreach (var edge in line.Edges)
        {
            Reach(edge.Bounds, edge.Baseline, edge.Ancestors);
        }

        foreach (var mark in line.Marks)
        {
            Reach(mark.Bounds, mark.Baseline, mark.Ancestors);
        }

        // An image that is one has nothing round it here.
        if (extent is null &&
            line.Images is [var image, ..])
        {
            return image.Bounds;
        }

        return extent;

        // The element is the outermost thing round everything on its line, or is what the thing itself
        // belongs to.
        void Reach(Rect bounds, float baseline, IReadOnlyList<InlineBackdrop>? around)
        {
            if (around is [var element, ..])
            {
                bounds = InlineMetrics.Reframe(bounds, element.Style, element.Face, baseline + element.Offset);
            }

            extent = extent is {} reached ? Rect.Union(reached, bounds) : bounds;
        }
    }

    /// <summary>
    /// Moves an inline element that is painted apart with everything in it.
    /// </summary>
    static void Move(LayoutBox inline, float dx, float dy)
    {
        if ((dx, dy) is (0, 0))
        {
            return;
        }

        // The lines of the elements inside it are inside its own.
        foreach (var line in inline.Lines)
        {
            line.Shift(dx, dy);
        }

        Rest(inline);

        void Rest(LayoutBox box)
        {
            box.BorderBox = box.BorderBox.Offset(dx, dy);
            box.ContentBox = box.ContentBox.Offset(dx, dy);

            foreach (var child in box.Children)
            {
                child.Translate(dx, dy);
            }

            foreach (var floated in box.Floats)
            {
                floated.Box.Translate(dx, dy);
            }

            foreach (var positioned in box.Positioned)
            {
                if (positioned.Box.StaticPosition is {} at)
                {
                    positioned.Box.StaticPosition = (at.X + dx, at.Y + dy);
                }
            }

            box.Apart.ForEach(Rest);
        }
    }
}
