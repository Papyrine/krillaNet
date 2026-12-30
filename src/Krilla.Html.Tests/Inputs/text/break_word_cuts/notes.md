# Where `overflow-wrap: break-word` cuts a word

Between any two letters, brackets and commas included, and only where the whole word has no room on a line of its own.
A letter keeps its marks.

- **`#markw` and `#markw2`** have marks. **`#bw1` to `#bw4`** have what `break-all` would not cut.
- **`#n1` to `#na`** and **`#x1` to `#x4`** have a word that goes on from one element into the next, where only one of the
  two can be cut. The line is filled again with a cut allowed, and takes the last one that fits. If none fits it takes
  the first there is.
- **`#i1` to `#ib`** have one property inside the other. `word-break` and `overflow-wrap` inherit by themselves, so
  `word-break: normal` turns `break-all` off and `overflow-wrap: normal` does not. With both, a word is cut where
  `break-all` says, and anywhere if that leaves nothing. `word-break: break-word` is `overflow-wrap: anywhere`.
- **`#p1` to `#pd`** have padding. **`#w1` to `#w6`** have dashes, preserved spaces and kerning.

**Residual**: two pixels, one shade out.
