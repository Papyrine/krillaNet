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

    /// <summary>Whether its group declared a height in pixels.</summary>
    public bool IsFixed => Group is {Style.Height.Kind: LengthKind.Absolute};

    /// <summary>
    /// The part of the table its group asked for, or zero. Only a table with a height of its own has
    /// anything for that to be a part of.
    /// </summary>
    public float Percentage
    {
        get
        {
            if (Group is {Style.Height: {Kind: LengthKind.Percent} height})
            {
                return height.Value / 100;
            }

            return 0;
        }
    }
}
