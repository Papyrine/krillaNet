# A float as wide as its container, or wider

- **`#closed` and `#closedbr`** leave no room, and everything is below, a line with nothing but a
  `<wbr>` included.
- **`#overwide` to `#overempty`** have a float wider than the container, which is the same.
- **`#order`** has three floats. The second does not fit beside the first and drops, and the third,
  which would fit higher up, starts no higher than the second.
