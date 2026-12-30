/// <summary>
/// The outlines of the inline elements on a box's lines.
/// </summary>
/// <remarks>
/// <para>
/// One goes round all of an element at once, so an element on two lines that meet has a single ring
/// with a step in it, and one on two lines that do not has two rings. What it goes round is the
/// element's own rectangle on each line and the border box of every image, inline-block and float in
/// it, however deep. A nested element adds nothing, unless it is painted apart, and then it is gone
/// round where it has been moved to. A block in the element and an absolute box in it are left out, as
/// is what overflows an inline-block.
/// </para>
/// <para>
/// All of that is measured, CSS UI 4 leaving the shape to the user agent. <c>inline/outline</c> and
/// <c>inline/outline_content</c> have it.
/// </para>
/// </remarks>
static class InlineOutlines
{
    /// <summary>
    /// The outlines on <paramref name="lines"/>, those inside another before it.
    /// </summary>
    public static IEnumerable<(ComputedStyle Style, IReadOnlyList<Rect> Rects)> On(
        LayoutBox box,
        IReadOnlyList<LineBox> lines)
    {
        var found = new List<Element>();

        foreach (var line in lines)
        {
            // An outer element is met before one inside it, both starting at the same place.
            var here = InlineFragments
                .OnLine(line, IsOutlined)
                .Select(_ => new Element(_.Identity, _.Style, _.Depth, _.Bounds))
                .OrderBy(_ => _.Rects[0].X)
                .ThenBy(_ => _.Depth);

            foreach (var element in here)
            {
                if (found.Find(_ => _.Identity.Equals(element.Identity)) is {} before)
                {
                    before.Rects.Add(element.Rects[0]);
                }
                else
                {
                    found.Add(element);
                }
            }
        }

        if (found.Count == 0)
        {
            return [];
        }

        foreach (var element in found)
        {
            if (element.Identity is string path)
            {
                element.Rects.AddRange(lines.SelectMany(_ => Inside(_, path)));
                element.Rects.AddRange(
                    box.Floats
                        .Where(_ => SelectorPath.IsInside(_.Box.Selector, path))
                        .Select(_ => _.Box.BorderBox));
            }
        }

        return InnerFirst(found);
    }

    static bool IsOutlined(ComputedStyle style) =>
        style is {OutlineWidth: > 0, Visibility: VisibilityKind.Visible};

    static IEnumerable<Rect> Inside(LineBox line, string path)
    {
        foreach (var image in line.Images)
        {
            if (SelectorPath.IsInside(image.Selector, path))
            {
                yield return image.Bounds;
            }
        }

        foreach (var atomic in line.Boxes)
        {
            if (SelectorPath.IsInside(atomic.Selector, path))
            {
                yield return atomic.BorderBox;
            }
        }

        foreach (var (inline, part) in line.Parts)
        {
            if (SelectorPath.IsInside(inline.Selector, path) &&
                AbsoluteLayout.Extent(part) is {} extent)
            {
                yield return extent;
            }

            foreach (var rect in Inside(part, path))
            {
                yield return rect;
            }
        }
    }

    /// <summary>
    /// The elements in the order they end, where they come in the order they begin.
    /// </summary>
    static IEnumerable<(ComputedStyle Style, IReadOnlyList<Rect> Rects)> InnerFirst(List<Element> elements)
    {
        var open = new Stack<Element>();

        foreach (var element in elements)
        {
            while (open.TryPeek(out var last) &&
                   last.Depth >= element.Depth)
            {
                yield return Close();
            }

            open.Push(element);
        }

        while (open.Count > 0)
        {
            yield return Close();
        }

        (ComputedStyle, IReadOnlyList<Rect>) Close()
        {
            var last = open.Pop();
            return (last.Style, last.Rects);
        }
    }

    sealed class Element(object identity, ComputedStyle style, int depth, Rect first)
    {
        public object Identity { get; } = identity;

        public ComputedStyle Style { get; } = style;

        public int Depth { get; } = depth;

        public List<Rect> Rects { get; } = [first];
    }
}
