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

        var columns = MeasureColumns(grid, fonts, spacingX, style);
        var contentWidth = ResolveWidth(
            style,
            columns,
            gaps,
            CaptionMinimum(grid, fonts),
            containingWidth,
            surround,
            room);
        var widths = Distribute(columns, contentWidth - gaps);

        var marginLeft = ResolveMargin(style, containingWidth, surround, contentWidth, align);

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
        PlaceColumns(grid, widths, columnX, contentX, contentY);
        PlaceRowBoxes(grid, contentX, contentY, contentWidth, spacingX);

        var borderBoxHeight = captionHeight + gridHeight;

        table.BorderBox = new(borderBoxX, y, borderBoxWidth, borderBoxHeight);
        table.GridBox = new(borderBoxX, gridY, borderBoxWidth, gridHeight);
        table.ContentBox = new(contentX, contentY, contentWidth, contentHeight);

        // After placement, since every line is centred on a boundary two placed cells share.
        table.CollapsedLines = table.CollapsedBorders?.Lines(grid);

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
        var columns = MeasureColumns(grid, fonts, spacingX, table.Style);

        var gaps = grid.ColumnCount == 0 ? 0 : (grid.ColumnCount + 1) * spacingX;
        var minimum = Math.Max(columns.MinTotal + gaps, CaptionMinimum(grid, fonts));

        return (minimum, Math.Max(minimum, columns.MaxTotal + gaps));
    }

    /// <summary>
    /// What each column can be, before any width has been chosen.
    /// </summary>
    /// <param name="Min">Narrowest each column can be without its content overflowing.</param>
    /// <param name="Max">Width each column would take given unlimited room.</param>
    /// <param name="Fixed">
    /// A width a cell declared outright, which pins the column rather than letting it share.
    /// </param>
    /// <param name="Percent">A width declared as a fraction of the space available to columns.</param>
    /// <param name="PercentSurround">
    /// Border and padding to add on top of a resolved percentage, which fixed layout needs and
    /// automatic layout does not. See <see cref="MeasureFirstRow"/>.
    /// </param>
    sealed record ColumnSizes(
        float[] Min,
        float[] Max,
        float?[] Fixed,
        float?[] Percent,
        float[] PercentSurround)
    {
        /// <summary>Narrowest the columns can be in total, declared widths included.</summary>
        /// <remarks>
        /// What a table SHRINK-WRAPS to, so a declared column width counts: a table with no width of
        /// its own is at least as wide as its columns asked to be.
        /// </remarks>
        public float MinTotal => Min.Zip(Fixed, (min, pinned) => Math.Max(min, pinned ?? 0)).Sum();

        /// <summary>Narrowest the columns can be on their CONTENT alone.</summary>
        /// <remarks>
        /// The floor under a table that declares its own width, where a declared column width does
        /// NOT raise it — measured: three columns declaring 220, 220 and 60 in a table declaring 480
        /// come out 207.5, 207.5 and 57.0, so the table keeps the width it asked for and the columns
        /// shrink to fit it. Using the pinned total here instead grew the table to 500 and left
        /// nothing to distribute; using the content total for the shrink-wrap case instead let a
        /// table collapse below the widths its columns declared, which is what
        /// <c>table/spans</c> caught.
        /// </remarks>
        public float ContentMinTotal => Min.Sum();

        /// <summary>Widest the columns want to be in total.</summary>
        public float MaxTotal => Max.Zip(Fixed, (max, pinned) => Math.Max(max, pinned ?? 0)).Sum();
    }

    /// <summary>
    /// Measures every column from the cells in it.
    /// </summary>
    /// <remarks>
    /// Cells spanning one column are taken first, and spanning cells afterwards, because a
    /// spanning cell can only be shared out once the columns it covers have a size to share it in
    /// proportion to. Spans are handled narrowest first for the same reason.
    /// </remarks>
    static ColumnSizes MeasureColumns(
        TableGrid grid,
        FontSet fonts,
        float spacingX,
        ComputedStyle table)
    {
        var count = grid.ColumnCount;
        var sizes = new ColumnSizes(
            new float[count],
            new float[count],
            new float?[count],
            new float?[count],
            new float[count]);

        if (count == 0)
        {
            return sizes;
        }

        // Fixed layout reads the first row and stops. That is the whole point of it: the columns
        // can be settled without measuring any content, so a long table lays out in one pass and
        // its columns do not shift as more rows arrive. It needs a declared table width to divide
        // up, and falls back to the automatic algorithm without one.
        if (table is {TableLayout: TableLayoutKind.Fixed, Width.IsAuto: false})
        {
            MeasureFirstRow(grid, sizes);
            return sizes;
        }

        // A <col> width applies to the whole column before any cell is consulted, and a cell's own
        // declared width then competes with it on the same terms — which is what makes a table with
        // both behave as though the column definition were a cell in every row.
        Declared(grid, sizes);

        foreach (var cell in grid.Cells.Where(_ => _.ColumnSpan == 1))
        {
            var (min, max) = IntrinsicWidths.Measure(cell.Box, fonts);
            var column = cell.Column;
            var width = cell.Box.Style.Width;

            // A declared width pins the column and does NOT raise its minimum, which is what lets
            // a table squeeze it: measured, a cell asking for 700px in a table declaring 300px
            // comes out at 232. `Measure` returns the declaration for both, so the minimum has to
            // be asked for separately — otherwise the declaration reaches `ContentMinTotal`, and
            // that total is precisely the floor a declared width is not.
            sizes.Min[column] = Math.Max(
                sizes.Min[column],
                width.Kind == LengthKind.Absolute ? IntrinsicWidths.ContentMinimum(cell.Box, fonts) : min);

            sizes.Max[column] = Math.Max(sizes.Max[column], max);

            if (width.Kind == LengthKind.Absolute)
            {
                sizes.Fixed[column] = Math.Max(sizes.Fixed[column] ?? 0, max);
            }
            else if (width.Kind == LengthKind.Percent)
            {
                sizes.Percent[column] = Math.Max(sizes.Percent[column] ?? 0, width.Value / 100f);
            }
        }

        foreach (var cell in grid.Cells.Where(_ => _.ColumnSpan > 1).OrderBy(_ => _.ColumnSpan))
        {
            var (min, max) = IntrinsicWidths.Measure(cell.Box, fonts);
            var inner = (cell.ColumnSpan - 1) * spacingX;

            Spread(sizes.Min, cell.Column, cell.ColumnSpan, min - inner);
            Spread(sizes.Max, cell.Column, cell.ColumnSpan, max - inner);
        }

        return sizes;
    }

    /// <summary>
    /// Folds the table's <c>&lt;col&gt;</c> widths into the column sizes.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A column definition contributes a width and nothing else — no content, so no minimum and no
    /// maximum of its own. An absolute width becomes the column's fixed width and a percentage its
    /// percentage, exactly as a cell's declared width does; a column with more definitions than the
    /// grid has columns ignores the extras, which is what a browser does with a <c>&lt;colgroup&gt;</c>
    /// that over-counts.
    /// </para>
    /// <para>
    /// Read for BOTH algorithms. Fixed layout is where <c>&lt;col&gt;</c> is most often used and
    /// automatic layout is where it is most often written by accident, and the specification gives
    /// the width to the column either way.
    /// </para>
    /// </remarks>
    static void Declared(TableGrid grid, ColumnSizes sizes)
    {
        var columns = grid.Table.Columns;

        for (var index = 0; index < columns.Count && index < sizes.Min.Length; index++)
        {
            if (columns[index].Kind == LengthKind.Absolute)
            {
                sizes.Fixed[index] = Math.Max(sizes.Fixed[index] ?? 0, columns[index].Value);
            }
            else if (columns[index].Kind == LengthKind.Percent)
            {
                sizes.Percent[index] = Math.Max(sizes.Percent[index] ?? 0, columns[index].Value / 100f);
            }
        }
    }

    /// <summary>
    /// Sizes the columns from the first row alone, for fixed layout.
    /// </summary>
    /// <remarks>
    /// A column whose first-row cell declares no width is left wanting nothing at all, rather than
    /// wanting its content. That is what makes the leftover space divide equally between the auto
    /// columns instead of in proportion to what is in them, and it is the visible difference
    /// between the two algorithms.
    /// </remarks>
    static void MeasureFirstRow(TableGrid grid, ColumnSizes sizes)
    {
        Declared(grid, sizes);

        foreach (var cell in grid.Cells.Where(_ => _.Row == 0))
        {
            var width = cell.Box.Style.Width;

            // A spanning cell in the first row declares a width for the columns together, and
            // splitting it between them needs a rule that only matters for a construct the corpus
            // does not cover. Leaving them auto shares the space evenly, which is at least stable.
            if (cell.ColumnSpan != 1)
            {
                continue;
            }

            if (width.Kind == LengthKind.Absolute)
            {
                var style = cell.Box.Style;
                var surround = style.SurroundX(0);
                var declared = style.ContentSize(width.Value, surround);

                // Its `max-width` counts and its `min-width` does not, which is measured in
                // `block/limited_widths`. Automatic layout takes both.
                if (style.MaxWidth.Kind == LengthKind.Absolute)
                {
                    declared = Math.Min(declared, style.ContentSize(style.MaxWidth.Value, surround));
                }

                sizes.Fixed[cell.Column] = declared + surround;
            }
            else if (width.Kind == LengthKind.Percent)
            {
                sizes.Percent[cell.Column] = width.Value / 100f;

                // The one place the two algorithms read a percentage differently, and it was
                // measured rather than reasoned about. Automatic layout treats the percentage as
                // the whole column — border, padding and all — because it has to compete with
                // content widths, which are border-box. Fixed layout has no content to compete
                // with, so the percentage is the cell's `width` under ordinary content-box sizing
                // and the padding is added on top. The difference is exactly the cell's padding,
                // which is small enough to look like a rounding error and is not one.
                sizes.PercentSurround[cell.Column] = cell.Box.Style.SurroundX(0);
            }
        }
    }

    /// <summary>
    /// Widens the columns a spanning cell covers until they can hold it.
    /// </summary>
    /// <remarks>
    /// The shortfall is shared in proportion to what the columns already want, which is what
    /// Chrome does and is not the obvious choice — sharing it equally is, and it puts a wide
    /// spanning cell's extra width into a column that had nothing in it. Columns that all want
    /// nothing are the one case where equal shares are right, because there is no proportion to
    /// go by.
    /// </remarks>
    static void Spread(float[] sizes, int start, int span, float required)
    {
        var current = 0f;

        for (var index = start; index < start + span; index++)
        {
            current += sizes[index];
        }

        if (required <= current)
        {
            return;
        }

        var extra = required - current;

        for (var index = start; index < start + span; index++)
        {
            if (current > 0)
            {
                sizes[index] += extra * sizes[index] / current;
            }
            else
            {
                sizes[index] += extra / span;
            }
        }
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
        ColumnSizes columns,
        float gaps,
        float captionMinimum,
        float containingWidth,
        float surround,
        float? room)
    {
        if (style.Width.ResolveOrNull(containingWidth) is {} declared)
        {
            return Math.Max(
                BlockLayout.Clamp(style.ContentSize(declared, surround), style, containingWidth, surround),
                Math.Max(columns.ContentMinTotal + gaps, captionMinimum));
        }

        var minimum = Math.Max(columns.MinTotal + gaps, captionMinimum);

        room ??= containingWidth -
                 style.MarginLeft.Resolve(containingWidth) -
                 style.MarginRight.Resolve(containingWidth);

        var available = room.Value - surround;

        // Shrink to fit: as wide as the content wants, but not wider than there is room for, and
        // never narrower than the content can survive.
        var wanted = Math.Clamp(available, minimum, Math.Max(minimum, columns.MaxTotal + gaps));

        return Math.Max(minimum, BlockLayout.Clamp(wanted, style, containingWidth, surround));
    }

    /// <summary>
    /// Shares a surplus or a shortfall among columns that are all pinned.
    /// </summary>
    /// <remarks>
    /// <para>
    /// TWO RULES, which is the same shape the column algorithm already has and was measured the same
    /// way. A SURPLUS is shared in proportion to the widths themselves: three columns wanting 220,
    /// 60 and 60 with 132 left over come out 305.4, 83.3 and 83.3, each grown by its own share. A
    /// SHORTFALL is shared in proportion to what each column can GIVE UP — its width less its
    /// min-content width — so three wanting 220, 220 and 60 with 28 too many come out 207.5, 207.5
    /// and 57.0 rather than the 207.7, 207.7 and 56.6 that shrinking by width gives.
    /// </para>
    /// <para>
    /// The difference is four tenths of a pixel on this arrangement and it is the whole of what
    /// separates the two readings, which is why it took a scenario to find: the wide columns give up
    /// nearly all of the shortfall either way, and only the narrow one moves.
    /// </para>
    /// <para>
    /// Unreachable until <c>&lt;col&gt;</c> arrived. A table whose columns are ALL pinned needs every
    /// one of them declared, and a cell declaring a width in every column of every row is rare
    /// enough that no scenario had it.
    /// </para>
    /// </remarks>
    static void Reconcile(ColumnSizes columns, float[] widths, float remaining)
    {
        if (Math.Abs(remaining) <= 0.001f)
        {
            return;
        }

        var shares = new float[widths.Length];

        for (var index = 0; index < widths.Length; index++)
        {
            shares[index] = remaining > 0
                ? widths[index]
                : Math.Max(0, widths[index] - columns.Min[index]);
        }

        var total = shares.Sum();

        if (total <= 0)
        {
            return;
        }

        // Allocated on Chrome's 1/64 pixel grid, with the LAST column taking whatever is left over.
        // Sharing the remainder evenly instead leaves two identical columns identical, and the
        // browser does not: two columns both wanting 60 come out 83.28 and 83.31, three hundredths
        // apart, because the second is handed the residue. That is small enough to look like noise
        // and is the difference between a scenario that is exact and one that is nearly exact.
        const float grid = 64;

        var target = (long) MathF.Round((widths.Sum() + remaining) * grid);
        var assigned = 0L;

        for (var index = 0; index < widths.Length - 1; index++)
        {
            var wanted = Math.Max(
                columns.Min[index],
                widths[index] + remaining * shares[index] / total);

            var units = (long) MathF.Floor(wanted * grid);

            widths[index] = units / grid;
            assigned += units;
        }

        widths[^1] = Math.Max(columns.Min[^1], (target - assigned) / grid);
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
    /// Shares <paramref name="available"/> among the columns.
    /// </summary>
    static float[] Distribute(ColumnSizes columns, float available)
    {
        var count = columns.Min.Length;
        var widths = new float[count];
        var free = new List<int>();
        var held = new List<int>();
        var remaining = available;

        for (var index = 0; index < count; index++)
        {
            var pinned = columns.Percent[index] is {} percent
                ? percent * available + columns.PercentSurround[index]
                : columns.Fixed[index];

            if (pinned is {} width)
            {
                widths[index] = Math.Max(width, columns.Min[index]);
                remaining -= widths[index];
                held.Add(index);
                continue;
            }

            free.Add(index);
        }

        // Every column pinned, and the pinned widths do not add up to the table. The surplus or the
        // shortfall is shared in PROPORTION to the widths themselves, which is measured rather than
        // reasoned: three columns wanting 220, 60 and 60 in a 480px table come out 305.4, 83.3 and
        // 83.3 — each grown by its own share of the 140 left over — and three wanting 220, 220 and
        // 60 in the same table come out 207.5, 207.5 and 57.0, each shrunk by its share of the 20 too
        // many.
        //
        // Unreachable until <col> arrived: a table whose columns are all pinned needs every one of
        // them declared, and a cell declaring a width in every column of every row is rare enough
        // that no scenario had it. `table/columns` has three.
        if (free.Count == 0)
        {
            Reconcile(columns, widths, remaining);
            return widths;
        }

        var minTotal = free.Sum(_ => columns.Min[_]);
        var maxTotal = free.Sum(_ => columns.Max[_]);

        // A declared width is a PREFERENCE rather than a floor, so a table with no room for it
        // takes the shortfall out of the pinned columns before it lets anything overflow — in
        // proportion to what each can give up, which is the same rule `Reconcile` follows when
        // every column is pinned. Measured: a cell asking for 700px in a table declaring 300px
        // comes out at 232, with the column beside it at its own min-content and the table exactly
        // as wide as it asked to be.
        if (remaining < minTotal &&
            held.Count > 0)
        {
            var shortfall = minTotal - remaining;
            var room = held.Sum(_ => widths[_] - columns.Min[_]);

            foreach (var index in held)
            {
                var given = room > 0 ? shortfall * (widths[index] - columns.Min[index]) / room : 0;
                widths[index] = Math.Max(columns.Min[index], widths[index] - given);
            }

            remaining = available - held.Sum(_ => widths[_]);
        }

        if (remaining <= minTotal)
        {
            // Nothing to share, and the table is already as narrow as it can be. The columns take
            // their minimums and the table overflows, which is what a browser does rather than
            // shrinking text below what fits.
            foreach (var index in free)
            {
                widths[index] = columns.Min[index];
            }

            return widths;
        }

        if (remaining >= maxTotal)
        {
            // Wider than the content wants: every column gets a share proportional to what it
            // wanted. Handing each its maximum and dumping the surplus on the last column would
            // also fill the row, and looks nothing like a browser.
            //
            // Never below the column's own maximum, which the arithmetic already guarantees and
            // the arithmetic in floating point does not. A shrink-to-fit table lands on exactly
            // this branch with nothing to spare, and the multiply-then-divide round trip loses a
            // hundredth of a pixel — enough for the last word in the widest cell to stop fitting,
            // which wraps it and makes the table a whole line taller.
            foreach (var index in free)
            {
                widths[index] = maxTotal > 0
                    ? Math.Max(columns.Max[index], remaining * columns.Max[index] / maxTotal)
                    : remaining / free.Count;
            }

            return widths;
        }

        var slack = remaining - minTotal;
        var growth = maxTotal - minTotal;

        foreach (var index in free)
        {
            var room = columns.Max[index] - columns.Min[index];
            widths[index] = columns.Min[index] + (growth > 0 ? slack * room / growth : 0);
        }

        return widths;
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
    /// border box. A pre-order walk, so a cell whose first line is inside a nested block still
    /// finds it — which is what CSS 2.1 §17.5.4 means by the cell's first in-flow line box.
    /// </para>
    /// <para>
    /// With no line at all it is the bottom of what is in the cell. The padding and border under
    /// that are below the baseline, and so is the rest of a height the cell declared.
    /// </para>
    /// </remarks>
    static float FirstBaseline(LayoutBox box, float containingWidth)
    {
        foreach (var descendant in box.Descendants())
        {
            if (descendant.Lines.Count > 0)
            {
                var line = descendant.Lines[0];
                return line.Bounds.Y + line.Baseline;
            }
        }

        return box.Style.BorderTop + box.Style.PaddingTop.Resolve(containingWidth) + box.FlowHeight;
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
    /// Cells spanning one row settle it; a cell spanning several can only widen the rows it covers
    /// if they cannot already hold it, and the shortfall is then shared equally between them.
    /// Equally rather than proportionally, which is the opposite of the column rule and is what
    /// Chrome does — measured, not assumed.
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

        for (var index = 0; index < grid.Cells.Count; index++)
        {
            var cell = grid.Cells[index];
            if (cell.RowSpan == 1)
            {
                continue;
            }

            var available = SpannedHeight(grid, cell, spacingY);
            var wanted = natural[index].Used + Offset(grid, cell, natural[index]);

            if (wanted <= available)
            {
                continue;
            }

            var extra = (wanted - available) / cell.RowSpan;

            for (var row = cell.Row; row < cell.Row + cell.RowSpan; row++)
            {
                grid.Rows[row].Height += extra;
            }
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
    static List<float> Split(float amount, List<float> weights)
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
    static void PlaceColumns(TableGrid grid, float[] widths, float[] columnX, float contentX, float contentY)
    {
        if (grid.Table.ColumnBoxes.Count == 0 || grid.Rows.Count == 0)
        {
            return;
        }

        var top = contentY + grid.Rows[0].Y;
        var height = grid.Rows[^1].Y + grid.Rows[^1].Height - grid.Rows[0].Y;

        foreach (var column in grid.Table.ColumnBoxes)
        {
            if (column.First >= widths.Length || column.Span <= 0)
            {
                // More definitions than the grid has columns. A browser reports nothing for the
                // extras, and a zero rectangle would be reported as a difference.
                column.Bounds = new(0, 0, 0, 0);
                continue;
            }

            var last = Math.Min(column.First + column.Span, widths.Length) - 1;
            var left = columnX[column.First];

            column.Bounds = new(contentX + left, top, columnX[last] + widths[last] - left, height);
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
                VerticalAlignKind.Baseline => Offset(grid, cell, natural[index]),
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
