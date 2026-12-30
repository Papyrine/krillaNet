# No-break spaces

A line cannot be broken at one. Otherwise it is a space: a justified line is stretched there, and
`word-spacing` applies. Neither happened.

- **`#middle` to `#afterelement`** and **`#elements` to `#elementround`** are justified, with one in the text, and
  between and inside elements.
- **`#end`**, **`#endempty`** and **`#endofline`** have one at the end. The last thing in the text is no place to
  stretch, and it still takes up room.
- **`#wide` to `#justifywidespace`** and **`#words`** and **`#wordsin`** have `word-spacing`. **`#tabwords`** has a
  tab, whose stops are as far apart as so many spaces with that spacing.
- **`#zerowidth`** and **`#dash`** are places to break and not to stretch.

The letters that differ are a third of a pixel to the left, for the reason `text/justify_preserved` gives.
