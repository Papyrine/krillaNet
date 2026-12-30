/// <summary>
/// Checks on <see cref="HtmlOptions.OnDiagnostic"/>.
///
/// The invariant it exists to carry is that a conversion reporting nothing laid out every
/// construct in the document the way a browser would. That makes the silent cases as much a part
/// of the contract as the reported ones, and worth as many tests: a sink that reports a document
/// which converts correctly is worse than no sink, because it trains the reader to ignore it.
/// </summary>
public class DiagnosticTests
{
    [Test]
    public async Task OrdinaryMarkupReportsNothing()
    {
        // Everything the corpus proves is rendered correctly. Deliberately includes an <hr>, whose
        // inset border arrives from the default stylesheet rather than from the document, and a
        // <small>, whose size the cascade resolves before it reaches the engine.
        var reports = await Collect(
            """
            <h1>Heading</h1>
            <p>A paragraph with <b>bold</b>, <i>italic</i> and <a href="#x">a link</a>.</p>
            <hr>
            <ul><li>One</li><li>Two</li></ul>
            <ol start="3"><li>Three</li></ol>
            <blockquote><small>Quoted</small></blockquote>
            <table><tr><th>Head</th></tr><tr><td>Cell</td></tr></table>
            """);

        await Assert.That(reports).IsEmpty();
    }

    /// <summary>
    /// Scenarios that report, and are meant to.
    /// </summary>
    /// <remarks>
    /// Asserted to be STILL reporting, so a construct that becomes fully supported forces its own
    /// removal from this list rather than rotting here.
    /// </remarks>
    static readonly HashSet<string> expectedReports =
    [
        with(StringComparer.OrdinalIgnoreCase),

        // A row that deliberately names an image which does not exist, to measure the fallback to
        // the counter style. The fallback is exactly what a browser does, so the RENDER is right
        // and the report is still wanted: from the resolved style, an image the policy refused and
        // an image that is simply absent are the same null, and the first is worth hearing about.
        "block/list_image",

        // A row that measures the NON-BREAKING hyphen, U+2011, which no Liberation face covers — so
        // it really is drawn as .notdef here, and the coverage report is right. The scenario is
        // pixel-identical all the same, because the reference browser is pinned to the same font
        // files and draws the same .notdef; outside the corpus a browser would reach a system face
        // and this document would differ, which is what the report is for.
        "inline/hyphen_breaks"

        // inline/border_radius used to be here, for the row whose four border edges disagree on a
        // colour. With no single ring to draw, its edges were painted as axis-aligned bands cut to
        // the rounded outline — which rounded the OUTER corner and could not reach the inner one,
        // part of the ring at a corner lying past the inner rectangle's corner and still short of
        // the inner arc. The bands are mitre sectors now, which reach it, and the whole scenario is
        // silent.
    ];

    /// <summary>
    /// Every corpus scenario converts without reporting anything.
    /// </summary>
    /// <remarks>
    /// The strongest test of the invariant available here, and the one that keeps the false
    /// positive rate at zero as the table grows. Every scenario has box geometry independently
    /// proven to match Chrome exactly, so a report against one outside
    /// <see cref="expectedReports"/> is a false positive by construction rather than by opinion —
    /// no judgement call about whether the reported construct "really" renders wrongly.
    ///
    /// It found two while it was being written: a <c>&lt;hr&gt;</c> reported four times over a
    /// border style the default stylesheet supplies rather than the document, and a plain
    /// <c>&lt;small&gt;</c> reported a font size the cascade had already resolved correctly.
    /// </remarks>
    [Test]
    public async Task TheCorpusReportsNothing()
    {
        var reports = new List<(string Scenario, HtmlDiagnostic Report)>();
        var reporting = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var directory in CorpusLayout.Directories())
        {
            var name = CorpusLayout.Name(directory);
            var options = CorpusRunner.Options(directory);
            options.OnDiagnostic = report =>
            {
                reporting.Add(name);

                if (!expectedReports.Contains(name))
                {
                    reports.Add((name, report));
                }
            };

            await HtmlConverter.ConvertAsync(CorpusLayout.Html(directory), options);
        }

        await Assert.That(reports).IsEmpty();

        await Assert.That(expectedReports.Except(reporting))
            .IsEmpty()
            .Because("these are listed as expected to report but now report nothing, so they " +
                     "should be removed from the list");
    }

    [Test]
    public async Task UnrecognisedCssIsSilent()
    {
        // Properties the engine has no opinion about. Reporting these would bury the ones it does,
        // which is the whole reason the table is a list rather than a sweep of the cascade.
        var reports = await Collect(
            "<p>Text</p>",
            "p { cursor: pointer; content: 'x'; scroll-behavior: smooth; caret-color: red; }");

        await Assert.That(reports).IsEmpty();
    }

    [Test]
    public async Task DisplayNoneIsSilent()
    {
        // A browser draws nothing for it either, so nothing was lost.
        var reports = await Collect("<p style=\"display: none\">Hidden</p>");

        await Assert.That(reports).IsEmpty();
    }

    [Test]
    public async Task NoOpValuesAreSilent()
    {
        // What a reset stylesheet writes. Each is the value that makes ignoring the property
        // correct, so each renders exactly as asked.
        var reports = await Collect(
            "<p>Text</p>",
            """
            p {
              float: none; clear: none; position: static;
              overflow: visible; visibility: visible; opacity: 1; transform: none;
              text-transform: none; letter-spacing: normal; word-spacing: normal;
            }
            """);

        await Assert.That(reports).IsEmpty();
    }

    [Test]
    public async Task NothingIsBuiltWithoutASink()
    {
        // The scan is skipped rather than run and discarded, so this is really a check that a
        // document full of unsupported css converts without the reporting path throwing.
        var options = CorpusRunner.Options();

        await Assert.That(options.OnDiagnostic).IsNull();

        var pdf = await HtmlConverter.ConvertAsync(Page("<div style=\"float: left\">Floated</div>", null), options);

        await Assert.That(pdf).IsNotEmpty();
    }

    /// <summary>
    /// What layout still reports.
    /// </summary>
    /// <remarks>
    /// <c>display: flex</c> used to lead this list and does not any more — it is laid out by the
    /// flex algorithm rather than as a block, so the entry came off the table and the arrangement
    /// moved to <see cref="ImplementedPropertiesStopReporting"/> to assert its silence. What is
    /// left of the layout modes is <c>grid</c>, which still lays out as a block and still says so.
    /// </remarks>
    [Test]
    public async Task UnsupportedLayoutIsReported() =>
        await Verify(
            await Collect(
                """
                <div style="display: grid"><span>b</span></div>
                <div style="position: fixed">e</div>
                <table style="border-collapse: collapse"><tr><td>f</td></tr></table>
                <p style="hyphens: auto">g</p>
                <p style="hyphens: manual">h</p>
                """));

    /// <summary>
    /// What painting still reports.
    /// </summary>
    /// <remarks>
    /// A bevelled border style used to lead this list. It does not any more: <c>groove</c>,
    /// <c>ridge</c>, <c>inset</c> and <c>outset</c> are drawn in the two shades Chromium draws them
    /// in, so every value <c>border-style</c> takes is now honoured and the whole entry came off the
    /// table. What is left of the borders here is a RADIUS on an edge that is not solid, which is a
    /// different gap — the corner is painted square.
    ///
    /// The inline half of the same entry used to be the second row here. It is gone: an inline
    /// element's radius is honoured whether or not its edges agree on a colour, since the edges
    /// that cannot be drawn as one ring are drawn as one mitre sector each, cut to that same ring.
    /// <see cref="ImplementedPropertiesStopReporting"/> keeps the arrangement, now asserting its
    /// silence.
    /// </remarks>
    [Test]
    public async Task UnsupportedPaintingIsReported() =>
        await Verify(
            await Collect(
                """
                <div style="border-radius: 4px; border: 2px dashed red">b</div>
                <div style="text-transform: full-width">f</div>
                <div style="visibility: collapse">g</div>
                <div style="transform: rotate3d(1, 1, 0, 45deg)">t</div>
                <div style="outline: 2px dashed red">o</div>
                <div style="background-image: url(missing.png)">h</div>
                <div style="background-image: repeating-linear-gradient(red, blue 20px)">i</div>
                """));

    /// <summary>
    /// Every pagination property is silent, because every one of them is honoured.
    /// </summary>
    /// <remarks>
    /// An assertion of ABSENCE, which is what makes it worth having: these values are the ones this
    /// engine paginates the way a browser does, and a report against any of them would be a false
    /// positive of exactly the kind the sink exists not to produce. The list is the history of the
    /// feature — each entry reported at some point and stopped when the value was implemented, and
    /// a value that stops reporting has to be seen to stop. <c>avoid</c> at a box edge was the last
    /// to go, moving a break to the declaring box's own edge rather than taking it where pagination
    /// put it.
    ///
    /// The two line-count properties were named here as well, as honoured only on request because
    /// the reference browser did not implement them. Both halves of that were wrong — the browser
    /// does implement them and they are on by default now — so they have a test of their own below,
    /// which reports for the caller who turned them OFF.
    /// </remarks>
    [Test]
    public async Task PaginationPropertiesAreSilent() =>
        await Assert.That(
                await Collect(
                    """
                    <div style="break-before: page">a</div>
                    <div style="page-break-after: always">b</div>
                    <div style="break-inside: avoid">c</div>
                    <div style="page-break-before: avoid">d</div>
                    <div style="break-after: avoid">e</div>
                    <div style="break-after: left">f</div>
                    """))
            .IsEmpty();

    /// <summary>
    /// <c>orphans</c> and <c>widows</c> report only for a caller who has turned them off.
    /// </summary>
    /// <remarks>
    /// They are honoured by default, so reporting them there would fire on documents that are
    /// laid out exactly as the browser lays them out — the one thing the table must never do. The
    /// switch is the only thing that makes them unhonoured, and it is a document-wide decision
    /// rather than a property of the value, which is why this is not an entry in the table.
    /// </remarks>
    [Test]
    public async Task RunConstraintsReportOnlyWhenTurnedOff()
    {
        const string body = """<p style="orphans: 3; widows: 3">f</p>""";

        await Assert.That(await Collect(body)).IsEmpty();

        var reports = new List<HtmlDiagnostic>();
        var options = CorpusRunner.Options();
        options.OnDiagnostic = reports.Add;
        options.HonourOrphansAndWidows = false;

        await HtmlConverter.ConvertAsync(Page(body, null), options);

        await Assert.That(reports.Select(_ => _.Name)).Contains("orphans");
        await Assert.That(reports.Select(_ => _.Name)).Contains("widows");
    }

    /// <summary>
    /// The attributes that reach no CSS property at all, and colour attributes only HTML's legacy
    /// parse reads.
    /// </summary>
    /// <remarks>
    /// The second kind is the one worth having a test for: a browser paints
    /// <c>bgcolor="chucknorris"</c> <c>#c00000</c>, and this deliberately does not. A
    /// <c>bordercolor</c> is the same report reached through a correction rather than a fallback,
    /// and an <c>&lt;hr color&gt;</c> through two properties at once.
    /// </remarks>
    [Test]
    public async Task PresentationalAttributesAreReported() =>
        await Verify(
            await Collect(
                """
                <body link="blue" vlink="purple" alink="red">
                <table rules="all" frame="box" border="1" bordercolor="chucknorris">
                  <tbody><tr><td bgcolor="chucknorris">a</td></tr></tbody>
                </table>
                <hr color="chucknorris">
                """));

    /// <summary>
    /// What the cascade applies where a browser ignores it: <c>align="middle"</c> centring a
    /// table, and a list type that belongs to the other kind of list.
    /// </summary>
    /// <remarks>
    /// Reported only while the cascade still holds the attribute's answer, so an author rule that
    /// overrides it — the second table, the third list — says nothing.
    /// </remarks>
    [Test]
    public async Task AttributesABrowserIgnoresAreReported() =>
        await Verify(
            await Collect(
                """
                <table align="middle"><tr><td>a</td></tr></table>
                <table align="middle" style="margin: 0"><tr><td>b</td></tr></table>
                <ol type="disc"><li>c</li></ol>
                <ul type="a"><li>d</li></ul>
                <ol type="none" style="list-style-type: decimal"><li>e</li></ol>
                <ul><li type="1">f</li></ul>
                """));

    /// <summary>
    /// The attributes that reach the cascade say nothing, which is the invariant this change had
    /// to keep: an attribute is reported exactly when it is not rendered as a browser renders it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The second block is what AngleSharp.Css's own mapping and the fallbacks over it made
    /// silent: a value read by its leading digits or the legacy way, a bordered table's colour, and
    /// the image alignments AngleSharp maps that the old mapping reported.
    /// </para>
    /// <para>
    /// The third is values that name nothing, which used to be reported and are no-ops in Chrome
    /// exactly as here — each measured against it, with every box exact. <c>align="char"</c>
    /// aligns a column on a decimal point in HTML 4 and in no browser.
    /// </para>
    /// </remarks>
    [Test]
    public async Task AppliedPresentationalAttributesAreSilent() =>
        await Assert.That(
                await Collect(
                    """
                    <table width="300" cellpadding="8" cellspacing="0" border="1" bgcolor="silver">
                      <caption align="bottom">c</caption>
                      <tbody height="60"><tr height="40" valign="top"><td align="right" nowrap bgcolor="#eee">a</td></tr></tbody>
                    </table>
                    <p align="center">c</p>
                    <h2 align="right">h</h2>
                    <hr size="4" noshade width="200" align="left">
                    <ol type="a"><li type="I">b</li></ol>
                    <ul type="square"><li>c</li></ul>
                    <font color="red" size="6" face="Liberation Serif">d</font>
                    <body bgcolor="silver" text="#333">

                    <table width="0" cellspacing="10%" border bordercolor="cc3333" bgcolor="dde6f0aa">
                      <tr><td width="0" bgcolor="f6d6d6">e</td></tr>
                    </table>
                    <table border="abc" align="center"><tr><td>f</td></tr></table>
                    <table border="5%" bordercolor="red"><tr><td>g</td></tr></table>
                    <hr size="thick" align="junk">
                    <hr size="9px" color="3366cc">
                    <font size="5px" color="cc3333">h</font>
                    <ul type="none"><li>i</li></ul>
                    <ol type="i"><li type="disc">j</li></ol>
                    <menu type="toolbar"><li>k</li></menu>
                    <p>
                      <img src="data:image/gif;base64,R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7" align="absmiddle">
                      <img src="data:image/gif;base64,R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7" align="texttop">
                      <img src="data:image/gif;base64,R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7" align="absbottom">
                      <img src="data:image/gif;base64,R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7" align="baseline">
                      <img src="data:image/gif;base64,R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7" align="center">
                      <img src="data:image/gif;base64,R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7" align="abscenter">
                    </p>

                    <table width="abc" align="justify" bgcolor="" cellspacing="abc" cellpadding="abc">
                      <caption align="left">l</caption>
                      <tr valign="char"><td align="char" valign="char" bgcolor="transparent">1.5</td></tr>
                    </table>
                    <p align="start">m</p>
                    <hr width="abc">
                    <ol type="q"><li type="q">n</li></ol>
                    <font face="3D Font, Arial" size="+">o</font>
                    <p>
                      <img src="data:image/gif;base64,R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7" align="middleish" border="abc" hspace="abc">
                    </p>
                    """))
            .IsEmpty();

    [Test]
    public async Task ColumnsAndUnresolvedImagesAreReported() =>
        await Verify(
            await Collect(
                """
                <table>
                  <colgroup><col width="200"><col></colgroup>
                  <tr><td>a</td><td>b</td></tr>
                </table>
                <img src="does-not-exist.png" alt="missing">
                """))
                .Snapshot(
                    """
                    [
                      {
                        "Kind": "UnresolvedImage",
                        "Element": "img",
                        "Name": "src",
                        "Value": "does-not-exist.png",
                        "Reason": "did not resolve to an image, so no box was generated"
                      }
                    ]
                    """);

    /// <summary>
    /// A font-size keyword resolves to a real size, and says nothing about it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A regression test with a specific failure behind it: the fallback used to be an absolute
    /// zero, so every keyword — <c>medium</c> and <c>large</c> as much as <c>smaller</c> — resolved
    /// to a font size of 0 and the element rendered as nothing at all. It then spent a while
    /// falling back to the INHERITED size, which was visible but wrong, and reporting that it had.
    /// </para>
    /// <para>
    /// Checked by measuring the same text against the size the keyword names, which is the only
    /// way to read a font size back out of a box tree. The expected pixel values are the table
    /// measured out of Chrome, so this pins the table itself and not merely that something
    /// happened.
    /// </para>
    /// </remarks>
    [Test]
    [Arguments("xx-small", "9px")]
    [Arguments("x-small", "10px")]
    [Arguments("small", "13px")]
    [Arguments("medium", "16px")]
    [Arguments("large", "18px")]
    [Arguments("x-large", "24px")]
    [Arguments("xx-large", "32px")]
    [Arguments("smaller", "13.3333px")]
    [Arguments("larger", "19.2px")]
    public async Task AFontSizeKeywordResolvesToItsSize(string keyword, string equivalent)
    {
        await Assert.That(await Collect($"<p style=\"font-size: {keyword}\">Text</p>")).IsEmpty();

        await Assert.That(await Height(keyword)).IsGreaterThan(0);
        await Assert.That(await Height(keyword)).IsEqualTo(await Height(equivalent));

        static async Task<float> Height(string size)
        {
            var markup = $"<p style=\"font-size: {size}\">Text</p>";
            var boxes = await BoxDump.MeasureAsync(Page(markup, null), CorpusRunner.Options());

            return boxes[^1].Height;
        }
    }

    [Test]
    public async Task InheritIsSilentBecauseTheFallbackIsWhatItAsksFor()
    {
        var reports = await Collect("<p style=\"font-size: inherit\">Text</p>");

        await Assert.That(reports).IsEmpty();
    }

    /// <summary>
    /// The properties the most recent audit found: read by nothing and listed by nothing.
    /// </summary>
    /// <remarks>
    /// Each one arrives from the cascade, changes what a browser draws, and said nothing at all
    /// until this — which is the failure mode the table exists to prevent and the reason the audit
    /// has to be re-run rather than trusted. Nothing failed to produce them; the list is the
    /// difference between what AngleSharp hands back and what this engine reads.
    ///
    /// The three individual transform properties were found by the same pass and are not here,
    /// because they were implemented rather than reported: <c>translate</c>, <c>rotate</c> and
    /// <c>scale</c> are not shorthands for <c>transform</c> and do not reach it, so a document using
    /// the modern spelling moved nothing and was told nothing. They report only where a
    /// three-dimensional form drops the whole composite, which the test below covers.
    /// </remarks>
    [Test]
    public async Task ThePropertiesTheAuditFoundAreReported() =>
        await Verify(
            await Collect(
                """
                <div style="mix-blend-mode: multiply">a</div>
                <div style="background-blend-mode: multiply">b</div>
                <div style="isolation: isolate">c</div>
                <div style="border-image-source: linear-gradient(red, blue)">d</div>
                <div style="mask-image: url(m.png)">e</div>
                <div style="column-width: 100px">f</div>
                <div style="font-size-adjust: 0.5">g</div>
                <div style="font-kerning: none">h</div>
                <div style="font-variant: small-caps">k</div>
                <div style="font-variant-numeric: tabular-nums">q</div>
                <div style="font-feature-settings: 'smcp'">r</div>
                <div style="text-justify: distribute">i</div>
                <div style="line-break: strict">j</div>
                <div style="unicode-bidi: bidi-override">l</div>
                <div style="transform-style: preserve-3d">m</div>
                <div style="perspective: 400px">n</div>
                <div style="background-attachment: fixed">o</div>
                <div style="text-wrap: balance">p</div>
                <div style="content-visibility: hidden">u</div>
                <div style="initial-letter: 2">v</div>
                """));

    /// <summary>
    /// The same properties at the values this engine happens to agree with, which stay silent.
    /// </summary>
    /// <remarks>
    /// The half of the table that is easy to get wrong, and the half a corpus cannot check: these
    /// are values nothing in the corpus writes. <c>unicode-bidi: embed</c> is the one that would
    /// have reported every element of every document — AngleSharp's own default stylesheet puts it
    /// there — which is why the table carries a list of no-ops per property rather than one.
    /// </remarks>
    [Test]
    public async Task TheirNoOpValuesAreSilent()
    {
        var reports = await Collect(
            """
            <div style="mix-blend-mode: normal">a</div>
            <div style="isolation: auto">b</div>
            <div style="font-kerning: auto">c</div>
            <div style="text-justify: inter-word">d</div>
            <div style="text-wrap: wrap">e</div>
            <div style="white-space-collapse: preserve; text-wrap: nowrap">f</div>
            <div style="background-attachment: local">g</div>
            <div style="unicode-bidi: embed">h</div>
            <div style="translate: none; rotate: none; scale: none">i</div>
            <div style="transform-style: flat; perspective: none">j</div>
            <div style="font-variant: normal; font-feature-settings: normal">k</div>
            <div style="font-variant: none">l</div>
            <div style="font-variant-ligatures: no-common-ligatures discretionary-ligatures">m</div>
            """);

        await Assert.That(reports).IsEmpty();
    }

    /// <summary>
    /// A three-dimensional individual transform, which drops the whole composite.
    /// </summary>
    /// <remarks>
    /// The four properties compose into ONE matrix, so a <c>rotate</c> naming a third axis loses
    /// the <c>translate</c> beside it as surely as a <c>rotate3d()</c> inside <c>transform</c> loses
    /// the <c>scale()</c> beside that. Every declared property reports for that reason: the report
    /// is about the composite, not about the one function that could not be applied.
    /// </remarks>
    [Test]
    public async Task AThreeDimensionalIndividualTransformIsReported() =>
        await Verify(
            await Collect(
                """
                <div style="rotate: x 45deg; translate: 10px">a</div>
                <div style="scale: 1 2 3">b</div>
                <div style="translate: 1px 2px 3px">c</div>
                """));

    /// <summary>
    /// The one <c>white-space-collapse</c> value that does not fold onto a value of the shorthand.
    /// </summary>
    /// <remarks>
    /// <c>preserve-spaces</c> keeps spaces and tabs while collapsing a newline into a space, and
    /// this folds it onto <c>preserve</c>, which honours the newline too. <c>break-spaces</c> would
    /// belong here as well and cannot: AngleSharp drops it from BOTH spellings, which is the same
    /// blind spot <c>revert</c> and <c>text-overflow</c> sit in.
    /// </remarks>
    [Test]
    public async Task APreservedNewlineThatShouldCollapseIsReported()
    {
        var reports = await Collect("<div style=\"white-space-collapse: preserve-spaces\">a b</div>");

        await Assert.That(reports.Single().Name).IsEqualTo("white-space-collapse");
    }

    [Test]
    public async Task ADiagnosticReadsAsASentence()
    {
        var reports = await Collect("<div style=\"column-count: 3\">a</div>");

        var report = reports.Single();

        await Assert.That(report.Kind).IsEqualTo(HtmlDiagnosticKind.UnsupportedProperty);
        await Assert.That(report.Element).IsEqualTo("div");
        await Assert.That(report.Name).IsEqualTo("column-count");
        await Assert.That(report.Value).IsEqualTo("3");
        await Assert.That(report.ToString())
            .IsEqualTo("<div> column-count: 3 — laid out in one column");
    }

    /// <summary>
    /// A property stops reporting once it is implemented.
    /// </summary>
    /// <remarks>
    /// The table is a list of what the engine gets wrong, so an entry that outlives its bug turns
    /// the sink into noise — and worse, into noise that says a correct document is broken. This is
    /// the check that the removal happens; <c>float</c> earned it by being the first entry ever
    /// removed.
    /// </remarks>
    [Test]
    public async Task ImplementedPropertiesStopReporting()
    {
        var reports = await Collect(
            """
            <div style="float: left; width: 50px; height: 20px"></div>
            <p style="clear: left">text</p>
            <div style="position: relative; top: 2px">shifted</div>
            <div style="position: absolute; top: 0; left: 0">out of flow</div>
            <div style="min-height: 40px; max-height: 80px">held open</div>
            <p style="text-indent: 2em">indented</p>
            <span style="display: inline-block; width: 40px">atomic</span>
            <div style="overflow: hidden">clipped</div>
            <div style="visibility: hidden">unpainted</div>
            <span style="visibility: visible">shown again</span>
            <p style="text-transform: uppercase">cased</p>
            <p style="letter-spacing: 2px; word-spacing: 4px">spaced</p>
            <p style="font-size: large">sized by keyword</p>
            <p style="text-decoration: underline overline line-through">ruled</p>
            <p>an <sup>exponent</sup> and a <sub>subscript</sub></p>
            <div style="border: 3px dotted red; border-radius: 0">dotted</div>
            <div style="border-radius: 8px; background: silver">rounded</div>
            <div style="opacity: 0.4">faded</div>
            <div style="outline: 2px solid red; outline-offset: 3px">ringed</div>
            <img src="data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAIAAAABCAIAAAB7QOjdAAAAD0lEQVR4nGM8YWPDwMAAAAbaAUIi0kNIAAAAAElFTkSuQmCC" style="object-fit: cover" alt="">
            <table style="caption-side: bottom"><caption>below</caption><tr><td>a</td></tr></table>
            <ul style="list-style-position: inside"><li>inside</li></ul>
            <table style="border-collapse: collapse; border: 2px solid red">
              <tr><td style="border: 1px solid blue">a</td><td>b</td></tr>
            </table>
            <div style="background-image: linear-gradient(to right, red, blue)">ramped</div>
            <div style="background-image: radial-gradient(circle, red, blue)">round</div>
            <div style="transform: rotate(15deg) scale(1.2); transform-origin: top left">turned</div>
            <div style="border: 2px solid rgba(0, 0, 0, 0.4); outline: 1px solid rgba(0, 0, 0, 0.2)">faint</div>
            <div style="box-shadow: inset 4px 4px #000">pressed in</div>
            <ul style="list-style-type: lower-greek"><li>counted in Greek</li></ul>
            <p><span style="background-image: linear-gradient(to right, red, blue)">a ramp on a span</span></p>
            <p style="margin-inline: 4px; inline-size: 100px">logically sized</p>
            <p style="word-wrap: break-word">breakable</p>
            <ul style="list-style-type: '→'"><li>marked with a literal</li></ul>
            <p style="text-decoration: underline; text-decoration-color: rgba(0, 0, 0, 0.3)">faintly ruled</p>
            <p style="height: 40px"><span style="height: 50%">a share of a definite height</span></p>
            <p>A <span style="background: silver; padding: 2px 6px; border-radius: 8px">rounded badge</span>.</p>
            <p>A <span style="border: 2px solid red; border-radius: 8px">rounded frame</span>.</p>
            <p>A <span style="border: 4px solid red; border-right-color: blue; border-radius: 8px">two-toned frame</span>.</p>
            <div style="break-before: avoid; break-after: avoid">kept with its neighbours</div>
            <table><tr><td style="vertical-align: baseline">on the row's baseline</td></tr></table>
            <div style="display: flex; justify-content: space-between; align-items: center; gap: 8px">
              <div style="flex: 1">a share of the row</div>
              <div style="flex: none; order: -1; align-self: flex-end">sized by its content</div>
            </div>
            <div style="display: flex; flex-direction: column; flex-wrap: wrap; height: 60px">
              <div style="flex-basis: 20px; flex-grow: 1; flex-shrink: 0">a column</div>
            </div>
            <p>An <span style="display: inline-flex; column-gap: 4px"><span>atomic</span><span>row</span></span>.</p>
            """);

        await Assert.That(reports).IsEmpty();
    }

    /// <summary>
    /// The properties that stayed unimplemented and now say so.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The other half of <see cref="ImplementedPropertiesStopReporting"/>: a property the engine
    /// reads and does not honour has to be in the table, or a document using it converts wrongly in
    /// silence. Each of these was found by auditing what the resolver reads against what the table
    /// lists, rather than by anything failing.
    /// </para>
    /// <para>
    /// <c>border-style: hidden</c> inside a collapsed table used to be here and is not. It was
    /// documented as unimplementable because the width was folded to zero before anything could tell
    /// it from an absent border, and became a two-line change once the style was kept as its own
    /// value. A translucent border was here too, until the alpha was given somewhere to travel
    /// beside the colour. A property that stops reporting has to be seen to stop, which is what
    /// <see cref="ImplementedPropertiesStopReporting"/> is for.
    /// </para>
    /// </remarks>
    [Test]
    public async Task SilentlyIgnoredPropertiesReport()
    {
        var reports = await Collect(
            """
            <div style="box-shadow: 0 0 4px #000">a blurred shadow</div>
            <div style="column-count: 2">two columns</div>
            <div style="list-style-type: armenian">an unimplemented counter style</div>
            """);

        var lines = reports.Select(_ => _.ToString()).ToList();

        await Assert.That(lines).Contains(_ => _.Contains("box-shadow"));
        await Assert.That(lines).Contains(_ => _.Contains("column-count"));
        await Assert.That(lines).Contains(_ => _.Contains("list-style-type"));
    }

    /// <summary>
    /// Text this engine cannot lay out correctly reports, though no declaration is involved.
    /// </summary>
    /// <remarks>
    /// The class of gap both audits are blind to: they compare CSS against CSS, and line breaking,
    /// bidirectional reordering and font coverage belong to the CHARACTERS. A document in Japanese
    /// or Arabic used to convert silently and wrongly.
    /// </remarks>
    [Test]
    public async Task TextTheEngineCannotLayOutIsReported()
    {
        var lines = (await Collect(
                """
                <p lang="ja">日本語のテキストです。</p>
                <p lang="he">שלום עולם</p>
                <p lang="ar">مرحبا بالعالم</p>
                """))
            .Select(_ => _.ToString())
            .ToList();

        await Assert.That(lines).Contains(_ => _.Contains("line breaking"));
        await Assert.That(lines).Contains(_ => _.Contains("bidirectional text"));
        await Assert.That(lines).Contains(_ => _.Contains("font coverage"));

        // Once per run of text, not once per character.
        await Assert.That(lines.Count(_ => _.Contains("line breaking"))).IsEqualTo(1);
        await Assert.That(lines.Count(_ => _.Contains("bidirectional text"))).IsEqualTo(2);
    }

    /// <summary>
    /// Latin text a registered face covers reports nothing, whatever punctuation it carries.
    /// </summary>
    /// <remarks>
    /// The half that keeps the scan honest: it runs over every text node in every document, so a
    /// range drawn one code point too wide would report the corpus.
    /// </remarks>
    [Test]
    public async Task OrdinaryTextIsSilent()
    {
        var reports = await Collect(
            "<p>Ordinary text — with an en dash, a “quote”, a café, ½ and ©.</p>");

        await Assert.That(reports).IsEmpty();
    }

    /// <summary>
    /// A document that ships its own fonts is told they are not loaded.
    /// </summary>
    [Test]
    public async Task FontFaceRulesAreReported()
    {
        var lines = (await Collect(
                "<p>Text</p>",
                "@font-face { font-family: \"Corporate\"; src: url(corporate.woff2); }"))
            .Select(_ => _.ToString())
            .ToList();

        await Assert.That(lines)
            .Contains(_ => _.Contains("@font-face") &&
                           _.Contains("Corporate"));
    }

    static async Task<List<HtmlDiagnostic>> Collect(string body, string? css = null)
    {
        var reports = new List<HtmlDiagnostic>();
        var options = CorpusRunner.Options();
        options.OnDiagnostic = reports.Add;

        // Through the whole conversion rather than layout alone, so a report raised while painting
        // would be caught here too.
        await HtmlConverter.ConvertAsync(Page(body, css), options);
        return reports;
    }

    static string Page(string body, string? css) =>
        $"""
         <!doctype html>
         <html><head><style>{css}</style></head><body>{body}</body></html>
         """;
}
