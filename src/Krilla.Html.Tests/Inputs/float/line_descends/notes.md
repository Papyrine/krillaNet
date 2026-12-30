# A line that does not fit beside a float

A line goes into the first gap beside the floats that it fits by width and by height. A first word
too wide for the gap was left there, sticking out of it.

- **`#tall` to `#tallfont`** fit by width and not by height, in one of the steps two floats make.
- **`#first` to `#stairs`** are too wide, on either side and between two floats.
- **`#nowrap` and `#pre`** do not wrap, and stay. That is asked of the block: **`#nowrapspan`** has it
  on an element inside, and moves.
- **`#breakword` to `#breakwide`** may be cut, and are cut beside the float rather than moved.
- **`#indent`, `#padded` and `#inside`** count the indent and the padding, and a float in the middle
  of the paragraph.
- **`#brfirst` to `#para`** have a line before the one that moves, and that one stays where it is.
- **`#li`** has an `inside` marker, which keeps a line of its own beside the float when the word
  after it has to move.
- **`#zeroheight`** has a float with no height, which nothing has to avoid.

The pixels that differ are the edges of one bullet, by up to 4 levels.
