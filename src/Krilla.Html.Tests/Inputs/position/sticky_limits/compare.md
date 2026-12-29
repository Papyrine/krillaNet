# position/sticky_limits

# How near the edge a sticky box may come

An offset on a sticky box is a limit rather than a distance. The box moves only as far as it takes to
be that far inside the scrolling area, and never out of its containing block. On paper nothing
scrolls, so the area is the FIRST page for the whole document.

- **`#top`, `#left` and `#right`** start nearer than their limits allow and move up to them.
- **`#held`** asks for 900px and stops at the bottom of its frame, its own margin still inside.
- **`#inner`, `#padded` and `#lifted`** are in boxes with `overflow: hidden`, which are scrolling
  areas of their own. The limit is measured from inside the padding, which is what `#padded` shows.
- **`#cell` and `#group`** are held by the TABLE, not by the row or the group around them.
- **`#nested`** is measured from where its own sticky parent went.
- **`#percent`** is of the scrolling area's height.
- **`#clear`** is inside both its limits and does not move, the ordinary case: a sticky table header
  anywhere but the top of page one.
- **`#pulled`** starts on page two and is drawn on page one, `bottom: 200px` being measured from the
  foot of the first page. **`#stopped`** wants to go as far and stops at its container's top.
  **`#overleaf`** has a `top` limit of the first page, which it is long past.

**Boxes**: 60 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |
| **Page 2** | **Page 2. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0002.png" width="480"> | <img src="result%23page_0002.verified.png" width="480"> |

