# `top` and `bottom` on a line

They are aligned after everything else, with whatever height that has come to.

- **`#tplain` to `#tboxline`** are `top` and the same arrangements as **`#bplain` to `#bboxline`**, which
  are `bottom`.
- **`#tbox60`, `#tnestbox60`** and the like are taller than the rest of the line and make it taller.
- **`#tmixed` to `#tequalback`** have one of each on a line. The taller decides which way the line grows,
  and the first of two that are equal.
- **`#tsup` and `#tsupbox`** are in a raised element, which makes no difference.

In `#tboxline` and `#bboxline` the text after the box is 1/64 of a pixel out.
