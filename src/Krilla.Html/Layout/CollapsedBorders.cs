/// <summary>
/// The collapsing border model: one line per grid edge, shared by the boxes either side of it.
/// </summary>
/// <remarks>
/// <para>
/// Under <c>border-collapse: collapse</c> a table has no border-spacing and adjacent cells do not
/// each draw an edge. Every boundary in the grid carries ONE line, whose width and colour are won
/// by one of the boxes touching it, and that line is centred on the boundary — so each box's used
/// border on an edge is HALF the line there, and the table's own box reaches half a line beyond
/// its outermost cells.
/// </para>
/// <para>
/// That halving is the whole trick, and it is why this runs before anything measures a cell. The
/// column algorithm sizes columns from cell border-box widths, so the halved widths have to be in
/// the cells' styles by the time it looks — resolving them afterwards would size the table with
/// one set of borders and paint it with another. It runs ONCE, as the box tree is built, because
/// a halved border halved again is a quarter of the line.
/// </para>
/// <para>
/// Painting is the other half. Two cells each drawing their own half would seam down the middle of
/// every line at any odd width — 3px gives two 1.5px halves meeting on a half pixel, which
/// antialiases into a visible join. So the boxes paint no borders at all in this mode and the lines
/// are drawn once, from <see cref="LayoutBox.CollapsedLines"/>.
/// </para>
/// <para>
/// Every number here was measured out of Chrome: 2px uniform on 80px cells with 6px padding gives
/// 94px cells inside a 190px table; a 6px cell against a 2px neighbour gives 98px against 96px; a
/// 4px table border against 2px cells puts the cells 2px inside the table box; and 3px gives cells
/// at x=1.5. <c>table/collapse</c> keeps all four.
/// </para>
/// </remarks>
sealed class CollapsedBorders
{
    /// <summary>
    /// Which box an edge's border came from, highest priority first when widths and styles tie.
    /// </summary>
    /// <remarks>
    /// CSS 2.1 §17.6.2's origin order, minus the two this engine cannot reach: a column and a
    /// column group generate no box here, so they can carry no border to contribute.
    /// </remarks>
    enum Origin
    {
        Table,
        Group,
        Row,
        Cell
    }

    readonly record struct Edge(
        float Width,
        Color? Color,
        BorderStyleKind Style,
        Origin Origin,
        float Alpha = 1,
        int Order = 0)
    {
        public static readonly Edge None = new(0, null, BorderStyleKind.Solid, Origin.Table);

        /// <summary>
        /// Whether this one gives way to another where they cross.
        /// </summary>
        /// <remarks>
        /// To a wider one, then to a stronger style, then to the border of an earlier box, a cell before
        /// a row before a group before the table. Two of one box do not give way to each other.
        /// </remarks>
        public bool GivesWayTo(Edge other)
        {
            if (Width != other.Width)
            {
                return Width < other.Width;
            }

            var mine = Rank(Style);
            var theirs = Rank(other.Style);

            if (mine != theirs)
            {
                return mine < theirs;
            }

            if (Origin != other.Origin)
            {
                return Origin < other.Origin;
            }

            return Order > other.Order;
        }

        /// <summary>
        /// The winner of a conflict between two candidates for one edge.
        /// </summary>
        /// <remarks>
        /// Widest first, then style, then origin — the specification's order. After that the box
        /// written first has it, which is not always the one to the left: beside a cell that spans
        /// rows it is that cell.
        /// </remarks>
        public Edge Against(Edge other)
        {
            // `hidden` wins outright, ahead of width — CSS's own rule and the whole point of the
            // value: it is how a table suppresses one internal rule without touching the cells
            // around it. Checked first because a hidden border carries no width to compare, so
            // every test below would hand the edge to its neighbour.
            if (Style == BorderStyleKind.Hidden || other.Style == BorderStyleKind.Hidden)
            {
                if (Style == BorderStyleKind.Hidden)
                {
                    return this;
                }

                return other;
            }

            if (Width != other.Width)
            {
                if (Width > other.Width)
                {
                    return this;
                }

                return other;
            }

            var mine = Rank(Style);
            var theirs = Rank(other.Style);

            if (mine != theirs)
            {
                if (mine > theirs)
                {
                    return this;
                }

                return other;
            }

            if (Origin != other.Origin)
            {
                if (Origin > other.Origin)
                {
                    return this;
                }

                return other;
            }

            if (Order <= other.Order)
            {
                return this;
            }

            return other;
        }

        /// <summary>
        /// Style precedence, higher winning: CSS 2.1 §17.6.2's order, in full.
        /// </summary>
        /// <remarks>
        /// The four bevelled styles used to be absent from this list because
        /// <see cref="StyleResolver"/> never produced them, so all four fell into the same bucket
        /// as <c>dotted</c> — which is two ranks too high for three of them and one too low for
        /// <c>ridge</c>. Nothing failed, because the tie is only observable where two edges of
        /// equal width meet with different bevelled styles.
        /// </remarks>
        static int Rank(BorderStyleKind style) =>
            style switch
            {
                BorderStyleKind.Double => 8,
                BorderStyleKind.Solid => 7,
                BorderStyleKind.Dashed => 6,
                BorderStyleKind.Dotted => 5,
                BorderStyleKind.Ridge => 4,
                BorderStyleKind.Outset => 3,
                BorderStyleKind.Groove => 2,
                _ => 1
            };

    }

    readonly Edge[,] vertical;
    readonly Edge[,] horizontal;
    readonly int rows;
    readonly int columns;

    CollapsedBorders(Edge[,] vertical, Edge[,] horizontal, int rows, int columns)
    {
        this.vertical = vertical;
        this.horizontal = horizontal;
        this.rows = rows;
        this.columns = columns;
    }

    /// <summary>
    /// Resolves every grid line and rewrites the boxes' borders to their halves.
    /// </summary>
    /// <remarks>
    /// The rewrite is what makes the rest of table layout work unchanged: a cell whose style says
    /// it has a 1px left border behaves exactly like any other cell with a 1px left border, so the
    /// column algorithm, the row heights and the cell placement need to know nothing about this
    /// model. Colours are cleared at the same time, so the boxes paint no borders and the lines are
    /// drawn once instead.
    /// </remarks>
    public static CollapsedBorders? Resolve(LayoutBox table)
    {
        // On the display as well as the property, which inherits: every cell of a collapsed table
        // carries it, and so does everything inside one.
        if (table.Style is not {Display: DisplayKind.Table, BorderCollapse: BorderCollapseKind.Collapse})
        {
            return null;
        }

        var grid = TableGrid.Build(table);

        if (grid.Rows.Count == 0 ||
            grid.ColumnCount == 0)
        {
            return null;
        }

        var rows = grid.Rows.Count;
        var columns = grid.ColumnCount;

        var occupancy = Occupancy(grid, rows, columns);
        var vertical = new Edge[columns + 1, rows];
        var horizontal = new Edge[rows + 1, columns];

        for (var row = 0; row < rows; row++)
        {
            for (var line = 0; line <= columns; line++)
            {
                vertical[line, row] = Vertical(grid, occupancy, table, row, line, columns);
            }
        }

        for (var line = 0; line <= rows; line++)
        {
            for (var column = 0; column < columns; column++)
            {
                horizontal[line, column] = Horizontal(grid, occupancy, table, line, column, rows);
            }
        }

        var borders = new CollapsedBorders(vertical, horizontal, rows, columns);
        borders.Apply(grid, table);
        return borders;
    }

    /// <summary>Which cell owns each slot, so an edge can find the boxes either side of it.</summary>
    static TableCell?[,] Occupancy(TableGrid grid, int rows, int columns)
    {
        var occupancy = new TableCell?[rows, columns];

        foreach (var cell in grid.Cells)
        {
            for (var row = cell.Row; row < Math.Min(rows, cell.Row + cell.RowSpan); row++)
            {
                for (var column = cell.Column; column < Math.Min(columns, cell.Column + cell.ColumnSpan); column++)
                {
                    occupancy[row, column] = cell;
                }
            }
        }

        return occupancy;
    }

    static Edge Vertical(
        TableGrid grid,
        TableCell?[,] occupancy,
        LayoutBox table,
        int row,
        int line,
        int columns)
    {
        var winner = Edge.None;

        // There is none inside a cell that spans columns.
        if (line > 0 &&
            line < columns &&
            occupancy[row, line] is {} across &&
            ReferenceEquals(across, occupancy[row, line - 1]))
        {
            return winner;
        }

        if (line > 0 &&
            occupancy[row, line - 1] is {} left)
        {
            winner = winner.Against(Of(left.Box, Side.Right, Origin.Cell));
        }

        if (line < columns &&
            occupancy[row, line] is {} right)
        {
            winner = winner.Against(Of(right.Box, Side.Left, Origin.Cell));
        }

        // A row's own side borders reach only the outer edges of the grid, and a group's likewise.
        if (line == 0 || line == columns)
        {
            var side = line == 0 ? Side.Left : Side.Right;

            winner = winner.Against(Of(grid.Rows[row].Box, side, Origin.Row));

            if (grid.Rows[row].Group is {} group)
            {
                winner = winner.Against(Of(group, side, Origin.Group));
            }

            winner = winner.Against(Of(table, side, Origin.Table));
        }

        return winner;
    }

    static Edge Horizontal(
        TableGrid grid,
        TableCell?[,] occupancy,
        LayoutBox table,
        int line,
        int column,
        int rows)
    {
        var winner = Edge.None;

        // There is none inside a cell that spans rows.
        if (line > 0 &&
            line < rows &&
            occupancy[line, column] is {} across &&
            ReferenceEquals(across, occupancy[line - 1, column]))
        {
            return winner;
        }

        if (line > 0 &&
            occupancy[line - 1, column] is {} above)
        {
            winner = winner.Against(Of(above.Box, Side.Bottom, Origin.Cell));
        }

        if (line < rows &&
            occupancy[line, column] is {} below)
        {
            winner = winner.Against(Of(below.Box, Side.Top, Origin.Cell));
        }

        // The row above contributes its bottom edge and the row below its top, whether or not the
        // line is at the table's own boundary — a row border shows between rows too.
        if (line > 0)
        {
            winner = winner.Against(Of(grid.Rows[line - 1].Box, Side.Bottom, Origin.Row));
        }

        if (line < rows)
        {
            winner = winner.Against(Of(grid.Rows[line].Box, Side.Top, Origin.Row));
        }

        // A group has a border where it ends, against the table's edge or another group. A group with
        // no rows is not between the two beside it, and its border is on neither of them.
        var upper = line > 0 ? grid.Rows[line - 1].Group : null;
        var lower = line < rows ? grid.Rows[line].Group : null;

        if (!ReferenceEquals(upper, lower))
        {
            if (upper is not null)
            {
                winner = winner.Against(Of(upper, Side.Bottom, Origin.Group));
            }

            if (lower is not null)
            {
                winner = winner.Against(Of(lower, Side.Top, Origin.Group));
            }
        }

        if (line == 0 || line == rows)
        {
            winner = winner.Against(Of(table, line == 0 ? Side.Top : Side.Bottom, Origin.Table));
        }

        return winner;
    }

    enum Side
    {
        Top,
        Right,
        Bottom,
        Left
    }

    static Edge Of(LayoutBox box, Side side, Origin origin)
    {
        var style = box.Style;

        return side switch
        {
            Side.Top => new(style.BorderTop, style.BorderTopColor, style.BorderTopStyle, origin, style.BorderTopAlpha, box.Order),
            Side.Right => new(style.BorderRight, style.BorderRightColor, style.BorderRightStyle, origin, style.BorderRightAlpha, box.Order),
            Side.Bottom => new(style.BorderBottom, style.BorderBottomColor, style.BorderBottomStyle, origin, style.BorderBottomAlpha, box.Order),
            _ => new(style.BorderLeft, style.BorderLeftColor, style.BorderLeftStyle, origin, style.BorderLeftAlpha, box.Order)
        };
    }

    /// <summary>
    /// Rewrites every box's borders to half the lines around it, and clears their colours.
    /// </summary>
    /// <remarks>
    /// A cell spanning several rows or columns takes the WIDEST line along each of its edges. The
    /// specification resolves each segment separately, which a single border box cannot express;
    /// the widest is what keeps the cell's content clear of every line it touches.
    /// </remarks>
    void Apply(TableGrid grid, LayoutBox table)
    {
        foreach (var cell in grid.Cells)
        {
            var lastRow = Math.Min(rows, cell.Row + cell.RowSpan) - 1;
            var lastColumn = Math.Min(columns, cell.Column + cell.ColumnSpan) - 1;

            var left = 0f;
            var right = 0f;

            for (var row = cell.Row; row <= lastRow; row++)
            {
                left = MathF.Max(left, vertical[cell.Column, row].Width);
                right = MathF.Max(right, vertical[lastColumn + 1, row].Width);
            }

            var top = 0f;
            var bottom = 0f;

            for (var column = cell.Column; column <= lastColumn; column++)
            {
                top = MathF.Max(top, horizontal[cell.Row, column].Width);
                bottom = MathF.Max(bottom, horizontal[lastRow + 1, column].Width);
            }

            Rewrite(cell.Box, top, right, bottom, left);

            var within = grid.Rows[cell.Row];

            cell.Box.ClearsRules =
                Apart(cell.Box) ||
                Apart(within.Box) ||
                Apart(within.Group);
        }

        // A row and a group keep their space but paint nothing: their borders have already been
        // folded into the lines above.
        foreach (var row in grid.Rows)
        {
            Rewrite(row.Box, 0, 0, 0, 0);

            row.Box.ClearsRules = Apart(row.Box) || Apart(row.Group);
        }

        foreach (var section in grid.Sections)
        {
            if (section.Group is {} group)
            {
                Rewrite(group, 0, 0, 0, 0);

                group.ClearsRules = Apart(group);
            }
        }

        Rewrite(
            table,
            Widest(horizontal, 0, columns),
            Widest(vertical, columns, rows),
            Widest(horizontal, rows, columns),
            Widest(vertical, 0, rows));

        static bool Apart(LayoutBox? box) =>
            box?.Style.PaintsApart == true;
    }

    /// <summary>
    /// Gives one box its halved borders, and repoints the text that was sharing its style.
    /// </summary>
    /// <remarks>
    /// The repointing is not housekeeping. A text node takes its parent's style INSTANCE, and line
    /// layout uses that shared reference to tell the block's own text from an inline box of its
    /// own — which is what keeps a cell's <c>vertical-align: middle</c>, inherited so the cell can
    /// read it, from shifting the cell's text half an x-height. Replacing the style without
    /// replacing the text's copy breaks that reference and every collapsed cell comes out 0.77px
    /// too tall, which is exactly how this was found.
    /// </remarks>
    static void Rewrite(LayoutBox box, float top, float right, float bottom, float left)
    {
        var previous = box.Style;
        var halved = Halved(previous, top, right, bottom, left);

        box.Style = halved;

        for (var index = 0; index < box.Inlines.Count; index++)
        {
            if (ReferenceEquals(box.Inlines[index].Style, previous))
            {
                box.Inlines[index] = box.Inlines[index] with {Style = halved};
            }
        }
    }

    static float Widest(Edge[,] lines, int index, int count)
    {
        var widest = 0f;

        for (var along = 0; along < count; along++)
        {
            widest = MathF.Max(widest, lines[index, along].Width);
        }

        return widest;
    }

    static ComputedStyle Halved(ComputedStyle style, float top, float right, float bottom, float left) =>
        style with
        {
            BorderTop = top / 2,
            BorderRight = right / 2,
            BorderBottom = bottom / 2,
            BorderLeft = left / 2,
            BorderTopColor = null,
            BorderRightColor = null,
            BorderBottomColor = null,
            BorderLeftColor = null
        };

    /// <summary>
    /// The lines to paint, once the cells have been placed.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Each line is centred on the boundary between two rows or two columns, which after the halving
    /// above is where the border boxes of the cells either side meet. A cell that spans has a line for
    /// each row or column it covers.
    /// </para>
    /// <para>
    /// Where lines cross, the one no other beats has the whole crossing and the rest stop at the edge of
    /// it, which <see cref="Edge.GivesWayTo"/> decides. Dashes are fitted to what each line is left with,
    /// so it shows. Two borders of ONE box both go through, and the later in the list is on top.
    /// </para>
    /// <para>
    /// A row group with <c>position: relative</c> takes its lines along, which a moved row or cell
    /// does not. The line between two groups goes with the one ABOVE it, so where they part the
    /// lower group's uprights are left without it.
    /// </para>
    /// </remarks>
    /// <param name="grid">The table, with the height of every row settled.</param>
    /// <param name="edges">Where each column starts, and where the last one ends.</param>
    /// <param name="top">Where the first row starts.</param>
    public List<CollapsedLine> Lines(TableGrid grid, float[] edges, float top)
    {
        var lines = new List<CollapsedLine>();

        for (var row = 0; row <= rows; row++)
        {
            for (var column = 0; column <= columns; column++)
            {
                AddUpright(row, column);
                AddLevel(row, column);
            }
        }

        return lines;

        void AddUpright(int row, int line)
        {
            if (row == rows ||
                vertical[line, row] is not {Width: > 0, Color: {} color} edge)
            {
                return;
            }

            var from = At(row) + Within(edge, row, line, isUpright: true);
            var to = At(row + 1) - Within(edge, row + 1, line, isUpright: true);

            var (dx, dy) = Moved(row);

            lines.Add(
                new(
                    new(edges[line] - edge.Width / 2 + dx, from + dy, edge.Width, to - from),
                    IsUpright: true,
                    color,
                    edge.Style,
                    edge.Alpha));
        }

        void AddLevel(int line, int column)
        {
            if (column == columns ||
                horizontal[line, column] is not {Width: > 0, Color: {} color} edge)
            {
                return;
            }

            var from = edges[column] + Within(edge, line, column, isUpright: false);
            var to = edges[column + 1] - Within(edge, line, column + 1, isUpright: false);

            var (dx, dy) = Moved(line - 1);

            lines.Add(
                new(
                    new(from + dx, At(line) - edge.Width / 2 + dy, to - from, edge.Width),
                    IsUpright: false,
                    color,
                    edge.Style,
                    edge.Alpha));
        }

        // Where a row starts, or where the last one ends.
        float At(int row)
        {
            if (row < rows)
            {
                return top + grid.Rows[row].Y;
            }

            return top + grid.Rows[rows - 1].Y + grid.Rows[rows - 1].Height;
        }

        // How far a row's group has been moved. Above the first row is the first row's own group.
        (float X, float Y) Moved(int row) =>
            grid.Rows[Math.Max(0, row)].Group?.RelativeOffset ?? default;
    }

    /// <summary>
    /// How far inside the middle of a crossing a line ends, which is below zero for one that goes
    /// through it.
    /// </summary>
    float Within(Edge edge, int row, int column, bool isUpright)
    {
        var above = row > 0 ? vertical[column, row - 1] : Edge.None;
        var below = row < rows ? vertical[column, row] : Edge.None;
        var before = column > 0 ? horizontal[row, column - 1] : Edge.None;
        var after = column < columns ? horizontal[row, column] : Edge.None;

        // As wide as what crosses it, which two groups can have on one side of an edge alone.
        var half = isUpright
            ? Math.Max(before.Width, after.Width) / 2
            : Math.Max(above.Width, below.Width) / 2;

        if (edge.GivesWayTo(above) ||
            edge.GivesWayTo(below) ||
            edge.GivesWayTo(before) ||
            edge.GivesWayTo(after))
        {
            return half;
        }

        return -half;
    }
}
