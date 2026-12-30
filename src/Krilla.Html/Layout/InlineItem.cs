/// <summary>A run of text waiting to be flowed into lines.</summary>
/// <param name="Text">The text, after white-space processing.</param>
/// <param name="Style">The style it is measured and painted with.</param>
/// <param name="Selector">
/// The selector path of the inline element this run came from, or null when it came straight from
/// a block's own text.
/// </param>
/// <param name="ForcedBreak">
/// Whether this item is a <c>&lt;br&gt;</c> rather than text. Carried as a flag rather than as a
/// newline character because white-space processing would collapse a newline into a space under
/// the default <c>white-space: normal</c>, which is exactly what a forced break must survive.
/// </param>
/// <param name="SoftBreak">
/// Set on a <c>&lt;wbr&gt;</c>: a break OPPORTUNITY rather than a break. It carries no text and
/// generates no box (a browser returns an empty rectangle for one), so the only trace it leaves
/// is that the line may break at the point it sits at.
/// </param>
/// <param name="Image">
/// An image, when this item is an inline-level replaced element rather than text. It occupies a
/// box on the line instead of a run of glyphs, which is what CSS calls an atomic inline.
/// </param>
/// <param name="Link">
/// The <c>href</c> of the enclosing <c>&lt;a&gt;</c>, or null. Carried on the item rather than
/// looked up later because an anchor's text is flattened into the line's runs, so by painting time
/// there is nothing left to ask which element it came from.
/// </param>
/// <param name="Box">
/// A whole box tree, when this item is an <c>inline-block</c>. The other atomic inline: it takes a
/// box on the line the way an image does, and differs in having contents of its own that were laid
/// out in their own formatting context before the line was filled.
/// </param>
/// <param name="Backdrops">
/// The styles of the inline ANCESTORS that paint a background over this item, outermost first.
/// Null when there are none, which is nearly always.
/// </param>
/// <param name="Generated">
/// Set on content produced by a <c>::before</c> or <c>::after</c>. It has a style of its own and no
/// element, so this is what tells the painter to draw its background — a selector cannot, there
/// being no element to name.
/// </param>
/// <param name="Marker">
/// Set on the image standing in for a list marker. Either way it contributes its height, which is
/// measured: a 32px image marker grows a 24px item to 39px, exactly as an atomic inline of that
/// height would. The two placements differ in the advance they take.
/// </param>
/// <param name="ListMarker">
/// The marker of a list item under <c>list-style-position: inside</c>, which is the first thing on
/// the item's first line and takes room on it.
/// </param>
/// <param name="Anchor">
/// An absolutely positioned box written among the content, which takes no room and makes no line. The
/// line it is on is where it goes when it has no offsets.
/// </param>
/// <param name="Floated">
/// A float written among the content, which is placed beside the line it is on, or under it.
/// </param>
/// <param name="IsOpening">
/// Set where an inline element with no edge of its own begins with something that takes no room. A line
/// that breaks in front of the element takes that down with it.
/// </param>
/// <param name="IsHollow">
/// Set with <paramref name="IsEmpty"/> where nothing out of flow is in the element either.
/// </param>
/// <param name="Edge">
/// Set when this item is not content at all but the opening or closing edge of an inline element
/// carrying padding or a border. Emitted only for an element that has one, so a document full of
/// plain <c>&lt;span&gt;</c>s produces none.
/// </param>
/// <param name="IsEmpty">
/// Set for an inline element with nothing in it. It takes no room and makes no line, and is carried
/// because a browser says where it is.
/// </param>
/// <param name="Apart">
/// The innermost inline element round this that is painted apart, or null. It is this one for an image
/// that is.
/// </param>
/// <param name="Order">
/// Where this item comes in the document, on the count <see cref="LayoutBox.Order"/> is on. Taken for
/// text and pictures, which are what a structure tree holds, and zero for everything else.
/// </param>
sealed record InlineItem(
    string Text,
    ComputedStyle Style,
    string? Selector,
    bool ForcedBreak = false,
    bool SoftBreak = false,
    ImageData? Image = null,
    AnchorLink? Link = null,
    LayoutBox? Box = null,
    LayoutBox? Anchor = null,
    LayoutBox? Floated = null,
    bool IsOpening = false,
    bool IsHollow = false,
    InlineAncestors? Backdrops = null,
    InlineEdgeKind Edge = InlineEdgeKind.None,
    MarkerPlacement Marker = MarkerPlacement.None,
    ListMarker? ListMarker = null,
    bool Generated = false,
    bool IsEmpty = false,
    LayoutBox? Apart = null,
    int Order = 0)
{
    /// <summary>
    /// Whether this takes no room on a line and does not make one, whatever its style.
    /// </summary>
    public bool TakesNoRoom =>
        IsEmpty ||
        IsOpening ||
        Anchor is not null ||
        Floated is not null;
}