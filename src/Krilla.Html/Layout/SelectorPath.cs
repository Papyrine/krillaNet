/// <summary>
/// A stable path identifying an element, used to line our geometry up with the browser's.
/// </summary>
/// <remarks>
/// The format is <c>html &gt; body &gt; div:nth-child(2)</c>. Both this and the script that
/// harvests <c>getBoundingClientRect()</c> in the reference generator build it by the same walk,
/// which is the whole requirement — the string only has to be reproducible, not minimal or
/// pretty, and index-based paths are reproducible in a way that class- or id-based ones are not.
/// </remarks>
static class SelectorPath
{
    /// <summary>Builds the path for <paramref name="element"/>.</summary>
    public static string For(IElement element)
    {
        var segments = new List<string>();

        for (var current = element; current is not null; current = current.ParentElement)
        {
            segments.Add(Segment(current));
        }

        segments.Reverse();
        return string.Join(separator, segments);
    }

    /// <summary>
    /// The path for an element where its parent's is known, and its place among that one's elements.
    /// </summary>
    public static string For(IElement element, string parent, int position) =>
        $"{parent}{separator}{Segment(element, position)}";

    /// <summary>
    /// The path for what one of <paramref name="element"/>'s pseudo-elements generates, which is one
    /// step further on and names no element.
    /// </summary>
    public static string For(IElement element, string pseudo) =>
        $"{For(element)}{separator}::{pseudo}";

    /// <summary>Whether a path is an element's, rather than that of something made up inside one.</summary>
    public static bool IsElement(string path) =>
        !path.EndsWith(separator, StringComparison.Ordinal) &&
        !path.Contains($"{separator}::", StringComparison.Ordinal);

    /// <summary>
    /// The path for something beside <paramref name="path"/>, in the same element, that is not one.
    /// </summary>
    public static string Beside(string path) =>
        $"{Parent(path)}{separator}";

    /// <summary>Whether a path is for something inside the element at another.</summary>
    public static bool IsInside(string? path, string element) =>
        path is not null &&
        path.StartsWith(element, StringComparison.Ordinal) &&
        path.AsSpan(element.Length).StartsWith(separator);

    /// <summary>The path of the element that something on a line belongs to.</summary>
    public static string Owner(string path)
    {
        if (IsElement(path))
        {
            return path;
        }

        return Parent(path)!;
    }

    /// <summary>The path one step out, or null at the root.</summary>
    public static string? Parent(string path)
    {
        var cut = path.LastIndexOf(separator, StringComparison.Ordinal);

        if (cut < 0)
        {
            return null;
        }

        return path[..cut];
    }

    /// <summary>
    /// How much of a path is the one a step out from the first <paramref name="length"/> characters of
    /// it, or -1 at the root.
    /// </summary>
    public static int Parent(string path, int length) =>
        path.AsSpan(0, length).LastIndexOf(separator);

    const string separator = " > ";

    static string Segment(IElement element)
    {
        var name = element.LocalName;

        if (element.ParentElement is not {} parent)
        {
            return name;
        }

        var index = 1;
        foreach (var sibling in parent.Children)
        {
            if (ReferenceEquals(sibling, element))
            {
                break;
            }

            index++;
        }

        return Segment(element, index);
    }

    static string Segment(IElement element, int index) =>
        $"{element.LocalName}:nth-child({index})";
}