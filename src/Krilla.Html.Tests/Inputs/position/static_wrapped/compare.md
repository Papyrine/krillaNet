# position/static_wrapped

# An absolute box where a line breaks

An absolute box with no offsets belongs where it was written, and where a line breaks there that can be the
end of one line or the start of the next. It stays on the line above only when it comes straight after the
space or the dash that the line broke at, and that space had room.

- **`#la10`** has a space with no room, so the box goes down with the word. **`#fr6`** is the same beside a float.
- **`#la11` to `#la16`** and **`#pfa` and `#pfa2`** have a float before or after it. After one it goes down.
- **`#daa`** comes after a dash.
- **`#la18` to `#la21`** and **`#fr1` to `#fr7`** have a float at the start of the line, and a word that does not
  fit beside it. What is in front of the word stays at the top, unless an element that holds the word has it.
- **`#la13`** and **`#ue` to `#uep2`** have an empty element. It stays above, and in an element that opens
  there it goes down.
- **`#oa` and `#oa2`** have the box at the start of an element.
- **`#aes` and `#sea`** have an empty element and the box, and the two the other way round.
- **`#ima` to `#imc`** are beside a picture.
- **`#clo` and `#clp2`** have it where an element ends.
- **`#aend` and `#abr`** are at the end of the text and in front of a `<br>`.
- **`#cen` and `#rgt`** are aligned, and **`#blk`** has the box as a block.

**Boxes**: 240 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

