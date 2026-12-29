/// <summary>One row group in a table being laid out, or the rows with no group round them.</summary>
sealed class TableSection
{
    /// <summary>The group's box, or null for rows sitting directly in the table.</summary>
    public LayoutBox? Group { get; init; }

    /// <summary>The rows it holds, which may be none.</summary>
    public required List<TableRow> Rows { get; init; }

    /// <summary>Top edge, relative to the table's content box.</summary>
    public float Y { get; set; }

    /// <summary>Height, spacing between the rows included.</summary>
    public float Height { get; set; }
}
