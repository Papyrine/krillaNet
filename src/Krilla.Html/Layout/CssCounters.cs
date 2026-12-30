/// <summary>
/// The CSS counters in scope while the box tree is built.
/// </summary>
/// <remarks>
/// <para>
/// Held by the box builder and mutated as it walks, for the same reason <see cref="ListNumbering"/>
/// is: a counter's value depends on which elements were VISITED before it, which is a property of
/// the walk rather than of the element. Deriving it from the DOM afterwards would have to redo the
/// walk, and would have to redo it identically or the numbers would disagree with the boxes.
/// </para>
/// <para>
/// Scoping is the part worth stating. A counter is there for the element that made it, for what is in
/// that element, and for the siblings after it with what is in them, so it ends where the PARENT does.
/// That is what lets a chapter heading start the numbering of the section headings beside it. Made
/// again by one of those siblings it starts over. Made by an element further in it is a second counter
/// inside the first, and <c>counter()</c> reads the innermost of them where <c>counters()</c> reads
/// them all, which is the whole mechanism behind a numbered outline.
/// </para>
/// <para>
/// One made inside another ends with its own element instead, and what is after that element goes back
/// to the outer one. The specification has it go on there too. Measured.
/// </para>
/// </remarks>
sealed class CssCounters
{
    readonly Dictionary<string, List<int>> scopes = new(StringComparer.Ordinal);

    // The counters in scope that the children of each open element have made, the root's own parent
    // included.
    readonly Stack<HashSet<string>> levels = new([[]]);

    // What each open element resets.
    readonly Stack<(string Name, int Value)[]> resets = [];

    /// <summary>
    /// Applies an element's <c>counter-reset</c>, <c>counter-increment</c> and <c>counter-set</c>,
    /// in that order.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The order is CSS's own and it is observable: <c>counter-reset: n 0; counter-increment: n 1</c>
    /// on one element gives 1, where the other order gives 0. An element resetting and incrementing
    /// the same counter is how a numbered heading restarts its own subsection numbering, and one
    /// that also sets it ends on the value it set rather than on the one it counted to.
    /// </para>
    /// <para>
    /// The last two make the counter only where there is none, as though the element had reset it to
    /// zero. So <c>li { counter-increment: item }</c> works with no reset anywhere, and each list then
    /// has numbers of its own.
    /// </para>
    /// <para>
    /// Every call has a <see cref="Leave"/> to go with it, once what is in the element has been read.
    /// </para>
    /// </remarks>
    public void Enter(ComputedStyle style)
    {
        foreach (var (name, value) in style.CounterReset)
        {
            Make(name, value);
        }

        foreach (var (name, value) in style.CounterIncrement)
        {
            Innermost(name)[^1] += value;
        }

        foreach (var (name, value) in style.CounterSet)
        {
            Innermost(name)[^1] = value;
        }

        levels.Push([]);
        resets.Push(style.CounterReset);
    }

    /// <summary>
    /// Ends the counters made in the element that is being left, and those it made inside another.
    /// </summary>
    public void Leave()
    {
        foreach (var name in levels.Pop())
        {
            End(name);
        }

        foreach (var (name, _) in resets.Pop())
        {
            if (scopes[name].Count > 1 &&
                levels.Peek().Remove(name))
            {
                End(name);
            }
        }
    }

    void End(string name)
    {
        var stack = scopes[name];
        stack.RemoveAt(stack.Count - 1);
    }

    void Make(string name, int value)
    {
        if (!scopes.TryGetValue(name, out var stack))
        {
            stack = [];
            scopes[name] = stack;
        }

        if (levels.Peek().Add(name))
        {
            stack.Add(value);
            return;
        }

        stack[^1] = value;
    }

    List<int> Innermost(string name)
    {
        if (!scopes.TryGetValue(name, out var stack) ||
            stack.Count == 0)
        {
            Make(name, 0);
        }

        return scopes[name];
    }

    /// <summary>The innermost value of one counter, which is zero when it has none.</summary>
    public int Value(string name)
    {
        if (scopes.TryGetValue(name, out var stack) &&
            stack.Count > 0)
        {
            return stack[^1];
        }

        return 0;
    }

    /// <summary>Every value of one counter, outermost first, which is a zero when it has none.</summary>
    public IReadOnlyList<int> Values(string name)
    {
        if (scopes.TryGetValue(name, out var stack) &&
            stack.Count > 0)
        {
            return stack;
        }

        return [0];
    }
}
