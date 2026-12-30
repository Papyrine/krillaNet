# image/faded

# A picture with `opacity`, between two pixels

**`#between`** is 7px across and 5px down, where no edge of the picture is on a whole unit of the browser's PDF,
which has 300 to the inch. The pixels that differ are the browser's.

It puts the group that is faded on a whole unit, and what is left over goes on the picture inside the group.
PDFium then draws the picture one pixel larger, and its right and top edges are cut off by the group. Moving
that rest from the picture to the group, in the browser's own file and with nothing else changed, gives
exactly the page this engine draws. The size of the group makes no difference.

**`#nearly`** has an opacity of `.999` and is the same. **`#whole`** is at the corner of the page and has nothing
left over, and **`#opaque`** has no group.

**Boxes**: 10 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0002 · SSIM 0.9998** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

