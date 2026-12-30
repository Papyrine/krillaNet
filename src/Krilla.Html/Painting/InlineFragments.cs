/// <summary>
/// The runs and edge boxes of one inline element on one line, grouped into the single rectangle a
/// browser rounds the corners of.
/// </summary>
/// <remarks>
/// <para>
/// Not the runs one at a time, though square fills that meet look the same as one long one. A
/// <c>&lt;span&gt;</c> holding a <c>&lt;b&gt;</c> is three runs, and rounding each of them would put a
/// notch at every element boundary inside a word. A run's own piece of background would also cover
/// whatever the letter before it hangs over by, where a browser puts the whole background behind all of
/// the words.
/// </para>
/// <para>
/// The rectangle spans from the element's opening edge, or its first run where it has no surround, to
/// its closing edge on that line.
/// </para>
/// <para>
/// A background GRADIENT or PICTURE needs it for a different reason: its box is the element's fragments
/// laid end to end, so it continues over a break rather than restarting on the next line, and a fragment
/// reaches past its first and last run by whatever padding and border the element carries.
/// </para>
/// <para>
/// Built only for an element that paints something, so an ordinary paragraph pays one walk of its runs
/// and nothing else.
/// </para>
/// </remarks>
sealed class InlineFragments
{
    readonly Dictionary<LineBox, List<InlineFragment>> lines = [];

    /// <summary>
    /// The fragments <paramref name="box"/>'s lines carry, or null when no inline element in it paints
    /// anything.
    /// </summary>
    public static InlineFragments? For(LayoutBox box)
    {
        // Every fragment built, keyed by element, in the order the lines were walked — which is
        // what says which of them carries the element's opening edge and which its closing one.
        // Neither can be known while a line is being read: an element that turns out to occupy one
        // line owns all four corners, and the same element wrapped owns two on each of two lines.
        Dictionary<object, List<Fragment>> byElement = [];
        List<(LineBox Line, List<Fragment> OnLine)> walked = [];

        foreach (var line in box.Lines)
        {
            // Outermost first, so an element nested inside another is painted over it rather
            // than under it. The depth is the run's own backdrop count, which is exactly the
            // nesting the painter already walks in.
            var ordered = Gather(line, Paints, empty: false).OrderBy(_ => _.Depth).ToList();

            if (ordered.Count == 0)
            {
                continue;
            }

            walked.Add((line, ordered));

            foreach (var fragment in ordered)
            {
                if (!byElement.TryGetValue(fragment.Identity, out var all))
                {
                    all = [];
                    byElement[fragment.Identity] = all;
                }

                all.Add(fragment);
            }
        }

        if (walked.Count == 0)
        {
            return null;
        }

        var fragments = new InlineFragments();

        // An element's fragments laid end to end, which is the box a background gradient runs
        // across — measured: a span carrying a ramp and wrapping continues it where the first line
        // left off rather than restarting. Recorded here rather than asked of `InlineRamps`,
        // because that counts RUNS and a fragment reaches past its first and last run by whatever
        // padding and border the element carries.
        Dictionary<object, float> advance = [];

        foreach (var (line, ordered) in walked)
        {
            fragments.lines[line] =
            [
                ..ordered.Select(
                    fragment =>
                    {
                        var all = byElement[fragment.Identity];
                        var before = advance.GetValueOrDefault(fragment.Identity);
                        advance[fragment.Identity] = before + fragment.Right - fragment.Left;

                        return fragment.Build(
                            opening: ReferenceEquals(all[0], fragment),
                            closing: ReferenceEquals(all[^1], fragment),
                            before,
                            total: all.Sum(_ => _.Right - _.Left));
                    })
            ];
        }

        return fragments;
    }

    /// <summary>
    /// What the elements <paramref name="wanted"/> picks have on a line, one rectangle each, which has no
    /// width for an element with nothing in it.
    /// </summary>
    public static IEnumerable<(object Identity, ComputedStyle Style, int Depth, Rect Bounds)> OnLine(
        LineBox line,
        Func<ComputedStyle, bool> wanted) =>
        Gather(line, wanted, empty: true).Select(_ => (_.Identity, _.Style, _.Depth, _.Bounds));

    static IReadOnlyCollection<Fragment> Gather(LineBox line, Func<ComputedStyle, bool> wanted, bool empty)
    {
        Dictionary<object, Fragment> onLine = [];

        foreach (var run in line.Runs)
        {
            // A run with no advance fills nothing, so it neither extends a fragment nor is a
            // place one could be painted at.
            if (run.Width <= 0)
            {
                continue;
            }

            foreach (var (identity, style, face, depth, offset) in Owners(run, wanted))
            {
                Extend(onLine, identity, style, face, depth, run.X, run.X + run.Width, run.Y + offset, run);
            }
        }

        foreach (var mark in line.Marks)
        {
            if (!empty &&
                mark.Bounds.Width <= 0)
            {
                continue;
            }

            foreach (var (identity, style, face, depth, offset) in Owners(mark, wanted))
            {
                Extend(
                    onLine,
                    identity,
                    style,
                    face,
                    depth,
                    mark.Bounds.X,
                    mark.Bounds.Right,
                    mark.Baseline + offset,
                    run: null);
            }
        }

        foreach (var edge in line.Edges)
        {
            foreach (var (identity, style, face, depth, offset) in Owners(edge, wanted))
            {
                Extend(
                    onLine,
                    identity,
                    style,
                    face,
                    depth,
                    edge.Bounds.X,
                    edge.Bounds.Right,
                    edge.Baseline + offset,
                    run: null);
            }
        }

        return onLine.Values;
    }

    /// <summary>
    /// Whether an element paints anything of its own.
    /// </summary>
    static bool Paints(ComputedStyle style) =>
        style.BackgroundImage is not null ||
        style.BackgroundPicture is not null ||
        style.BackgroundColor is not null ||
        style.BoxShadows.Length > 0 ||
        style.HasBorder;

    static void Extend(
        Dictionary<object, Fragment> onLine,
        object identity,
        ComputedStyle style,
        FontFace face,
        int depth,
        float left,
        float right,
        float baseline,
        TextRun? run)
    {
        if (onLine.TryGetValue(identity, out var fragment))
        {
            fragment.Left = MathF.Min(fragment.Left, left);
            fragment.Right = MathF.Max(fragment.Right, right);
            fragment.First ??= run;
            return;
        }

        // The element's own baseline, and not the union of what its contributors reach. Its rectangle
        // is its own font box: a plain span holding a nested one is two pixels shorter at each end
        // than the union would be, which is measured.
        onLine[identity] = new(identity, style, face, depth, left, right, baseline, run);
    }

    /// <summary>The fragments on <paramref name="line"/>, outermost first.</summary>
    public IReadOnlyList<InlineFragment>? On(LineBox line) =>
        lines.GetValueOrDefault(line);

    /// <summary>
    /// The elements a run paints a background for, with the face and nesting depth each needs.
    /// </summary>
    /// <remarks>
    /// The face comes with each one because the rectangle is measured against the OWNER's font
    /// rather than the run's, and the depth because an element nested inside another has to
    /// be painted after it. The offset is how far the owner's baseline is below the run's.
    /// </remarks>
    static IEnumerable<(object Identity, ComputedStyle Style, FontFace Face, int Depth, float Offset)> Owners(
        TextRun run,
        Func<ComputedStyle, bool> wanted)
    {
        foreach (var enclosing in Enclosing(run.Selector, run.Backdrops, wanted))
        {
            yield return enclosing;
        }

        if (!wanted(run.Style))
        {
            yield break;
        }

        var depth = run.Backdrops?.Count ?? 0;

        if (run.Selector is {} selector)
        {
            yield return (selector, run.Style, run.Measured, depth, 0);
        }
        else if (run.Generated)
        {
            yield return (run.Style, run.Style, run.Measured, depth, 0);
        }
    }

    /// <summary>The same, for an edge box, whose identity has to agree with its runs'.</summary>
    static IEnumerable<(object Identity, ComputedStyle Style, FontFace Face, int Depth, float Offset)> Owners(
        InlineEdgeBox edge,
        Func<ComputedStyle, bool> wanted)
    {
        foreach (var enclosing in Enclosing(edge.Selector, edge.Ancestors, wanted))
        {
            yield return enclosing;
        }

        if (!wanted(edge.Style))
        {
            yield break;
        }

        yield return ((object?) edge.Selector ?? edge.Style, edge.Style, edge.Face, edge.Ancestors?.Count ?? 0, 0);
    }

    /// <summary>The same, for what an element leaves other than text.</summary>
    static IEnumerable<(object Identity, ComputedStyle Style, FontFace Face, int Depth, float Offset)> Owners(
        InlineMark mark,
        Func<ComputedStyle, bool> wanted)
    {
        foreach (var enclosing in Enclosing(mark.Selector, mark.Ancestors, wanted))
        {
            yield return enclosing;
        }

        if (mark.Empty is {} own &&
            wanted(own.Style))
        {
            yield return ((object?) mark.Selector ?? own.Style, own.Style, own.Face, mark.Ancestors?.Count ?? 0, 0);
        }
    }

    /// <summary>
    /// The elements round something on a line, outermost first, each under the path its own text is
    /// known by, which is the thing's path with that many elements left off the end.
    /// </summary>
    /// <remarks>
    /// All of them, or those that <paramref name="wanted"/> picks. A path is as long as the element is
    /// deep, so none is put together for an element that nobody asked about.
    /// </remarks>
    public static IEnumerable<(object Identity, ComputedStyle Style, FontFace Face, int Depth, float Offset)> Enclosing(
        string? selector,
        IReadOnlyList<InlineBackdrop>? ancestors,
        Func<ComputedStyle, bool>? wanted = null)
    {
        if (ancestors is null)
        {
            yield break;
        }

        var paths = new object?[ancestors.Count];
        var length = selector?.Length ?? -1;

        for (var index = ancestors.Count - 1; index >= 0; index--)
        {
            if (length >= 0)
            {
                length = SelectorPath.Parent(selector!, length);
            }

            var style = ancestors[index].Style;

            if (wanted is null ||
                wanted(style))
            {
                paths[index] = length < 0 ? style : selector![..length];
            }
        }

        for (var depth = 0; depth < ancestors.Count; depth++)
        {
            if (paths[depth] is {} identity)
            {
                var (style, face, offset) = ancestors[depth];
                yield return (identity, style, face, depth, offset);
            }
        }
    }

    /// <summary>One fragment while it is still being accumulated.</summary>
    sealed class Fragment(
        object identity,
        ComputedStyle style,
        FontFace face,
        int depth,
        float left,
        float right,
        float baseline,
        TextRun? first)
    {
        public object Identity { get; } = identity;

        public int Depth { get; } = depth;

        public float Left { get; set; } = left;

        public float Right { get; set; } = right;

        public TextRun? First { get; set; } = first;

        public ComputedStyle Style => style;

        public Rect Bounds
        {
            get
            {
                var (top, bottom) = InlineMetrics.Extent(style, face, baseline);

                return new(X: Left, Y: top, Width: Right - Left, Height: bottom - top);
            }
        }

        public InlineFragment Build(bool opening, bool closing, float before, float total) =>
            new(
                Identity,
                style,
                Bounds,
                opening,
                closing,
                First,
                before,
                total);
    }
}

/// <summary>
/// One inline element's rectangle on one line, and which of its four corners it owns.
/// </summary>
/// <param name="Identity">The element, as the painter keys backgrounds by it.</param>
/// <param name="Style">Its style, for the radii, the colours and the border widths.</param>
/// <param name="Bounds">The border box of this fragment, unsnapped.</param>
/// <param name="Opening">
/// Whether this fragment carries the element's opening edge, and so its two left corners. A
/// fragment that does not is open at the break — a browser rounds neither corner where a line
/// ended, because the element did not end there.
/// </param>
/// <param name="Closing">Whether it carries the closing edge, and so the two right corners.</param>
/// <param name="First">
/// The first run inside it, which it is painted just before, or null for a fragment with no text in it,
/// which is painted before the run after it.
/// </param>
/// <param name="Before">How much of the element's advance stands before this fragment.</param>
/// <param name="Total">
/// The element's whole advance, its fragments laid end to end. With <paramref name="Before"/> it
/// gives the box a background gradient runs across, so a ramp continues over a break rather than
/// restarting on the next line.
/// </param>
readonly record struct InlineFragment(
    object Identity,
    ComputedStyle Style,
    Rect Bounds,
    bool Opening,
    bool Closing,
    TextRun? First,
    float Before,
    float Total);
