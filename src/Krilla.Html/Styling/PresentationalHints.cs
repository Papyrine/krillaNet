namespace Krilla.Html.Styling;

/// <summary>
/// Completes and corrects the presentational attributes AngleSharp.Css maps onto the cascade.
/// </summary>
/// <remarks>
/// <para>
/// HTML maps <c>&lt;table width&gt;</c>, <c>&lt;td bgcolor&gt;</c>, <c>&lt;p align&gt;</c> and the
/// rest onto CSS, as declarations below every author rule. AngleSharp.Css 1.6 performs that mapping
/// itself — author-origin declarations of specificity zero, ahead of every author rule — so for most
/// attributes there is nothing left to do here, where this class used to do all of it. Every
/// attribute it handled was measured against Chrome after the upgrade, one value at a time, and
/// what is left falls into three kinds.
/// </para>
/// <para>
/// FALLBACKS, for values AngleSharp's mapping refuses and a browser does not. A colour written
/// without its hash, which AngleSharp hands to the CSS parser and the CSS parser rejects in a
/// standards-mode document; <c>&lt;font size="5px"&gt;</c> and <c>&lt;hr size="9px"&gt;</c>, which
/// a browser reads by their leading digits; an <c>&lt;hr size&gt;</c> of one or less, or of nothing
/// readable, which a browser draws as a single pixel; <c>&lt;img align="center"&gt;</c> and
/// <c>"abscenter"</c>; and <c>&lt;caption align&gt;</c>, <c>&lt;br clear&gt;</c> and the <c>height</c>
/// of a row group, which AngleSharp does not map at all. A fallback is written only where the cascade holds NOTHING for the property, which keeps it below
/// every author rule and below AngleSharp's own answer.
/// </para>
/// <para>
/// CORRECTIONS, where AngleSharp's answer is not the browser's, and there are two. A paragraph's
/// <c>align</c> gets the plain keyword where Chromium uses the <c>-webkit-</c> one, which aligns a
/// narrower block inside it as well — see <see cref="Paragraph"/>. And
/// <c>&lt;table border&gt;</c>: AngleSharp writes <c>border: 1px outset gray</c> on the table and
/// <c>1px inset gray</c> on its cells, which is the HTML Standard's rendering section to the
/// letter; Chrome derives the bevel from <c>currentColor</c> instead, draws a table carrying
/// <c>bordercolor</c> SOLID, reads that colour with the legacy parser, and reads a percentage by
/// its digits. A correction is written where the cascade holds AngleSharp's own value — a constant,
/// since it comes from a fixed string — and the limitation is the familiar one: an author restating
/// exactly that value loses to the attribute, <c>ComputeCascadedStyle</c> not exposing origin.
/// </para>
/// <para>
/// And REPORTS, for what is still not drawn the way a browser draws it. A colour only HTML's legacy
/// parse can read — <c>bgcolor="chucknorris"</c>, which a browser paints <c>#c00000</c> — is
/// deliberately not painted, for the reason <see cref="Legacy"/> gives. And two things AngleSharp
/// applies where a browser ignores them, where a value test cannot tell the attribute from an author
/// rule that is common in its own right: <c>&lt;table align="middle"&gt;</c> centres the table
/// where Chrome does not, and a list type belonging to the other kind of list —
/// <c>&lt;ol type="disc"&gt;</c>, <c>&lt;ul type="a"&gt;</c> — is applied where Chrome keeps the
/// list's own. Correcting those by value would undo <c>table { margin: 0 auto }</c> and
/// <c>ol { list-style: none }</c>.
/// </para>
/// <para>
/// A value that names nothing at all — <c>align="char"</c>, <c>type="q"</c>, <c>width="abc"</c>,
/// a <c>face</c> the CSS parser refuses — is SILENT. Measured one at a time, Chrome ignores every
/// one of them exactly as this does, so the output is the browser's and there is nothing to report:
/// a value that is a no-op in both engines is a no-op, the same rule <c>float: none</c> follows. This
/// used to report them, which was invisible until a corpus scenario carried one.
/// </para>
/// <para>
/// Everything else this used to map — the widths and heights, <c>cellspacing</c> and
/// <c>cellpadding</c>, <c>align</c> and <c>valign</c>, <c>nowrap</c>, <c>noshade</c>,
/// <c>&lt;font face&gt;</c>, the image spacing attributes and the list types — AngleSharp now maps
/// the way Chrome draws it, including six the old mapping got WRONG: <c>width="0"</c>, which a
/// browser ignores; a percentage <c>cellspacing</c>, likewise; <c>&lt;caption
/// align="left"&gt;</c>, which leaves a caption centred; a <c>face</c> the CSS parser cannot read,
/// which a browser drops whole rather than quoting into a family name; <c>&lt;menu type&gt;</c>,
/// which no browser reads; and a hashless colour of other than six digits, which is not the colour
/// the hash would make it.
/// </para>
/// <para>
/// The declaration <see cref="Apply"/> writes into is the one
/// <c>IStyleCollection.ComputeCascadedStyle</c> just returned, which is a fresh mutable object per
/// call rather than a view onto the cascade — so setting a property here affects this element's
/// resolution and nothing else.
/// </para>
/// </remarks>
static class PresentationalHints
{
    static readonly string[] sides = ["top", "right", "bottom", "left"];

    /// <summary>
    /// The colour AngleSharp gives a bordered table and its cells when <c>bordercolor</c> names
    /// none, as the cascade serialises it.
    /// </summary>
    const string gray = "rgba(128, 128, 128, 1)";

    /// <summary>
    /// Writes the fallbacks and corrections for <paramref name="element"/>'s presentational
    /// attributes into <paramref name="declaration"/>, its cascaded style.
    /// </summary>
    public static void Apply(IElement element, ICssStyleDeclaration declaration) =>
        Populate(new(element, declaration));

    /// <summary>
    /// Reports a colour only the legacy parse reads, and what the cascade applies where a browser
    /// ignores it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The same walk <see cref="Apply"/> takes, over a cascade of its own. Running it twice rather
    /// than reporting from inside the application is what keeps the two gates separate: a hint
    /// applies to every element, and a report is owed only for an element a browser would have
    /// drawn — so this is called from the same place, and under the same <c>display: none</c>
    /// check, as every other attribute report.
    /// </para>
    /// <para>
    /// The cascade is asked for only when a report needs it, because this runs for every element
    /// carrying an attribute.
    /// </para>
    /// </remarks>
    public static void Report(
        IElement element,
        Func<ICssStyleDeclaration> cascade,
        Action<HtmlDiagnostic>? sink) =>
        Populate(new(element, cascade, sink));

    static void Populate(Hints hints)
    {
        var element = hints.Element;

        // A cell's hints come from its TABLE too, so a bare `<td>` still has something to read.
        if (element.Attributes.Length == 0 &&
            element.LocalName is not ("td" or "th"))
        {
            return;
        }

        switch (element.LocalName)
        {
            case "table":
                Table(hints);
                break;
            case "td":
            case "th":
                Cell(hints);
                break;
            case "tr":
                hints.Colour("bgcolor", "background-color");
                break;
            case "thead":
            case "tbody":
            case "tfoot":
                hints.Colour("bgcolor", "background-color");

                if (hints.Raw("height") is {} height &&
                    Dimension(height) is {} length)
                {
                    hints.Set("height", length);
                }

                break;
            case "p":
                Paragraph(hints);
                break;
            case "caption":
                Caption(hints);
                break;
            case "hr":
                Rule(hints);
                break;
            case "font":
                hints.Colour("color", "color");

                if (hints.Raw("size") is {} size &&
                    Size(size) is {} keyword)
                {
                    hints.Set("font-size", keyword);
                }

                break;
            case "body":
                hints.Colour("bgcolor", "background-color");
                hints.Colour("text", "color");
                break;
            case "img":
                Image(hints);
                break;
            case "br":
                LineBreak(hints);
                break;
            case "ol":
                List(hints, ordered: true);
                break;
            case "ul":
                List(hints, ordered: false);
                break;
        }
    }

    static void Table(Hints hints)
    {
        hints.Colour("bgcolor", "background-color");

        // `align` FLOATS a table, where the same attribute on a paragraph aligns its text, and
        // centring is the auto-margin idiom. AngleSharp centres on `middle` as well, which Chrome
        // does not — measured, the table stays at the start edge.
        if (hints.Reporting &&
            hints.Raw("align") is {} align &&
            align.Trim().Equals("middle", StringComparison.OrdinalIgnoreCase) &&
            hints.Declared("margin-left") == "auto" &&
            hints.Declared("margin-right") == "auto")
        {
            hints.Diverges("align", align);
        }

        if (hints.Raw("border") is not {} border)
        {
            return;
        }

        var bordercolor = hints.Raw("bordercolor");

        // A percentage is read by its digits, where AngleSharp reads it as one pixel.
        var width = $"{Integer(border) ?? 1}px";
        var theirs = width;

        if (Percentage(border))
        {
            theirs = "1px";
        }

        var style = "outset";

        if (bordercolor is {Length: > 0})
        {
            style = "solid";
        }

        var colour = BorderColour(bordercolor);

        foreach (var side in sides)
        {
            hints.Set($"border-{side}-width", width, replacing: theirs);
            hints.Set($"border-{side}-style", style, replacing: "outset");
            hints.Set($"border-{side}-color", colour, replacing: gray);
        }

        // Without `border` the colour reaches nothing, in Chrome as here, so it is only worth
        // reporting where it was meant to draw something.
        if (hints.Reporting &&
            bordercolor is not null &&
            LegacyOnly(bordercolor) &&
            hints.Declared("border-top-color").Length == 0)
        {
            hints.Report("bordercolor", bordercolor);
        }
    }

    static void Cell(Hints hints)
    {
        hints.Colour("bgcolor", "background-color");

        // `border` is declared on the TABLE and lands on its cells, which is the one place a hint
        // is not a property of the element carrying the attribute. A cell reached through
        // `display: table-cell` rather than through markup has no such ancestor and gets nothing,
        // which is also what a browser does.
        if (hints.Element.Closest("table") is not {} table ||
            table.GetAttribute("border") is not {} border ||
            Integer(border) == 0)
        {
            return;
        }

        var bordercolor = table.GetAttribute("bordercolor");
        var style = "inset";

        if (bordercolor is {Length: > 0})
        {
            style = "solid";
        }

        var colour = BorderColour(bordercolor);

        foreach (var side in sides)
        {
            hints.Set($"border-{side}-width", "1px");
            hints.Set($"border-{side}-style", style, replacing: "inset");
            hints.Set($"border-{side}-color", colour, replacing: gray);
        }
    }

    /// <summary>
    /// The colour a bordered table draws its own border and its cells' in: the
    /// <c>bordercolor</c> it names, read the legacy way, or <c>currentColor</c> where it names
    /// none.
    /// </summary>
    /// <remarks>
    /// <c>currentColor</c> rather than AngleSharp's <c>gray</c> is what puts a table's bevel on the
    /// shades its own text colour derives: measured, <c>&lt;table border="1"&gt;</c> in black text
    /// draws <c>#a8a8a8</c> over <c>#545454</c> where grey gives <c>#d4d4d4</c> over
    /// <c>#2c2c2c</c>, and in <c>#3366cc</c> text it draws <c>#3f7fff</c> over <c>#1e3c78</c>.
    /// </remarks>
    static string BorderColour(string? bordercolor)
    {
        if (bordercolor is not {Length: > 0})
        {
            return "currentcolor";
        }

        return Legacy(bordercolor) ?? bordercolor.Trim();
    }

    /// <summary>
    /// <c>&lt;p align&gt;</c>, which AngleSharp maps onto the PLAIN keyword — where it gives a
    /// <c>div</c> the <c>-webkit-</c> one, and where Chromium gives both the <c>-webkit-</c> one.
    /// </summary>
    /// <remarks>
    /// The difference is whether a narrower block inside is aligned, which a paragraph reaches
    /// only through <c>display</c>, and it was measured: <c>&lt;p align="center"&gt;</c> centres a
    /// <c>display: block</c> span and <c>&lt;h3 align="center"&gt;</c> does not, so a heading keeps
    /// AngleSharp's answer. This is a correction rather than a fallback — AngleSharp's own value is
    /// replaced — with the limitation that brings: an author rule restating it in the plain
    /// spelling loses to the attribute. <c>justify</c> has no <c>-webkit-</c> keyword and stays as
    /// it is.
    /// </remarks>
    static void Paragraph(Hints hints)
    {
        var plain = hints.Raw("align")?.Trim().ToLowerInvariant() switch
        {
            "left" => "left",
            "right" => "right",
            "center" or "middle" => "center",
            _ => null
        };

        if (plain is not null)
        {
            hints.Set("text-align", $"-webkit-{plain}", replacing: plain);
        }
    }

    /// <summary>
    /// <c>&lt;caption align&gt;</c>, which AngleSharp does not map.
    /// </summary>
    /// <remarks>
    /// <c>top</c> and <c>bottom</c> choose the side the caption sits on. <c>left</c> and
    /// <c>right</c> are not mapped onto <c>text-align</c>, which is what this used to do and what a
    /// reading of the attribute suggests: measured, Chrome keeps the caption centred.
    /// </remarks>
    static void Caption(Hints hints)
    {
        switch (hints.Raw("align")?.Trim().ToLowerInvariant())
        {
            case "top":
                hints.Set("caption-side", "top");
                break;
            case "bottom":
                hints.Set("caption-side", "bottom");
                break;
        }
    }

    /// <summary>
    /// <c>&lt;hr&gt;</c>, whose <c>size</c> AngleSharp reads more strictly than a browser does.
    /// </summary>
    /// <remarks>
    /// A rule is a zero-height box drawn entirely by its 1px border, so <c>size</c> asks for a
    /// THICKER BOX rather than a thicker line and the two border pixels come out of it. AngleSharp
    /// gets that right for a plain positive number and maps nothing else, where Chrome reads the
    /// leading digits — <c>size="9px"</c> is nine pixels tall — and treats a size of one or less, or
    /// of nothing it can read, as a single-pixel rule: the bottom border goes and the top one stays.
    /// So a rule whose <c>size</c> is <c>"0"</c>, <c>"abc"</c> or empty is one pixel tall rather
    /// than the two an unsized rule is.
    /// </remarks>
    static void Rule(Hints hints)
    {
        // The rule is grey already, so it is the background that shows whether anything read the value.
        if (hints.Colour("color", "background-color") is {} colour)
        {
            hints.Set("color", colour, replacing: gray);
        }

        if (hints.Raw("size") is not {} declared)
        {
            return;
        }

        var size = Signed(declared);

        if (size > 1)
        {
            hints.Set("height", $"{size - 2}px");
        }
        else
        {
            hints.Set("border-bottom-width", "0", replacing: "1px");
        }
    }

    /// <summary>
    /// <c>&lt;img align&gt;</c>, of which AngleSharp maps the floats and seven of the vertical
    /// keywords — <c>middle</c> onto <c>-webkit-baseline-middle</c>, as Chromium does — and misses
    /// two of a browser's aliases.
    /// </summary>
    static void Image(Hints hints)
    {
        switch (hints.Raw("align")?.Trim().ToLowerInvariant())
        {
            case "center":
                hints.Set("vertical-align", "-webkit-baseline-middle");
                break;
            case "abscenter":
                hints.Set("vertical-align", "middle");
                break;
        }
    }

    /// <summary>
    /// <c>clear</c> on a line break, which is the property with <c>all</c> for <c>both</c>. Chromium
    /// takes any other value as CSS, and so does this.
    /// </summary>
    static void LineBreak(Hints hints)
    {
        if (hints.Raw("clear") is not {} clear)
        {
            return;
        }

        if (clear.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            clear = "both";
        }

        hints.Set("clear", clear);
    }

    /// <summary>
    /// <c>type</c> on a list, which AngleSharp maps from either list's values and Chrome only from
    /// the list's own.
    /// </summary>
    /// <remarks>
    /// Measured: <c>&lt;ol type="disc"&gt;</c>, <c>"none"</c> and <c>"CIRCLE"</c> are numbered, and
    /// <c>&lt;ul type="a"&gt;</c> and <c>"i"</c> keep their disc. The cascade carries AngleSharp's
    /// answer, and it is reported rather than undone, because the value undoing it would have to be
    /// told apart from <c>ol { list-style: none }</c>. An item takes either list's values, in
    /// Chrome as in AngleSharp, an item not knowing which kind of list it is in.
    /// </remarks>
    static void List(Hints hints, bool ordered)
    {
        if (!hints.Reporting ||
            hints.Raw("type") is not {} type)
        {
            return;
        }

        var foreign = Ordered(type);

        if (ordered)
        {
            foreign = Unordered(type);
        }

        if (foreign is not null &&
            string.Equals(hints.Declared("list-style-type"), foreign, StringComparison.OrdinalIgnoreCase))
        {
            hints.Diverges("type", type);
        }
    }

    static string? Ordered(string value) =>
        value.Trim() switch
        {
            "1" => "decimal",
            "a" => "lower-alpha",
            "A" => "upper-alpha",
            "i" => "lower-roman",
            "I" => "upper-roman",
            _ => null
        };

    static string? Unordered(string value) =>
        value.Trim().ToLowerInvariant() switch
        {
            "disc" => "disc",
            "circle" => "circle",
            "square" => "square",
            "none" => "none",
            _ => null
        };

    /// <summary>
    /// <c>&lt;font size&gt;</c>, which is a level from 1 to 7 rather than a length, and may be
    /// written relative to the middle of that range.
    /// </summary>
    /// <remarks>
    /// The relative form is relative to 3 rather than to the parent's own level, which is what
    /// HTML says and what stops a nested <c>&lt;font size="+1"&gt;</c> growing without bound. Read
    /// by its leading digits, as a browser reads it: AngleSharp requires the whole value to be a
    /// number, so <c>size="5px"</c> reached nothing where Chrome draws it <c>x-large</c>.
    /// </remarks>
    static string? Size(string value)
    {
        var text = value.Trim();

        if (text.Length == 0)
        {
            return null;
        }

        var relative = text[0] is '+' or '-';

        if (Integer(relative ? text[1..] : text) is not {} number)
        {
            return null;
        }

        var level = number;

        if (relative)
        {
            level = 3 + (text[0] == '-' ? -number : number);
        }

        return Math.Clamp(level, 1, 7) switch
        {
            1 => "x-small",
            2 => "small",
            3 => "medium",
            4 => "large",
            5 => "x-large",
            6 => "xx-large",
            _ => "xxx-large"
        };
    }

    /// <summary>
    /// HTML's non-negative integer parse: leading digits win and trailing rubbish is ignored,
    /// which is what makes <c>size="9px"</c> in a legacy document mean 9.
    /// </summary>
    static int? Integer(string? value)
    {
        if (value is null)
        {
            return null;
        }

        var text = value.Trim();
        var length = 0;

        while (length < text.Length &&
               char.IsAsciiDigit(text[length]))
        {
            length++;
        }

        if (length == 0)
        {
            return null;
        }

        if (int.TryParse(text.AsSpan(0, length), out var number))
        {
            return number;
        }

        return int.MaxValue;
    }

    /// <summary>
    /// A signed integer by its leading digits, and zero where there are none — how a browser reads
    /// <c>&lt;hr size&gt;</c>.
    /// </summary>
    static int Signed(string value)
    {
        var text = value.Trim();
        var negative = text.StartsWith('-');

        if (negative ||
            text.StartsWith('+'))
        {
            text = text[1..];
        }

        var number = Integer(text) ?? 0;

        if (negative)
        {
            return -number;
        }

        return number;
    }

    /// <summary>
    /// HTML's parse of a dimension attribute: leading digits with an optional fraction, a percentage
    /// where a percent sign follows them and pixels where anything else does, or null without any.
    /// </summary>
    static string? Dimension(string value)
    {
        var text = value.Trim();
        var length = Digits(0);

        if (length == 0)
        {
            return null;
        }

        if (length < text.Length &&
            text[length] == '.')
        {
            length = Digits(length + 1);
        }

        var number = text[..length].TrimEnd('.');

        if (length < text.Length &&
            text[length] == '%')
        {
            return $"{number}%";
        }

        return $"{number}px";

        int Digits(int index)
        {
            while (index < text.Length &&
                   char.IsAsciiDigit(text[index]))
            {
                index++;
            }

            return index;
        }
    }

    /// <summary>Whether a dimension attribute's digits are followed by a percent sign.</summary>
    static bool Percentage(string value)
    {
        var text = value.Trim();
        var length = 0;

        while (length < text.Length &&
               char.IsAsciiDigit(text[length]))
        {
            length++;
        }

        return length > 0 &&
               length < text.Length &&
               text[length] == '%';
    }

    /// <summary>
    /// HTML's rules for parsing a legacy colour value, for a value made of hex digits alone, or
    /// null for anything else.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The value a browser draws for a colour attribute AngleSharp hands to the CSS parser and the
    /// CSS parser refuses. Not merely the value with a hash added: the legacy algorithm pads the
    /// digits to a multiple of three and takes the first two of each third, so
    /// <c>bgcolor="fff"</c> is <c>#0f0f0f</c> rather than white and <c>"dde6f0aa"</c> is
    /// <c>#dd6faa</c> — both measured. Only six digits come out the way the hash would have them.
    /// </para>
    /// <para>
    /// The full algorithm turns anything at all into a colour, by reading every character that is
    /// not a hex digit as a zero — <c>bgcolor="chucknorris"</c> is famously red. That is faithful
    /// and unhelpful: a value naming nothing is far more likely to be a mistake than a colour, and
    /// turning it into one would paint a background nobody asked for. It is reported instead,
    /// which is why this takes nothing but hex digits.
    /// </para>
    /// </remarks>
    static string? Legacy(string value)
    {
        var text = value.Trim();

        if (text is ['#', _, _, _] &&
            IsHex(text.AsSpan(1)))
        {
            return $"#{text[1]}{text[1]}{text[2]}{text[2]}{text[3]}{text[3]}";
        }

        if (text.Length > 128)
        {
            text = text[..128];
        }

        if (text.StartsWith('#'))
        {
            text = text[1..];
        }

        if (text.Length == 0 ||
            !IsHex(text))
        {
            return null;
        }

        while (text.Length % 3 != 0)
        {
            text += '0';
        }

        var length = text.Length / 3;
        var red = text[..length];
        var green = text.Substring(length, length);
        var blue = text[(length * 2)..];

        if (length > 8)
        {
            red = red[^8..];
            green = green[^8..];
            blue = blue[^8..];
            length = 8;
        }

        while (length > 2 &&
               red[0] == '0' &&
               green[0] == '0' &&
               blue[0] == '0')
        {
            red = red[1..];
            green = green[1..];
            blue = blue[1..];
            length--;
        }

        if (length > 2)
        {
            red = red[..2];
            green = green[..2];
            blue = blue[..2];
        }

        return $"#{Channel(red):x2}{Channel(green):x2}{Channel(blue):x2}";
    }

    /// <summary>
    /// Whether a browser's legacy parse reads <paramref name="value"/> as a colour at all, which it
    /// does for anything but an empty value and <c>transparent</c>.
    /// </summary>
    /// <remarks>
    /// The test for whether a colour attribute nothing here applied is worth reporting. A value
    /// the legacy parse refuses is ignored by a browser as well — measured, <c>bgcolor=""</c> and
    /// <c>bgcolor="transparent"</c> paint nothing in Chrome — so the output is already the
    /// browser's.
    /// </remarks>
    static bool LegacyOnly(string value)
    {
        var text = value.Trim();

        return text.Length != 0 &&
               !text.Equals("transparent", StringComparison.OrdinalIgnoreCase);
    }

    static int Channel(string digits) =>
        int.Parse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    static bool IsHex(CharSpan text)
    {
        foreach (var digit in text)
        {
            if (!char.IsAsciiHexDigit(digit))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// One element's hints in progress: the attributes to read, the cascade to write, and where a
    /// report goes when there is one to make.
    /// </summary>
    sealed class Hints
    {
        readonly Func<ICssStyleDeclaration>? resolve;
        readonly Action<HtmlDiagnostic>? sink;

        public Hints(IElement element, ICssStyleDeclaration declaration)
        {
            Element = element;
            Declaration = declaration;
        }

        public Hints(IElement element, Func<ICssStyleDeclaration> resolve, Action<HtmlDiagnostic>? sink)
        {
            Element = element;
            this.resolve = resolve;
            this.sink = sink;
        }

        public IElement Element { get; }

        /// <summary>Whether this pass reports, rather than applies.</summary>
        public bool Reporting => sink is not null;

        ICssStyleDeclaration Declaration => field ??= resolve!();

        /// <summary>The raw value of <paramref name="attribute"/>, or null when it is absent.</summary>
        public string? Raw(string attribute) =>
            Element.GetAttribute(attribute);

        /// <summary>What the cascade holds for <paramref name="property"/>, empty for nothing.</summary>
        public string Declared(string property) =>
            Declaration.GetPropertyValue(property);

        /// <summary>
        /// Sets <paramref name="property"/> where the cascade holds nothing for it, or holds
        /// <paramref name="replacing"/> — the value a correction exists to overwrite.
        /// </summary>
        public void Set(string property, string value, string? replacing = null)
        {
            var declared = Declared(property);

            if (declared.Length != 0 &&
                !string.Equals(declared, replacing, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            Declaration.SetProperty(property, value);
        }

        /// <summary>
        /// A colour attribute: AngleSharp's own mapping where the CSS parser accepted the value,
        /// the legacy reading of its hex digits where it did not, and a report where only the
        /// legacy parse's reading of other characters would name one.
        /// </summary>
        /// <returns>The legacy reading, where that is what was applied.</returns>
        public string? Colour(string attribute, string property)
        {
            if (Raw(attribute) is not {} raw)
            {
                return null;
            }

            var legacy = Legacy(raw);

            if (legacy is not null)
            {
                Set(property, legacy);
            }

            // Still empty is a value nothing here could read. An author rule winning leaves it
            // non-empty, so the two cases stay apart without either being tested for.
            if (Reporting &&
                LegacyOnly(raw) &&
                Declared(property).Length == 0)
            {
                Report(attribute, raw);
            }

            return legacy;
        }

        public void Report(string attribute, string value) =>
            Diagnostic.Attribute(
                sink,
                Element.LocalName,
                attribute,
                value,
                "a colour only HTML's legacy parse reads, which is not applied");

        public void Diverges(string attribute, string value) =>
            Diagnostic.Attribute(
                sink,
                Element.LocalName,
                attribute,
                value,
                "applied by the cascade, where a browser ignores it");
    }
}
