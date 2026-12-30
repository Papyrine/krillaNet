/// <summary>
/// A node in the layout tree: one box, its style, and where layout put it.
/// </summary>
/// <remarks>
/// <para>
/// The tree is built from the DOM but is not the DOM — an element with <c>display: none</c>
/// generates no box, and a block containing both text and blocks generates anonymous boxes the
/// document never mentioned. That divergence is why layout gets its own tree rather than
/// annotating elements.
/// </para>
/// <para>
/// <see cref="BorderBox"/> is the geometry of record, deliberately: it is what a background paints
/// into, what a border strokes around, and — the reason it wins over the content box — what the
/// browser's <c>getBoundingClientRect()</c> returns, so the corpus comparison is comparing like
/// with like.
/// </para>
/// </remarks>
sealed class LayoutBox
{
    /// <summary>The resolved style for this box.</summary>
    /// <remarks>
    /// Settable, and only one caller uses that: <see cref="CollapsedBorders"/> rewrites a table's
    /// boxes to the halved borders the collapsing model gives them, before anything measures one.
    /// Everything else treats it as fixed from construction.
    /// </remarks>
    public required ComputedStyle Style { get; set; }

    /// <summary>
    /// The element this box came from, or null for an anonymous box.
    /// </summary>
    public IElement? Element { get; init; }

    /// <summary>
    /// A selector path identifying <see cref="Element"/>, or null for an anonymous box.
    /// </summary>
    /// <remarks>
    /// The join between our geometry and the browser's. Both sides derive it from the same
    /// document by the same rule (<see cref="SelectorPath"/>), so a box here and a rect from
    /// <c>getBoundingClientRect()</c> can be matched without either side inventing an id.
    /// Anonymous boxes have none, and are excluded from the comparison for that reason.
    /// </remarks>
    public string? Selector { get; init; }

    /// <summary>
    /// The path of what stands for the elements round this one, where it is painted apart from them.
    /// </summary>
    public string Beside => field ??= SelectorPath.Beside(Selector!);

    /// <summary>
    /// Whether this box is only a run of its parent's inline content, wrapped because the run has a
    /// block beside it.
    /// </summary>
    public bool IsAnonymous { get; init; }

    /// <summary>
    /// Whether this stands for an inline element, or an image on a line, that is painted apart from the
    /// text around it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// An inline element has no box, only what it puts on the lines of the block it is in. One that is
    /// positioned or faded has to be moved, faded and stacked as a whole, and this is that whole. It is
    /// not in <see cref="Children"/>, which describe the flow. The block has it in
    /// <see cref="Apart"/>, and <see cref="AbsoluteLayout"/> fills it in once flow has finished: its
    /// share of each line in <see cref="Lines"/>, and the blocks, floats and absolute boxes declared in
    /// it, which the block still has as well.
    /// </para>
    /// <para>
    /// <see cref="BorderBox"/> goes round all of it, and <see cref="ContentBox"/> is what an absolute
    /// box in it is placed against.
    /// </para>
    /// </remarks>
    public bool IsInline { get; init; }

    /// <summary>
    /// The innermost inline element painted apart that this box is in, short of the block round both.
    /// </summary>
    public LayoutBox? Within { get; init; }

    /// <summary>
    /// The inline elements painted apart in this box, except those inside another of them.
    /// </summary>
    public List<LayoutBox> Apart { get; } = [];

    /// <summary>
    /// Whether a child, a float or an absolute box of this one is painted with it, rather than with an
    /// inline element between the two.
    /// </summary>
    public bool Paints(LayoutBox inner) =>
        ReferenceEquals(inner.Within, IsInline ? this : null);

    /// <summary>
    /// Whether this is the root element's box.
    /// </summary>
    /// <remarks>
    /// The root is special in exactly one way that matters here: CSS 2.1 §8.3.1 says its margins
    /// do not collapse. Without that rule the first child's top margin would collapse out through
    /// the root and then be dropped, because the root has no parent to apply it — so every
    /// document whose first element carries a top margin would start flush against the page edge.
    /// </remarks>
    public bool IsRoot { get; init; }

    /// <summary>
    /// Where this box's element comes in the document, counted as the tree is built.
    /// </summary>
    /// <remarks>
    /// What settles two positioned boxes at one <c>z-index</c>. The tree cannot answer it: children,
    /// floats, inline-blocks and absolute boxes hang off four different lists, and which of two came
    /// first is not recorded in any of them. Zero for an anonymous box, which is never positioned.
    /// </remarks>
    public int Order { get; init; }

    /// <summary>
    /// Whether this box's <c>overflow</c> belongs to the page rather than to the box.
    /// </summary>
    /// <remarks>
    /// CSS Overflow 3 §3.3: the root element's is taken by the viewport, and <c>body</c>'s when the
    /// root has none, leaving the box itself <c>visible</c>. So <c>body { overflow: hidden }</c>
    /// clips nothing on paper, however little of the content its height covers.
    /// </remarks>
    public bool GivesOverflowToPage { get; set; }

    /// <summary>Whether this box clips what overflows it.</summary>
    public bool ClipsOverflow =>
        Style.Overflow != OverflowKind.Visible &&
        !GivesOverflowToPage;

    /// <summary>
    /// Whether this box establishes a block formatting context of its own.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Only <c>overflow</c> and <c>display: flex</c> answer here. A float, an inline-block, an
    /// absolute box, a flex item and a table cell establish one too, and each reaches it
    /// structurally instead — by being laid out through a call that passes no
    /// <see cref="FloatContext"/> — because each is already on a path of its own. This property is
    /// for the one case that is an ordinary in-flow block and has to be recognised by looking at it.
    /// </para>
    /// <para>
    /// Three consequences. The box grows to contain its own floats, and it is placed BESIDE a float
    /// outside it rather than overlapping it, both measured by <c>float/overflow_bfc</c>. The second
    /// is the reason the property is written at all in practice — a float with a text block beside
    /// it is the pre-flexbox way to lay out a media object, and the text block is given
    /// <c>overflow: hidden</c> for exactly this effect. And its children's margins stay inside it,
    /// which <c>block/context_margins</c> measures.
    /// </para>
    /// <para>
    /// A flex container establishes one as well, and for a reason of its own rather than by
    /// analogy: a flex item is neither a block in normal flow nor an inline, so a float from
    /// outside has nothing to shorten and a float declared inside has no line to sit beside.
    /// </para>
    /// </remarks>
    public bool EstablishesContext =>
        ClipsOverflow ||
        Style.IsFlexContainer;

    /// <summary>
    /// Whether this box goes beside a float or below it, where an ordinary block goes under it.
    /// </summary>
    /// <remarks>
    /// CSS 2.1 §9.5: a table, a replaced element, and any other box with a formatting context of its
    /// own. <c>float/beside</c> measures it.
    /// </remarks>
    public bool AvoidsFloats =>
        EstablishesContext ||
        Image is not null ||
        Style.Display == DisplayKind.Table;

    /// <summary>
    /// How tall the content came to, before a declared height or a limit replaced it.
    /// </summary>
    /// <remarks>
    /// What a table cell centres. The margins its first and last children keep inside it are part
    /// of the content and belong to no box, so this cannot be read back off the children.
    /// </remarks>
    public float FlowHeight { get; set; }

    /// <summary>
    /// Whether this is a collapsed table's cell, row or row group that is painted after the table's
    /// rules, and so has to keep its background off them.
    /// </summary>
    /// <remarks>
    /// A collapsed cell's border box reaches the middle of every rule around it. That is hidden
    /// while the rules go down last, and covers half of each when the cell, or the row or group it
    /// is in, is positioned. <see cref="CollapsedBorders"/> settles it.
    /// </remarks>
    public bool ClearsRules { get; set; }

    /// <summary>
    /// The image this box replaces its content with, when it is a block-level replaced element.
    /// </summary>
    /// <remarks>
    /// A replaced box has content that comes from outside CSS, so it sizes from the image's own
    /// dimensions rather than from its children — and it has no children to size from anyway.
    /// </remarks>
    public ImageData? Image { get; init; }

    /// <summary>
    /// The marker this box shows, when it is a list item.
    /// </summary>
    /// <remarks>
    /// Carried on the item rather than modelled as a child box: a marker is placed outside the
    /// principal box, so it neither takes part in layout nor has a counterpart in the browser
    /// geometry the corpus compares against.
    /// </remarks>
    public ListMarker? Marker { get; init; }

    /// <summary>
    /// The image an item has for a marker, where layout put it, when it is <c>outside</c>. An
    /// <c>inside</c> one is on the item's first line.
    /// </summary>
    public InlineImage? MarkerImage { get; set; }

    /// <summary>
    /// The grid lines a collapsed table paints, or null for every other box.
    /// </summary>
    /// <remarks>
    /// Held on the table rather than on the cells because a line belongs to the boundary and not to
    /// either box beside it — two cells each painting their half seams at any odd width.
    /// </remarks>
    public List<CollapsedLine>? CollapsedLines { get; set; }

    /// <summary>
    /// The borders a collapsed table's boxes share, or null for every other box.
    /// </summary>
    /// <remarks>
    /// Resolved when the tree is built and never again, because resolving REWRITES the borders it
    /// reads: a second pass would share out what the first had already halved. A table is laid out
    /// more than once whenever it sits in something that measures before it places, a flex item
    /// being the ordinary case.
    /// </remarks>
    public CollapsedBorders? CollapsedBorders { get; set; }

    /// <summary>
    /// What a table cell measured at the border-box and containing widths it was last measured at.
    /// </summary>
    /// <remarks>
    /// Kept for a cell that is laid out a second time once its height is known. A table nested in
    /// one is laid out in both passes, and would otherwise measure its own cells again in the
    /// second, which doubles the work for every level of nesting.
    /// </remarks>
    public (float Width, float ContainingWidth, CellHeight Height)? Measured { get; set; }

    /// <summary>
    /// Whether it collapses through itself, for the containing width and height it was last asked about.
    /// </summary>
    /// <remarks>
    /// The answer takes all that is in the box, and every box around it asks again.
    /// </remarks>
    public (float ContainingWidth, float? ContainingHeight, bool Collapses)? SelfCollapsing { get; set; }

    /// <summary>
    /// How narrow and how wide its content wants to be, for the height it was last asked about.
    /// </summary>
    /// <remarks>
    /// A box sized by its content asks this of all that is in it, and so does each such box around it.
    /// </remarks>
    public (float? Height, float Min, float Max)? Intrinsic { get; set; }

    /// <summary>
    /// What a flex item came to with each sizing it has been asked about.
    /// </summary>
    /// <remarks>
    /// The same thing for a flex container, whose items are laid out more than once each time it is.
    /// </remarks>
    public Dictionary<FlexSizing, FlexExtent> Extents => field ??= [];

    /// <summary>
    /// What a flex item was last laid out with, while it is still at the origin, and null once its
    /// container has put it in its place.
    /// </summary>
    public FlexSizing? Arrangement { get; set; }

    /// <summary>Child boxes, in document order.</summary>
    /// <remarks>
    /// Document order even for a flex container whose items declare <c>order</c>. That property is
    /// a VISUAL reordering, so <see cref="FlexLayout"/> sorts a view of this list and leaves the
    /// tree alone — which keeps the tag tree, the box dump and the link resolution reading the
    /// document rather than the picture.
    /// </remarks>
    public List<LayoutBox> Children { get; } = [];

    /// <summary>
    /// The inline content this box establishes, when it is an inline container.
    /// </summary>
    /// <remarks>
    /// A block container holds either block children or inline content, never a mix — the mixed
    /// case is normalised during box construction by wrapping stray inlines in anonymous blocks.
    /// </remarks>
    public List<InlineItem> Inlines { get; } = [];

    /// <summary>The lines inline layout produced.</summary>
    public List<LineBox> Lines { get; } = [];

    /// <summary>
    /// The floats this box contains, out of flow, each with the position in the flow where it was
    /// declared.
    /// </summary>
    /// <remarks>
    /// Held apart from <see cref="Children"/> rather than mixed in, because a float takes no part
    /// in the flow those describe: it neither advances the stacking position nor contributes to
    /// the height. Keeping it out also preserves the rule that a block container holds either
    /// block children or inline content — a float inside a paragraph would otherwise turn that
    /// paragraph into a mixed container and force an anonymous box around every run of its text.
    /// </remarks>
    public List<FloatChild> Floats { get; } = [];

    /// <summary>
    /// The widths a table's <c>&lt;col&gt;</c> and <c>&lt;colgroup&gt;</c> definitions declare, one
    /// entry per column they cover, in order.
    /// </summary>
    /// <remarks>
    /// A column definition generates no box, so its width has nowhere of its own to live. The list
    /// is positional rather than keyed, which is what lets the grid read the nth column's declared
    /// width without knowing anything about the elements that declared it. Empty for every box that
    /// is not a table with column definitions, which is nearly all of them.
    /// </remarks>
    public List<CssLength> Columns { get; } = [];

    /// <summary>
    /// The <c>&lt;col&gt;</c> and <c>&lt;colgroup&gt;</c> elements a table has, with the columns each
    /// covers and the rectangle it ends up occupying.
    /// </summary>
    /// <remarks>
    /// Separate from <see cref="Columns"/>, which is one width per column for the sizing algorithm.
    /// This is one entry per ELEMENT, for the box dump: a browser reports a rectangle for a
    /// <c>&lt;col&gt;</c> — its column's extent by the row area's height — and without these the
    /// geometry comparison counts every column definition as an element the engine did not produce.
    /// </remarks>
    public List<ColumnBox> ColumnBoxes { get; } = [];

    /// <summary>
    /// The absolutely positioned boxes this box contains, out of flow.
    /// </summary>
    /// <remarks>
    /// Held against the box they were DECLARED in rather than the one they are positioned against,
    /// which are usually not the same. The declaring parent is what knows their static position —
    /// where flow would have put them, which is where they go when their offsets are auto — and
    /// the containing block is found later, by <see cref="AbsoluteLayout"/> walking the ancestor
    /// chain.
    /// </remarks>
    public List<FloatChild> Positioned { get; } = [];

    /// <summary>
    /// Where flow would have put this box, for an absolutely positioned box whose offsets are
    /// auto.
    /// </summary>
    /// <remarks>
    /// Recorded during normal layout because that is the only moment it exists: the box takes no
    /// space, so nothing afterwards can reconstruct where it would have gone. It is a position in
    /// the box that declared it, so <see cref="Translate"/> moves it along with that box.
    /// </remarks>
    public (float X, float Y)? StaticPosition { get; set; }

    /// <summary>
    /// What an absolute box is placed against: the box, or null for the first page, and the area.
    /// Null for every other box.
    /// </summary>
    public (LayoutBox? Box, Rect Area, float End)? Against { get; set; }

    /// <summary>
    /// How much of the box lies before <see cref="StaticPosition"/> on each axis: 0 puts its start
    /// edge there, a half its middle and 1 its end edge.
    /// </summary>
    /// <remarks>
    /// Zero for every box but a child of a flex container, whose alignment places the box by its
    /// middle or its end. The size that takes is not known until the box is laid out, in the pass
    /// after flow.
    /// </remarks>
    public (float X, float Y) StaticShare { get; set; }

    /// <summary>
    /// How far <c>position: relative</c> moves this box, and zero for every other box.
    /// </summary>
    /// <remarks>
    /// Not yet part of <see cref="BorderBox"/> while flow is running, and part of it once
    /// <see cref="AbsoluteLayout"/> has been past.
    /// </remarks>
    public (float X, float Y) RelativeOffset { get; set; }

    /// <summary>
    /// The border box: the outer edge of the border, which is also the padding box's outer edge
    /// when there is no border.
    /// </summary>
    public Rect BorderBox { get; set; }

    /// <summary>
    /// The part of a table its background and border go round, or null for every other box.
    /// </summary>
    /// <remarks>
    /// <see cref="BorderBox"/> without the caption, which is part of the table and outside its
    /// border. <see cref="Frame"/> is what to paint from.
    /// </remarks>
    public Rect? GridBox { get; set; }

    /// <summary>
    /// How far under the top of a table's border box its baseline is, which is that of its first row.
    /// Null for a table with no rows, and for every other box.
    /// </summary>
    public float? RowBaseline { get; set; }

    /// <summary>
    /// Whether this is a float written among words, which <see cref="InlineLayout"/> places beside its
    /// line or under it. Any other goes where <see cref="BlockLayout"/> had got to.
    /// </summary>
    public bool IsOnLine { get; set; }

    /// <summary>
    /// Whether this is a float or a flex item that <see cref="PageEnds"/> has put on pages of its own, so that
    /// where the document's end does not depend on it.
    /// </summary>
    public bool IsPaged { get; set; }

    /// <summary>
    /// How far down the page it begins on that box is, where it lies below everything of the document on
    /// that page. In the document it is then at the start of the next one.
    /// </summary>
    public float? Foot { get; set; }

    /// <summary>
    /// How much further down than the last line of a page this goes, where it ends on that page below what the
    /// document has there.
    /// </summary>
    public float Under { get; set; }

    /// <summary>
    /// The lines of a flex container that is a row, from the top down.
    /// </summary>
    public List<FlexRow> Rows { get; } = [];

    /// <summary>What says how tall this is, once it has been laid out.</summary>
    public HeightSource HeightSource { get; set; }

    /// <summary>
    /// Whether a table cell or a flex container is among what this box is laid out in.
    /// </summary>
    /// <remarks>
    /// Such a box is measured with no limit on its width, so there a table does not ask for the extra
    /// width its percentage columns would have it take. It still takes it when it is laid out, if there
    /// is any.
    /// </remarks>
    public bool IsNested { get; set; }

    /// <summary>What the box's background, border, radius and shadow go round.</summary>
    public Rect Frame => GridBox ?? BorderBox;

    /// <summary>The content box, inset from <see cref="BorderBox"/> by border and padding.</summary>
    public Rect ContentBox { get; set; }

    /// <summary>
    /// The inline elements with nothing in them that this box stands for, where there is no line for
    /// them to be on.
    /// </summary>
    /// <remarks>
    /// Kept out of <see cref="Inlines"/>, because a box holding only these has no line and margins
    /// collapse through it.
    /// </remarks>
    public List<InlineItem> Empties { get; } = [];

    /// <summary>Whether this box lays out inline content rather than block children.</summary>
    public bool IsInlineContainer => Inlines.Count > 0;

    /// <summary>Every box in this subtree, this one first.</summary>
    /// <remarks>
    /// Floats are included. They are out of FLOW, which is a statement about how they are
    /// positioned, not about whether they exist — everything walking the tree to paint, to
    /// paginate or to compare against a browser needs to see them.
    ///
    /// So are the <c>inline-block</c> boxes held by <see cref="LineBox.Boxes"/>, which are not in
    /// <see cref="Children"/> and would otherwise be invisible to every caller here: the box dump
    /// would report no geometry for one, and a fragment link inside one would resolve to nothing.
    /// </remarks>
    /// <summary>
    /// The named strings this box's element sets, from <c>string-set</c>, or null.
    /// </summary>
    /// <remarks>
    /// Resolved when the box is built rather than when a page asks, because the value is a function
    /// of the ELEMENT — its text, or one of its attributes — while WHICH page sees it is a function
    /// of where the box landed. The two are settled in different passes, and this is where they
    /// meet.
    /// </remarks>
    public IReadOnlyList<(string Name, string Value)>? Strings { get; set; }

    /// <summary>
    /// This box and every one in it, whichever list it hangs off.
    /// </summary>
    /// <remarks>
    /// One list of what is still to come, and not an enumerator inside another for every level, which
    /// passes each box up through all of them.
    /// </remarks>
    public IEnumerable<LayoutBox> Descendants()
    {
        var open = new Stack<LayoutBox>();
        open.Push(this);

        while (open.TryPop(out var box))
        {
            yield return box;

            // Last to first, since what is pushed last is next.
            for (var index = box.Positioned.Count - 1; index >= 0; index--)
            {
                open.Push(box.Positioned[index].Box);
            }

            for (var index = box.Floats.Count - 1; index >= 0; index--)
            {
                open.Push(box.Floats[index].Box);
            }

            for (var index = box.Lines.Count - 1; index >= 0; index--)
            {
                foreach (var atomic in box.Lines[index].AllBoxes().Reverse())
                {
                    open.Push(atomic);
                }
            }

            for (var index = box.Children.Count - 1; index >= 0; index--)
            {
                open.Push(box.Children[index]);
            }
        }
    }

    /// <summary>Moves this box and everything under it by the given offset.</summary>
    public void Translate(float dx, float dy)
    {
        // Worth a test, since whatever is laid out where it belongs already comes through here with
        // everything inside it, once for every level.
        if (dx == 0 && dy == 0)
        {
            return;
        }

        BorderBox = BorderBox.Offset(dx, dy);
        GridBox = GridBox?.Offset(dx, dy);
        ContentBox = ContentBox.Offset(dx, dy);

        Marker?.Translate(dx, dy);
        MarkerImage = MarkerImage?.Offset(dx, dy);

        // Neither of these is a box, so nothing below reaches them. A collapsed table's rules
        // belong to the table rather than to its cells, and left behind they are drawn wherever
        // the table was first laid out, which for most of what moves a table is the page origin.
        if (CollapsedLines is {} rules)
        {
            for (var index = 0; index < rules.Count; index++)
            {
                rules[index] = rules[index] with {Bounds = rules[index].Bounds.Offset(dx, dy)};
            }
        }

        foreach (var column in ColumnBoxes)
        {
            column.Bounds = column.Bounds.Offset(dx, dy);
        }

        foreach (var line in Lines)
        {
            line.Translate(dx, dy);
        }

        foreach (var child in Children)
        {
            child.Translate(dx, dy);
        }

        // Floats move with their container even though they were positioned absolutely. A table
        // cell lays its contents out at a provisional origin and is moved once its row height is
        // known, and a float left behind would part company with the lines that were shortened
        // around it.
        foreach (var floated in Floats)
        {
            floated.Box.Translate(dx, dy);
        }

        // The static position is what has to move here. These boxes are laid out after everything
        // that moves the one declaring them, so there is nothing else in them to move yet, and one
        // with no offsets goes wherever this says. Left behind, it said where flow had been before
        // the float, cell, flex item or inline-block around it was put in place, which for most of
        // them is the page origin.
        foreach (var positioned in Positioned)
        {
            if (positioned.Box.StaticPosition is {} at)
            {
                positioned.Box.StaticPosition = (at.X + dx, at.Y + dy);
            }

            positioned.Box.Translate(dx, dy);
        }
    }
}