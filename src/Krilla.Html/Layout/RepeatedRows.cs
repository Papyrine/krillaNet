/// <summary>
/// A table header or footer group that is re-drawn on every page its table continues onto.
/// </summary>
/// <param name="Group">The <c>thead</c> or <c>tfoot</c> box, laid out once where the table put it.</param>
/// <param name="Table">
/// The table it belongs to. Carried for two reasons: a COLLAPSED table's grid lines belong to the
/// table rather than to the boxes either side of them, so the group's own rules are not in its
/// subtree; and those rules put the edge of the band at the TABLE's outer edge rather than at the
/// group's.
/// </param>
/// <param name="AtFoot">
/// Whether this is the footer group. The two are mirror images — a band reserved at the bottom of
/// a page rather than at the top, and a translate that puts the group where the page's content
/// ended rather than where it began — which is why one record carries both.
/// </param>
/// <param name="Beside">
/// For a table in a positioned box, how far down the document anything OUTSIDE that box reaches.
/// Negative infinity for a table in flow. A band is made by moving the whole slice, which is right while the
/// table is what the page holds and wrong for text the table merely lies beside: a browser leaves
/// that where it was. So such a group repeats only where there is nothing beside it to move.
/// </param>
readonly record struct RepeatedRows(LayoutBox Group, LayoutBox Table, bool AtFoot, float Beside)
{
    /// <summary>
    /// The strip re-drawn on a continuation page: the group, and the gap or the rule beyond it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Under the COLLAPSING model a header's band starts at the table's edge and not at the
    /// group's, which is a difference of half a rule. Measured: Chromium lands the first continued
    /// row 61.5px down a page whose header is 61px tall, and the half pixel is the top rule the
    /// table draws above it. Reserving the group's own height instead puts every horizontal rule
    /// on the page one device pixel high. A footer's band reaches to the table's bottom edge for
    /// the same reason.
    /// </para>
    /// <para>
    /// Under the SEPARATED model there is no shared rule, and what lies above the header is the
    /// table's own border, padding and first gap. None of those is there again overleaf: Chromium
    /// puts the header flush with the top of the page and one <c>border-spacing</c> under it.
    /// </para>
    /// <para>
    /// A CAPTION is not repeated, so the band stops short of one. Without that a captioned table
    /// would carry the caption's height as blank space on every page it continues onto.
    /// </para>
    /// </remarks>
    public Rect Band
    {
        get
        {
            if (!AtFoot &&
                Table.Style.BorderCollapse == BorderCollapseKind.Separate)
            {
                return new(
                    Table.BorderBox.X,
                    Group.BorderBox.Y,
                    Table.BorderBox.Width,
                    Group.BorderBox.Height + Table.Style.BorderSpacingY);
            }

            var top = AtFoot ? Group.BorderBox.Y : Table.BorderBox.Y;
            var bottom = AtFoot ? Table.BorderBox.Bottom : Group.BorderBox.Bottom;

            foreach (var child in Table.Children)
            {
                if (child.Style.Display != DisplayKind.TableCaption)
                {
                    continue;
                }

                if (AtFoot)
                {
                    if (child.BorderBox.Y >= Group.BorderBox.Bottom)
                    {
                        bottom = Math.Min(bottom, child.BorderBox.Y);
                    }
                }
                else if (child.BorderBox.Bottom <= Group.BorderBox.Y)
                {
                    top = Math.Max(top, child.BorderBox.Bottom);
                }
            }

            return new(
                Table.BorderBox.X,
                top,
                Table.BorderBox.Width,
                Math.Max(0, bottom - top));
        }
    }

    /// <summary>Where the table begins. Before it there is nothing yet to label or total.</summary>
    public float TableTop => Table.BorderBox.Y;

    /// <summary>
    /// Where the table ends. Past it there is nothing left to label, so the group stops
    /// repeating — a page holding the paragraph AFTER a table should not carry that table's
    /// column headings.
    /// </summary>
    public float TableBottom => Table.BorderBox.Bottom;
}
