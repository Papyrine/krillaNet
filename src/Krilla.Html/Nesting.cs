/// <summary>
/// How deeply the elements of a document may nest.
/// </summary>
/// <remarks>
/// <para>
/// Building the boxes, laying them out, painting them and tagging them all go a few calls deeper for
/// every level. A document nested deeply enough runs out of stack, and that ends the process with
/// nothing able to catch it.
/// </para>
/// <para>
/// So there is a limit, which is Chromium's, and a document anywhere near it is converted on a
/// <see cref="DeepStack"/>. The heaviest kind of box takes 24 KB a level, or 12 MB at the limit.
/// </para>
/// </remarks>
static class Nesting
{
    /// <summary>
    /// How many levels there can be, the root element being the first.
    /// </summary>
    /// <remarks>
    /// Measured. What a document nests any deeper than this Chromium's parser puts beside its parent
    /// instead of in it. AngleSharp's does the same one level sooner, so it takes a document that was
    /// put together by a program to be deeper.
    /// </remarks>
    const int most = 513;

    /// <summary>
    /// How many levels are converted on the stack of whoever asked, which most documents are.
    /// </summary>
    const int ordinary = 24;

    /// <summary>
    /// Brings a document down to as many levels as there can be, and does something with it where
    /// there is stack enough for the ones it has.
    /// </summary>
    public static T Run<T>(IDocument document, Func<T> work)
    {
        if (Limit(document) > ordinary)
        {
            return DeepStack.Run(work);
        }

        return work();
    }

    /// <summary>
    /// Moves what is too deep, and says how deep the document then is.
    /// </summary>
    static int Limit(IDocument document)
    {
        var deepest = 0;
        var open = new Stack<(INodeList Nodes, int Index)>();
        open.Push((document.ChildNodes, 0));

        while (open.TryPop(out var at))
        {
            if (at.Index == at.Nodes.Length)
            {
                continue;
            }

            open.Push((at.Nodes, at.Index + 1));

            if (at.Nodes[at.Index] is not IElement element)
            {
                continue;
            }

            deepest = Math.Max(deepest, open.Count);

            if (open.Count == most)
            {
                Lift(element);
                continue;
            }

            open.Push((element.ChildNodes, 0));
        }

        return deepest;
    }

    /// <summary>
    /// Puts the elements in one beside it, after it and in order. Its text stays where it is.
    /// </summary>
    /// <remarks>
    /// The walk comes to each of them next and does the same with what is in them, so they all end up
    /// in the order they were written.
    /// </remarks>
    static void Lift(IElement element)
    {
        var parent = element.Parent!;
        var next = element.NextSibling;

        while (element.FirstElementChild is {} child)
        {
            parent.InsertBefore(child, next);
        }
    }
}
