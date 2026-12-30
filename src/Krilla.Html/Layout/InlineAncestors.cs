/// <summary>
/// The styles of the inline elements round something, outermost first.
/// </summary>
/// <remarks>
/// They are found from the inside out, each element putting its own in front of those of what is in it.
/// With a list that is a copy for every level, and so the square of how deeply they nest.
/// </remarks>
sealed class InlineAncestors(ComputedStyle outermost, InlineAncestors? others) :
    IReadOnlyCollection<ComputedStyle>
{
    ComputedStyle Outermost { get; } = outermost;

    InlineAncestors? Others { get; } = others;

    public int Count { get; } = (others?.Count ?? 0) + 1;

    public IEnumerator<ComputedStyle> GetEnumerator()
    {
        for (var at = this; at is not null; at = at.Others)
        {
            yield return at.Outermost;
        }
    }

    IEnumerator IEnumerable.GetEnumerator() =>
        GetEnumerator();
}
