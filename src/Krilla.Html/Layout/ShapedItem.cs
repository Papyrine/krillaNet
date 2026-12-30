/// <summary>
/// The text of one inline item, and where it is in what was shaped.
/// </summary>
/// <param name="text">The text, without its soft hyphens.</param>
/// <param name="softHyphens">Where those were, or null.</param>
/// <param name="runs">What was shaped, which can hold the text of the items beside it too.</param>
/// <param name="offset">How much further along there each of its characters is.</param>
sealed class ShapedItem(string text, HashSet<int>? softHyphens, List<ShapedRun> runs, int offset)
{
    public string Text { get; } = text;

    public HashSet<int>? SoftHyphens { get; } = softHyphens;

    public List<ShapedRun> Runs { get; } = runs;

    public int Offset { get; } = offset;

    /// <summary>Where its text ends in what was shaped.</summary>
    public int End => Offset + Text.Length;
}

/// <summary>One stretch of text that one face draws, shaped on its own.</summary>
/// <param name="Start">Where it begins in the text.</param>
/// <param name="End">Where it ends, exclusive.</param>
/// <param name="Face">The face covering it.</param>
/// <param name="Shaped">That stretch shaped, indexed from its own start.</param>
readonly record struct ShapedRun(int Start, int End, FontFace Face, ShapedText Shaped);
