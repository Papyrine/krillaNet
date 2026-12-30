/// <summary>
/// What the columns of a table can be, and how a width is shared out among them.
/// </summary>
/// <remarks>
/// <para>
/// CSS 2.1 §17.5.2 leaves nearly all of this to the browser, so the rules are Chromium's and were
/// measured. <c>table/percent_columns</c> and <c>table/mixed_columns</c> hold them.
/// </para>
/// <para>
/// Widths are in whole sixty-fourths of a pixel, which is what Chromium measures in. What is measured
/// is rounded up, or the last word in the widest cell would not fit the column it is the width of.
/// </para>
/// </remarks>
sealed class TableColumns
{
    /// <summary>As wide as anything can be, which is what columns that leave no room for others ask for.</summary>
    const float unlimited = 1_000_000;

    readonly bool isFixed;

    /// <summary>The narrowest each column can be.</summary>
    readonly float[] least;

    /// <summary>What each column would take with no limit on it, which for a pinned one is what it declared.</summary>
    readonly float[] most;

    /// <summary>The columns with a width that is a length.</summary>
    readonly bool[] pinned;

    /// <summary>The widths that are percentages, out of a hundred.</summary>
    readonly float?[] percent;

    /// <summary>What goes on top of a percentage, which is only something in the fixed layout.</summary>
    readonly float[] surround;

    TableColumns(int count, bool isFixed) :
        this(isFixed, new float[count], new float[count], new bool[count], new float?[count], new float[count])
    {
    }

    TableColumns(bool isFixed, float[] least, float[] most, bool[] pinned, float?[] percent, float[] surround)
    {
        this.isFixed = isFixed;
        this.least = least;
        this.most = most;
        this.pinned = pinned;
        this.percent = percent;
        this.surround = surround;
    }

    /// <summary>The narrowest the columns can be together.</summary>
    /// <remarks>
    /// A declared width does not raise it. It is a preference, which a table with less room than that
    /// squeezes.
    /// </remarks>
    public float Least => least.Sum();

    /// <summary>
    /// The widest the columns want to be together.
    /// </summary>
    /// <remarks>
    /// A percentage is of the whole, so a 50px column that asks for a quarter wants 200px of table, and
    /// two that take four fifths between them leave a fifth for the rest to fit in. With all of it
    /// taken, no width is enough.
    /// </remarks>
    /// <param name="widens">Whether percentages count.</param>
    public float Most(bool widens)
    {
        var total = most.Sum();

        if (!widens)
        {
            return total;
        }

        var taken = 0f;
        var others = 0f;

        for (var index = 0; index < most.Length; index++)
        {
            if (percent[index] is not {} part)
            {
                others += most[index];
                continue;
            }

            taken += part;

            if (part > 0)
            {
                total = Math.Max(total, LayoutGrid.Down(100 / part * most[index]));
            }
        }

        if (others == 0)
        {
            return total;
        }

        if (taken >= 99.999f)
        {
            return unlimited;
        }

        return Math.Max(total, LayoutGrid.Down(100 / (100 - taken) * others));
    }

    /// <summary>Measures every column from the cells in it.</summary>
    public static TableColumns Measure(TableGrid grid, FontSet fonts, float spacing)
    {
        var isFixed = IsFixed(grid.Table);
        var columns = new TableColumns(grid.ColumnCount, isFixed);

        columns.ReadDefinitions(grid.Definitions);

        if (isFixed)
        {
            columns.ReadFirstRow(grid, spacing);
        }
        else
        {
            columns.ReadCells(grid, fonts);
            columns.ReadSpans(grid, fonts, spacing);
        }

        columns.LimitPercentages();
        return columns;
    }

    /// <summary>Whether a table has the fixed layout.</summary>
    /// <remarks>
    /// That one reads the first row and stops, so its columns do not shift as more rows arrive. It needs a
    /// declared width to divide up, and without one it is the automatic layout.
    /// </remarks>
    public static bool IsFixed(LayoutBox table) =>
        table.Style is {TableLayout: TableLayoutKind.Fixed, Width.IsAuto: false};

    /// <summary>Takes in the <c>&lt;col&gt;</c> widths, each as though it were on a cell.</summary>
    void ReadDefinitions(List<CssLength> definitions)
    {
        for (var index = 0; index < definitions.Count && index < least.Length; index++)
        {
            Declare(index, definitions[index], definitions[index].Value, 0);
        }
    }

    /// <summary>Takes in a declared width, which is nothing when it is <c>auto</c>.</summary>
    void Declare(int column, CssLength width, float borderBox, float around)
    {
        if (width.Kind == LengthKind.Absolute)
        {
            pinned[column] = true;
            most[column] = Math.Max(most[column], LayoutGrid.Up(borderBox));

            if (isFixed)
            {
                least[column] = most[column];
            }
        }
        else if (width.Kind == LengthKind.Percent &&
                 (width.Value > 0 || !isFixed))
        {
            percent[column] = Math.Max(percent[column] ?? 0, width.Value);
            surround[column] = around;
        }
    }

    /// <summary>
    /// Sizes the columns from the first row alone, for the fixed layout.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A column with no width wants nothing at all rather than its content, so what is left is shared
    /// equally. A width wins over content here: the table grows to hold what is declared.
    /// </para>
    /// <para>
    /// A percentage is the width of the cell's content, so its padding and border go on top, where in
    /// the automatic layout it is the whole column. Measured.
    /// </para>
    /// <para>
    /// A <c>&lt;col&gt;</c> with a width is not asked about again. The width of a cell across several
    /// columns is in equal parts, and the others take theirs.
    /// </para>
    /// </remarks>
    void ReadFirstRow(TableGrid grid, float spacing)
    {
        foreach (var cell in grid.Cells)
        {
            if (cell.Row != 0)
            {
                continue;
            }

            var style = cell.Box.Style;
            var around = style.SurroundX(0);
            var declared = style.ContentSize(style.Width.Value, around);

            // Its `max-width` counts and its `min-width` does not, which is measured in
            // `block/limited_widths`. The automatic layout takes both.
            if (style.MaxWidth.Kind == LengthKind.Absolute)
            {
                declared = Math.Min(declared, style.ContentSize(style.MaxWidth.Value, around));
            }

            var span = cell.ColumnSpan;
            var width = style.Width;

            if (width.Kind == LengthKind.Percent)
            {
                width = new(LengthKind.Percent, width.Value / span);
            }

            for (var column = cell.Column; column < cell.Column + span; column++)
            {
                if (!pinned[column] &&
                    percent[column] is null)
                {
                    Declare(column, width, (declared + around - spacing * (span - 1)) / span, around / span);
                }
            }
        }
    }

    /// <summary>
    /// Sizes the columns from the cells in only one of them, for the automatic layout.
    /// </summary>
    /// <remarks>
    /// <para>
    /// In a column where one cell declares a width, the content of the others only counts for how
    /// narrow it can be.
    /// </para>
    /// <para>
    /// A cell with a <c>colspan</c> is not one of them, even where the grid has left out all but one of
    /// its columns. A width on it does not pin that one.
    /// </para>
    /// </remarks>
    void ReadCells(TableGrid grid, FontSet fonts)
    {
        var wanted = new float[most.Length];

        foreach (var cell in grid.Cells)
        {
            if (cell.DeclaredSpan != 1)
            {
                continue;
            }

            var (min, max) = Sizes(cell, fonts);

            least[cell.Column] = Math.Max(least[cell.Column], min);
            Declare(cell.Column, cell.Box.Style.Width, max, 0);

            if (cell.Box.Style.Width.Kind != LengthKind.Absolute)
            {
                wanted[cell.Column] = Math.Max(wanted[cell.Column], max);
            }
        }

        for (var index = 0; index < most.Length; index++)
        {
            most[index] = Math.Max(least[index], pinned[index] ? most[index] : wanted[index]);
        }
    }

    /// <summary>
    /// Widens the columns under the cells that are in several of them.
    /// </summary>
    /// <remarks>
    /// The narrowest first, so that what they come to is known when a wider one is shared out over them.
    /// A width is shared among the columns as the table's own is among all of them.
    /// </remarks>
    void ReadSpans(TableGrid grid, FontSet fonts, float spacing)
    {
        var spans = grid.Cells
            .Where(_ => _.DeclaredSpan > 1)
            .OrderBy(_ => _.DeclaredSpan)
            .ThenBy(_ => _.Column);

        foreach (var cell in spans)
        {
            var range = cell.Column..(cell.Column + cell.ColumnSpan);
            var gaps = (cell.ColumnSpan - 1) * spacing;
            var width = cell.Box.Style.Width;
            var (min, max) = Sizes(cell, fonts);

            if (width.Kind == LengthKind.Percent)
            {
                SharePercentage(range, width.Value);
            }

            Raise(least, min, growsPinned: true);
            Raise(most, max, growsPinned: width.Kind == LengthKind.Absolute);

            void Raise(float[] sizes, float size, bool growsPinned)
            {
                var shares = Slice(range).Share(size - gaps, growsPinned);

                for (var index = 0; index < shares.Length; index++)
                {
                    var column = cell.Column + index;
                    sizes[column] = Math.Max(Math.Max(least[column], sizes[column]), shares[index]);
                }
            }
        }
    }

    /// <summary>
    /// Shares a percentage among the columns under a cell that have none, in proportion to their
    /// content.
    /// </summary>
    void SharePercentage(Range range, float value)
    {
        var (start, count) = range.GetOffsetAndLength(percent.Length);
        var without = Enumerable
            .Range(start, count)
            .Where(_ => percent[_] is null)
            .ToList();
        var left = value - percent[range].Sum(_ => _ ?? 0);

        if (left <= 0)
        {
            return;
        }

        var total = without.Sum(_ => most[_]);

        foreach (var index in without)
        {
            var part = total == 0 ? 1f / without.Count : most[index] / total;
            percent[index] = left * part;
        }
    }

    /// <summary>
    /// Keeps the percentages to a hundred between them.
    /// </summary>
    /// <remarks>
    /// In the automatic layout the first ones have theirs and the rest get what is left. In the fixed
    /// layout they are all scaled down.
    /// </remarks>
    void LimitPercentages()
    {
        var total = percent.Sum(_ => _ ?? 0);
        var left = 100f;

        for (var index = 0; index < percent.Length; index++)
        {
            if (percent[index] is not {} part)
            {
                continue;
            }

            if (!isFixed)
            {
                percent[index] = Math.Min(part, left);
                left -= percent[index]!.Value;
            }
            else if (total > 100)
            {
                percent[index] = part * 100 / total;
            }
        }
    }

    /// <summary>
    /// Shares <paramref name="available"/> among the columns.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Every column has the least it can be. Then those with a percentage get what they ask for, then
    /// those with a length, then the rest what their content does. Where there is too little for all of
    /// a kind, each gets a part of what is left in proportion to how much more it wants.
    /// </para>
    /// <para>
    /// What is left after that goes to the columns with no width of their own, or when there are none
    /// to those with a length, or when there are none of those either to those with a percentage.
    /// </para>
    /// </remarks>
    /// <param name="available">The width to share, without the gaps.</param>
    /// <param name="growsPinned">Whether what is left may go to a column with a length.</param>
    public float[] Share(float available, bool growsPinned = true)
    {
        var widths = (float[]) least.Clone();
        var left = available - Least;

        if (left <= 0)
        {
            return widths;
        }

        var all = Enumerable.Range(0, widths.Length).ToList();
        var parts = all.FindAll(_ => percent[_] is not null);
        var lengths = all.FindAll(_ => percent[_] is null && pinned[_]);
        var free = all.FindAll(_ => percent[_] is null && !pinned[_]);

        if (!Grow(parts, Part) ||
            !Grow(lengths, _ => most[_]) ||
            !Grow(free, _ => most[_]))
        {
            return widths;
        }

        if (free.Count > 0)
        {
            Add(free, left, _ => most[_]);
        }
        else if (lengths.Count > 0 && growsPinned)
        {
            Add(lengths, left, _ => most[_]);
        }
        else if (parts.Count > 0)
        {
            Add(parts, left, _ => isFixed ? widths[_] : percent[_]!.Value);
        }

        return widths;

        float Part(int column) =>
            Math.Max(least[column], LayoutGrid.Down(available * percent[column]!.Value / 100) + surround[column]);

        // Whether there was enough for all of them.
        bool Grow(List<int> columns, Func<int, float> wanted)
        {
            var needed = columns.Sum(_ => wanted(_) - widths[_]);

            if (needed < left)
            {
                foreach (var column in columns)
                {
                    widths[column] = wanted(column);
                }

                left -= needed;
                return true;
            }

            Add(columns, left, _ => wanted(_) - least[_]);
            return false;
        }

        void Add(List<int> columns, float amount, Func<int, float> weight)
        {
            var shares = TableLayout.Split(amount, columns.Select(weight).ToList());

            for (var index = 0; index < columns.Count; index++)
            {
                widths[columns[index]] += shares[index];
            }
        }
    }

    TableColumns Slice(Range range) =>
        new(isFixed, least[range], most[range], pinned[range], percent[range], surround[range]);

    /// <summary>The narrowest and the widest a cell's border box can be.</summary>
    /// <remarks>
    /// A declared width is both to anything else that asks, and here it is only the second. A cell
    /// asking for 700px in a table of 300px comes out at 232.
    /// </remarks>
    static (float Min, float Max) Sizes(TableCell cell, FontSet fonts)
    {
        var (min, max) = IntrinsicWidths.Measure(cell.Box, fonts);

        if (cell.Box.Style.Width.Kind == LengthKind.Absolute)
        {
            min = IntrinsicWidths.ContentMinimum(cell.Box, fonts);
        }

        return (LayoutGrid.Up(min), Math.Max(LayoutGrid.Up(min), LayoutGrid.Up(max)));
    }
}
