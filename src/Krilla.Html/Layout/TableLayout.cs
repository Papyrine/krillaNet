/// <summary>
/// Lays out a table: the separated border model, with columns sized from their content.
/// </summary>
/// <remarks>
/// <para>
/// A table is the one construct here whose parts cannot be laid out independently. A column's
/// width is a property of every cell in it, so no cell can be measured until all of them have
/// been, and a row's height is a property of every cell in the row. That is why this is a
/// formatting context of its own rather than a variation on <see cref="BlockLayout"/>: the order
/// is measure everything, decide, then place, where block layout can place as it goes.
/// </para>
/// <para>
/// The width rules are not in any specification in usable detail — CSS 2.1 §17.5.2 describes the
/// automatic algorithm as a sketch and leaves the distribution to the user agent. They were
/// measured out of Chrome instead, and they turn out to be two rules rather than one:
/// </para>
/// <list type="bullet">
/// <item>
/// A table wider than its max-content width gives each column a share proportional to its
/// max-content width.
/// </item>
/// <item>
/// A table between its min-content and max-content widths gives each column its min-content width
/// plus a share of the slack proportional to how much the column could grow.
/// </item>
/// </list>
/// <para>
/// Both reproduce Chrome to within a hundredth of a pixel across the cases the corpus measures.
/// The two are genuinely different distributions and using either alone is visibly wrong in the
/// other regime.
/// </para>
/// <para>
/// Only the separated border model is implemented. <c>border-collapse: collapse</c> lays out as
/// separated, which is a real difference rather than a rounding one — collapsed borders are
/// shared between neighbours and half of each sits outside the cell.
/// </para>
/// </remarks>
static class TableLayout
{
    /// <summary>
    /// Lays out <paramref name="table"/> with its border box starting at
    /// (<paramref name="x"/>, <paramref name="y"/>), and returns the border box height.
    /// </summary>
    /// <param name="table">The table box.</param>
    /// <param name="x">Left edge of the containing block's content box.</param>
    /// <param name="y">Top edge of the table's border box.</param>
    /// <param name="containingWidth">The containing block's content width.</param>
    /// <param name="fonts">The faces available for measuring text.</param>
    /// <param name="align">
    /// The container's <see cref="ComputedStyle.BlockAlign"/>, which is what centres a table
    /// inside <c>&lt;div align="center"&gt;</c> or <c>&lt;center&gt;</c>. A table is the box that
    /// alignment is nearly always written for, being narrower than its container by default.
    /// </param>
    /// <param name="containingHeight">
    /// The containing block's content height when that is definite, for a percentage height.
    /// </param>
    /// <param name="assignedWidth">
    /// The width of the border box, where the container settled it: for a flex item, and for a table
    /// that is absolutely positioned.
    /// </param>
    /// <param name="assignedHeight">
    /// A content height the container decided on, caption included, for a table with none of its
    /// own. A stretched flex item has one.
    /// </param>
    /// <param name="room">
    /// How wide the gap beside a float is that the table goes in, its margins already out of it, and
    /// <paramref name="x"/> the left edge of that. Null where nothing is beside it.
    /// </param>
    public static float Layout(
        LayoutBox table,
        float x,
        float y,
        float containingWidth,
        FontSet fonts,
        TextAlignKind? align = null,
        float? containingHeight = null,
        float? assignedWidth = null,
        float? assignedHeight = null,
        float? room = null)
    {
        var grid = TableGrid.Build(table);

        var style = table.Style;

        var paddingLeft = style.PaddingLeft.Resolve(containingWidth);
        var paddingRight = style.PaddingRight.Resolve(containingWidth);
        var paddingTop = style.PaddingTop.Resolve(containingWidth);
        var paddingBottom = style.PaddingBottom.Resolve(containingWidth);
        var surround = paddingLeft + paddingRight + style.BorderWidthX;

        var (spacingX, spacingY) = Spacing(table);

        // No columns means no edge spacing. The separated model puts a gap outside the first and
        // last column, and with neither of them there is nothing for a gap to be outside of — so an
        // empty table is empty rather than two pixels square.
        var gaps = grid.ColumnCount == 0 ? 0 : (grid.ColumnCount + 1) * spacingX;

        var columns = TableColumns.Measure(grid, fonts, spacingX);
        var contentWidth = ResolveWidth(
            style,
            columns,
            gaps,
            CaptionMinimum(grid, fonts),
            containingWidth,
            surround,
            assignedWidth,
            room);
        var widths = columns.Share(contentWidth - gaps);

        var marginLeft = assignedWidth is null
            ? ResolveMargin(style, containingWidth, surround, contentWidth, align)
            : 0;

        if (room is {} beside)
        {
            marginLeft = BlockLayout.Spare(style, beside - surround - contentWidth, align);
        }

        var borderBoxX = x + marginLeft;
        var borderBoxWidth = contentWidth + surround;
        var contentX = borderBoxX + style.BorderLeft + paddingLeft;

        // The captions go OUTSIDE the table's border and padding and are as wide as they are. The
        // top ones move the whole grid down, its border included, and the bottom ones wait for the
        // grid's height below.
        var above = LayoutCaptions(grid, CaptionSideKind.Top, borderBoxX, y, borderBoxWidth, fonts);
        var gridY = y + above;
        var captionHeight = above + LayoutCaptions(grid, CaptionSideKind.Bottom, borderBoxX, gridY, borderBoxWidth, fonts);

        var contentY = gridY + style.BorderTop + paddingTop;

        // Column left edges, relative to the table's content box. The leading gap is the edge
        // spacing, which the separated model puts outside the first column as well as between.
        var columnX = new float[grid.ColumnCount + 1];
        columnX[0] = spacingX;

        for (var index = 0; index < grid.ColumnCount; index++)
        {
            columnX[index + 1] = columnX[index] + widths[index] + spacingX;
        }

        var natural = MeasureCells(grid, widths, contentWidth, spacingX, fonts);
        SetRowHeights(grid, natural, spacingY);

        var surroundY = paddingTop + paddingBottom + style.BorderWidthY;
        var wanted = BlockLayout.ClampHeight(
            BlockLayout.Definite(style.Height, containingHeight, style, surroundY) ??
            assignedHeight - captionHeight ??
            0,
            style,
            surroundY,
            containingHeight);

        StretchRows(grid, wanted, spacingY);

        // More than the sections come to only when there were none to give it to, or when one with
        // no rows took a share: the gap reckoned for that one is not beside it.
        var contentHeight = Math.Max(PlaceRows(grid, spacingY), wanted);
        var gridHeight = contentHeight + surroundY;

        foreach (var caption in grid.Captions)
        {
            if (caption.Style.CaptionSide == CaptionSideKind.Bottom)
            {
                caption.Translate(0, gridHeight);
            }
        }

        // A percentage on a cell is of its row, which leaves out the spacing at either end. The heights
        // above took it of the table, because that is what Chromium sizes the rows by.
        var rowWidth = Math.Max(0, contentWidth - 2 * spacingX);

        FillCells(grid, natural, widths, rowWidth, spacingX, spacingY, fonts);
        PlaceCells(grid, natural, widths, rowWidth, columnX, contentX, contentY, spacingX, spacingY);
        PlaceColumns(grid, widths, columnX, contentX, contentY, borderBoxX, gridY);
        PlaceRowBoxes(grid, contentX, contentY, contentWidth, spacingX);

        var borderBoxHeight = captionHeight + gridHeight;

        table.BorderBox = new(borderBoxX, y, borderBoxWidth, borderBoxHeight);
        table.GridBox = new(borderBoxX, gridY, borderBoxWidth, gridHeight);
        table.ContentBox = new(contentX, contentY, contentWidth, contentHeight);

        if (grid.Rows.Count > 0)
        {
            table.RowBaseline = FirstRowBaseline(grid, contentY) - y;
        }

        table.CollapsedLines = table.CollapsedBorders?.Lines(
            grid,
            [.. columnX.Select(_ => contentX + _)],
            contentY);

        return borderBoxHeight;
    }

    /// <summary>The gaps between cells, along each axis.</summary>
    /// <remarks>
    /// Collapsed tables have no spacing at all: the boundary a gap would sit in is where the
    /// shared line goes instead.
    /// </remarks>
    static (float X, float Y) Spacing(LayoutBox table)
    {
        if (table.CollapsedBorders is null)
        {
            return (table.Style.BorderSpacingX, table.Style.BorderSpacingY);
        }

        return (0, 0);
    }

    /// <summary>
    /// The min-content and max-content widths of <paramref name="table"/>'s CONTENT box.
    /// </summary>
    /// <remarks>
    /// <para>
    /// For a table nested inside something that has to size to it — a cell in an outer table, or a
    /// shrink-to-fit block. It runs the column measurement and stops, which is exactly the part of
    /// the algorithm that does not need a width to have been chosen.
    /// </para>
    /// <para>
    /// Without the table's own border and padding, which <see cref="IntrinsicWidths"/> adds to
    /// whatever it is measuring. Adding them here as well counts them twice, and a float round a
    /// table with a 5px border comes out ten pixels wider than the table in it.
    /// </para>
    /// </remarks>
    public static (float Min, float Max) Intrinsic(LayoutBox table, FontSet fonts)
    {
        var grid = TableGrid.Build(table);
        var (spacingX, _) = Spacing(table);
        var columns = TableColumns.Measure(grid, fonts, spacingX);

        var gaps = grid.ColumnCount == 0 ? 0 : (grid.ColumnCount + 1) * spacingX;
        var minimum = Math.Max(columns.Least + gaps, CaptionMinimum(grid, fonts));

        return (minimum, Math.Max(minimum, columns.Most(widens: !table.IsNested) + gaps));
    }

    /// <summary>
    /// The table's content width.
    /// </summary>
    /// <remarks>
    /// A declared width on a table is normally a BORDER-box width — the user-agent stylesheet
    /// gives tables <c>box-sizing: border-box</c>, so <c>width: 300px</c> with a 10px border
    /// leaves 280 for content rather than making the table 320 wide. That comes from the rule
    /// rather than from table layout, which is why it goes through <c>box-sizing</c> like every
    /// other declared width: an author who writes <c>content-box</c> on a table gets 320, as
    /// Chrome gives.
    ///
    /// It is also a minimum rather than an instruction: a table never renders narrower than its
    /// columns' min-content widths, however narrow the declaration, or its <c>max-width</c>.
    /// </remarks>
    static float ResolveWidth(
        ComputedStyle style,
        TableColumns columns,
        float gaps,
        float captionMinimum,
        float containingWidth,
        float surround,
        float? assignedWidth,
        float? room)
    {
        var minimum = Math.Max(columns.Least + gaps, captionMinimum);

        if (assignedWidth is {} given)
        {
            return Math.Max(given - surround, minimum);
        }

        if (style.Width.ResolveOrNull(containingWidth) is {} declared)
        {
            return Math.Max(
                BlockLayout.Clamp(style.ContentSize(declared, surround), style, containingWidth, surround),
                minimum);
        }

        room ??= containingWidth -
                 style.MarginLeft.Resolve(containingWidth) -
                 style.MarginRight.Resolve(containingWidth);

        var available = room.Value - surround;

        // Shrink to fit: as wide as the content wants, but not wider than there is room for, and
        // never narrower than the content can survive.
        var wanted = Math.Clamp(available, minimum, Math.Max(minimum, columns.Most(widens: true) + gaps));

        return Math.Max(minimum, BlockLayout.Clamp(wanted, style, containingWidth, surround));
    }

    /// <summary>
    /// Stacks the captions on one side of the grid downwards from
    /// (<paramref name="x"/>, <paramref name="y"/>), and returns the height they take up, which is
    /// nothing when there are none.
    /// </summary>
    /// <remarks>
    /// In document order on either side, with their margins added up rather than collapsed. CSS 2.1
    /// §17.4 has a table with one caption and HTML allows no more, but a browser lays out all of
    /// them.
    /// </remarks>
    static float LayoutCaptions(TableGrid grid, CaptionSideKind side, float x, float y, float width, FontSet fonts)
    {
        var height = 0f;

        foreach (var caption in grid.Captions)
        {
            if (caption.Style.CaptionSide != side)
            {
                continue;
            }

            height += caption.Style.MarginTop.Resolve(width);
            height += BlockLayout.Layout(caption, x, y + height, width, fonts);
            height += caption.Style.MarginBottom.Resolve(width);
        }

        return height;
    }

    /// <summary>
    /// The content width the captions force the table to be at least.
    /// </summary>
    /// <remarks>
    /// Its MIN-content width, not its maximum: a table is never narrower than its caption's
    /// longest word, but a long caption wraps rather than stretching the table out to hold it on
    /// one line. Both halves were measured — a caption of two words and one of eight produced
    /// tables of exactly the same width, because they share their longest word.
    /// </remarks>
    static float CaptionMinimum(TableGrid grid, FontSet fonts)
    {
        if (grid.Captions.Count == 0)
        {
            return 0;
        }

        // Less what the table has round its grid, because a caption is as wide as that is too.
        return grid.Captions.Max(_ =>
            IntrinsicWidths.Measure(_, fonts).Min +
            _.Style.MarginLeft.Resolve(0) +
            _.Style.MarginRight.Resolve(0)) - grid.Table.Style.SurroundX(0);
    }

    /// <summary>
    /// The table's left margin, with the auto rules a shrink-to-fit box takes.
    /// </summary>
    static float ResolveMargin(
        ComputedStyle style,
        float containingWidth,
        float surround,
        float contentWidth,
        TextAlignKind? align)
    {
        var room = containingWidth - surround - contentWidth;
        var slack = Math.Max(0, room);
        var marginLeft = style.MarginLeft.ResolveOrNull(containingWidth);
        var marginRight = style.MarginRight.ResolveOrNull(containingWidth);

        return (marginLeft, marginRight) switch
        {
            (null, null) => slack / 2,
            (null, not null) => Math.Max(0, slack - marginRight.Value),
            (not null, not null) => BlockLayout.AlignedMargin(marginLeft.Value, marginRight.Value, room, align),
            _ => marginLeft.Value
        };
    }

    /// <summary>
    /// Lays out every cell at its column width, returning the height each came out.
    /// </summary>
    /// <remarks>
    /// Laid out at the origin and moved later, because where a cell ends up depends on row heights
    /// that are not known until every cell in every row has been measured. Doing it in this order
    /// is what lets a cell's own content decide its row's height.
    /// </remarks>
    static CellHeight[] MeasureCells(
        TableGrid grid,
        float[] widths,
        float contentWidth,
        float spacingX,
        FontSet fonts)
    {
        var natural = new CellHeight[grid.Cells.Count];

        for (var index = 0; index < grid.Cells.Count; index++)
        {
            var cell = grid.Cells[index];
            var box = cell.Box;
            var width = CellWidth(cell, widths, spacingX);

            // `FillCells` is about to lay it out whatever happens here.
            if (box.Measured is var (measuredWidth, containingWidth, height) &&
                measuredWidth == width &&
                containingWidth == contentWidth &&
                IsLaidOutAgain(grid, box))
            {
                natural[index] = height;
                continue;
            }

            var used = BlockLayout.Layout(box, 0, 0, contentWidth, fonts, width);

            natural[index] = new(used, box.FlowHeight, FirstBaseline(box, contentWidth));
            box.Measured = (width, contentWidth, natural[index]);
        }

        return natural;
    }

    /// <summary>
    /// Where a cell's baseline is, measured from its border-box top. Its FIRST line has it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Cells are laid out at the origin, so the line's own position is already relative to the
    /// border box.
    /// </para>
    /// <para>
    /// With no line at all it is the bottom of what is in the cell. The padding and border under
    /// that are below the baseline, and so is the rest of a height the cell declared.
    /// </para>
    /// </remarks>
    static float FirstBaseline(LayoutBox box, float containingWidth) =>
        BoxBaseline.First(box) ??
        box.Style.BorderTop + box.Style.PaddingTop.Resolve(containingWidth) + box.FlowHeight;

    /// <summary>
    /// Where the baseline of the first row is, which is the table's own.
    /// </summary>
    /// <remarks>
    /// With no cell aligned on it by its text, CSS 2.1 §17.5.4 has it at the bottom of the lowest
    /// cell's content box. A cell that goes on into the next row is not one of those.
    /// </remarks>
    static float FirstRowBaseline(TableGrid grid, float contentY)
    {
        var top = contentY + grid.Rows[0].Y;
        var cells = grid.Cells.Where(_ => _.Row == 0).ToList();

        if (cells.Any(_ => Aligns(_) && BoxBaseline.First(_.Box) is not null))
        {
            return top + grid.Rows[0].Baseline;
        }

        return cells
            .Where(_ => _.RowSpan == 1)
            .Select(_ => _.Box.ContentBox.Bottom)
            .DefaultIfEmpty(top)
            .Max();
    }

    /// <summary>The border-box width a cell gets: its columns, and the gaps it spans across.</summary>
    static float CellWidth(TableCell cell, float[] widths, float spacingX)
    {
        var width = (cell.ColumnSpan - 1) * spacingX;

        for (var index = cell.Column; index < cell.Column + cell.ColumnSpan; index++)
        {
            width += widths[index];
        }

        return width;
    }

    /// <summary>
    /// Decides how tall each row is.
    /// </summary>
    /// <remarks>
    /// Cells spanning one row settle it. A cell spanning several makes the rows it covers taller only
    /// where they cannot already hold it, which <see cref="StretchSpanned"/> does. Of two such cells one
    /// inside the other goes first, and otherwise the higher.
    /// </remarks>
    static void SetRowHeights(TableGrid grid, CellHeight[] natural, float spacingY)
    {
        foreach (var row in grid.Rows)
        {
            row.Height = row.Box.Style.Height.Kind == LengthKind.Absolute
                ? Math.Max(0, row.Box.Style.Height.Value)
                : 0;

            row.Ask(row.Box.Style.Height);
        }

        foreach (var cell in grid.Cells)
        {
            if (cell.RowSpan == 1)
            {
                grid.Rows[cell.Row].Ask(cell.Box.Style.Height);
            }
        }

        // The row's own baseline first, because a baseline-aligned cell's contribution to the
        // row's height is not its used height: it is how far it reaches above that baseline plus
        // how far the DEEPEST cell reaches below it, and those two maxima come from different
        // cells. A spanning cell takes part in the row it starts in — CSS 2.1 §17.5.4 aligns it
        // there — and its own height is settled by the shortfall pass below like any other.
        var below = new float[grid.Rows.Count];

        for (var index = 0; index < grid.Cells.Count; index++)
        {
            var cell = grid.Cells[index];

            if (!Aligns(cell))
            {
                continue;
            }

            var row = grid.Rows[cell.Row];
            row.Baseline = Math.Max(row.Baseline, natural[index].Baseline);

            if (cell.RowSpan == 1)
            {
                below[cell.Row] = Math.Max(below[cell.Row], natural[index].Below);
            }
        }

        for (var row = 0; row < grid.Rows.Count; row++)
        {
            grid.Rows[row].Height = Math.Max(grid.Rows[row].Height, grid.Rows[row].Baseline + below[row]);
        }

        for (var index = 0; index < grid.Cells.Count; index++)
        {
            var cell = grid.Cells[index];

            if (cell.RowSpan == 1 &&
                !Aligns(cell))
            {
                var row = grid.Rows[cell.Row];
                row.Height = Math.Max(row.Height, natural[index].Used);
            }
        }

        var spanning = grid.Cells
            .Select((cell, index) => (Cell: cell, Height: natural[index]))
            .Where(_ => _.Cell.RowSpan > 1)
            .OrderBy(_ => _.Cell.Row + _.Cell.RowSpan)
            .ThenByDescending(_ => _.Cell.Row)
            .ToList();

        var starting = spanning
            .Select(_ => grid.Rows[_.Cell.Row])
            .ToHashSet();

        foreach (var (cell, height) in spanning)
        {
            StretchSpanned(
                grid.Rows.GetRange(cell.Row, cell.RowSpan),
                height.Used + Offset(grid, cell, height) - SpannedHeight(grid, cell, spacingY),
                starting);
        }

        // A group's own height is the least it may be, like a row's. A percentage waits for
        // `StretchRows`, and a `min-height` or a `max-height` does nothing here.
        foreach (var section in grid.Sections)
        {
            if (section.IsFixed)
            {
                Stretch(section, section.Group!.Style.Height.Value - SectionHeight(section, spacingY), spacingY);
            }
        }
    }

    /// <summary>
    /// Shares what a cell spanning several rows needs beyond their height among them.
    /// </summary>
    /// <remarks>
    /// Measured, and <c>table/rowspan_heights</c> keeps it. It all goes to the rows another spanning
    /// cell starts in, the first of these rows apart. With none of those it goes to the rows with some
    /// height, in proportion to it, and only to those that declared none where there are any. Rows
    /// with nothing in them get nothing, unless they all are, and then the last has it.
    /// </remarks>
    /// <param name="rows">The rows the cell covers.</param>
    /// <param name="extra">What they are short of.</param>
    /// <param name="starting">Every row a spanning cell starts in.</param>
    static void StretchSpanned(List<TableRow> rows, float extra, HashSet<TableRow> starting)
    {
        if (extra <= 0)
        {
            return;
        }

        var starts = rows
            .Skip(1)
            .Where(starting.Contains)
            .ToList();

        if (starts.Count > 0)
        {
            Grow(starts, extra, starts.ConvertAll(_ => 1f));
            return;
        }

        var growing = rows.FindAll(_ => _.Height > 0);

        if (growing.Count == 0)
        {
            rows[^1].Height += extra;
            return;
        }

        // There is nothing yet for a percentage to be of, so a row with one has declared nothing.
        if (growing.Exists(_ => _ is {IsFixed: false} or {Percentage: > 0}))
        {
            growing = growing.FindAll(_ => _ is {IsFixed: false} or {Percentage: > 0});
        }

        Grow(growing, extra, growing.ConvertAll(_ => _.Height));
    }

    /// <summary>
    /// Makes the rows taller until the grid's content is <paramref name="wanted"/> high.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A height on a table is the least it may be, so rows that already come to more are left
    /// alone. What is over goes first to the groups that declared a percentage, up to the part of
    /// the table each asked for, a header or a footer included. The rest goes to the <c>tbody</c>
    /// sections, and reaches a header or a footer only in a table without one: to those with no
    /// height of their own, then to those with one in pixels, then to the percentages again. Each
    /// section takes it in proportion to its height, whatever its rows declare, and then shares it
    /// out among them.
    /// </para>
    /// <para>
    /// A section with no rows counts as one, with a gap of its own in the reckoning. It has no
    /// height to be in proportion to unless it declared one, so it takes nothing beside a section
    /// that has some, and all of it when it is the only <c>tbody</c> there is.
    /// </para>
    /// <para>
    /// CSS 2.1 §17.5.3 leaves the distribution undefined, so all of it was measured.
    /// <c>table/height</c>, <c>table/empty_sections</c> and <c>table/group_height</c> keep the
    /// arrangements.
    /// </para>
    /// </remarks>
    static void StretchRows(TableGrid grid, float wanted, float spacingY)
    {
        var sections = grid.Sections;

        // What there is for the sections, once the gaps round them are out of it.
        var room = wanted - (sections.Count + 1) * spacingY;
        var extra = room - sections.Sum(_ => SectionHeight(_, spacingY));

        if (sections.Count == 0 ||
            extra <= 0)
        {
            return;
        }

        var missing = sections.ConvertAll(_ => Math.Max(0, _.Percentage * room - SectionHeight(_, spacingY)));
        var given = Math.Min(extra, missing.Sum());

        if (given > 0)
        {
            Share(sections, given, missing);
        }

        if (given >= extra)
        {
            return;
        }

        // Rows with no group round them are in an anonymous `tbody`.
        var growing = sections.FindAll(_ => _.Group is null or {Style.Display: DisplayKind.TableRowGroup});

        if (growing.Count == 0)
        {
            growing = sections;
        }

        if (growing.Exists(_ => _ is {IsFixed: false, Percentage: 0}))
        {
            growing = growing.FindAll(_ => _ is {IsFixed: false, Percentage: 0});
        }
        else if (growing.Exists(_ => _.IsFixed))
        {
            growing = growing.FindAll(_ => _.IsFixed);
        }

        Share(growing, extra - given, growing.ConvertAll(_ => SectionHeight(_, spacingY)));

        void Share(List<TableSection> among, float amount, List<float> weights)
        {
            var shares = Split(amount, weights);

            for (var index = 0; index < among.Count; index++)
            {
                Stretch(among[index], shares[index], spacingY);
            }
        }
    }

    /// <summary>Makes one section taller by <paramref name="extra"/>, its rows with it.</summary>
    static void Stretch(TableSection section, float extra, float spacingY)
    {
        if (extra <= 0)
        {
            return;
        }

        if (section.Rows.Count == 0)
        {
            section.Height += extra;
            return;
        }

        StretchSection(section.Rows, extra, spacingY);
    }

    /// <summary>
    /// Shares <paramref name="extra"/> among the rows of one section.
    /// </summary>
    /// <remarks>
    /// Percentage rows first, up to the part of the section each asks for, and the rest to the rows
    /// that asked for nothing. A row with a height in pixels keeps it for as long as there is any
    /// other to grow, an empty one included.
    /// </remarks>
    static void StretchSection(List<TableRow> rows, float extra, float spacingY)
    {
        var height = SectionHeight(rows, spacingY) + extra;
        var missing = new List<float>();
        var unclaimed = 1f;

        foreach (var row in rows)
        {
            // No more than the whole section between them, the first written coming first.
            var claimed = Math.Min(row.Percentage, unclaimed);

            unclaimed -= claimed;
            missing.Add(Math.Max(0, claimed * height - row.Height));
        }

        var given = Math.Min(extra, missing.Sum());

        Grow(rows, given, missing);

        if (given >= extra)
        {
            return;
        }

        var growing = rows.FindAll(_ => _ is {IsFixed: false, Percentage: 0, Height: > 0});

        if (growing.Count == 0)
        {
            growing = rows.FindAll(_ => _.Height == 0);
        }

        if (growing.Count == 0)
        {
            growing = rows;
        }

        Grow(growing, extra - given, growing.ConvertAll(_ => _.Height));
    }

    /// <summary>How tall a section has come to so far, spacing between its rows included.</summary>
    static float SectionHeight(TableSection section, float spacingY)
    {
        if (section.Rows.Count == 0)
        {
            return section.Height;
        }

        return SectionHeight(section.Rows, spacingY);
    }

    static float SectionHeight(List<TableRow> rows, float spacingY) =>
        rows.Sum(_ => _.Height) + Math.Max(0, rows.Count - 1) * spacingY;

    static void Grow(List<TableRow> rows, float amount, List<float> weights)
    {
        var shares = Split(amount, weights);

        for (var index = 0; index < rows.Count; index++)
        {
            rows[index].Height += shares[index];
        }
    }

    /// <summary>
    /// Splits <paramref name="amount"/> in proportion to <paramref name="weights"/>, or equally when
    /// there is nothing to be in proportion to.
    /// </summary>
    /// <remarks>
    /// In whole sixty-fourths of a pixel, which is what Chromium measures in, and with whatever that
    /// leaves over given to the last. The shares then add up to exactly what there was, where a
    /// rounding error in the last row's bottom edge would draw a rule a pixel out.
    /// </remarks>
    public static List<float> Split(float amount, List<float> weights)
    {
        var total = weights.Sum();
        var left = amount;
        var last = weights.FindLastIndex(_ => total == 0 || _ > 0);
        var shares = new List<float>();

        for (var index = 0; index < weights.Count; index++)
        {
            var part = total == 0 ? 1f / weights.Count : weights[index] / total;
            var share = index == last ? left : MathF.Floor(amount * part * 64) / 64;

            left -= share;
            shares.Add(share);
        }

        return shares;
    }

    /// <summary>Whether a cell's content is aligned on its row's baseline.</summary>
    /// <remarks>
    /// The property's initial value, and NOT the usual case: the user-agent sheet gives a table
    /// <c>middle</c> and its cells <c>inherit</c>, so a cell only reaches this by asking for it.
    /// </remarks>
    static bool Aligns(TableCell cell) =>
        cell.Box.Style.VerticalAlign == VerticalAlignKind.Baseline;

    /// <summary>Whether a box holds anything that is not absolutely positioned.</summary>
    static bool HasFlow(LayoutBox box) =>
        box.Inlines.Count > 0 ||
        box.Floats.Count > 0 ||
        box.Children.Exists(_ => !_.IsAnonymous || _.Empties.Count > 0 || HasFlow(_));

    /// <summary>How far down a cell's content is moved inside the space its row gives it.</summary>
    static float Offset(TableGrid grid, TableCell cell, CellHeight height)
    {
        if (Aligns(cell))
        {
            return grid.Rows[cell.Row].Baseline - height.Baseline;
        }

        return 0;
    }

    /// <summary>The height a cell has across the rows it spans, gaps included.</summary>
    static float SpannedHeight(TableGrid grid, TableCell cell, float spacingY)
    {
        var height = (cell.RowSpan - 1) * spacingY;

        for (var row = cell.Row; row < cell.Row + cell.RowSpan; row++)
        {
            height += grid.Rows[row].Height;
        }

        return height;
    }

    /// <summary>
    /// Stacks the sections and the rows in them, and returns the height they come to.
    /// </summary>
    /// <remarks>
    /// The gaps are beside ROWS. A section with none sits straight under the one before it, and a
    /// table with no rows at all has no gaps.
    /// </remarks>
    static float PlaceRows(TableGrid grid, float spacingY)
    {
        var end = 0f;

        foreach (var section in grid.Sections)
        {
            section.Y = end;

            if (section.Rows.Count == 0)
            {
                end += section.Height;
                continue;
            }

            section.Y += spacingY;

            foreach (var row in section.Rows)
            {
                row.Y = end + spacingY;
                end = row.Y + row.Height;
            }

            section.Height = end - section.Y;
        }

        if (grid.Rows.Count > 0)
        {
            end += spacingY;
        }

        return end;
    }

    /// <summary>
    /// Lays out again the cells whose height is known, now that it is, for the percentages in them to
    /// be of.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The rows were sized with every such percentage as <c>auto</c>, because the answer depends on
    /// them. CSS 2.1 §17.5.3 leaves what comes next to the browser, and Chromium takes a cell's
    /// height as definite when the cell declares one in pixels or its table declares one of any
    /// kind, even a percentage that comes to nothing. A row's height does not do it, nor a
    /// <c>min-height</c>, nor a taller cell in the same row.
    /// </para>
    /// <para>
    /// What it is definite AT is the height the cell ends up with, not the one it declared. The rows
    /// keep the heights they have, so content that comes out taller than its cell hangs out of the
    /// bottom.
    /// </para>
    /// <para>
    /// A cell with a percentage padding is laid out again too, whatever its height, because the
    /// padding it is drawn with is not quite the one its row was sized by.
    /// </para>
    /// </remarks>
    static void FillCells(
        TableGrid grid,
        CellHeight[] natural,
        float[] widths,
        float rowWidth,
        float spacingX,
        float spacingY,
        FontSet fonts)
    {
        var aligned = new HashSet<int>();

        for (var index = 0; index < grid.Cells.Count; index++)
        {
            var cell = grid.Cells[index];
            var box = cell.Box;

            if (!IsLaidOutAgain(grid, box))
            {
                continue;
            }

            var width = CellWidth(cell, widths, spacingX);
            var surround = box.Style.SurroundY(rowWidth);
            float? room = null;

            if (IsDefinite(grid, box))
            {
                room = Math.Max(0, SpannedHeight(grid, cell, spacingY) - surround);
            }

            BlockLayout.Layout(box, 0, 0, rowWidth, fonts, width, assignedHeight: room);
            natural[index] = new(box.FlowHeight + surround, box.FlowHeight, FirstBaseline(box, rowWidth));

            if (Aligns(cell))
            {
                aligned.Add(cell.Row);
            }
        }

        // The content may have moved the line a cell is aligned by.
        foreach (var row in aligned)
        {
            grid.Rows[row].Baseline = grid.Cells
                .Select((cell, index) => (cell, natural[index].Baseline))
                .Where(_ => _.cell.Row == row && Aligns(_.cell))
                .Max(_ => _.Baseline);
        }
    }

    /// <summary>Whether <paramref name="cell"/>'s height is one a percentage can be of.</summary>
    static bool IsDefinite(TableGrid grid, LayoutBox cell) =>
        !grid.Table.Style.Height.IsAuto ||
        cell.Style.Height.Kind == LengthKind.Absolute;

    /// <summary>Whether <see cref="FillCells"/> has anything to do for <paramref name="cell"/>.</summary>
    static bool IsLaidOutAgain(TableGrid grid, LayoutBox cell) =>
        cell.Style is
            {PaddingTop.IsProportional: true} or
            {PaddingRight.IsProportional: true} or
            {PaddingBottom.IsProportional: true} or
            {PaddingLeft.IsProportional: true} ||
        (IsDefinite(grid, cell) && DependsOnHeight(cell));

    /// <summary>
    /// Whether anything in flow under <paramref name="box"/> has a height, or is moved by an offset,
    /// that is a part of the height round it.
    /// </summary>
    static bool DependsOnHeight(LayoutBox box) =>
        box.Children.Any(IsProportional) ||
        box.Floats.Any(_ => IsProportional(_.Box)) ||
        box.Inlines.Any(_ => _.Image is not null && IsProportional(_.Style)) ||
        box.Inlines.Any(_ => _.Box is {} inline && IsProportional(inline));

    static bool IsProportional(LayoutBox box) =>
        IsProportional(box.Style) ||
        DependsOnHeight(box);

    static bool IsProportional(ComputedStyle style) =>
        style.Height.IsProportional ||
        style.MinHeight.IsProportional ||
        style.MaxHeight.IsProportional ||
        (style.Position == PositionKind.Relative &&
         (style.Top.IsProportional || style.Bottom.IsProportional));

    /// <summary>
    /// Gives each <c>&lt;col&gt;</c> and <c>&lt;colgroup&gt;</c> the rectangle a browser reports for
    /// it.
    /// </summary>
    /// <remarks>
    /// Its columns' extent by the height of the ROW AREA — measured: a <c>&lt;col&gt;</c> comes back
    /// with exactly its column's x and width, and the height and y of the section holding the rows.
    /// A group covers its columns from the first one's left edge to the last one's right, which
    /// includes the spacing between them.
    /// </remarks>
    static void PlaceColumns(
        TableGrid grid,
        float[] widths,
        float[] columnX,
        float contentX,
        float contentY,
        float tableX,
        float tableY)
    {
        var top = contentY;
        var height = 0f;

        if (grid.Cells.Count > 0)
        {
            top += grid.Rows[0].Y;
            height = grid.Rows[^1].Y + grid.Rows[^1].Height - grid.Rows[0].Y;
        }

        // From the end, where a group is after the columns in it.
        for (var index = grid.Table.ColumnBoxes.Count - 1; index >= 0; index--)
        {
            var column = grid.Table.ColumnBoxes[index];
            var first = grid.Before[column.First];
            var last = grid.Before[column.First + column.Span] - 1;

            if (first == grid.ColumnCount)
            {
                // After the last there is, it is nowhere, which is the corner of its group or of the table.
                var group = grid.Table.ColumnBoxes
                    .Skip(index + 1)
                    .FirstOrDefault(_ => _.First <= column.First && column.First < _.First + _.Span);

                column.Bounds = new(group?.Bounds.X ?? tableX, group?.Bounds.Y ?? tableY, 0, 0);
                continue;
            }

            if (last < first)
            {
                // One that is left out is at the end of the one before it.
                column.Bounds = new(contentX + columnX[last] + widths[last], top, 0, 0);
                continue;
            }

            var left = columnX[first];
            var width = columnX[last] + widths[last] - left;

            // With no width it has no height either.
            column.Bounds = new(contentX + left, top, width, width > 0 ? height : 0);
        }
    }

    /// <summary>
    /// Puts each cell where its column and row say, and aligns its content within it.
    /// </summary>
    /// <remarks>
    /// A cell is stretched to its row's height whatever its content came to, so the content has to
    /// be moved down inside it — which is what <c>vertical-align</c> decides, and why cells are
    /// laid out at the origin and translated rather than laid out in place.
    ///
    /// <c>middle</c> and <c>bottom</c> centre or sink the CONTENT within the room the cell's
    /// padding leaves, which is not the same as centring the cell's used height: a cell asking for
    /// <c>height: 100px</c> and holding one line is a hundred pixels tall with eighteen pixels of
    /// content in it. <c>baseline</c> ignores that room entirely and measures against the row's own
    /// baseline instead.
    /// </remarks>
    static void PlaceCells(
        TableGrid grid,
        CellHeight[] natural,
        float[] widths,
        float rowWidth,
        float[] columnX,
        float contentX,
        float contentY,
        float spacingX,
        float spacingY)
    {
        for (var index = 0; index < grid.Cells.Count; index++)
        {
            var cell = grid.Cells[index];
            var style = cell.Box.Style;

            var width = CellWidth(cell, widths, spacingX);
            var height = SpannedHeight(grid, cell, spacingY);

            var left = contentX + columnX[cell.Column];
            var topEdge = contentY + grid.Rows[cell.Row].Y;

            var room = Math.Max(0, height - style.SurroundY(rowWidth));
            var content = natural[index].Content;

            var offset = style.VerticalAlign switch
            {
                VerticalAlignKind.Middle => (room - content) / 2,
                VerticalAlignKind.Bottom => room - content,
                // Against the ROW's baseline rather than against its edges, and the quantity is
                // the whole border-box top of the cell rather than the room its padding leaves —
                // which is why this one does not go through `room` at all.
                // A cell with nothing in flow has nothing to align, which shows where an absolute
                // box in it is.
                VerticalAlignKind.Baseline when HasFlow(cell.Box) => Offset(grid, cell, natural[index]),
                _ => 0
            };

            cell.Box.Translate(left, topEdge + Math.Max(0, offset));

            // Set after translating, because the translate moved these too and the stretched
            // height is not what layout gave them.
            cell.Box.BorderBox = new(left, topEdge, width, height);
            cell.Box.ContentBox = cell.Box.BorderBox.Deflate(
                style.BorderTop + style.PaddingTop.Resolve(rowWidth),
                style.BorderRight + style.PaddingRight.Resolve(rowWidth),
                style.BorderBottom + style.PaddingBottom.Resolve(rowWidth),
                style.BorderLeft + style.PaddingLeft.Resolve(rowWidth));
        }
    }

    /// <summary>
    /// Gives the rows and row groups the boxes a browser reports for them.
    /// </summary>
    /// <remarks>
    /// Both span the grid rather than their own content: a row reaches from the first column's
    /// left edge to the last column's right, and a group from its first row's top to its last
    /// row's bottom. They exist to be compared against the browser and to carry a background, and
    /// neither would be right if they were sized from what is inside them.
    /// </remarks>
    static void PlaceRowBoxes(
        TableGrid grid,
        float contentX,
        float contentY,
        float contentWidth,
        float spacingX)
    {
        // No columns means no edge spacing, for the reason the table's own width uses: the
        // separated model puts a gap OUTSIDE the first and last columns, and with no columns there
        // is nothing for it to be outside of. Adding it anyway leaves the section of an empty
        // table two pixels along from an origin that occupies nothing.
        var edge = grid.ColumnCount == 0 ? 0 : spacingX;
        var left = contentX + edge;
        var width = Math.Max(0, contentWidth - 2 * edge);

        foreach (var row in grid.Rows)
        {
            row.Box.BorderBox = new(left, contentY + row.Y, width, row.Height);
            row.Box.ContentBox = row.Box.BorderBox;
            BlockLayout.Relocate(row.Box, width, null);
        }

        // A second time for a cell, whose own layout worked it out from the table's width. Measured:
        // a percentage offset on a cell or a row is of the row, without the spacing at either end,
        // and one on a group is of the table with it. A vertical one has nothing to be of, even in
        // a row that declares a height, because that is only the least the row may be.
        foreach (var cell in grid.Cells)
        {
            BlockLayout.Relocate(cell.Box, width, null);
        }

        foreach (var section in grid.Sections)
        {
            if (section.Group is not {} group)
            {
                continue;
            }

            BlockLayout.Relocate(group, contentWidth, null);

            group.BorderBox = new(left, contentY + section.Y, width, section.Height);
            group.ContentBox = group.BorderBox;
        }
    }
}
