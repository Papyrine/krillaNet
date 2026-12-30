using Krilla.Html.Diagnostics;

/// <summary>
/// Where each <c>id</c> and named anchor in the document ended up, so a <c>#fragment</c> link can point at it.
/// </summary>
/// <remarks>
/// <para>
/// Built after pagination, because that is the earliest it can be. A fragment names an element,
/// and a PDF internal link names a page and a point on it — the mapping between the two only exists
/// once the document has been cut into pages.
/// </para>
/// <para>
/// Coordinates come out in PDF points, in the destination page's own space, which is what
/// <see cref="Surface.AddLink(Rectangle, int, Point)"/> takes.
/// </para>
/// </remarks>
sealed class LinkTargets
{
    readonly Dictionary<string, (int Page, Point Target)> targets = new(StringComparer.Ordinal);

    LinkTargets()
    {
    }

    /// <summary>
    /// Maps every element a fragment can name to the page it landed on.
    /// </summary>
    /// <remarks>
    /// By its <c>id</c>, or by the <c>name</c> of an <c>&lt;a&gt;</c> where nothing has that id. An
    /// inline element has no box, so where it is comes from the geometry a browser would report for
    /// it, which is also where Chromium's printer sends the link. That is only gathered for a document
    /// that needs it.
    /// </remarks>
    /// <param name="document">The document the tree was built from.</param>
    /// <param name="root">The laid-out tree.</param>
    /// <param name="flows">Where each page's content starts, in layout units.</param>
    /// <param name="content">The page content box, in layout units.</param>
    /// <param name="scale">Points per layout unit.</param>
    public static LinkTargets Build(
        IDocument document,
        LayoutBox root,
        PageFlows flows,
        Rect content,
        float scale)
    {
        var targets = new LinkTargets();

        foreach (var box in root.Descendants())
        {
            if (box.Element?.Id is {Length: > 0} id)
            {
                Add(id, box, box.BorderBox.X, box.BorderBox.Y);
            }
        }

        Dictionary<string, BoxGeometry>? places = null;
        Dictionary<IElement, LayoutBox>? boxes = null;

        foreach (var element in document.All)
        {
            if (element.Id is {Length: > 0} id)
            {
                Find(id, element);
            }
        }

        foreach (var anchor in document.QuerySelectorAll("a[name]"))
        {
            if (anchor.GetAttribute("name") is {Length: > 0} name)
            {
                Find(name, anchor);
            }
        }

        return targets;

        void Find(string name, IElement element)
        {
            if (targets.targets.ContainsKey(name))
            {
                return;
            }

            places ??= BoxDump
                .Collect(root)
                .DistinctBy(_ => _.Selector)
                .ToDictionary(_ => _.Selector);

            if (places.TryGetValue(SelectorPath.For(element), out var place))
            {
                Add(name, Around(element), place.X, place.Y);
            }
        }

        // The box that an element with none of its own is in.
        LayoutBox Around(IElement element)
        {
            boxes ??= root
                .Descendants()
                .Where(_ => _.Element is not null)
                .DistinctBy(_ => _.Element)
                .ToDictionary(_ => _.Element!);

            for (var around = element; around is not null; around = around.ParentElement)
            {
                if (boxes.TryGetValue(around, out var box))
                {
                    return box;
                }
            }

            return root;
        }

        void Add(string name, LayoutBox box, float x, float y)
        {
            var (page, offset) = flows.Locate(box, y);

            targets.targets.TryAdd(
                name,
                (page, new((content.X + x) * scale, (content.Y + offset) * scale)));
        }
    }

    /// <summary>
    /// Every id in the document with the page and point it landed on.
    /// </summary>
    /// <remarks>
    /// Read to register PDF named destinations, which are the same mapping viewed from outside the
    /// document: a <c>#fragment</c> link resolves one internally, and a named destination lets a URL
    /// resolve the same one from another file.
    /// </remarks>
    public IEnumerable<(string Name, int Page, Point Target)> All() =>
        targets.Select(_ => (_.Key, _.Value.Page, _.Value.Target));

    /// <summary>
    /// Resolves a fragment, or returns false when nothing in the document carries that id.
    /// </summary>
    /// <remarks>
    /// <para>
    /// An id may be written with its other characters percent-encoded. With no such id, nothing at all
    /// and <c>top</c> in any case are the top left corner of the first page, which is the HTML
    /// Standard's rule and where Chromium's printer sends them.
    /// </para>
    /// <para>
    /// Any other unresolved fragment produces no annotation at all rather than one pointing at page one.
    /// A link that silently goes to the wrong place is worse than one that is not there.
    /// </para>
    /// </remarks>
    public bool TryResolve(string fragment, out int page, out Point target)
    {
        if (targets.TryGetValue(fragment, out var found) ||
            targets.TryGetValue(Uri.UnescapeDataString(fragment), out found))
        {
            (page, target) = found;
            return true;
        }

        page = 0;
        target = default;
        return fragment.Length == 0 ||
               fragment.Equals("top", StringComparison.OrdinalIgnoreCase);
    }
}
