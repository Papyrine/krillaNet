/// <summary>
/// That a deeply nested document is converted, and in time that is in proportion to its depth or to a
/// small power of it.
/// </summary>
/// <remarks>
/// <para>
/// Every stage goes a few calls deeper for each level, and running out of stack ends the process. So
/// where one of the tests of that fails there is no failure to read, only a run that stops.
/// </para>
/// <para>
/// Laying a box out twice is harmless until the box holds another that is laid out twice each time.
/// Then every level doubles the work, and a page of a few hundred bytes takes hours. At this depth the
/// two are so far apart that a minute is a limit on the work and not on the machine: every arrangement
/// here takes a fraction of a second, and doubled at every level until that was put right.
/// </para>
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
    // What is out of flow has pages of its own.
    [Arguments("<div style='float:left;height:1500px'>x", "x", "</div>")]
    [Arguments("<div style='position:absolute;top:9px;height:1500px'>x", "x", "</div>")]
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

    /// <summary>
    /// Ten thousand levels of one thing, from a thread-pool thread and with a structure tree.
    /// </summary>
    /// <remarks>
    /// One at a time. Collecting garbage takes a walk of every stack there is, and these allocate a
    /// great deal while theirs are deep: twelve at once took ten times as long as one after another.
    /// </remarks>
    /// <param name="open">What each level opens. None is closed, which HTML allows.</param>
    /// <param name="elements">How many elements deep that is.</param>
    [Test]
    [NotInParallel(nameof(NestingTests))]
    [Arguments("<div>", 1)]
    [Arguments("<span>", 1)]
    [Arguments("<table><tr><td>", 4)]
    [Arguments("<div style='display:flex'>", 1)]
    [Arguments("<div style='display:inline-block'>", 1)]
    public Task TenThousandLevelsConvert(string open, int elements) =>
        Deep(open, 10_000 / elements);

    /// <summary>
    /// The same for what else has a layout of its own, only just deeper than there is a limit to.
    /// </summary>
    [Test]
    [NotInParallel(nameof(NestingTests))]
    [Arguments("<span style='position:relative'>", 1)]
    [Arguments("<ul><li>", 2)]
    [Arguments("<div style='display:flex;flex-direction:column'>", 1)]
    [Arguments("<div style='display:inline-table'>", 1)]
    [Arguments("<div style='display:table-cell'>", 1)]
    [Arguments("<div style='position:absolute'>", 1)]
    [Arguments("<div style='float:left'>", 1)]
    [Arguments("<table><tr><td><div style='display:flex'>", 5)]
    public Task SixHundredLevelsConvert(string open, int elements) =>
        Deep(open, 600 / elements);

    static async Task Deep(string open, int times)
    {
        var html = string.Concat(Enumerable.Repeat(open, times)) + "x";
        var options = CorpusRunner.Options();
        options.Tagged = true;

        var pdf = await Task
            .Run(() => HtmlConverter.ConvertAsync(html, options))
            .WaitAsync(TimeSpan.FromMinutes(5));

        await Assert.That(pdf.Length).IsGreaterThan(0);
    }

    /// <summary>
    /// The caller may have little stack left, and only the parsing is done on it.
    /// </summary>
    [Test]
    public async Task ASmallStackIsEnough()
    {
        var html = string.Concat(Enumerable.Repeat("<div style='display:inline-table'>", 1_000)) + "x";
        var pdf = Array.Empty<byte>();
        var boxes = 0;

        var thread = new Thread(
            () =>
            {
                pdf = HtmlConverter.ConvertAsync(html, CorpusRunner.Options()).GetAwaiter().GetResult();
                boxes = BoxDump.MeasureAsync(html, CorpusRunner.Options()).GetAwaiter().GetResult().Count;
            },
            512 * 1024);

        thread.Start();
        thread.Join();

        await Assert.That(pdf.Length).IsGreaterThan(0);
        await Assert.That(boxes).IsGreaterThan(1_000);
    }

    /// <summary>
    /// Chromium's parser nests no deeper than 513 elements, and puts what would be deeper after its
    /// parent instead. Its text stays in it.
    /// </summary>
    [Test]
    public async Task WhatIsTooDeepGoesBesideItsParent()
    {
        using var document = await Nested(600);
        HtmlConverter.Convert(document, CorpusRunner.Options());

        // `html` and `body` are the first two levels.
        var deepest = document.GetElementById("d511")!;
        var holder = document.GetElementById("d510")!;

        await Assert.That(deepest.ParentElement!.Id).IsEqualTo("d510");

        await Assert
            .That(string.Join(' ', holder.Children.Select(_ => $"{_.Id}={_.TextContent}")))
            .IsEqualTo(string.Join(' ', Enumerable.Range(511, 90).Select(_ => $"d{_}={_}")));
    }

    [Test]
    public async Task WhatIsNotTooDeepIsLeftAlone()
    {
        using var document = await Nested(511);
        var before = document.DocumentElement.OuterHtml;
        HtmlConverter.Convert(document, CorpusRunner.Options());

        await Assert.That(document.DocumentElement.OuterHtml).IsEqualTo(before);
    }

    [Test]
    [NotInParallel(nameof(NestingTests))]
    public async Task ADocumentPutTogetherByAProgramConverts()
    {
        using var document = await Nested(2_000);
        var pdf = HtmlConverter.Convert(document, CorpusRunner.Options());

        await Assert.That(pdf.Length).IsGreaterThan(0);
    }

    /// <summary>
    /// Elements in one another without a parser, which would not nest them so deep.
    /// </summary>
    static async Task<AngleSharp.Dom.IDocument> Nested(int depth)
    {
        var document = await HtmlConverter.ParseAsync("", CorpusRunner.Options());
        AngleSharp.Dom.INode at = document.Body!;

        for (var level = 1; level <= depth; level++)
        {
            var element = document.CreateElement("div");
            element.Id = $"d{level}";
            element.TextContent = level.ToString();
            at.AppendChild(element);
            at = element;
        }

        return document;
    }

    /// <summary>
    /// A deep document is converted on another thread, and what goes wrong there is still the
    /// caller's to catch.
    /// </summary>
    [Test]
    public async Task AFailureReachesTheCaller()
    {
        var html = string.Concat(Enumerable.Repeat("<div style='display:grid'>", 100));
        var options = CorpusRunner.Options();
        options.OnDiagnostic = _ => throw new NotSupportedException(_.Name);

        await Assert
            .That(() => HtmlConverter.ConvertAsync(html, options))
            .Throws<NotSupportedException>();
    }

    /// <summary>
    /// There is a limit to how many layers can be in one another, and it is what the exception says.
    /// </summary>
    [Test]
    public async Task TooManyLayersSaysSo()
    {
        var html = string.Concat(Enumerable.Repeat("<div style='opacity:.99;overflow:hidden'>", 500)) + "x";

        await Assert
            .That(() => HtmlConverter.ConvertAsync(html, CorpusRunner.Options()))
            .Throws<Krilla.KrillaException>()
            .WithMessageContaining("the push nesting limit was exceeded");
    }

    /// <summary>
    /// A drawing has levels of its own, whichever way it comes.
    /// </summary>
    [Test]
    [Arguments(1_000)]
    [Arguments(10_000)]
    public async Task ADeepDrawingRunsOutOfNoStack(int depth)
    {
        var svg =
            "<svg xmlns='http://www.w3.org/2000/svg' width='10' height='10'>" +
            string.Concat(Enumerable.Repeat("<g>", depth)) +
            "<rect width='10' height='10'/>" +
            string.Concat(Enumerable.Repeat("</g>", depth)) +
            "</svg>";

        var image = System.Convert.ToBase64String(Encoding.UTF8.GetBytes(svg));

        var pdf = await Convert($"<img src='data:image/svg+xml;base64,{image}'>{svg}");

        await Assert.That(pdf.Length).IsGreaterThan(0);
    }

    static Task<byte[]> Convert(string html) =>
        Task.Run(() => HtmlConverter.ConvertAsync(html, CorpusRunner.Options()))
            .WaitAsync(TimeSpan.FromMinutes(1));
}
