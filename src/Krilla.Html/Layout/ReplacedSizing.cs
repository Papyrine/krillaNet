/// <summary>
/// Sizes a replaced element — one whose content comes from outside CSS, which here means an image.
/// </summary>
/// <remarks>
/// <para>
/// Replaced elements size differently from everything else, and the difference is the aspect
/// ratio. An ordinary block with <c>width: auto</c> fills its container; an image with
/// <c>width: auto</c> uses its own intrinsic width. Specify one dimension and the other follows
/// from the ratio, which is why <c>width: 100%</c> on a photograph scales it rather than
/// stretching it.
/// </para>
/// <para>
/// CSS 2.1 §10.3.2 and §10.4. The min/max pass is the part most implementations get subtly wrong:
/// clamping either dimension has to rescale the other where neither was given, or a constrained
/// image distorts. <c>image/limits</c> measures it.
/// </para>
/// </remarks>
static class ReplacedSizing
{
    /// <summary>
    /// The content size for <paramref name="image"/> under <paramref name="style"/>.
    /// </summary>
    /// <param name="style">The element's resolved style.</param>
    /// <param name="image">The image being sized.</param>
    /// <param name="containing">
    /// The containing block's content width, which a percentage resolves against. NOT the width
    /// left after this element's own padding and border: a percentage width on a replaced element
    /// is a share of its container, and subtracting the element's own surround first makes a
    /// padded image narrower than an unpadded one asking for the same share. Measured — Chrome
    /// gives a `width: 50%` image in a 600px block 300px of picture whatever padding it carries.
    ///
    /// Null when the container is being sized from the image, which makes a percentage width
    /// <c>auto</c> and a percentage limit no limit.
    /// </param>
    /// <param name="surroundX">
    /// The element's own horizontal padding and border, which <c>box-sizing: border-box</c> takes
    /// out of a declared width. The ratio then applies to what is LEFT of it: an image declared
    /// 100px wide with 15px of surround is 100px on the page and 70px of picture.
    /// </param>
    /// <param name="surroundY">
    /// The vertical pair, which the same rule takes out of a declared height. It has to be its own
    /// argument rather than reusing <paramref name="surroundX"/>: the two differ the moment the
    /// padding is not uniform, and a declared height deflated by the horizontal surround feeds a
    /// wrong number straight into the aspect ratio, so the WIDTH comes out wrong as well.
    /// </param>
    /// <param name="containingHeight">
    /// The containing block's content height when that is definite, which a percentage height is a
    /// part of. Null makes such a height <c>auto</c>, as it does for any other box.
    /// </param>
    /// <param name="givenWidth">
    /// The content width a flex container settled on, in place of the declared one. The height still
    /// follows from it by the ratio, which is what keeps a picture stretched across a column in
    /// proportion.
    /// </param>
    /// <param name="givenHeight">The same on the other axis.</param>
    public static (float Width, float Height) Resolve(
        ComputedStyle style,
        ImageData image,
        float? containing,
        float surroundX,
        float surroundY,
        float? containingHeight = null,
        float? givenWidth = null,
        float? givenHeight = null)
    {
        if (givenWidth is {} settledWidth &&
            givenHeight is {} settledHeight)
        {
            return (settledWidth, settledHeight);
        }

        var ratio = image.Ratio;

        // A ratio the stylesheet gave is of the box `box-sizing` names, where the picture's own is
        // always of the picture. Everything below is in terms of whichever box that is.
        var (outsideX, outsideY) = (0f, 0f);

        if (style.AspectRatio > 0)
        {
            ratio = style.AspectRatio;
            (outsideX, outsideY) = RatioSizing.Outside(style, surroundX, surroundY);
        }

        var width = (givenWidth ?? BlockLayout.Definite(style.Width, containing, style, surroundX)) + outsideX;
        var height = (givenHeight ?? BlockLayout.Definite(style.Height, containingHeight, style, surroundY)) + outsideY;

        var minWidth = BlockLayout.Definite(style.MinWidth, containing, style, surroundX) + outsideX ?? 0;
        var minHeight = BlockLayout.Definite(style.MinHeight, containingHeight, style, surroundY) + outsideY ?? 0;

        // A minimum above its own maximum wins, which is the order CSS specifies.
        var maxWidth = Math.Max(
            minWidth,
            BlockLayout.Definite(style.MaxWidth, containing, style, surroundX) + outsideX ?? float.PositiveInfinity);
        var maxHeight = Math.Max(
            minHeight,
            BlockLayout.Definite(style.MaxHeight, containingHeight, style, surroundY) + outsideY ?? float.PositiveInfinity);

        // The size the picture has when nothing gives it one. A ratio from the stylesheet keeps the
        // width and replaces the height.
        var (ownWidth, ownHeight) = (image.Width + outsideX, image.Height);

        if (!image.HasIntrinsicSize)
        {
            // An SVG declaring only a viewBox, whose root width and height default to 100%. The
            // percentage resolves against the containing block, and the height follows the ratio
            // because the containing block has no definite height for the second percentage to
            // resolve against. Measured — `image/svg`'s #viewbox row is 816 wide in Chrome and its
            // #inline row is 400, each the full content width of its own container, inline and
            // block-level alike.
            ownWidth = (containing ?? Unsized(style)) + outsideX;
            ownHeight = ownWidth / ratio ?? ownHeight;
        }
        else if (style.AspectRatio > 0)
        {
            ownHeight = ownWidth / style.AspectRatio;
        }

        var size = (width, height) switch
        {
            (float given, float tall) => (LimitWidth(given), LimitHeight(tall)),

            // One dimension given: it takes its own limits, the other follows from the ratio, which
            // is what keeps a scaled image from distorting, and then takes its own in turn. With no
            // ratio to follow, fall back to the intrinsic value.
            (float given, null) => (LimitWidth(given), LimitHeight(LimitWidth(given) / ratio ?? image.Height)),
            (null, float given) => (LimitWidth(LimitHeight(given) * ratio ?? image.Width), LimitHeight(given)),
            _ => Constrain(ownWidth, ownHeight)
        };

        return (Math.Max(0, size.Item1 - outsideX), Math.Max(0, size.Item2 - outsideY));

        float LimitWidth(float value) =>
            Math.Clamp(value, minWidth, maxWidth);

        float LimitHeight(float value) =>
            Math.Clamp(value, minHeight, maxHeight);

        // CSS 2.1 §10.4's table, for an image whose two dimensions are both its own. Whichever limit
        // is broken by more decides, and the other dimension follows it as far as its own limits let
        // it. Only two limits pulling opposite ways, too narrow and too tall at once, distort.
        (float, float) Constrain(float wide, float tall)
        {
            if (ratio is null ||
                wide <= 0 ||
                tall <= 0)
            {
                return (LimitWidth(wide), LimitHeight(tall));
            }

            var narrower = maxWidth / wide;
            var shorter = maxHeight / tall;
            var wider = minWidth / wide;
            var taller = minHeight / tall;

            if ((narrower < 1 && taller > 1) ||
                (wider > 1 && shorter < 1))
            {
                return (LimitWidth(wide), LimitHeight(tall));
            }

            var scale = Math.Min(1, Math.Min(narrower, shorter)) * Math.Max(1, Math.Max(wider, taller));

            return (LimitWidth(wide * scale), LimitHeight(tall * scale));
        }
    }

    /// <summary>
    /// How wide an image with no size of its own makes a container that is sized from it.
    /// </summary>
    /// <remarks>
    /// Measured, and not one answer: an SVG with only a viewBox asks for nothing, so it is not drawn
    /// in a float at all, and with a percentage <c>width</c> it asks for the 300px CSS gives a
    /// replaced element that has no better idea.
    /// </remarks>
    static float Unsized(ComputedStyle style)
    {
        if (style.Width.IsProportional)
        {
            return 300;
        }

        return 0;
    }

    /// <summary>
    /// The least and the most room the image asks of a container that is sized from it, padding and
    /// border left out.
    /// </summary>
    /// <remarks>
    /// The most is its size with every percentage left out, since there is nothing yet for one to be
    /// a part of. The least is nothing at all where a percentage would let it shrink with its
    /// container, which is what lets <c>max-width: 100%</c> keep a picture inside a narrow column.
    /// </remarks>
    /// <param name="style">The element's resolved style.</param>
    /// <param name="image">The image being sized.</param>
    /// <param name="containingHeight">The containing block's content height, where that is definite.</param>
    /// <param name="height">The content height it will be given if it declares none.</param>
    public static (float Min, float Max) Intrinsic(ComputedStyle style, ImageData image, float? containingHeight, float? height = null)
    {
        var surround = style.SurroundX(0);
        var surroundY = style.SurroundY(0);

        if (BlockLayout.Definite(style.Height, containingHeight, style, surroundY) is not null)
        {
            height = null;
        }

        var width = Resolve(style, image, null, surround, surroundY, containingHeight, givenHeight: height).Width;

        if (!style.Width.IsProportional &&
            !style.MaxWidth.IsProportional)
        {
            return (width, width);
        }

        var least = BlockLayout.Definite(style.MinWidth, null, style, surround) ?? 0;

        return (Math.Min(least, width), width);
    }
}
