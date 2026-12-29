/// <summary>
/// That a deeply nested document takes time in proportion to its depth, or to a small power of it.
/// </summary>
/// <remarks>
/// Laying a box out twice is harmless until the box holds another that is laid out twice each time.
/// Then every level doubles the work, and a page of a few hundred bytes takes hours. At this depth the
/// two are so far apart that a minute is a limit on the work and not on the machine: every arrangement
/// here takes a fraction of a second, and doubled at every level until that was put right.
/// </remarks>
public class NestingTests
{
    const int depth = 32;

    [Test]
    // A column asked how tall each item is and then laid it out at that height.
    [Arguments("<div style='display:flex;flex-direction:column'>", "x", "</div>")]
    [Arguments("<div style='display:flex;flex-direction:column'><div>", "x", "</div></div>")]
    [Arguments("<div style='display:flex;flex-direction:column;flex:1'>", "x", "</div>")]
    [Arguments("<div style='display:flex;flex-wrap:wrap;flex-direction:column'>", "x", "</div>")]
    [Arguments("<div style='display:inline-flex;flex-direction:column'>", "x", "</div>")]
    [Arguments("<div style='display:flex'><div style='display:flex;flex-direction:column'>", "x", "</div></div>")]
    // And twice over with a ratio, whichever way it went.
    [Arguments("<div style='display:flex;aspect-ratio:2/1'>", "x", "</div>")]
    [Arguments("<div style='display:flex;flex-direction:column;aspect-ratio:2/1'>", "x", "</div>")]
    // The same through what is laid out on its own in between.
    [Arguments("<div style='display:flex;flex-direction:column'><table><tr><td>", "x", "</td></tr></table></div>")]
    [Arguments("<table style='height:100%'><tr><td style='height:50px'><div style='display:flex;flex-direction:column;height:100%'>", "x", "</div></td></tr></table>")]
    // An empty box was asked for the margin at its top and then for the one at its bottom, and both are
    // all of the margins in it.
    [Arguments("<div style='margin:1px'>", "", "</div>")]
    public async Task DepthDoesNotMultiply(string open, string content, string close)
    {
        var html =
            string.Concat(Enumerable.Repeat(open, depth)) +
            content +
            string.Concat(Enumerable.Repeat(close, depth));

        var pdf = await Convert(html);

        await Assert.That(pdf.Length).IsGreaterThan(0);
    }

    /// <summary>
    /// An item shorter than the one beside it is stretched to it, at every level.
    /// </summary>
    [Test]
    public async Task StretchingDoesNotMultiply()
    {
        var html = "x";

        for (var index = 0; index < depth; index++)
        {
            html = $"<div style='display:flex'><p style='height:{20 * index + 40}px'>a</p>{html}</div>";
        }

        var pdf = await Convert(html);

        await Assert.That(pdf.Length).IsGreaterThan(0);
    }

    static Task<byte[]> Convert(string html) =>
        Task.Run(() => HtmlConverter.ConvertAsync(html, CorpusRunner.Options()))
            .WaitAsync(TimeSpan.FromMinutes(1));
}
