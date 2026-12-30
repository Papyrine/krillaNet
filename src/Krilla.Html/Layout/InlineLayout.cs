/// <summary>
/// Flows a block's inline content into lines.
/// </summary>
/// <remarks>
/// <para>
/// Greedy line breaking: take words until one does not fit, then break. That is what browsers do
/// for normal text — the optimal-fit algorithm TeX uses is a different rendering, not a better
/// implementation of the same one — so matching a browser means being greedy here too.
/// </para>
/// <para>
/// A break opportunity is a property of a token rather than of the gap between two of them, and
/// <c>Token.BreaksBefore</c> carries it. That is the more roundabout of the two available models
/// and it is the one that matches a browser: adjacency is NOT an opportunity, so two inline
/// elements written with no space between them are one word and overflow together, while a dash
/// offers a break in the middle of what looks like a single token.
/// </para>
/// <para>
/// Opportunities are at spaces, at dashes, at soft hyphens, either side of an atomic inline, and —
/// where <c>overflow-wrap</c> or <c>word-break</c> permits it — between any two characters of a
/// word. What is missing is a hyphenation dictionary and the Unicode line breaking algorithm (UAX
/// #14) beyond the dashes, so CJK in particular will overflow rather than wrap. The corpus stays
/// out of that territory until UAX #14 is worth implementing.
/// </para>
/// </remarks>
static partial class InlineLayout
{
    /// <summary>
    /// Lays out <paramref name="box"/>'s inline content into lines
    /// <paramref name="contentWidth"/> wide, and returns the total height.
    /// </summary>
    /// <remarks>
    /// Lines are positioned relative to the content box origin; the caller translates them once
    /// the block's own position is settled.
    /// </remarks>
    public static float Layout(
        LayoutBox box,
        float contentX,
        float contentY,
        float contentWidth,
        FontSet fonts,
        FloatContext floats,
        float? contentHeight = null)
    {
        box.Lines.Clear();

        var tokens = Tokenize(box.Inlines, fonts, contentWidth, containingHeight: contentHeight);

        // A `<wbr>` with nothing beside it makes a line, though it puts nothing on one.
        var isBare = tokens.All(_ => TakesNoRoom(_) || Collapses(_));

        var y = 0f;

        if (isBare &&
            !box.Inlines.Any(_ => _.SoftBreak))
        {
            Lead(0);
            return 0;
        }

        // `text-indent` applies to the FIRST line of a block container and to no other. It narrows
        // the band from the start edge rather than shifting it, so alignment still measures against
        // the room the line actually has. A negative value widens it the other way, hanging the
        // first line outside the content box.
        var indent = LayoutGrid.Down(box.Style.TextIndent.Resolve(contentWidth));

        var isExact = box.Style.TextAlign != TextAlignKind.Left ||
                      box.Style.TextAlignLast is not (null or TextAlignKind.Left);

        var unbreakable = UnbreakableRuns(tokens);
        var start = new LineStart(0, null);

        do
        {
            start = LayoutLine(start);
            indent = 0;
        } while (start.Index < tokens.Count);

        return y;

        // Fills one line and adds it to the box, in the first opening beside the floats that it goes
        // into, and returns where the next one starts. CSS 2.1 §9.5 moves a line down until it fits
        // or no floats remain, and it is the whole line that has to: one that turns out too tall for
        // the gap it was filled in is filled again in the next.
        LineStart LayoutLine(LineStart from)
        {
            var top = contentY + y;
            var led = from.Rest is null ? Lead(from.Index) : from.Index;

            // What is left where the first opening is, once the line has gone to another.
            (int From, int Until, float X, float Y)? left = null;

            foreach (var opening in floats.Openings(top, contentX, contentX + contentWidth))
            {
                var room = new LineRoom(floats, opening, contentX, contentX + contentWidth, indent);

                if (FillLine(tokens, unbreakable, from, led, room, isBare, isExact) is not {} line)
                {
                    Trail(from.Index, tokens.Count, room.Left + Slack(box.Style.TextAlign, room.Width), y);
                    return new(tokens.Count, null);
                }

                // Under a white-space value that does not wrap, a line stays where it is and
                // overflows. Asked of the block, unlike everything about breaking: measured, a
                // `nowrap` element in an ordinary paragraph does move.
                var overflows = box.Style.Wraps &&
                                !Fits(line.Width, room.Width);

                if (!opening.IsOpen &&
                    (overflows || !opening.IsTallEnough(LineHeight(box, line, fonts))))
                {
                    // Beside a float of its own the line has begun where that is, and what takes no
                    // room is there already. Measured.
                    if (led > from.Index)
                    {
                        var words = Words(led);

                        left ??= (from.Index, words, room.Left + Slack(box.Style.TextAlign, room.Width), y);
                        from = new(words, null);
                    }

                    room.Rewind(0);
                    continue;
                }

                if (opening.Top > top)
                {
                    y = opening.Top - contentY;
                }

                Flush(
                    box,
                    line.Tokens,
                    line.Width,
                    new(room.Left, room.Width),
                    (contentX, contentY),
                    fonts,
                    ref y,
                    line.Forced,
                    line.EndedBy,
                    line.Closed);

                var push = 0f;

                // An image outside the item stands on its first line, which goes down for one that is
                // taller. A float that the line is beside goes with it, and the lines after that are laid
                // out as though it had not. Measured.
                if (box.Style.HasOutsideImage &&
                    box.Lines is [var first])
                {
                    var edge = contentY + first.Bounds.Y;

                    (box.MarkerImage, push) = ListMarkers.ImageBeside(box.Style, fonts, edge, edge + first.Baseline);
                    first.Translate(0, push);
                    y += push;

                    foreach (var token in line.Tokens)
                    {
                        Push(token.Box, push, token.Kind == TokenKind.Anchor);
                    }

                    foreach (var token in left is null ? tokens.Take(led).Skip(from.Index) : [])
                    {
                        Push(token.Box, push, false);
                    }
                }

                foreach (var token in room.Settle(contentWidth, push))
                {
                    BlockLayout.PlaceFloat(token.Box!, (token.Width, token.Height), contentX, contentY + y, contentWidth, floats);
                }

                if (left is {} there)
                {
                    Trail(there.From, there.Until, there.X, there.Y);
                }

                // What comes after a <br> that clears is below the floats, and where nothing does the block
                // ends there. A line break in the text itself has the style of the block, and clears nothing.
                if (line.EndedBy is {Selector: not null, Style.Clear: not ClearKind.None and var clear})
                {
                    y = Math.Max(y, floats.ClearLine(clear, contentY + y, LineHeight(box, line with {Tokens = []}, fonts)) - contentY);
                }

                return line.Next;
            }

            throw new UnreachableException("Below the last float there is always room.");
        }

        // Places the floats that a line begins with, which are there before it is, and returns the first
        // token after them.
        int Lead(int from)
        {
            var led = from;

            for (var index = from; index < tokens.Count; index++)
            {
                var token = tokens[index];

                if (token is {Kind: TokenKind.Float, Box: {} floated})
                {
                    BlockLayout.PlaceFloat(floated, (token.Width, token.Height), contentX, contentY + y, contentWidth, floats);
                    led = index + 1;
                }
                else if (!TakesNoRoom(token) &&
                         !Collapses(token) &&
                         (token.Kind != TokenKind.Edge || HoldsApart(token.Style, token.Edge)))
                {
                    break;
                }
            }

            return led;
        }

        // The first token after the floats a line begins with that goes where its words go. An absolute box
        // does not where it comes straight after a float, and an element with nothing in it never does.
        int Words(int from)
        {
            var isPast = false;

            while (from < tokens.Count &&
                   (Collapses(tokens[from]) ||
                    tokens[from].Kind == TokenKind.Empty ||
                    (tokens[from].Kind == TokenKind.Anchor && !isPast)))
            {
                isPast |= tokens[from].IsHollow;
                from++;
            }

            return from;
        }

        // An empty element with no line to be on has no size. Only a forced break leaves one after the last
        // line, and only a float before the first.
        void Trail(int from, int until, float x, float at)
        {
            if (box.Lines.Count == 0)
            {
                return;
            }

            foreach (var token in tokens.Take(until).Skip(from))
            {
                if (token is {Kind: TokenKind.Anchor, Box: {} anchored})
                {
                    anchored.StaticPosition = (contentX + (anchored.Style.WasInline ? x : 0), contentY + at);
                }
                else if (token.Kind == TokenKind.Empty)
                {
                    var (line, around) = Share(box.Lines[^1], token.Apart, new(x, at, 0, 0), token.Backdrops);

                    line.Marks.Add(new(token.Selector, new(x, at, 0, 0), at, around));
                }
            }
        }
    }

    /// <summary>
    /// Moves what is out of flow among some words down with them.
    /// </summary>
    public static void Push(List<InlineItem> items, float push)
    {
        foreach (var item in items)
        {
            Push(item.Floated ?? item.Anchor, push, item.Anchor is not null);
        }
    }

    static void Push(LayoutBox? box, float push, bool isAbsolute)
    {
        if (box is {StaticPosition: {} at} &&
            isAbsolute)
        {
            box.StaticPosition = (at.X, at.Y + push);
        }
        else if (box?.IsOnLine == true)
        {
            box.Translate(0, push);
        }
    }

    /// <summary>
    /// How far along the room it has something goes, <paramref name="left"/> being what it leaves.
    /// </summary>
    /// <remarks>What does not fit starts at the edge, however it is aligned. Measured.</remarks>
    public static float Slack(TextAlignKind align, float left) =>
        align switch
        {
            TextAlignKind.Center => Math.Max(0, LayoutGrid.Down(left / 2)),
            TextAlignKind.Right => Math.Max(0, left),
            _ => 0
        };

    /// <summary>Whether a token is white space that collapses.</summary>
    static bool Collapses(Token token) =>
        token.Kind == TokenKind.Space &&
        !token.Style.PreservesSpaces;

    /// <summary>Whether a token is something on the line that has no width and makes no line.</summary>
    static bool TakesNoRoom(Token token) =>
        token.Kind is TokenKind.Empty or TokenKind.Anchor or TokenKind.Float or TokenKind.Opening;

    /// <summary>
    /// Whether a token is an edge that stays on the line with what is before it, room for it or not: one
    /// that closes an element, and both of an element with nothing in it.
    /// </summary>
    static bool Stays(Token token) =>
        token.Edge == InlineEdgeKind.Trailing ||
        token.IsHollow;

    /// <summary>
    /// Where a line starts: a token, and what is left of it when the line before was cut inside it.
    /// </summary>
    readonly record struct LineStart(int Index, Token? Rest);

    /// <summary>
    /// Whether content <paramref name="width"/> wide goes on a line with this much room.
    /// </summary>
    /// <remarks>
    /// A line takes 1/64 of a pixel more than it has. Measured, for every kind of content.
    /// </remarks>
    static bool Fits(float width, float room) =>
        width <= LayoutGrid.Down(room) + 1 / 64f + Opening.Slop;

    /// <summary>One line's content, before anything on it has a position.</summary>
    /// <param name="Tokens">What is on the line.</param>
    /// <param name="Width">How wide that is.</param>
    /// <param name="Next">Where the line after it starts.</param>
    /// <param name="Forced">Whether the content ended there, rather than the room.</param>
    /// <param name="EndedBy">The break that ended it, if one did.</param>
    /// <param name="Closed">How many of the tokens are edges written after that break.</param>
    sealed record FilledLine(
        List<Token> Tokens,
        float Width,
        LineStart Next,
        bool Forced,
        Token? EndedBy = null,
        int Closed = 0);

    /// <summary>
    /// Takes tokens from <paramref name="start"/> until one does not fit in <paramref name="room"/>.
    /// </summary>
    /// <remarks>
    /// Changes nothing but the floats in <paramref name="room"/>, which can be taken back, so a line can be
    /// tried in one opening beside the floats and then in another. Those before <paramref name="led"/> are
    /// placed already. The first unbreakable run is taken whether it fits or not, a line having to hold something,
    /// and it is for the caller to see that the line came out too wide. Where it says it may be cut, the line is
    /// filled once more as far as <paramref name="cut"/>. And where it ends in a soft hyphen that has no room, it is
    /// filled once more with <paramref name="kept"/> of the room kept for that. Null when there is nothing
    /// left to put on a line but the white space after a forced break, unless
    /// <paramref name="isBare"/> says there never was. <paramref name="isExact"/> says that what is done
    /// with the line depends on how wide it is.
    /// </remarks>
    static FilledLine? FillLine(
        List<Token> tokens,
        Unbreakable[] unbreakable,
        LineStart start,
        int led,
        LineRoom room,
        bool isBare,
        bool isExact,
        LineCut? cut = null,
        float kept = 0)
    {
        var current = new List<Token>();
        var reached = new LineReach();
        Token? pendingSpace = null;

        // What stays on the line after that space even where the line ends at it: empty elements, and
        // the edges that close one.
        var held = new List<Token>();

        // Whether there is anything on the line, and anything a space can come after. The edge of an
        // element is the first and not the second.
        var isFilled = false;
        var isStarted = false;

        // Whether a space has been dropped at the start of the line and nothing is after it yet. The line
        // has broken there already.
        var isBroken = false;

        // Where the line is broken if it is broken before the next thing on it, where that is not in front of
        // it: at an absolute box, with what was there before it was met. And whether what came last is a float
        // or an element with nothing in it.
        (int Index, int Taken, int Held, int Floats)? back = null;
        var isPast = false;

        // Whether anything on the line says that it may be cut where it would stick out.
        var isLoose = false;

        for (var index = start.Index; index < tokens.Count; index++)
        {
            var token = tokens[index];

            if (index == start.Index &&
                start.Rest is {} rest)
            {
                token = rest;
            }

            // A break inside a ligature leaves its last letters to be drawn by themselves.
            if (!isFilled)
            {
                token = Parted(token);
            }

            if (cut is {} end &&
                end.Index == index)
            {
                TakeSpace();

                if (end.Length == 0)
                {
                    Settle();
                    return new(current, reached.Width, new(index, null), false);
                }

                var (head, tail) = Split(token, token.TextStart + end.Length);
                Take(head);
                return new(current, reached.Width, new(index, tail), false);
            }

            if (token.Kind == TokenKind.Break)
            {
                // A forced break ends the line even when empty, which is what produces the blank
                // line for a double newline in preformatted text.
                LeaveSpace();

                // An element that ends at the break ends on this line.
                var next = index + 1;

                while (next < tokens.Count &&
                       tokens[next] is {Edge: InlineEdgeKind.Trailing, IsHollow: false})
                {
                    Take(tokens[next]);
                    next++;
                }

                return new(current, reached.Width, new(next, null), true, token, next - index - 1);
            }

            if (token.Kind == TokenKind.Float)
            {
                if (index >= led)
                {
                    room.Meet(token, Closed(Reach(), tokens, index));
                }

                isPast = true;
                continue;
            }

            if ((TakesNoRoom(token) && token.Kind != TokenKind.Opening) ||
                Stays(token))
            {
                // An absolute box stays on the line only straight after what the line is broken at, and only
                // where a space it is broken at has room. Measured.
                if (token.Kind == TokenKind.Anchor &&
                    (isPast || !Fits(Reach([]).Width, room.Width - kept)))
                {
                    back ??= (index, current.Count, held.Count, room.Count);
                }

                isPast |= token.IsHollow;

                if (pendingSpace is null)
                {
                    Take(token);
                    continue;
                }

                held.Add(token);
                continue;
            }

            if (token.Kind != TokenKind.Opening)
            {
                isPast = false;
            }

            if (token.Kind == TokenKind.Space)
            {
                back = null;

                // A space at the start of a line is dropped — but only where white space
                // collapses. Under `pre` the indentation IS leading spaces, and dropping them
                // left-aligns every line that was deliberately indented, which is the entire
                // point of preformatted text.
                if (!isStarted &&
                    Collapses(token))
                {
                    isBroken = true;
                    continue;
                }

                // Runs collapse into one pending space that only materialises if a word follows on
                // the same line. Under a preserving value the run arrived as a single token
                // already carrying its full width, and another after it is another run.
                TakeSpace();
                pendingSpace = token;
                continue;
            }

            if (token.Kind == TokenKind.Tab)
            {
                TakeSpace();

                // The distance to the next stop, from where the line has reached. `Width` on the
                // token is the STOP SPACING rather than an advance, which is the one place a
                // token's width means something other than how wide it is.
                var stop = token.Width;

                Take(token with {Width = stop * MathF.Floor(reached.Width / stop + 1) - reached.Width});
                back = null;
                isStarted = true;
                continue;
            }

            // A pending space is an opportunity whatever follows it; otherwise the token has to
            // offer one itself. Without this second half a line breaks between any two adjacent
            // tokens, which puts a break inside a word split across two inline elements — measured
            // against Chrome, which overflows the line instead.
            //
            // Asked of the TOKEN at the opportunity rather than of the block, because `white-space`
            // inherits and an element inside a wrapping paragraph can turn wrapping off for its own
            // text alone. Reading the block's suppressed nothing on `<span style="white-space:
            // nowrap">`, which is how the property is nearly always written — a whole block that
            // never wraps is the rarer case.
            var breakable =
                (pendingSpace is {} opportunity &&
                 opportunity.Style.Wraps) ||
                (token.BreaksBefore &&
                 !isBroken) ||
                (token.GivesWay &&
                 Fits(reached.Width, room.Width - kept));

            // Measured over the whole UNBREAKABLE RUN starting here, not over this token alone.
            // The two differ whenever a break opportunity is followed by tokens that offer none —
            // an inline element's padding and the first word inside it, or two elements written
            // with no space between them. Measuring the first token alone lets it onto the line
            // and then appends the rest with nowhere left to break, so the line overruns its band
            // instead of moving the group down whole.
            if (breakable &&
                isFilled &&
                !Goes(token, index))
            {
                if (back is {} there)
                {
                    current.RemoveRange(there.Taken, current.Count - there.Taken);
                    held.RemoveRange(there.Held, held.Count - there.Held);
                    room.Rewind(there.Floats);
                }

                // Measured: the line is filled again in what the hyphen leaves of it, and may then end in
                // front of the word or at another hyphen. It has this one where there is no other place.
                if (kept == 0 &&
                    current.FindLast(_ => !Trails(_)) is {HyphenAfter: true} hyphenated &&
                    Hyphen(hyphenated).Width is var hyphen &&
                    !Fits(reached.Width + hyphen, room.Width))
                {
                    room.Rewind(0);
                    return FillLine(tokens, unbreakable, start, led, room, isBare, isExact, kept: hyphen);
                }

                Settle();

                // The pending space is deliberately dropped rather than carried down: it sits at
                // the break, and a trailing space must not affect where the line's alignment puts
                // its content. A preserved one is still there, hanging off the end. The token starts
                // the next line, where it may still have to be cut.
                LeaveSpace();
                return new(current, Hung(current), new(back?.Index ?? index, null), false);
            }

            if (token.Kind == TokenKind.Opening)
            {
                continue;
            }

            back = null;
            TakeSpace();

            // `overflow-wrap` lets a line break INSIDE a word, which every rule above forbids, where all that is on
            // the line so far would have to stick out. What is left starts the next line, and is cut again there
            // if one cut was not enough.
            isLoose |= token is {Kind: TokenKind.Word, Style.CutsLongWords: true};

            if (isLoose &&
                !Fits(Reached(token, token.Width), room.Width - kept) &&
                Cut(tokens, start, index, room.Width - kept) is {} last)
            {
                room.Rewind(0);
                return FillLine(tokens, unbreakable, start, led, room, isBare, isExact, last, kept);
            }

            Take(token);
            isBroken = false;
            isStarted |= token.Kind != TokenKind.Edge;
        }

        // With nothing at all the line is a `<wbr>`'s, and is there.
        if (!isFilled &&
            !isBare &&
            pendingSpace is not {Style.PreservesSpaces: true})
        {
            return null;
        }

        LeaveSpace();
        return new(current, reached.Width, new(tokens.Count, null), true);

        // How far the line reaches with the space it is waiting to put on it.
        LineReach Reach(List<Token>? after = null)
        {
            var next = reached;

            if (pendingSpace is {} space)
            {
                next.Add(space);
            }

            foreach (var token in after ?? held)
            {
                next.Add(token);
            }

            return next;
        }

        // Whether there is room on the line for a token and all that cannot be broken off it, and beside it
        // for the floats among that.
        bool Goes(Token token, int index)
        {
            var next = Reach();
            var met = room.Count;

            // Whether nothing but edges has come since a float that there was room for. Those stay with what
            // is before it.
            var isMet = false;
            var last = unbreakable[index].End - 1;

            while (last > index &&
                   tokens[last].Kind != TokenKind.Word)
            {
                last--;
            }

            for (var each = index; each < unbreakable[index].End; each++)
            {
                if (tokens[each].Kind == TokenKind.Float)
                {
                    isMet = room.Meet(tokens[each], Closed(next, tokens, each));
                    continue;
                }

                isMet &= tokens[each].Kind == TokenKind.Edge || TakesNoRoom(tokens[each]);

                if (unbreakable[each].IsLeft)
                {
                    continue;
                }

                var part = each == index ? token : tokens[each];
                next.Add(part, part.Width + (each == last && !IsClosed(unbreakable[index].End) ? Kerning(part) : 0));
            }

            var goes = isMet || Fits(next.Width, room.Width - kept);
            room.Rewind(met);
            return goes;
        }

        // Whether what a line would break at is a space with an edge after it that stays on the line.
        bool IsClosed(int index)
        {
            if (index >= tokens.Count ||
                tokens[index].Kind != TokenKind.Space)
            {
                return false;
            }

            do
            {
                index++;
            } while (index < tokens.Count && TakesNoRoom(tokens[index]));

            return index < tokens.Count && Stays(tokens[index]);
        }

        // How much wider a token is with the line ending after it.
        float Kerning(Token token)
        {
            if (IsKernedPast(token, isExact))
            {
                return token.Shaped!.Kerning(token.TextEnd);
            }

            return 0;
        }

        // Undoes the kerning of the last word with what is on the next line.
        void Settle()
        {
            // It keeps that where the space is at the end of its text and still there, and where it is the
            // edge after the space, and not what comes next, that there is no room for.
            if (pendingSpace is {Style.PreservesSpaces: true, Item: {} text} space &&
                space.ItemStart + space.TextEnd == text.End)
            {
                return;
            }

            var closing = held.TakeWhile(_ => _.Kind == TokenKind.Empty || !_.IsHollow).ToList();

            if (closing.Any(Stays) &&
                !Fits(Reach(closing).Width, room.Width - kept))
            {
                return;
            }

            for (var last = current.Count - 1; last >= 0; last--)
            {
                if (current[last].Kind == TokenKind.Edge ||
                    TakesNoRoom(current[last]))
                {
                    continue;
                }

                if (IsKernedPast(current[last], isExact) &&
                    !IsKernedThroughout(current, last) &&
                    Alone(current[last]) is var alone &&
                    alone.Width != current[last].Width)
                {
                    current[last] = alone;
                    reached = new();

                    foreach (var token in current)
                    {
                        reached.Add(token);
                    }
                }

                return;
            }
        }

        // How far it would reach with this much of a token, there being no space before it.
        float Reached(Token token, float width)
        {
            var next = reached;
            next.Add(token, width);
            return next.Width;
        }

        // The space a line ends with goes, unless it is preserved.
        void LeaveSpace()
        {
            if (pendingSpace is {} space &&
                Collapses(space))
            {
                pendingSpace = null;
            }

            TakeSpace();
        }

        void TakeSpace()
        {
            if (pendingSpace is {} space)
            {
                Take(space);
                pendingSpace = null;
            }

            foreach (var token in held)
            {
                Take(token);
            }

            held.Clear();
        }

        void Take(Token token)
        {
            current.Add(token);

            if (!TakesNoRoom(token))
            {
                reached.Add(token);
                isFilled = true;
            }
        }
    }

    /// <summary>
    /// How wide a line that has been broken is, without the white space hanging off the end of it.
    /// </summary>
    /// <remarks>
    /// All of it hangs, whichever elements it is in, and the edges of those are still part of the line.
    /// A space in the same piece of text as the word before it is rounded up with it, and only what the
    /// space itself comes to is taken off again.
    /// </remarks>
    static float Hung(List<Token> tokens)
    {
        var reached = new LineAdvance();
        var hanging = 0f;
        var first = tokens.FindLastIndex(_ => !Trails(_)) + 1;

        for (var index = 0; index < tokens.Count; index++)
        {
            var token = tokens[index];

            if (TakesNoRoom(token))
            {
                continue;
            }

            if (index >= first &&
                token.Kind != TokenKind.Edge)
            {
                hanging += reached.Continues(token) ? LayoutGrid.Down(token.Width) : LayoutGrid.Up(token.Width);
            }

            reached.Add(token);
        }

        return reached.Width - hanging;
    }

    /// <summary>
    /// Whether a token at the end of a line leaves the text before it the last there is on it.
    /// </summary>
    static bool Trails(Token token) =>
        token.Kind is TokenKind.Space or TokenKind.Tab or TokenKind.Edge ||
        TakesNoRoom(token);

    /// <summary>
    /// The two halves of <paramref name="token"/> with a line ending at <paramref name="end"/>.
    /// </summary>
    static (Token Head, Token Tail) Split(Token token, int end)
    {
        var shaped = token.Shaped!;

        return (
            Alone(token with
            {
                TextEnd = end,
                Width = shaped.Width(token.TextStart, end),
                // A word cut mid-way takes no hyphen: the break was forced by the box, not offered
                // by the text, and a browser draws nothing there.
                HyphenAfter = false
            }),
            Parted(token with
            {
                TextStart = end,
                Width = shaped.Width(end, token.TextEnd),
                BreaksBefore = false
            }));
    }

    /// <summary>
    /// Where a line that has nowhere to break is broken: before a token, or so many characters into it.
    /// </summary>
    readonly record struct LineCut(int Index, int Length);

    /// <summary>
    /// The last place that <c>overflow-wrap</c> lets a line be broken at and that it has room for, or the first
    /// one where it has room for none. Null where there is none as far as <paramref name="until"/>.
    /// </summary>
    /// <remarks>
    /// Measured: it is between any two letters, a comma and a no-break space included, and it is up to the
    /// element the first of the two is in. What closes that element stays on the line. A letter and the marks
    /// on it are not parted.
    /// </remarks>
    static LineCut? Cut(List<Token> tokens, LineStart start, int until, float room)
    {
        var reached = new LineAdvance();
        LineCut? found = null;
        var isStarted = false;

        // Whether the line may be broken before the next thing on it, and how far it reaches there.
        var isLoose = false;
        var ended = reached;

        for (var index = start.Index; index <= until; index++)
        {
            var token = index == start.Index && start.Rest is {} rest ? rest : tokens[index];

            if (TakesNoRoom(token) ||
                token.Kind == TokenKind.Float ||
                (!isStarted && Collapses(token)))
            {
                continue;
            }

            if (!isStarted)
            {
                token = Parted(token);
                isStarted = true;
            }

            if (token.Edge == InlineEdgeKind.Trailing)
            {
                reached.Add(token);
                ended.Add(token);
                continue;
            }

            if (isLoose &&
                !Meet(new(index, 0), ended.Width))
            {
                return found;
            }

            isLoose = token is {Kind: TokenKind.Word, Shaped: not null, Style.CutsLongWords: true};

            if (isLoose)
            {
                var shaped = token.Shaped!;
                var letters = Letters(shaped.Text);

                for (var end = token.TextStart + 1; end < token.TextEnd; end++)
                {
                    if (letters is not null &&
                        Array.BinarySearch(letters, end) < 0)
                    {
                        continue;
                    }

                    var next = reached;
                    next.Add(token, shaped.Width(token.TextStart, end) + shaped.Kerning(end));

                    if (!Meet(new(index, end - token.TextStart), next.Width))
                    {
                        return found;
                    }
                }
            }

            ended = reached;
            ended.Add(token, token.Width + (token.Shaped?.Kerning(token.TextEnd) ?? 0));
            reached.Add(token);
        }

        return found;

        // Whether to look further than a place that the line reaches this far at.
        bool Meet(LineCut cut, float width)
        {
            var fits = Fits(width, room);

            if (fits || found is null)
            {
                found = cut;
            }

            return fits;
        }
    }

    /// <summary>
    /// The run that draws a hyphen after <paramref name="token"/>, at its own style and face.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Shaped here rather than carried on the token, because it is needed on at most one line per
    /// break and building it for every hyphenated segment would shape a string per opportunity for
    /// the sake of the one that is taken.
    /// </para>
    /// <para>
    /// It carries the token's selector and inline ancestry, which is measured rather than assumed:
    /// a browser's rectangle for a hyphenated element is 5.33px wider than the text inside it, so
    /// the hyphen belongs to the element that broke. An inline background reaches under it for the
    /// same reason.
    /// </para>
    /// </remarks>
    static TextRun Hyphen(Token token)
    {
        var shaped = ShapedText.Create(
            token.Face,
            "-",
            token.Style.FontSize,
            token.Style.LetterSpacing,
            token.Style.WordSpacing,
            token.Style.Features);

        var (glyphs, text) = shaped.Slice(0, 1);

        return new(
            text,
            token.Style,
            token.Face,
            0,
            0,
            LayoutGrid.Up(shaped.Width(0, 1)),
            token.Link,
            glyphs,
            token.Selector,
            token.Backdrops,
            Order: token.Order);
    }

    /// <summary>
    /// The widest letter of a token, which is its min-content width when a line may break
    /// anywhere inside it.
    /// </summary>
    /// <remarks>
    /// Measured through the same shaped run the layout uses. Falls
    /// back to the whole token for anything with no shaped text — an image or an inline-block, which
    /// cannot be broken whatever the property says.
    /// </remarks>
    static float Narrowest(Token token)
    {
        if (token.Shaped is not {} shaped)
        {
            return token.Width;
        }

        var widest = 0f;

        for (var index = token.TextStart; index < token.TextEnd; index++)
        {
            widest = Math.Max(widest, shaped.Width(index, index + 1) + shaped.Kerning(index + 1));
        }

        return widest;
    }

    /// <summary>A token's place among those a line cannot break between.</summary>
    /// <param name="End">The first token after them.</param>
    /// <param name="IsLeft">
    /// Whether it is at the end of them and asks for no room there: a space, which is not on the line, or
    /// an edge of an element with nothing in it, which is on it either way.
    /// </param>
    readonly record struct Unbreakable(int End, bool IsLeft);

    /// <summary>
    /// For each token, the unbreakable run that starts there.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A run is the token plus every token after it that offers no break of its own, which is how
    /// a group that has to move together is recognised: an inline element's opening edge glued to
    /// the first word inside it, a word split across two elements, a word followed by the closing
    /// edge of the element it sat in and then a comma.
    /// </para>
    /// <para>
    /// Computed backwards in one pass rather than by looking ahead at each candidate, which would
    /// be quadratic in the length of a paragraph made entirely of glued tokens.
    /// </para>
    /// </remarks>
    static Unbreakable[] UnbreakableRuns(List<Token> tokens)
    {
        var runs = new Unbreakable[tokens.Count];

        // Whether nothing follows in the run that a space would be left standing before.
        var isLast = true;

        for (var index = tokens.Count - 1; index >= 0; index--)
        {
            var token = tokens[index];

            if (Ends(token))
            {
                runs[index] = new(index, false);
                isLast = true;
                continue;
            }

            var joins = index + 1 < tokens.Count &&
                        !Ends(tokens[index + 1]) &&
                        !Offers(tokens[index + 1]);

            isLast |= !joins;
            isLast &= token.Kind is TokenKind.Space or TokenKind.Edge || TakesNoRoom(token);

            runs[index] = new(
                joins ? runs[index + 1].End : index + 1,
                isLast && (Collapses(token) || token.IsHollow));
        }

        return runs;

        // A tab or a forced break is not content and ends the run rather than joining it. A tab in
        // particular must not be summed: its width field holds the stop spacing rather than an
        // advance, and adding that to a fit test measures nothing. A SPACE ends the run only where
        // it is an opportunity — inside a `nowrap` element it is content like any other, and a run
        // that stopped there would be measured short of the group that has to move together.
        static bool Ends(Token token) =>
            token.Kind is TokenKind.Break or TokenKind.Tab ||
            (token.Kind == TokenKind.Space &&
             token.Style.Wraps);

        static bool Offers(Token token) =>
            token.BreaksBefore ||
            token.GivesWay;
    }

    /// <summary>
    /// The min-content and max-content widths of <paramref name="items"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Measured from the same tokens line breaking uses, which is the point of putting it here
    /// rather than in <see cref="IntrinsicWidths"/>: a column sized from one set of measurements
    /// and filled by another would disagree with itself, and the disagreement would show as text
    /// overflowing a column that was supposedly wide enough.
    /// </para>
    /// <para>
    /// The maximum is the widest run between forced breaks. The minimum is the widest run between
    /// break OPPORTUNITIES, which is not the same as the widest word: under a non-wrapping
    /// white-space value a space is not an opportunity, so the whole run is unbreakable and the
    /// two measurements converge.
    /// </para>
    /// </remarks>
    /// <param name="items">The inline content to measure.</param>
    /// <param name="fonts">The faces available for measuring text.</param>
    /// <param name="beside">
    /// How much room the floats before the content take on each side, which its first line has to go beside.
    /// </param>
    /// <param name="containingHeight">The block's content height, where that is definite.</param>
    public static (float Min, float Max) Intrinsic(
        List<InlineItem> items,
        FontSet fonts,
        (float Left, float Right) beside = default,
        float? containingHeight = null)
    {
        var min = 0f;
        var max = 0f;
        var segment = new LineAdvance();
        var unbreakable = new LineAdvance();
        var started = false;

        // The spaces that count once something follows them, and how many of those a line would break at
        // or before.
        var pending = new List<Token>();
        var broken = 0;

        // What is before the last space, where nothing but edges has come after it. Those that stay on a
        // line that ends at the space go with it.
        LineAdvance? before = null;

        // The word that is the last thing so far.
        Token? last = null;

        // How much the floats that go beside the line take, which is all of those written on it, and the most
        // they have on the way to one that clears those before it.
        var (left, right) = beside;
        var most = left + right;

        foreach (var token in Tokenize(items, fonts, 0, measuring: true, containingHeight))
        {
            if (token is {Kind: TokenKind.Float, Box.Style: var floated})
            {
                if (floated.Clear is ClearKind.Left or ClearKind.Both)
                {
                    left = 0;
                }

                if (floated.Clear is ClearKind.Right or ClearKind.Both)
                {
                    right = 0;
                }

                if (floated.Float == FloatKind.Right)
                {
                    right += token.Width;
                }
                else
                {
                    left += token.Width;
                }

                most = Math.Max(most, left + right);
                min = Math.Max(min, token.MinWidth);
                continue;
            }

            if (TakesNoRoom(token))
            {
                if (token.BreaksBefore)
                {
                    Break();
                }

                continue;
            }

            if (token.Kind == TokenKind.Break)
            {
                LeaveSpaces();
                max = Math.Max(max, segment.Width + most);
                min = Math.Max(min, unbreakable.Width);
                left = 0;
                right = 0;
                most = 0;
                segment = new();
                unbreakable = new();
                started = false;
                continue;
            }

            if (before is {} text &&
                Stays(token))
            {
                text.Add(token);
                before = text;
                min = Math.Max(min, text.Width);

                if (pending.Count == 0)
                {
                    segment.Add(token);
                    continue;
                }

                if (broken == pending.Count)
                {
                    broken++;
                }

                pending.Add(token);
                continue;
            }

            if (token.Kind == TokenKind.Space)
            {
                // Leading white space collapses away and occupies nothing, exactly as it does when
                // a line is flushed — unless it is preserved, where it is content.
                if (!started &&
                    !token.Style.PreservesSpaces)
                {
                    continue;
                }

                // Only counts if a word follows it, unless it is preserved.
                pending.Add(token);
                before ??= unbreakable;

                if (token.Style.Wraps)
                {
                    // A break opportunity: it ends the current unbreakable run.
                    Break();
                }

                if (token.Style.PreservesSpaces)
                {
                    TakeSpaces();
                }

                started = true;
                continue;
            }

            // A break opportunity that is not a space — after a dash, or either side of an
            // atomic inline — ends the current unbreakable run exactly as a space does. Without
            // this the min-content width of a hyphenated word is the whole word, so a table column
            // is sized to hold text that layout would have broken and comes out too wide.
            if (token.BreaksBefore)
            {
                Break();
            }

            // An inline-block contributes its max-content width to the maximum and its
            // min-content width to the minimum, and so does an image. Every other token is unbreakable, so the one
            // number serves for both — unless the style lets a line break between any two letters, where the
            // minimum is the widest of those rather than the widest word.
            //
            // `break-word` deliberately does not do that: CSS
            // has it break a word that would otherwise overflow WITHOUT changing what the box asks
            // for, which is what keeps a table column from collapsing to one character wide the
            // moment the property is set on it.
            var floor = token.Kind is TokenKind.Box or TokenKind.Replaced
                ? token.MinWidth
                : token.Style.ShrinksWords
                    ? Narrowest(token)
                    : token.Width;

            TakeSpaces();
            before = null;
            segment.Add(token);
            unbreakable.Add(token, floor);
            started |= token.Kind != TokenKind.Edge;
            min = Math.Max(min, unbreakable.Width);
            last = token.Kind == TokenKind.Word ? token : null;
        }

        LeaveSpaces();
        return (Math.Max(min, unbreakable.Width), Math.Max(max, segment.Width + most));

        // The spaces waiting are left at the end of the line that a break here would make.
        void Break()
        {
            var width = unbreakable.Width;

            // The last word is by itself on the line that a break here makes, and has the hyphen where that is
            // what the line breaks at.
            if (last is {Style.ShrinksWords: false, Shaped: {} shaped} word &&
                pending.Count == 0)
            {
                width = LayoutGrid.Up(unbreakable.Unrounded + shaped.Kerning(word.TextEnd));

                if (word.HyphenAfter)
                {
                    width += Hyphen(word).Width;
                }
            }

            min = Math.Max(min, width);
            unbreakable = new();
            broken = pending.Count;
        }

        // The spaces waiting are at the end of a line, and the edges among them stay on it.
        void LeaveSpaces()
        {
            foreach (var token in pending)
            {
                if (token.Kind == TokenKind.Edge)
                {
                    segment.Add(token);
                }
            }

            pending.Clear();
            broken = 0;
            before = null;
        }

        void TakeSpaces()
        {
            for (var index = 0; index < pending.Count; index++)
            {
                segment.Add(pending[index]);

                if (index >= broken)
                {
                    unbreakable.Add(pending[index]);
                }
            }

            pending.Clear();
            broken = 0;
        }
    }

    /// <summary>
    /// Turns the block's inline items into breakable tokens, measuring each.
    /// </summary>
    static List<Token> Tokenize(
        List<InlineItem> items,
        FontSet fonts,
        float contentWidth,
        bool measuring = false,
        float? containingHeight = null)
    {
        var tokens = new List<Token>();

        // Whether a break is allowed BEFORE the next token emitted. It survives across items on
        // purpose: an element boundary is not an opportunity, so a word ending one inline element
        // and continuing in the next has to carry `false` over the join. At the start of a line there is
        // nothing to break after.
        var breakable = false;

        // The character before the next token, where whether a break is allowed is up to the two together, and
        // whether it is in an element with `word-break: break-all`. Its own element decides that, and not the
        // one after it.
        char? trailing = null;
        var cuts = false;

        // Whether what allowed it is in an element that wraps. It is enough for that or the next token to
        // be in one.
        var wraps = false;

        // Whether the last thing was a space that collapses. Another goes into it, in the next
        // element as much as in this one, and whatever padding stands between them.
        var spaced = false;

        // Whether the last thing was the edge that opens an element with something in it.
        var opened = false;

        // For each element that is open, whether there is nothing in it.
        var hollows = new Stack<bool>();

        ShapedItem?[] shaped = [];

        for (var position = 0; position < items.Count; position++)
        {
            var item = items[position];
            var face = fonts.Resolve(item.Style.FontFamilies, item.Style.FontWeight, item.Style.Italic);

            // Resolved once per item rather than once per token: the faces are the same for every
            // word the item produces, and resolving is a lookup through the whole family list.
            var backdrops = item.Backdrops is {Count: > 0} ancestors
                ? ancestors
                    .Select(_ => new InlineBackdrop(
                        _,
                        fonts.Resolve(_.FontFamilies, _.FontWeight, _.Italic)))
                    .ToArray()
                : null;

            if (item.IsEmpty)
            {
                tokens.Add(new(
                    item.Style,
                    face,
                    0,
                    TokenKind.Empty,
                    Link: item.Link,
                    Selector: item.Selector,
                    IsHollow: item.IsHollow,
                    Backdrops: backdrops,
                    Apart: item.Apart));
                continue;
            }

            if (item.Anchor is {} anchored)
            {
                tokens.Add(new(item.Style, face, 0, TokenKind.Anchor, Box: anchored, Backdrops: backdrops, Apart: item.Apart));
                continue;
            }

            if (item.Floated is {} floated)
            {
                tokens.Add(Floated(item, floated, face, fonts, contentWidth, measuring, containingHeight));
                continue;
            }

            // As at an opening edge, only with nothing to be on the line.
            if (item.IsOpening)
            {
                tokens.Add(new(item.Style, face, 0, TokenKind.Opening, BreaksBefore: Follows(position) && Wraps(item)));
                breakable = false;
                trailing = null;
                opened = true;
                continue;
            }

            // An inline element's opening or closing edge. It carries no text and takes the
            // advance its padding and border ask for, which is what pushes the words after it
            // along — the whole reason this is a layout concern rather than a painting one.
            if (item.Edge != InlineEdgeKind.None)
            {
                var leading = item.Edge == InlineEdgeKind.Leading;
                bool hollow;

                if (leading)
                {
                    hollow = IsHollow(position);
                    hollows.Push(hollow);
                }
                else
                {
                    // One opened in a block before this has something in it.
                    hollows.TryPop(out hollow);
                }

                // The horizontal margin is part of the advance and outside the border box, so it
                // is carried in the token's width and subtracted again when the box is placed.
                // CSS drops the VERTICAL margins on an inline element entirely, which is why only
                // this pair appears anywhere in the inline path.
                tokens.Add(new(
                    item.Style,
                    face,
                    leading
                        ? item.Style.MarginLeft.Resolve(contentWidth) +
                          item.Style.PaddingLeft.Resolve(contentWidth) + item.Style.BorderLeft
                        : item.Style.MarginRight.Resolve(contentWidth) +
                          item.Style.PaddingRight.Resolve(contentWidth) + item.Style.BorderRight,
                    TokenKind.Edge,
                    Link: item.Link,
                    Selector: item.Selector,
                    Backdrops: backdrops,
                    Apart: item.Apart,
                    BreaksBefore: leading && !hollow && Follows(position) && Wraps(item),
                    GivesWay: leading && !hollow && !Follows(position) && !opened && item.Style.Wraps && IsSpaced(position),
                    IsHollow: hollow,
                    Edge: item.Edge));

                // A line may break before the opening edge and never between it and the first word
                // inside, which would leave the padding stranded at the end of the line above. At the
                // closing edge it is the other way round: what could break before it breaks after it.
                if (leading && !hollow)
                {
                    breakable = false;
                    trailing = null;
                    opened = true;
                }

                continue;
            }

            if (!IsText(item))
            {
                opened = false;
            }

            if (item.ForcedBreak)
            {
                tokens.Add(new(
                    item.Style,
                    face,
                    0,
                    TokenKind.Break,
                    Link: item.Link,
                    Selector: item.Selector,
                    Backdrops: backdrops,
                    Apart: item.Apart));
                breakable = false;
                trailing = null;
                spaced = false;
                continue;
            }

            // A <wbr> produces no token at all. It says the next one may start a line, which is
            // exactly what `breakable` carries: the same variable a dash sets, so a <wbr> inside
            // a word behaves like a hyphen without drawing one.
            if (item.SoftBreak)
            {
                Offer(item);
                continue;
            }

            if (item.ListMarker is {} counter)
            {
                var (width, gap) = ListMarkers.Advance(item.Style, face, counter);

                tokens.Add(new(item.Style, face, width, TokenKind.Marker, BreaksBefore: true));

                if (gap is {} space)
                {
                    tokens.Add(new(item.Style, face, space, TokenKind.Space, Marker: MarkerPlacement.Inside));
                }

                breakable = false;
                trailing = null;
                spaced = gap is not null;
                continue;
            }

            if (item.Box is {} inline)
            {
                // Either side of an atomic inline is an opportunity, with or without a space —
                // measured, and the reason this is stated rather than inherited from `breakable`.
                tokens.Add(InlineBlock(item, inline, face, fonts, contentWidth, measuring, containingHeight) with
                {
                    BreaksBefore = item.Style.Wraps || Follows(position) && Wraps(item),
                    Backdrops = backdrops,
                    Apart = item.Apart
                });
                Offer(item);
                spaced = false;
                continue;
            }

            if (item.Image is {} image)
            {
                // An atomic inline: a box on the line rather than a run of glyphs. It breaks like
                // a word — a line can break before or after it, but never inside it. A marker's style
                // is the list item's, whose width and height are not its own.
                var (width, height) = item.Marker == MarkerPlacement.None
                    ? ReplacedSizing.Resolve(
                        item.Style,
                        image,
                        measuring ? null : contentWidth,
                        item.Style.SurroundX(contentWidth),
                        item.Style.SurroundY(contentWidth),
                        containingHeight)
                    : ListMarkers.Size(image, item.Style, fonts);

                // An atomic inline occupies its MARGIN box on the line and hangs the bottom of that
                // box on the baseline, so its whole box model counts — including the vertical
                // margins, which a non-replaced inline does not get. A marker image is not that
                // box: it is generated content with no element of its own, and takes its own width
                // plus the gap an outside marker leaves.
                var outerWidth = width + item.Style.SurroundX(contentWidth) +
                                 item.Style.MarginLeft.Resolve(contentWidth) +
                                 item.Style.MarginRight.Resolve(contentWidth);

                var outerHeight = height + item.Style.SurroundY(contentWidth) +
                                  item.Style.MarginTop.Resolve(contentWidth) +
                                  item.Style.MarginBottom.Resolve(contentWidth);

                var advance = item.Marker == MarkerPlacement.None
                    ? outerWidth
                    : width + ListMarkers.MarkerGap;

                var least = advance;

                if (measuring &&
                    item.Marker == MarkerPlacement.None)
                {
                    least += ReplacedSizing.Intrinsic(item.Style, image, containingHeight).Min - width;
                }

                tokens.Add(new(
                    item.Style, face, advance, TokenKind.Replaced, image,
                    item.Marker == MarkerPlacement.None ? outerHeight : height,
                    item.Selector, item.Link, MinWidth: least, BreaksBefore: item.Style.Wraps || Follows(position) && Wraps(item), Marker: item.Marker,
                    Backdrops: backdrops, Apart: item.Apart, Order: item.Order));
                Offer(item);
                spaced = false;
                continue;
            }

            if (position >= shaped.Length ||
                shaped[position] is null)
            {
                shaped = Shape(items, position, spaced, face, fonts, shaped);
            }

            // Where a piece of the text is in what was shaped, which is that much further on.
            var piece = shaped[position]!;
            var (text, conditional, runs, offset) = (piece.Text, piece.SoftHyphens, piece.Runs, piece.Offset);
            var index = 0;

            while (index < text.Length)
            {
                var character = text[index];

                if (character == '\n')
                {
                    // A newline in preformatted text ends a line without being an element, so it reports
                    // no rectangle — unlike the <br> above, which is one.
                    tokens.Add(new(item.Style, face, 0, TokenKind.Break, Link: item.Link));
                    breakable = false;
                    trailing = null;
                    opened = false;
                    spaced = false;
                    index++;
                    continue;
                }

                var start = index;

                // A tab advances to the next tab stop rather than to a width of its own, and where
                // that stop falls depends on how far along the line the tab sits — which is not
                // known here. So the token carries the STOP SPACING and its width is settled when
                // the line is being filled.
                //
                // Measured out of Chrome: the stops sit at multiples of `tab-size` space advances
                // from the line's start edge, and a tab already exactly on one advances to the
                // next rather than to nothing.
                if (character == '\t')
                {
                    index++;

                    var stop = At(runs, offset + start);

                    tokens.Add(new(
                        item.Style,
                        face,
                        item.Style.TabStop ??
                        item.Style.TabSize * (face.Advance(' ', item.Style.FontSize) + item.Style.LetterSpacing + item.Style.WordSpacing),
                        TokenKind.Tab,
                        Link: item.Link,
                        Selector: item.Selector,
                        Backdrops: backdrops,
                        Apart: item.Apart,
                        Shaped: stop.Shaped,
                        Drawn: stop.Face,
                        TextStart: offset + start - stop.Start,
                        TextEnd: offset + index - stop.Start,
                        Item: piece,
                        ItemStart: stop.Start,
                        Order: item.Order));

                    // A break opportunity, exactly as a space is, which is what lets `pre-wrap`
                    // wrap a tabulated line.
                    Offer(item);
                    opened = false;
                    spaced = false;
                    continue;
                }

                if (character == ' ')
                {
                    while (index < text.Length &&
                           text[index] == ' ')
                    {
                        index++;
                    }

                    // Preserved white space keeps its full run, since every space of it occupies
                    // the page. Collapsed white space arrives here already reduced to one, so the
                    // range is one character wide either way.
                    var end = item.Style.PreservesSpaces ? index : start + 1;

                    if (spaced &&
                        !item.Style.PreservesSpaces)
                    {
                        // The one it goes into is what a line breaks at, and an edge opened since is
                        // not left behind there.
                        if (!opened &&
                            item.Style.Wraps)
                        {
                            Offer(item);
                        }

                        continue;
                    }

                    opened = false;

                    spaced = !item.Style.PreservesSpaces;

                    var spaces = At(runs, offset + start);

                    tokens.Add(new(
                        item.Style,
                        face,
                        spaces.Shaped.Width(offset + start - spaces.Start, offset + end - spaces.Start),
                        TokenKind.Space,
                        Link: item.Link,
                        Selector: item.Selector,
                        Backdrops: backdrops,
                        Apart: item.Apart,
                        Shaped: spaces.Shaped,
                        Drawn: spaces.Face,
                        TextStart: offset + start - spaces.Start,
                        TextEnd: offset + end - spaces.Start,
                        Item: piece,
                        ItemStart: spaces.Start,
                        Generated: item.Generated,
                        Order: item.Order));

                    // Measured: nothing follows from a space where it cannot break the line itself, a word
                    // after the element included.
                    Offer(item);
                    breakable = item.Style.Wraps;
                    continue;
                }

                while (index < text.Length &&
                       text[index] is not (' ' or '\n' or '\t'))
                {
                    index++;
                }

                // One token per dash-terminated segment rather than one per word. Splitting here
                // rather than at the break itself keeps every width a sub-range of the one shaped
                // run, so the segments sum to exactly the width the whole word had and the kerning
                // across the dash survives.
                var segment = start;
                opened = false;
                spaced = false;
                breakable |= trailing is {} last && Breaks(cuts, last, text[start]);
                cuts = item.Style.CutsWords;

                // Each letter is a segment of its own under `break-all`, and the marks on one stay with it.
                var letters = cuts ? Letters(text) : null;

                for (var scan = start; scan < index; scan++)
                {
                    // Nothing follows a dash that ends the item's text, so it offers no break here
                    // — though it is still what `trailing` is, and the next item's first word
                    // can start a line. That is what makes `<span>page-</span><span>break</span>`
                    // break where `<span>page</span><span>break</span>` does not.
                    // A soft hyphen offers a break AFTER the character it followed, exactly as
                    // a real dash does — the difference being only whether the hyphen is drawn.
                    var soft = conditional?.Contains(scan + 1) == true;

                    if (scan + 1 >= index ||
                        (!soft && !Breaks(cuts, text[scan], text[scan + 1])) ||
                        (letters is not null && Array.BinarySearch(letters, scan + 1) < 0))
                    {
                        continue;
                    }

                    Word(segment, scan + 1, soft);
                    segment = scan + 1;
                }

                var hyphenated = conditional?.Contains(index) == true;

                Word(segment, index, hyphenated);
                breakable = hyphenated;
                trailing = text[index - 1];

                void Word(int from, int to, bool hyphenates)
                {
                    // One token per face the segment crosses, glued together: a change of face is
                    // not a break opportunity, so only the first carries `BreaksBefore` and only
                    // the last can hyphenate. With one run — every document whose text its own
                    // face covers — this is one token, exactly as it was.
                    var first = true;

                    foreach (var run in runs)
                    {
                        var head = Math.Max(offset + from, run.Start);
                        var tail = Math.Min(offset + to, run.End);

                        if (head >= tail)
                        {
                            continue;
                        }

                        tokens.Add(new(
                            item.Style,
                            face,
                            run.Shaped.Width(head - run.Start, tail - run.Start),
                            TokenKind.Word,
                            Link: item.Link,
                            Selector: item.Selector,
                            Shaped: run.Shaped,
                            Drawn: run.Face,
                            TextStart: head - run.Start,
                            TextEnd: tail - run.Start,
                            Item: piece,
                            ItemStart: run.Start,
                            BreaksBefore: first &&
                                          breakable &&
                                          Wraps(item),
                            Backdrops: backdrops,
                            Apart: item.Apart,
                            HyphenAfter: hyphenates &&
                                         tail == offset + to,
                            Generated: item.Generated,
                            Order: item.Order));

                        first = false;
                    }

                    // A run of dashes therefore offers a break after each one, and greedy line
                    // breaking takes the last that fits — which is how `a--b` keeps both dashes on
                    // the line above rather than carrying the second one down.
                    Offer(item);
                }
            }
        }

        LeaveLastSpace(tokens);
        return tokens;

        // Whether an item is where a line that may break does.
        bool Wraps(InlineItem item) =>
            wraps || item.Style.Wraps;

        // Whether a line may start with what an item that is not text begins, which for the edge that opens
        // an element is the text after it.
        bool Follows(int position)
        {
            if (trailing is not {} last)
            {
                return breakable;
            }

            for (var index = position; index < items.Count; index++)
            {
                var item = items[index];

                if (IsText(item) &&
                    item.Text.Length > 0)
                {
                    return breakable || Breaks(cuts, last, item.Text[0] == ' ' ? 'a' : item.Text[0]);
                }

                if (!item.TakesNoRoom &&
                    item.Edge == InlineEdgeKind.None)
                {
                    break;
                }
            }

            return breakable || Breaks(cuts, last, 'a');
        }

        // Lets a line start with whatever comes after an item.
        void Offer(InlineItem item)
        {
            breakable = true;
            trailing = null;
            wraps = item.Style.Wraps;
        }

        // Whether nothing comes between the edge that opens an element and the one that closes it but
        // white space that collapses.
        bool IsHollow(int opening)
        {
            var depth = 0;

            for (var index = opening; index < items.Count; index++)
            {
                var item = items[index];

                if (item.Edge == InlineEdgeKind.Leading)
                {
                    depth++;
                }
                else if (item.Edge == InlineEdgeKind.Trailing)
                {
                    depth--;

                    if (depth == 0)
                    {
                        return true;
                    }
                }
                else if (!item.TakesNoRoom &&
                         !(IsText(item) && !item.Style.PreservesSpaces && item.Text is "" or " "))
                {
                    return false;
                }
            }

            return false;
        }

        // Whether the edge that opens an element has a space straight after it, or after those of the
        // elements that start with it.
        bool IsSpaced(int opening)
        {
            for (var index = opening + 1; index < items.Count; index++)
            {
                if (items[index] is {TakesNoRoom: false, Edge: not InlineEdgeKind.Leading} item)
                {
                    return !spaced &&
                           IsText(item) &&
                           !item.Style.PreservesSpaces &&
                           item.Text.StartsWith(' ');
                }
            }

            return false;
        }
    }

    /// <summary>
    /// Lays out one <c>inline-block</c> and measures it as a token.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Laid out here rather than in <see cref="BlockLayout"/> because the line cannot be filled
    /// until the box's size is known, and its size is a whole layout of its own. It gets a fresh
    /// <see cref="FloatContext"/> by taking the default: an inline-block establishes its own block
    /// formatting context, so it sees no float from outside and grows to contain those inside it.
    /// </para>
    /// <para>
    /// Sized to the containing block's width rather than to the band left beside a float, which
    /// is the same approximation an inline image gets and for the same reason: tokenising happens
    /// once, before any line has been opened, and which band the box lands in is not yet known.
    /// </para>
    /// <para>
    /// The box is moved so its MARGIN box starts at the origin, which is what lets
    /// <see cref="Flush"/> place it with a single translate rather than carrying the margins
    /// through to the call site.
    /// </para>
    /// </remarks>
    static Token InlineBlock(
        InlineItem item,
        LayoutBox box,
        FontFace face,
        FontSet fonts,
        float contentWidth,
        bool measuring,
        float? containingHeight)
    {
        var style = box.Style;
        var marginLeft = style.MarginLeft.Resolve(contentWidth);
        var marginRight = style.MarginRight.Resolve(contentWidth);
        var marginTop = style.MarginTop.Resolve(contentWidth);
        var marginBottom = style.MarginBottom.Resolve(contentWidth);
        var horizontal = marginLeft + marginRight;

        var (minimum, maximum) = IntrinsicWidths.Measure(box, fonts, containingHeight);

        if (measuring)
        {
            // The intrinsic pass wants both extremes and no layout: it runs to decide a column's
            // width, so laying the box out now would size it against a width nobody has settled.
            return new(
                item.Style, face, maximum + horizontal, TokenKind.Box,
                Selector: item.Selector, Link: item.Link, MinWidth: minimum + horizontal);
        }

        // Always an assigned width, never the ordinary horizontal resolution: that path reads
        // `margin: auto` as a request to centre, which is what it means for a block in flow and
        // not what it means here — an auto margin on an inline-block is zero.
        var assigned = BlockLayout.ShrinkToFit(box, contentWidth, fonts, containingHeight) ??
                       Declared(style, contentWidth);

        // The containing height goes down with the width, so an inline-block's own percentage
        // height resolves against the block that holds the line — measured: a 50% one inside a
        // 200px frame is 100px, and its contents then see that as a definite height in turn.
        var height = BlockLayout.Layout(
            box,
            0,
            0,
            contentWidth,
            fonts,
            assigned,
            containingHeight: containingHeight);

        box.Translate(marginLeft - box.BorderBox.X, marginTop - box.BorderBox.Y);

        return new(
            item.Style,
            face,
            box.BorderBox.Width + horizontal,
            TokenKind.Box,
            Height: height + marginTop + marginBottom,
            Selector: item.Selector,
            Link: item.Link,
            Box: box,
            Baseline: BoxBaseline.Last(box) ?? height + marginTop + marginBottom,
            MinWidth: minimum + horizontal);
    }

    /// <summary>
    /// The border-box width a declared <c>width</c> asks for, or null when it is auto or on a table,
    /// which works its own out.
    /// </summary>
    static float? Declared(ComputedStyle style, float containingWidth)
    {
        if (style.Display != DisplayKind.Table &&
            style.Width.ResolveOrNull(containingWidth) is { } width)
        {
            // Under `border-box` the declaration is already the border box, and a declaration
            // narrower than the surround leaves the box as narrow as its own padding allows.
            var surround = style.SurroundX(containingWidth);
            return BlockLayout.Clamp(style.ContentSize(width, surround), style, containingWidth, surround) + surround;
        }

        return null;
    }

    /// <summary>
    /// Turns the accumulated tokens into a line, positions its runs, and advances
    /// <paramref name="y"/> past it.
    /// </summary>
    static void Flush(
        LayoutBox box,
        List<Token> tokens,
        float width,
        Band band,
        (float X, float Y) origin,
        FontSet fonts,
        ref float y,
        bool forced,
        Token? endedBy,
        int closed)
    {
        // `text-align-last` decides the last line of the block and the line before a forced
        // break, which is exactly what `forced` marks. Its `auto` hands the decision back to
        // `text-align` with the one carve-out CSS makes for it: the last line of a justified block
        // aligns to the start edge rather than being stretched. A declared value replaces the whole
        // of that rule, which is what lets `text-align-last: justify` stretch the line the default
        // exempts.
        var alignment = forced
            ? box.Style.TextAlignLast ??
              (box.Style.TextAlign == TextAlignKind.Justify ? TextAlignKind.Left : box.Style.TextAlign)
            : box.Style.TextAlign;

        if (alignment == TextAlignKind.Justify)
        {
            tokens = Stretched(tokens);
        }

        var lastContent = tokens.FindLastIndex(
            _ => _.Kind is TokenKind.Word or TokenKind.Edge or TokenKind.Tab || IsAtomic(_.Kind));

        // A soft hyphen renders only where the break actually falls on it, which is the whole of
        // what distinguishes it from a dash already in the text. The line it ends grows by the
        // hyphen's advance, so alignment measures the line as it will be drawn.
        TextRun? hyphen = !forced &&
                          lastContent >= 0 &&
                          tokens[lastContent].HyphenAfter
            ? Hyphen(tokens[lastContent])
            : null;

        if (hyphen is {} drawn)
        {
            width += drawn.Width;
        }

        var line = new LineBox();
        var (root, levels, ended) = Align(box, tokens, endedBy, fonts);
        var above = root.Above;
        var height = above + root.Below;

        // The line box is the BAND, not the content box: beside a float a line starts where the
        // float ends and is only as wide as what is left. Alignment follows from that — a
        // right-aligned line beside a left float ends at the content edge but begins inside the
        // band, which is measurably what a browser does rather than an interpretation of it.
        line.Bounds = new(band.Left, y, band.Width, height);
        line.Baseline = above;

        var x = band.Left + Slack(alignment, band.Width - width);
        line.Start = x;

        var gaps = alignment == TextAlignKind.Justify ? Gaps(tokens) : [];
        var extra = ExtraSpacePerGap(gaps, band.Width - width);

        // Adjacent tokens sharing a style become one run: fewer glyph draws, and the painted text
        // stays one selectable unit in the PDF.
        var runStart = 0;
        var reached = new LineAdvance();
        var start = x;

        // Where the content before the break stops, if one ended the line.
        var stop = x;

        while (runStart < tokens.Count)
        {
            if (runStart == tokens.Count - closed)
            {
                stop = x;
            }

            // An image is not text, so it interrupts the run rather than joining it. Its bottom
            // edge sits on the baseline.
            if (tokens[runStart] is {Kind: TokenKind.Replaced, Image: {} image} replaced)
            {
                // The token's extent is the MARGIN box; the rectangle recorded is the BORDER box,
                // which is what the browser reports and what the background and border paint into.
                // A marker image has no such box, so its two edges are zero and the two agree.
                var ordinary = replaced.Marker == MarkerPlacement.None;
                var style = replaced.Style;

                var marginLeft = ordinary ? style.MarginLeft.Resolve(band.Width) : 0;
                var marginTop = ordinary ? style.MarginTop.Resolve(band.Width) : 0;
                var marginRight = ordinary ? style.MarginRight.Resolve(band.Width) : 0;
                var marginBottom = ordinary ? style.MarginBottom.Resolve(band.Width) : 0;

                var outer = new Rect(
                    x + marginLeft,
                    y + above + levels[runStart].Offset - replaced.Height + marginTop,
                    ordinary ? replaced.Width - marginLeft - marginRight : replaced.Width - ListMarkers.MarkerGap,
                    replaced.Height - marginTop - marginBottom);

                var insetLeft = ordinary ? style.BorderLeft + style.PaddingLeft.Resolve(band.Width) : 0;
                var insetTop = ordinary ? style.BorderTop + style.PaddingTop.Resolve(band.Width) : 0;
                var insetRight = ordinary ? style.BorderRight + style.PaddingRight.Resolve(band.Width) : 0;
                var insetBottom = ordinary ? style.BorderBottom + style.PaddingBottom.Resolve(band.Width) : 0;

                On(replaced, levels[runStart]).Line.Images.Add(new(
                    image,
                    outer,
                    new(
                        outer.X + insetLeft,
                        outer.Y + insetTop,
                        Math.Max(0, outer.Width - insetLeft - insetRight),
                        Math.Max(0, outer.Height - insetTop - insetBottom)),
                    replaced.Selector,
                    style,
                    ordinary,
                    replaced.Order));

                Mark(replaced, levels[runStart]);
                Pass(runStart);
                runStart++;
                continue;
            }

            // A tab is pure advance. It carries a Shaped range like any other token, so without
            // this it would join the run beside it and the tab character would be drawn as a glyph
            // — with the run's summed width and the glyph's own advance disagreeing, which shifts
            // every glyph after it inside the same run.
            if (tokens[runStart].Kind == TokenKind.Tab)
            {
                Mark(tokens[runStart], levels[runStart], extra * Gap(runStart));
                Pass(runStart);
                runStart++;
                continue;
            }

            // An `inside` marker and the space after it, which `ListMarkers` draws.
            if (tokens[runStart] is {Kind: TokenKind.Marker} or {Kind: TokenKind.Space, Marker: MarkerPlacement.Inside})
            {
                Pass(runStart);
                runStart++;
                continue;
            }

            // One that was inline-level goes here on the line, level with the top of it. Any other goes
            // under the line, or at the top of it with nothing before it there. Measured.
            if (tokens[runStart] is {Kind: TokenKind.Anchor, Box: {} anchored})
            {
                var isUnder = tokens.Take(runStart).Any(_ => _.Kind != TokenKind.Edge && !TakesNoRoom(_));

                anchored.StaticPosition = anchored.Style.WasInline
                    ? (origin.X + x, origin.Y + y)
                    : (origin.X, origin.Y + y + (isUnder ? height : 0));

                // An element it is placed against is on this line, whether or not anything else in it is.
                if (tokens[runStart] is {Apart: {} against} inside)
                {
                    var (holder, around) = Share(line, against, new(x, y + above, 0, 1), inside.Backdrops);
                    var bounds = InlineMetrics.Reframe(new(x, 0, 0, 0), inside.Style, inside.Face, y + above);

                    holder.Marks.Add(new(null, bounds, y + above, around));
                }

                runStart++;
                continue;
            }

            if (tokens[runStart].Kind == TokenKind.Empty)
            {
                Mark(tokens[runStart], levels[runStart]);
                runStart++;
                continue;
            }

            if (tokens[runStart] is {Kind: TokenKind.Edge} edge)
            {
                var baseline = y + above + levels[runStart].Offset;
                var (top, bottom) = InlineMetrics.Extent(edge.Style, edge.Face, baseline);

                // The margin is advance and nothing else: it sits outside the border box, before
                // it at the opening edge and after it at the closing one.
                var margin = edge.Edge == InlineEdgeKind.Leading
                    ? edge.Style.MarginLeft.Resolve(0)
                    : 0;

                var surround = edge.Width - (edge.Edge == InlineEdgeKind.Leading
                    ? edge.Style.MarginLeft.Resolve(0)
                    : edge.Style.MarginRight.Resolve(0));

                var (holder, around) = On(edge, levels[runStart], edge.Width);

                holder.Edges.Add(new(
                    edge.Style,
                    edge.Face,
                    new(x + margin, top, surround, bottom - top),
                    edge.Edge,
                    edge.Selector,
                    baseline,
                    around));

                Pass(runStart);
                runStart++;
                continue;
            }

            // An inline-block was laid out with its margin box at the origin, so one translate
            // puts the whole tree where the line wants it: its own baseline onto the line's.
            if (tokens[runStart] is {Kind: TokenKind.Box, Box: {} inline} atomic)
            {
                inline.Translate(x, y + above + levels[runStart].Offset - atomic.Baseline);
                On(atomic, levels[runStart]).Line.Boxes.Add(inline);

                Mark(atomic, levels[runStart]);
                Pass(runStart);
                runStart++;
                continue;
            }

            var runEnd = runStart;
            while (runEnd + 1 < tokens.Count &&
                   !IsAtomic(tokens[runEnd + 1].Kind) &&
                   // A tab's text range is contiguous with the words either side of it, so without
                   // this it joins their run and the tab CHARACTER is drawn — at the glyph's own
                   // advance rather than at the distance to the tab stop, which moves every glyph
                   // after it inside the same run.
                   tokens[runEnd + 1].Kind != TokenKind.Tab &&
                   tokens[runEnd + 1].Link == tokens[runStart].Link &&
                   ReferenceEquals(tokens[runEnd + 1].Style, tokens[runStart].Style) &&
                   // Two runs under different inline ancestors paint different backgrounds, so
                   // merging them would put one element's highlight behind the other's text.
                   ReferenceEquals(tokens[runEnd + 1].Backdrops, tokens[runStart].Backdrops) &&
                   tokens[runEnd + 1].Selector == tokens[runStart].Selector &&
                   // Only tokens contiguous within one shaped run can be joined: their glyph
                   // ranges are adjacent slices of the same array, and merging across a gap
                   // would silently swallow whatever sat between them.
                   ReferenceEquals(tokens[runEnd + 1].Shaped, tokens[runStart].Shaped) &&
                   ReferenceEquals(tokens[runEnd + 1].Item, tokens[runStart].Item) &&
                   tokens[runEnd + 1].TextStart == tokens[runEnd].TextEnd &&
                   // What is widened to justify the line is not as wide as its glyphs.
                   (extra == 0 || Gap(runEnd) + Gap(runEnd + 1) == 0))
            {
                runEnd++;
            }

            // A piece goes on where its own glyphs have got to, and what comes after it where that is
            // rounded up to.
            var goesOn = reached.Continues(tokens[runStart]);

            if (goesOn)
            {
                x = start + reached.Unrounded;
            }

            var left = x;

            for (var index = runStart; index <= runEnd; index++)
            {
                Pass(index);
            }

            // One that goes on in another run ends where the rest of it starts.
            var right = x;

            if (runEnd + 1 < tokens.Count &&
                reached.Continues(tokens[runEnd + 1]))
            {
                right = start + reached.Unrounded;
            }

            var (glyphs, runText) = tokens[runStart].Shaped is {} shaped
                ? shaped.Slice(tokens[runStart].TextStart, tokens[runEnd].TextEnd)
                : ([], "");

            var (share, enclosing) = On(tokens[runStart], levels[runStart], right - left, left);

            share.Runs.Add(new(
                runText,
                tokens[runStart].Style,
                tokens[runStart].Drawn ?? tokens[runStart].Face,
                left,
                y + above + levels[runStart].Offset,
                right - left,
                tokens[runStart].Link,
                glyphs,
                tokens[runStart].Selector,
                enclosing,
                tokens[runStart].Generated,
                tokens[runStart].Order,
                tokens[runStart].Face,
                goesOn));

            runStart = runEnd + 1;
        }

        if (closed == 0)
        {
            stop = x;
        }

        if (hyphen is {} trailing)
        {
            var (share, enclosing) = On(tokens[lastContent], levels[lastContent], trailing.Width);

            share.Runs.Add(trailing with
            {
                X = x,
                Y = y + above + levels[lastContent].Offset,
                Backdrops = enclosing
            });
        }

        // The <br> that ended the line, where the line stopped and as tall as the text of the element
        // it is in. Measured: Chrome puts it at the end of the content rather than at the band's
        // edge, so an empty line reports it at the start and a centred one at the end of the centred
        // text.
        if (endedBy is {Selector: {} selector} token)
        {
            var size = ended.Style.FontSize;
            var ascent = ended.Face.Ascent(size);

            On(token, ended).Line.Breaks.Add(new(
                selector,
                new(stop, y + above + ended.Offset - ascent, 0, ascent + ended.Face.Descent(size))));

            Mark(token, ended);
        }

        box.Lines.Add(line);
        y += height;
        return;

        void Pass(int index)
        {
            var token = tokens[index];

            reached.Add(token, token.Width + extra * Gap(index));
            x = start + reached.Width;
        }

        int Gap(int index)
        {
            if (index < gaps.Length)
            {
                return gaps[index];
            }

            return 0;
        }

        // At the element's own baseline, wherever `vertical-align` has put the image in it. An empty
        // element has only itself to say where it is.
        void Mark(Token token, InlineLevel level, float wider = 0)
        {
            // Text in the block itself is in no element, a tab included.
            var isOwn = token.Kind == TokenKind.Empty ||
                        (token.Kind == TokenKind.Tab && token.Selector is not null);

            if (token.Backdrops is null &&
                !isOwn)
            {
                return;
            }

            var width = token.Width + wider;
            var baseline = line.Bounds.Y + above + level.Offset;
            var (holder, around) = On(token, level, width);

            if (around is null &&
                IsAtomic(token.Kind))
            {
                return;
            }

            holder.Marks.Add(new(
                token.Selector,
                InlineMetrics.Reframe(new(x, 0, width, 0), token.Style, token.Face, baseline),
                baseline,
                around,
                isOwn ? new(token.Style, token.Face) : null));
        }

        // The line that goes on, which is another one inside an element that is painted apart. With no
        // width it is only asked which.
        (LineBox Line, IReadOnlyList<InlineBackdrop>? Around) On(
            Token token,
            InlineLevel level,
            float? width = null,
            float? from = null)
        {
            if (width is {} taken)
            {
                return Share(
                    line,
                    token.Apart,
                    new(from ?? x, line.Bounds.Y + above + level.Offset, taken, 1),
                    Around(token, level));
            }

            return (Share(line, token.Apart, default, null).Line, null);
        }
    }

    /// <summary>How tall the line box holding <paramref name="line"/> comes out.</summary>
    static float LineHeight(LayoutBox box, FilledLine line, FontSet fonts)
    {
        var root = Align(box, line.Tokens, line.EndedBy, fonts).Root;

        return root.Above + root.Below;
    }

    /// <summary>
    /// How much to widen each space so a justified line reaches both edges.
    /// </summary>
    static float ExtraSpacePerGap(int[] gaps, float slack)
    {
        var count = gaps.Sum();

        if (slack <= 0 ||
            count == 0)
        {
            return 0;
        }

        return slack / count;
    }

    /// <summary>
    /// How many times a justified line can be widened at each of its tokens.
    /// </summary>
    /// <remarks>
    /// The spaces at the end are as wide as they were, and of what is before those the last is too,
    /// where it is a tab or a no-break space. All of this is measured.
    /// </remarks>
    static int[] Gaps(List<Token> tokens)
    {
        var gaps = new int[tokens.Count];
        var last = tokens.FindLastIndex(_ => _.Kind is not (TokenKind.Space or TokenKind.Edge) && !TakesNoRoom(_));

        for (var index = 0; index <= last; index++)
        {
            gaps[index] = Gaps(tokens[index]);
        }

        if (last >= 0 &&
            gaps[last] > 0)
        {
            gaps[last]--;
        }

        return gaps;
    }

    /// <summary>
    /// How many times a justified line can be widened at a token.
    /// </summary>
    /// <remarks>
    /// Once for every space there is, of those a preserving value keeps as much as of any others, and
    /// once for a tab and for a no-break space.
    /// </remarks>
    static int Gaps(Token token)
    {
        if (token is {Kind: TokenKind.Tab} or {Kind: TokenKind.Space, Marker: MarkerPlacement.Inside})
        {
            return 1;
        }

        if (token.Kind == TokenKind.Space ||
            IsHeld(token))
        {
            return token.TextEnd - token.TextStart;
        }

        return 0;
    }

    /// <summary>Whether a token is no-break spaces and nothing else, which <see cref="Stretched"/> makes one.</summary>
    static bool IsHeld(Token token) =>
        token is {Kind: TokenKind.Word, Shaped: {} shaped} &&
        shaped.Text[token.TextStart] == NoBreakSpace;

    /// <summary>
    /// The tokens of a line with the no-break spaces in its words apart from the rest of them, what is
    /// after one starting further along on a justified line.
    /// </summary>
    static List<Token> Stretched(List<Token> tokens)
    {
        if (!tokens.Any(_ => _ is {Kind: TokenKind.Word, Shaped: {} shaped} &&
                             shaped.Text.AsSpan(_.TextStart, _.TextEnd - _.TextStart).Contains(NoBreakSpace)))
        {
            return tokens;
        }

        var stretched = new List<Token>();

        foreach (var token in tokens)
        {
            if (token is not {Kind: TokenKind.Word, Shaped: {} shaped})
            {
                stretched.Add(token);
                continue;
            }

            var start = token.TextStart;

            for (var end = start + 1; end <= token.TextEnd; end++)
            {
                if (end < token.TextEnd &&
                    shaped.Text[end] == NoBreakSpace == (shaped.Text[start] == NoBreakSpace))
                {
                    continue;
                }

                stretched.Add(token with
                {
                    TextStart = start,
                    TextEnd = end,
                    Width = shaped.Width(start, end),
                    HyphenAfter = token.HyphenAfter && end == token.TextEnd
                });

                start = end;
            }
        }

        return stretched;
    }

    const char NoBreakSpace = '\u00a0';

    enum TokenKind
    {
        Word,
        Space,
        Break,

        /// <summary>An image, which occupies a box rather than glyphs.</summary>
        Replaced,

        /// <summary>An <c>inline-block</c>, which occupies a box holding a tree of its own.</summary>
        Box,

        /// <summary>
        /// One end of an inline element carrying padding or a border: no glyphs, and the advance
        /// that surround asks for.
        /// </summary>
        Edge,

        /// <summary>An inline element with nothing in it, which takes no room.</summary>
        Empty,

        /// <summary>
        /// A preserved tab, whose width is the distance to the next tab stop and so is not known
        /// until the line it sits on is being filled.
        /// </summary>
        Tab,

        /// <summary>Where an absolutely positioned box was written, which takes no room.</summary>
        Anchor,

        /// <summary>
        /// Where a float was written, which takes no room on the line and leaves the line less of it.
        /// </summary>
        Float,

        /// <summary>
        /// Where an element with no edge of its own opens, before something that takes no room. A line breaks
        /// here and not after that.
        /// </summary>
        Opening,

        /// <summary>An <c>inside</c> list marker, which is drawn from somewhere else.</summary>
        Marker
    }

    /// <summary>
    /// Whether a token is an atomic inline: one unbreakable box on the line, interrupting the run
    /// of glyphs around it rather than joining it.
    /// </summary>
    static bool IsAtomic(TokenKind kind) =>
        kind is TokenKind.Replaced or TokenKind.Box;

    /// <summary>One measured, unbreakable piece of a line.</summary>
    /// <remarks>
    /// <c>Width</c> is the token's advance, and for an atomic inline it is the MARGIN box: a
    /// horizontal margin holds the text around it away exactly as the box itself does.
    /// <c>Height</c> is the margin box too.
    ///
    /// <c>Baseline</c> is where an <c>inline-block</c> aligns, measured down from the top of its
    /// margin box. CSS 2.1 §10.8.1 puts it on the baseline of the box's LAST in-flow line, or on
    /// its bottom margin edge when it has none — which is what makes an empty one, or one holding
    /// nothing but an image, sit on the line the way an image does.
    ///
    /// <c>MinWidth</c> is an <c>inline-block</c>'s min-content width, which is not derivable from
    /// <c>Width</c>: the box has already been sized to the room available, and
    /// <see cref="Intrinsic"/> needs to know how far it could be squeezed.
    ///
    /// <c>BreaksBefore</c> is whether a line may START at this token. It is false for the ordinary
    /// case of one word following another with nothing between them, which is what stops a word
    /// split across two inline elements from breaking at the join.
    ///
    /// <c>GivesWay</c> is set on an opening edge with a space straight after it. The line breaks at that
    /// space, unless the edge is what there is no room for: then it breaks before the edge.
    ///
    /// <c>IsHollow</c> is set on both edges of an element with nothing in it, and on one with no edges
    /// where nothing out of flow is in it either.
    /// </remarks>
    readonly record struct Token(
        ComputedStyle Style,
        FontFace Face,
        float Width,
        TokenKind Kind,
        ImageData? Image = null,
        float Height = 0,
        string? Selector = null,
        AnchorLink? Link = null,
        ShapedText? Shaped = null,
        FontFace? Drawn = null,
        int TextStart = 0,
        int TextEnd = 0,
        ShapedItem? Item = null,
        int ItemStart = 0,
        LayoutBox? Box = null,
        float Baseline = 0,
        float MinWidth = 0,
        bool BreaksBefore = false,
        bool GivesWay = false,
        bool IsHollow = false,
        bool HyphenAfter = false,
        bool Generated = false,
        MarkerPlacement Marker = MarkerPlacement.None,
        IReadOnlyList<InlineBackdrop>? Backdrops = null,
        InlineEdgeKind Edge = InlineEdgeKind.None,
        LayoutBox? Apart = null,
        int Order = 0);
}

/// <summary>
/// The horizontal room available to one line, relative to its block content box.
/// </summary>
/// <param name="Left">Offset of the line box from the content box left edge.</param>
/// <param name="Width">How wide the line box is.</param>
/// <remarks>
/// Without floats this is always (0, contentWidth). With them it is what the floats beside this
/// particular line have left over, which differs line by line down the same block.
/// </remarks>
readonly record struct Band(float Left, float Width);
