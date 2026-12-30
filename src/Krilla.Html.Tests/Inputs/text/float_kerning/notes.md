# A float inside a word

`AVA` is kerned, and with a float between two of the letters those two are not. Nor do they make a
ligature.

- **`#left`** to **`#right`** and **`#inspan` to `#inspanfirst`** have the float in the word and in an element in it.
- **`#absolute`**, **`#absolutebox`** and **`#absoluteinspan`** have an absolute box instead, which changes
  nothing. Neither does anything in **`#gone`** to **`#comment`**.
- **`#narrow`**, **`#nowidth`** and **`#beforespace`** have it where nothing is kerned, with no width, and before a
  space.

The letters that differ are a third of a pixel to the left, for the reason `text/justify_preserved` gives.
