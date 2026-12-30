# text/decoration_nested

# Underlines across nested text

A decoration belongs to the element that declares it. It was drawn once for each piece of text, at that
text's own baseline and thickness, so in `<u>x<sup>2</sup></u>` the line had a step in it.

- **`#ib` to `#flexfl`** are what a decoration is not handed on to, and what it is.
- **`#nest` and `#neststrike`** have a second one inside, which is drawn over the first.
- **`#nestsize`, `#colonly` and `#styonly`** declare something about the decoration on the inner element and
  no line, which changes nothing.
- **`#strikebig` to `#strikemono2`** are strikes. The height is two thirds of the ascent of the element that
  declares it, from the top of the TEXT, so over a smaller word it is too low.
- **`#none`** is `text-decoration: none` inside an underlined element, which does not take it away.
- **`#big` to `#deep`** are text of another size, or raised, or both.
- **`#thick` to `#offouter`** are a declared thickness and a declared offset.
- **`#over` to `#overthick`** are overlines, which are above the top of each piece of text.
- **`#raised`** is a word with a relative offset, and its piece of the line goes with it.
- **`#olli` to `#olinb`** are lists. An `inside` number is text, and is underlined; an `outside` one is not.
- **`#z8` to `#v146_33`** are strikes over eight more sizes and heights, and **`#p125_5`** to **`#h4`** are
  text that is raised by part of a pixel, or on a line that starts at one. Text in an inline element
  moves to a whole pixel with the element, and by as much.

Every letter here is one with no descender. Chromium interrupts an underline round one
(`text-decoration-skip-ink`), which `text/decoration_style` has.

**Boxes**: 210 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

