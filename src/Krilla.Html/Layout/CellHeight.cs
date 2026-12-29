/// <summary>
/// How tall a table cell came out at one width, with every percentage height in it <c>auto</c>.
/// </summary>
/// <param name="Used">The cell's border-box height, which is what a row has to hold.</param>
/// <param name="Content">
/// How much of it the content actually occupies, which is what is centred. A cell with
/// <c>height: 100px</c> holding one line is a hundred pixels tall and its content is eighteen, so
/// centring the first leaves the text against the top edge.
/// </param>
/// <param name="Baseline">
/// How far its baseline sits below its border-box top.
/// </param>
readonly record struct CellHeight(float Used, float Content, float Baseline)
{
    /// <summary>
    /// What a baseline-aligned cell needs below the row's baseline. Above it is
    /// <see cref="Baseline"/>, and the two sum to <see cref="Used"/>.
    /// </summary>
    public float Below => Used - Baseline;
}
