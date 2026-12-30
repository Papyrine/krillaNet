# block/counter_scope

# How long a counter lasts

A counter lasts for the element that made it, what is in that, and what comes after it in the same parent. It
ended with the element that made it here, so a numbered heading after another started again at nothing.

- **`#sib` and `#sibe`** number an `h5` by the `h4` before it, which is what the rule is for.
- **`#auto` and `#autod`** have no `counter-reset` at all. An increment makes a counter where there is none, and
  that one ends with its parent as well.
- **`#twice` and `#two`** reset one again beside the first, which starts it over and does not put a second in it.
- **`#nest`, `#nesta`, `#ol` and `#deep`** reset one inside the element that has it, which does.
- **`#set`** has a `counter-set` with nothing to set.
- **`#bef` to `#noc`** change it in a `::before` or an `::after`. That is over at the end of the element, and
  nothing happens at all where the pseudo-element has no `content`.
- **`#img`, `#br` and `#svg`** count. **`#wbr`** and **`#none`** do not, the second being `display: none`.
  **`#hid`** and **`#abs`** do.

`b::before` shows the counter with `counters()`, which gives 0 where there is none.

**Residual**: none.

**Boxes**: 105 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

