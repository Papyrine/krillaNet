# block/context_margins

A box with a formatting context of its own keeps its children's margins inside it, at both ends (CSS
2.1 §8.3.1). Everything here is a 17px block with `margin: 5px 0 9px` in a box that is therefore 31px
tall, where an ordinary block would be 17.

- **Rows 1 to 7** are the ways to get a context: a float, `overflow: hidden`, an inline-block, an
  absolute box, a flex item, a caption and a cell. The red block in rows 2 and 5 is where flow
  resumes: straight after the box, the margins having been spent inside it.
- **Row 7** also centres one cell against a taller one, which centres the margins with the block.
- **Row 8** is an ordinary block, whose margins still collapse out through it.
- **Row 9** nests one ordinary block, whose margins collapse with its child's and then stop.
- **Row 10** gives the box margins of its own, which do not collapse with its child's.
- **Row 11** is an empty one between two margins. A box without a context would collapse through
  itself and let its own two margins join.
- **Rows 12 and 13** end on an empty block, whose margins collapse through it and stop at the edge.
- **Row 14** clamps the height, which counts the margins before the limit is applied.

**Boxes**: 61 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

