/// <summary>
/// Where a <c>#fragment</c> link goes when what it names is inside a line.
/// </summary>
/// <remarks>
/// An inline element has no box of its own, and the corpus reads only which page a link goes to, so
/// these read the point as well. Each point is what Chromium's printer writes for the same document,
/// which is a whole number of pixels.
/// </remarks>
public class LinkTargetTests
{
    [Test]
    public async Task AnIdOnAnInlineElement() =>
        await Assert
            .That(await Target("<p>text <span id=t>target</span></p>"))
            .IsEqualTo((0, 30, 27));

    [Test]
    public async Task AnInlineElementInsideAnother() =>
        await Assert
            .That(await Target("<p>text <i>and <b id=t>target</b></i></p>"))
            .IsEqualTo((0, 61, 27));

    /// <summary>The corner of everything it covers, so the left of its second line.</summary>
    [Test]
    public async Task AnInlineElementOnTwoLines() =>
        await Assert
            .That(await Target("<p style='width: 100px'>text text <b id=t>so wrapping</b></p>"))
            .IsEqualTo((0, 0, 27));

    [Test]
    public async Task APictureOnALine() =>
        await Assert
            .That(await Target("<p>x <img id=t width=10 height=30 src='data:image/gif;base64,R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7'></p>"))
            .IsEqualTo((0, 12, 24));

    /// <summary>How a document is given a place to link to before HTML 4.</summary>
    [Test]
    public async Task ANamedAnchor() =>
        await Assert
            .That(await Target("<p>text <a name=t>target</a></p>"))
            .IsEqualTo((0, 30, 27));

    /// <summary>It makes no line, and is where one would have started.</summary>
    [Test]
    public async Task AnEmptyNamedAnchorBetweenBlocks() =>
        await Assert
            .That(await Target("<p>text</p><a name=t></a><p>text</p>"))
            .IsEqualTo((0, 0, 48));

    [Test]
    public async Task AnIdWinsOverAName() =>
        await Assert
            .That(await Target("<p>text <a name=t>one</a></p><p>text <b id=t>two</b></p>"))
            .IsEqualTo((0, 30, 51));

    [Test]
    public async Task OnAnotherPage() =>
        await Assert
            .That(await Target("<div style='height: 1040px'></div><p>text <span id=t>target</span></p>"))
            .IsEqualTo((1, 30, 11));

    /// <summary>
    /// An absolute box is as far down as its offset says, counted in whole pages. The first page of the
    /// text beside it ends 16px early, and that brings the box no nearer to the top of the second.
    /// </summary>
    [Test]
    public async Task InAnAbsoluteBoxOnAnotherPage() =>
        await Assert
            .That(await Target($"<div id=t style='position: absolute; top: 1066px'>target</div><p>{string.Concat(Enumerable.Repeat("text<br>", 60))}</p>"))
            .IsEqualTo((1, 0, 10));

    /// <summary>The corner of the paper, wherever the link is.</summary>
    [Test]
    [Arguments("#")]
    [Arguments("#top")]
    [Arguments("#TOP")]
    public async Task TheTopOfTheDocument(string href) =>
        await Assert
            .That(await Target("<div style='height: 1100px'></div><p>text</p>", href))
            .IsEqualTo((0, 0, 0));

    [Test]
    public async Task AnElementCalledTop() =>
        await Assert
            .That(await Target("<p>text <span id=top>target</span></p>", "#top"))
            .IsEqualTo((0, 30, 27));

    [Test]
    public async Task AnEncodedId()
    {
        await Assert.That(await Target("<p>text <span id='café'>target</span></p>", "#caf%C3%A9")).IsEqualTo((0, 30, 27));
        await Assert.That(await Target("<p>text <span id='a b'>target</span></p>", "#a%20b")).IsEqualTo((0, 30, 27));
    }

    [Test]
    public async Task NothingForAnElementThatIsNotThere()
    {
        await Assert.That(await Target("<p>text <span id=t style='display: none'>target</span></p>")).IsNull();
        await Assert.That(await Target("<p>text <span name=t>target</span></p>")).IsNull();
    }

    /// <summary>Page, and the point on it in CSS pixels from the top left.</summary>
    static async Task<(int Page, int X, int Y)?> Target(string body, string href = "#t")
    {
        var pdf = await HtmlConverter.ConvertAsync(
            $$"""
              <!doctype html>
              <html><head><style>
                html, body, p { margin: 0; padding: 0; }
                p, div { font: 16px/24px "Liberation Sans"; }
              </style></head>
              <body><p><a href="{{href}}">link</a></p>{{body}}</body></html>
              """,
            CorpusRunner.Options());

        using var document = PdfiumDocument.Load(pdf);
        using var page = document.LoadPage(0);

        if (page.GetLinks() is not [{Destination: {} destination}])
        {
            return null;
        }

        return (
            destination.PageIndex,
            (int) Math.Floor((destination.X ?? 0) * 96 / 72 + 0.01),
            (int) Math.Round(CorpusLayout.PageHeight - (destination.Y ?? 0) * 96 / 72));
    }
}
