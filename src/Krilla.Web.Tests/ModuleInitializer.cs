using System.Text.RegularExpressions;

static class ModuleInitializer
{
    [ModuleInitializer]
    public static void Initialize()
    {
        VerifierSettings.AddExtraSettings(_ => _.OmitTrailingIndentSpace = true);
        VerifyPlaywright.Initialize(installPlaywright: true);
        VerifierSettings.UseSsimForPng(.7);
        VerifierSettings.InitializePlugins();

        // bUnit stamps a fresh element-reference GUID on InputFile each render; pin it so
        // component snapshots stay stable. Only matches the bUnit attribute, so the Playwright
        // and text snapshots are untouched.
        VerifierSettings.ScrubLinesWithReplace(_ =>
            Regex.Replace(
                _,
                "blazor:elementreference=\"[^\"]*\"",
                "blazor:elementreference=\"scrubbed\"",
                RegexOptions.IgnoreCase));

        // Blazor's component markers are comments in the page, but one in the title reads back as text when the
        // pretty print parses the html, since a title cannot hold a comment. Verify runs this kind of scrubber
        // before the pretty print, so they are gone by then.
        VerifierSettings.ScrubReplace("html", "<!--!-->", "");

        // Added before the scrubber below, so runs after it: that one matches the html as captured.
        HtmlPrettyPrint.All();

        // The build fills index.html's preload link and import map (OverrideHtmlAssetPlaceholders)
        // with the framework's fingerprinted file names and their hashes, which change with every
        // build of the app, and differ between a local Debug build and CI's Release one. The map's
        // integrity entries are sorted by those names, so even their order varies: pin the map's
        // content whole, leaving an empty map empty. The component (bUnit) snapshots carry none of
        // these, so the patterns simply don't match there.
        VerifierSettings.AddScrubber(
            "html",
            builder =>
            {
                var html = Regex.Replace(
                    builder.ToString(),
                    "(<script type=\"importmap\">).+?(</script>)",
                    "$1scrubbed$2",
                    RegexOptions.Singleline);
                html = Regex.Replace(
                    html,
                    @"(_framework/[\w.]+?)\.[a-z0-9]{10}\.js",
                    "$1.{fingerprint}.js");
                // BlazorBoot's boot.js preloads its module through the absolute URL the import map
                // resolves to, so the link carries the test server's port, which is picked per run,
                // as well as the module's fingerprint.
                html = Regex.Replace(
                    html,
                    @"http://localhost:\d+/(_content/BlazorBoot/BlazorBoot)\.[a-z0-9]{10}\.lib\.module\.js",
                    "http://localhost:{port}/$1.{fingerprint}.lib.module.js");
                html = Regex.Replace(
                    html,
                    "sha256-[A-Za-z0-9+/]+=*",
                    "sha256-scrubbed");
                builder.Clear();
                builder.Append(html);
            });

        // The footer's version, download total and RAM figure vary from capture to capture, but
        // they are pinned in the DOM before the page is captured (SnapshotTests.PinFooterAsync)
        // rather than scrubbed here — a scrubber can only fix the HTML, and those figures are
        // painted into the screenshot too.
    }
}
