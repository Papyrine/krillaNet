/// <summary>
/// Puts what is inside an inline element that is painted apart on a line of its own.
/// </summary>
static partial class InlineLayout
{
    /// <summary>
    /// The line that something in <paramref name="apart"/> goes on, and the elements round it there.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A positioned or faded element takes its content with it, and what it is written in stays, so the
    /// backgrounds round a word are divided between the two. The outer ones are painted behind the room
    /// the word took, which <paramref name="line"/> keeps a mark for, and that is where they stay
    /// however far the word is moved. Measured.
    /// </para>
    /// <para>
    /// One such element inside another has its line inside that one's, so that moving the outer moves
    /// both.
    /// </para>
    /// </remarks>
    /// <param name="line">The line of the block.</param>
    /// <param name="apart">The innermost element painted apart round it, or null.</param>
    /// <param name="room">Where it is, from its baseline down.</param>
    /// <param name="around">All the inline elements round it, outermost first.</param>
    static (LineBox Line, IReadOnlyList<InlineBackdrop>? Around) Share(
        LineBox line,
        LayoutBox? apart,
        Rect room,
        IReadOnlyList<InlineBackdrop>? around)
    {
        if (apart is null)
        {
            return (line, around);
        }

        if (apart.Within is {} outer)
        {
            (line, around) = Share(line, outer, room, around);
        }

        // It is not among them where it is what they are round, and then all of them stay.
        var outside = 0;

        while (around is not null &&
               outside < around.Count &&
               !ReferenceEquals(around[outside].Style, apart.Style))
        {
            outside++;
        }

        if (outside > 0)
        {
            line.Marks.Add(new(
                SelectorPath.Beside(apart.Selector!),
                room,
                room.Y,
                around!.Take(outside).ToArray(),
                Apart: apart));

            around = around!.Count == outside ? null : around.Skip(outside).ToArray();
        }

        return (line.Part(apart), around);
    }
}
