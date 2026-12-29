/// <summary>
/// The drawing operators a PDF's content streams hold, and whether each is inside a marked-content
/// span.
/// </summary>
/// <remarks>
/// <para>
/// For the one question <see cref="TaggedPdfTests"/> cannot ask any other way: PDF/UA requires
/// every operator that puts ink on the page to be inside either a structure element or an
/// artifact, and nothing in PDFium exposes that. So the streams are inflated and scanned here.
/// </para>
/// <para>
/// A deliberately small scanner. It tokenises on white space and looks only at the operators, which
/// is enough because the question is about NESTING rather than about what is drawn — and a string
/// or an inline image holding the word <c>EMC</c> would have to be constructed on purpose.
/// </para>
/// </remarks>
static class PdfContent
{
    /// <summary>
    /// The drawing operators found outside any marked-content span, with a little context.
    /// </summary>
    /// <remarks>
    /// What a form XObject draws is inside a span where every <c>Do</c> naming it is, as ISO 32000 has it.
    /// A group krilla opens in the middle of an artifact is written that way.
    /// </remarks>
    public static List<string> Untagged(byte[] pdf)
    {
        var loose = new List<(int Stream, string Token)>();
        var drawn = new List<(int By, int Form)>();
        var objects = Objects(pdf);

        foreach (var (number, content) in Streams(pdf))
        {
            var forms = Forms(objects, number);
            var depth = 0;
            var before = "";

            foreach (var token in Tokens(content))
            {
                switch (token)
                {
                    case "BDC":
                    case "BMC":
                        depth++;
                        break;
                    case "EMC":
                        depth--;
                        break;
                    case "Do" when depth == 0 && forms.TryGetValue(before, out var form):
                        drawn.Add((number, form));
                        break;
                    case var _ when depth == 0 && Draws(token):
                        loose.Add((number, token));
                        break;
                }

                before = token;
            }
        }

        // What no span is round: the pages, and every form one of those draws outside a span.
        var bare = new HashSet<int>(Pages(objects));

        while (drawn.Any(_ => bare.Contains(_.By) && bare.Add(_.Form)))
        {
        }

        return loose
            .Where(_ => bare.Contains(_.Stream))
            .Select(_ => _.Token)
            .ToList();
    }

    /// <summary>Everything in the file that is not in a stream, by object number.</summary>
    static Dictionary<int, string> Objects(byte[] pdf) =>
        Regex
            .Matches(Encoding.Latin1.GetString(pdf), @"(?<=^|\n)(\d+) 0 obj(.*?)(?=\bstream|endobj)", RegexOptions.Singleline)
            .ToDictionary(_ => int.Parse(_.Groups[1].Value), _ => _.Groups[2].Value);

    /// <summary>The content streams of the pages.</summary>
    static IEnumerable<int> Pages(Dictionary<int, string> objects) =>
        from item in objects.Values
        where item.Contains("/Type/Page/")
        select Reference(item, "Contents");

    /// <summary>The form XObjects a stream can draw, by the names it has for them.</summary>
    static Dictionary<string, int> Forms(Dictionary<int, string> objects, int stream)
    {
        var holder = objects.Values.FirstOrDefault(_ => Reference(_, "Contents") == stream) ?? objects[stream];
        var resources = objects.GetValueOrDefault(Reference(holder, "Resources"), holder);
        var forms = Regex.Match(resources, @"/XObject<<(.*?)>>");

        return Regex
            .Matches(forms.Groups[1].Value, @"/(\w+) (\d+) 0 R")
            .ToDictionary(_ => _.Groups[1].Value, _ => int.Parse(_.Groups[2].Value));
    }

    static int Reference(string item, string name)
    {
        var match = Regex.Match(item, $@"/{name} (\d+) 0 R");

        if (match.Success)
        {
            return int.Parse(match.Groups[1].Value);
        }

        return 0;
    }

    /// <summary>
    /// The stream's tokens, strings removed.
    /// </summary>
    /// <remarks>
    /// White space is not a reliable separator in a content stream: a name is self-delimiting, so
    /// krilla writes <c>EMC/Artifact BMC</c> with nothing between the first two — which a naive
    /// split reads as one token and neither of the two operators it holds. Splitting on the
    /// delimiters as well is the whole of the difference between this test failing everywhere and
    /// passing.
    ///
    /// Strings go first, because their contents are arbitrary and a text-showing operand could
    /// hold the letter <c>f</c>.
    /// </remarks>
    static IEnumerable<string> Tokens(string stream)
    {
        var stripped = Regex.Replace(stream, @"\((?:\\.|[^\\()])*\)|<[^>]*>", " ");

        foreach (Match match in Regex.Matches(stripped, @"[^\s/\[\]<>(){}]+"))
        {
            yield return match.Value;
        }
    }

    /// <summary>
    /// Operators that put ink on the page.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The path-painting operators and the four text-showing ones. Path CONSTRUCTION is not here:
    /// a <c>re</c> outside a span draws nothing until something paints it, and a clip path is
    /// construction.
    /// </para>
    /// <para>
    /// <c>sh</c> and <c>Do</c> are deliberately absent, and it is the one judgement in this file.
    /// Both REFERENCE content that lives in a stream of its own — a shading, or a form XObject,
    /// which is what krilla emits for an isolated transparency group — and this scanner reaches
    /// every such stream separately. A gradient's <c>sh</c> and an opacity group's <c>Do</c> both sit
    /// outside a span in the page's own stream while everything they draw is inside one.
    /// </para>
    /// </remarks>
    static bool Draws(string token) =>
        token is
            "f" or "F" or "f*" or "B" or "B*" or "b" or "b*" or "S" or "s" or
            "Tj" or "TJ" or "'" or "\"";

    /// <summary>
    /// Every flate-compressed stream in <paramref name="pdf"/> that inflates to text, with its object
    /// number.
    /// </summary>
    /// <remarks>
    /// Font programs and images inflate to bytes that are not text, and an uncompressed stream is
    /// not one krilla writes for page content. Both are skipped by the same test: a stream holding
    /// a NUL is not a content stream.
    /// </remarks>
    static IEnumerable<(int Number, string Content)> Streams(byte[] pdf)
    {
        var text = Encoding.Latin1.GetString(pdf);
        var at = 0;

        while (true)
        {
            var start = text.IndexOf("stream", at, StringComparison.Ordinal);

            if (start < 0)
            {
                yield break;
            }

            var end = text.IndexOf("endstream", start, StringComparison.Ordinal);

            if (end < 0)
            {
                yield break;
            }

            var numbered = text.LastIndexOf(" 0 obj", start, StringComparison.Ordinal);
            var number = int.Parse(text[(text.LastIndexOf('\n', numbered) + 1)..numbered]);

            at = end + "endstream".Length;

            var from = start + "stream".Length;

            while (from < end &&
                   text[from] is '\r' or '\n')
            {
                from++;
            }

            if (Inflate(pdf, from, end - from) is {} content &&
                !content.Contains('\0'))
            {
                yield return (number, content);
            }
        }
    }

    static string? Inflate(byte[] pdf, int offset, int length)
    {
        if (length <= 0)
        {
            return null;
        }

        try
        {
            using var source = new MemoryStream(pdf, offset, length);
            using var inflated = new ZLibStream(source, CompressionMode.Decompress);
            using var reader = new StreamReader(inflated, Encoding.Latin1);

            return reader.ReadToEnd();
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }
}
