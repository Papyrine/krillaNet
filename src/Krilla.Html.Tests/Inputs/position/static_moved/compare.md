# position/static_moved

Absolute boxes with an auto offset, inside a container that is moved after it is laid out. Geometry
is exact and the page is pixel-identical to Chrome.

Such a box goes where flow would have put it. That position only exists while its container is being
laid out, so it is written down then and read later. A container that is laid out at the origin and
moved into place took its contents with it and left the written position behind, which for most of
them is the top left corner of the page.

`position/absolute` and `position/anchors` could not see it, their containers being blocks that are
never moved.

## The rows

| | |
|---|---|
| `#block` | Never moved, and so always right |
| `#float`, `#item`, `#inline`, `#cell` | Each is laid out at the origin and then placed |
| `#cell`, last column | Centred in its row as well, which moves the content again |
| `#relative` | Moved by its own offset |
| `#absolute` | The container is itself absolute |
| `#container` | A flex container, which writes the position down separately |
| `#nested` | A relative box in a float, so it is moved twice |
| `#chained` | An absolute box whose own position is the static one, holding another |
| `#one` | One offset each, so only the other axis is static |
| `#table` | A table with an offset, holding the box in a cell |

There is no text and every box is sized, so nothing here depends on a font beyond the width of a
space.

**Boxes**: 72 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

