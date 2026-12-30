# How narrow a column gets when its words can be cut

As narrow as the widest piece that cannot be cut.

- **`break-all`**: the widest group of letters and signs that stay together, without the kerning at a cut.
- **`word-break: break-word`**: the widest letter.
- **`overflow-wrap: break-word`**: the longest word. It cuts a word that sticks out and makes no column narrower.
- **A soft hyphen** counts, with the letters before it. It was left out, so the hyphen stuck out of the column.

Each is a table of one pixel, which makes the column as narrow as it gets.

**Left out**: a soft hyphen in a word with `word-break: break-word`, where Chromium has one line more.

**Residual**: none.
