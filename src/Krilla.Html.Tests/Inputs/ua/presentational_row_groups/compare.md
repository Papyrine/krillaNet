# ua/presentational_row_groups

# ua/presentational_row_groups

`valign` on a ROW GROUP — `<thead>`, `<tbody>` and `<tfoot>` — which `ua/presentational` never
exercised: its one `valign` is on a `<tr>`. A sibling rather than more rows there, so that
scenario's reference stays the one it was measured against.

Every row puts a three-line cell beside a one-line `<span>`, so where the short content sits is an
element box the geometry comparison can see, not only ink the pixels can.

What each row is for:

- `#groups` — the three groups each carrying their own `valign`: the header `top`, the body
  `bottom`, the footer `top`, and a second body with none between them. `#plain` is the control:
  it has to come out MIDDLE, which is the HTML Standard's `thead, tbody, tfoot { vertical-align:
  middle }` and not anything inherited from the group before it. `#foot` is written last and drawn
  last, so it also says the footer is matched by element rather than by position.
- `#nearer` — precedence inside one group. `bottom` on the group, `top` on the first row, `middle`
  on the second row's cell and nothing on the third: the nearest declaration wins, and the third
  row is what says the group's value still reaches a row that says nothing.
- `#beaten` — a `valign` beaten by an author rule on the group itself, which is what makes it a
  hint rather than an inline style. The rule says `top`, the attribute `bottom`.

## Why it needed measuring

`PresentationalHints.defaults` listed `inherit` for the three groups, which was AngleSharp.Css
1.0.2's answer. 1.6.0 carries the HTML Standard's `middle` instead, so the hint took the
user-agent's own value for an author rule and stepped aside — the same class of mismatch that made
`<td align="right">` left-aligned. The entries say `middle` now.

It never reached the page, and this scenario is what says so: from 1.6.0 AngleSharp maps `valign`
ITSELF, below every author rule, case-insensitively and for exactly the four keywords the hint
accepts, so the cascade already carries the attribute's value before the hint is consulted. The
entries are corrected because the table claims to be measured, and because the day the two
mappings disagree the stale one would have dropped a row group's `valign` without a word.

**Boxes**: 59 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0001 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

