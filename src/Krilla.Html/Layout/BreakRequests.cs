/// <summary>
/// Where the boxes in flow ask for a page to begin, and where they ask for one not to.
/// </summary>
/// <remarks>
/// <para>
/// Both properties reduce to the same thing — a page starts at some box's top border edge —
/// which is what lets one list carry them. <c>break-before</c> names that box directly.
/// <c>break-after</c> names the box before it, and resolves to the top of the next in-flow box
/// in document order rather than to the declaring box's own bottom edge.
/// </para>
/// <para>
/// Those two are not the same point, and which one is right was measured rather than reasoned:
/// with a 40px margin between the boxes, Chrome starts the next page at the following box's
/// top and the margin is simply gone. Breaking at the bottom edge instead puts every box on
/// that page forty pixels low, under a strip of margin at the top of a page that should begin
/// with content. <c>page/break_after</c> carries that margin for exactly this reason.
/// </para>
/// <para>
/// Only in-flow boxes take part. A float or an absolutely positioned box is not at a flow
/// position, so a break "before" one names nothing a page could start at, and CSS excludes
/// them for the same reason. An inline-block is excluded by the same walk, since it hangs off
/// a line rather than off <see cref="LayoutBox.Children"/> — and these properties apply to
/// block-level boxes.
/// </para>
/// <para>
/// The boxes are met in document order, each before what is in it, so this can be filled while they are
/// laid out. Everything here is only added to, which makes going back a matter of counting.
/// </para>
/// </remarks>
sealed class BreakRequests
{
    readonly List<(float Position, BreakKind Kind)> forced = [];
    readonly List<(float From, float To)> avoided = [];
    State state = new(0, 0, 0, 0, null, null, []);

    /// <summary>How far this has got.</summary>
    /// <param name="Forced">How many breaks are forced so far.</param>
    /// <param name="Avoided">How many are avoided.</param>
    /// <param name="ForcedBefore">How many of the forced ones are on a page that has ended.</param>
    /// <param name="AvoidedBefore">How many of the others.</param>
    /// <param name="Previous">The top of the box met last.</param>
    /// <param name="Due">What a box that has ended asks for before the next.</param>
    /// <param name="Kept">The tops of the boxes that have ended and are to stay with the next.</param>
    public readonly record struct State(
        int Forced,
        int Avoided,
        int ForcedBefore,
        int AvoidedBefore,
        float? Previous,
        BreakKind? Due,
        float[] Kept);

    /// <summary>Where this is now, for <see cref="Restore"/>.</summary>
    public State Save() =>
        state with
        {
            Forced = forced.Count,
            Avoided = avoided.Count
        };

    /// <summary>Forgets every box met since.</summary>
    public void Restore(State saved)
    {
        forced.RemoveRange(saved.Forced, forced.Count - saved.Forced);
        avoided.RemoveRange(saved.Avoided, avoided.Count - saved.Avoided);
        state = saved;
    }

    /// <summary>Meets a box and everything in flow in it.</summary>
    public void Read(LayoutBox box)
    {
        Enter(box.Style, box.BorderBox.Y);

        foreach (var child in box.Children)
        {
            if (!child.IsPaged)
            {
                Read(child);
            }
        }

        Leave(box.Style, box.BorderBox.Y);
    }

    /// <summary>
    /// Meets a box, before what is in it, and returns whether a page has to begin with it.
    /// </summary>
    public bool Enter(ComputedStyle style, float y)
    {
        var before = forced.Count;

        // The later of two that ask for a page at the same place decides which sheet it is on.
        if (state.Due is {} due)
        {
            Force(y, due);
        }

        if (style.BreakBefore.Forces())
        {
            Force(y, style.BreakBefore);
        }

        // `break-after: avoid` moves the break back to the declaring box's OWN top edge, so
        // the box travels with what follows it. That is the property as every print
        // stylesheet uses it — a heading stranded at the foot of a page is the thing it is
        // written to prevent — and it is why the destination is recorded here rather than
        // searched for later. The nearest earlier place to break is a line inside the box, and
        // breaking there splits the very box the property was written to keep whole.
        for (var index = state.Kept.Length - 1; index >= 0; index--)
        {
            Avoid(y, state.Kept[index]);
        }

        // `break-before: avoid` moves the break back to whatever precedes the box in document
        // order — its previous sibling, or its parent when it is a first child, which is the
        // pre-order predecessor in both cases. The box at the very start of the document has
        // none, and a page could not begin earlier than the document does anyway.
        if (style.BreakBefore == BreakKind.Avoid &&
            state.Previous is {} previous)
        {
            Avoid(y, previous);
        }

        state = state with
        {
            Previous = y,
            Due = null,
            Kept = []
        };

        return forced.Count > before;
    }

    /// <summary>
    /// Meets the end of a box.
    /// </summary>
    /// <remarks>
    /// Nothing follows the last box in the document, so what that asks for is never read, and there is no
    /// break worth taking. A browser emits a trailing blank page here; one blank page at the end of a
    /// converted document is the less useful answer.
    /// </remarks>
    public void Leave(ComputedStyle style, float y)
    {
        if (style.BreakAfter.Forces())
        {
            state = state with {Due = state.Due ?? style.BreakAfter};
        }

        if (style.BreakAfter == BreakKind.Avoid)
        {
            state = state with {Kept = [.. state.Kept, y]};
        }
    }

    /// <summary>Leaves out what is above a page that has begun.</summary>
    public void Begin(float top)
    {
        while (state.ForcedBefore < forced.Count &&
               forced[state.ForcedBefore].Position <= top)
        {
            state = state with {ForcedBefore = state.ForcedBefore + 1};
        }

        while (state.AvoidedBefore < avoided.Count &&
               avoided[state.AvoidedBefore].From <= top)
        {
            state = state with {AvoidedBefore = state.AvoidedBefore + 1};
        }
    }

    /// <summary>Whether a page has to begin somewhere that none does yet.</summary>
    public bool IsForced =>
        state.ForcedBefore < forced.Count;

    /// <summary>
    /// The positions a page is required to begin at and the sheet each asks for.
    /// </summary>
    public SortedDictionary<float, BreakKind> Forced()
    {
        var positions = new SortedDictionary<float, BreakKind>();

        foreach (var (position, kind) in forced.Skip(state.ForcedBefore))
        {
            positions[position] = kind;
        }

        return positions;
    }

    /// <summary>
    /// The positions a page may not begin at and where it begins instead.
    /// </summary>
    /// <remarks>
    /// The first to ask wins, so two boxes both avoiding one position do not chase each other. A FORCED
    /// break at the same position wins over both, which is CSS's own precedence: a break that must be taken
    /// beats one that should not be.
    /// </remarks>
    public Dictionary<float, float> Avoided()
    {
        var positions = new Dictionary<float, float>();

        foreach (var (from, to) in avoided.Skip(state.AvoidedBefore))
        {
            positions.TryAdd(from, to);
        }

        foreach (var (position, _) in forced.Skip(state.ForcedBefore))
        {
            positions.Remove(position);
        }

        return positions;
    }

    void Avoid(float from, float to)
    {
        if (to < from)
        {
            avoided.Add((from, to));
        }
    }

    void Force(float y, BreakKind kind)
    {
        // A break at the very start of the document asks for the page that already exists, and
        // taking it would emit a blank first page. That is the usual shape of this mistake
        // rather than an exotic one: `page-break-before: always` on a section wrapper is
        // written to separate the sections, not to precede the first of them.
        if (y > 0)
        {
            forced.Add((y, kind));
        }
    }
}
