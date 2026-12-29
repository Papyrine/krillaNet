/// <summary>
/// An image that says it is one and cannot be read.
/// </summary>
/// <remarks>
/// It is left out and reported, as an image that is not there is. Any of these used to fail the
/// whole conversion: a drawing when it was painted, and the others when the finished PDF was
/// written, krilla decoding them as late as that.
/// </remarks>
public class BrokenImageTests
{
    const string reason = "could not be decoded, so no box was generated";

    const string broken = "data:image/svg+xml,<svg xmlns='http://www.w3.org/2000/svg' width='10' height='10'><g></svg>";

    [Test]
    [Arguments("png", "iVBORw0KGgoAAAANSUhEUgAAAAgAAAAICAIAAABLbSncAAAAP0lEQVR4nGNkYGCQw4ZYQASDKiaCS3ghIWYGBmZkiXwGhilgUgNNYgoY7QQ=")]
    [Arguments("gif", "R0lGODdhCAAIAIUAANLSFbTSEtK0ErS0NJbSD5a0VtKWD7SWVpaWnXjSDFrSCXi0eFq0mniW5FqWKzy0vB603jzSBh7SAwDSAAC0ADyWch6WuQCWAJZ45LR4eLRampZaK9J4DNJaCVp4vHh4UHhavFpaTR54lDxa3h5abzx4KAB4AABaALQ8vJY8crQe3pYeudI8BtIeA9IAALQAAJYAAFo83ngelFoeb3g8KHgAAFoAADw8lB48SjweSh4eJQA8AAAeADwAAB4AAAAAACwAAAAACAAIAAAISwB/+OhhowaMFy546MgxQ8YKFS124LgRg0YKFCxOkBgRAsQGDR1MiCjh4QOGDBwuWKjgoAGCAwYoQHjAYEE=")]
    [Arguments("webp", "UklGRmIAAABXRUJQVlA4TFUAAAAvB8ABALkyRPQ/dhHR/wBBtk1J5u/5Q4wHq8i209yvYBkknLIWkhMzVRI5ERITgNSP4A87ACYC4CZzAT4CdjIfhUQVAXBR")]
    public async Task AnImageCutShort(string type, string data)
    {
        var (diagnostics, text) = await Convert($"<img src='data:image/{type};base64,{data}'>");

        await Assert.That(diagnostics).IsEquivalentTo([reason]);
        await Assert.That(text).Contains("after");
    }

    /// <summary>It goes into the PDF as it came, and a reader shows as much of it as there is.</summary>
    [Test]
    public async Task AJpegCutShortIsKept()
    {
        var (diagnostics, text) = await Convert("<img src='data:image/jpeg;base64,/9j/4AAQSkZJRgABAQAAAQABAAD/2wBDAAgGBgcGBQgHBwcJCQgKDBQNDAsLDBkSEw8UHRofHh0aHBwgJC4nICIsIxwcKDcpLDAxNDQ0Hyc5PTgyPC4zNDL/2wBDAQkJCQwLDBgNDRgyIRwhMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjL/wAARCAAIAAgDASIAAhEBAxEB/8QAHwAAAQUBAQEBAQEAAAAAAAAAAAECAwQFBgcICQoL/8QAtRAAAgEDAwIEAwUFBAQAAAF9AQIDAAQRBRIhMUEGE1FhByJxFDKBkaEII0KxwRVS0fAkM2JyggkKFhcYGRolJicoKSo0NTY3ODk6Q0RFRkdISUpTVFVWV1hZWmNkZWZnaGlqc3R1dnd4eXqDhIWGh4iJipKTlJWWl5iZmqKjpKWmp6ipqrKztLW2t7i5usLDxMXGx8jJytLT1NXW19jZ2uHi4+Tl5ufo6erx8vP09fb3+Pn6/8QAHwEAAwEBAQEBAQEBAQAAAAAAAAECAwQFBgcICQoL/8QAtREAAgECBAQDBAcFBAQAAQJ3AAECAxEEBSExBhJBUQdhcRMiMoEIFEKRobHBCSMzUvAVYnLRChYkNOEl8RcYGRomJygpKjU2Nzg5OkNERUZHSElKU1RVVldYWVpjZGVmZ2hpanN0dXZ3eHl6goOEhYaHiImKkpOUlZaXmJmaoqOkpaanqKmqsrO0tba3uLm6wsPExcbHyMnK0tPU1dbX2Nna4uPk5ebn6Onq8vP09fb3+Pn6/9oADAMBAAIRAxEAPwDF0PwTGsK/ul3bfTOaKKK+NzXM'>");

        await Assert.That(diagnostics).IsEmpty();
        await Assert.That(text).Contains("after");
    }

    [Test]
    public async Task ADrawingWithATagLeftOpen()
    {
        var (diagnostics, text) = await Convert($"<img src=\"{broken}\">");

        await Assert.That(diagnostics).IsEquivalentTo([reason]);
        await Assert.That(text).Contains("after");
    }

    /// <summary>Every place an image can be named, each reported for itself.</summary>
    [Test]
    public async Task InAStylesheet()
    {
        var (diagnostics, text) = await Convert(
            $$"""
              <style>
                .a { background-image: url("{{broken}}"); }
                .b { list-style-image: url("{{broken}}"); }
                .c::before { content: url("{{broken}}"); }
              </style>
              <div class="a">a</div>
              <ul><li class="b">b</li></ul>
              <div class="c">c</div>
              """);

        await Assert.That(diagnostics.Count).IsEqualTo(3);
        await Assert.That(text).Contains("after");
    }

    /// <summary>The second is found out from the first, and says the same.</summary>
    [Test]
    public async Task TheSameOneTwice()
    {
        var (diagnostics, _) = await Convert($"<img src=\"{broken}\"><img src=\"{broken}\">");

        await Assert.That(diagnostics).IsEquivalentTo([reason, reason]);
    }

    /// <summary>A sheet of symbols other drawings use has no size and is not broken.</summary>
    [Test]
    public async Task ADrawingWithNoSizeIsNotBroken()
    {
        var (diagnostics, _) = await Convert(
            """
            <svg width="0" height="0"><symbol id="a"><rect width="4" height="4"/></symbol></svg>
            <svg style="display: none"><symbol id="b"><rect width="4" height="4"/></symbol></svg>
            <img src="data:image/svg+xml,<svg xmlns='http://www.w3.org/2000/svg' width='0' height='0'/>" style="width: 20px; height: 20px">
            """);

        await Assert.That(diagnostics).IsEmpty();
    }

    static async Task<(IReadOnlyList<string> Diagnostics, string Text)> Convert(string body)
    {
        var diagnostics = new List<string>();
        var options = CorpusRunner.Options();
        options.OnDiagnostic = _ => diagnostics.Add(_.Reason);

        var pdf = await HtmlConverter.ConvertAsync(
            $"<!doctype html><html><body>{body}<p>after</p></body></html>",
            options);

        using var document = PdfiumDocument.Load(pdf);
        using var page = document.LoadPage(0);

        return (diagnostics, page.GetText() ?? "");
    }
}
