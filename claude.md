# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

Krilla is a .NET wrapper over [krilla](https://github.com/LaurenzV/krilla), the Rust library that writes PDFs for typst. Unlike every other project in Papyrine, this one contains a native component it builds itself: krilla has no C API, so `rust/crates/krilla-capi` is a `cdylib` shim written here, and `src/Krilla` P/Invokes it. The public API lives in the `Krilla` namespace with `KrillaDocument` as the entry point.

`src/Krilla.Html` sits on top of it and converts HTML to PDF: AngleSharp parses and cascades, `Layout/` positions boxes, `Painting/` draws them through krilla. It is a layout engine under construction, so its corpus harness (`src/Krilla.Html.Tests/Inputs`) matters as much as the engine — see [The HTML converter](#the-html-converter-srckrillahtml).

## Build & Test Commands

Tests use **TUnit**, not VSTest. `dotnet test` is unsupported on the .NET 10 SDK and will error. Use `dotnet run`, and TUnit's `--treenode-filter` (not `--filter`) to narrow:

```bash
# Managed build. Shells out to cargo automatically when the native is missing or stale.
dotnet build src --configuration Release

# Managed tests
dotnet run --project src/Krilla.Tests --configuration Release

# One class
dotnet run --project src/Krilla.Tests --configuration Release -- --treenode-filter "/*/*/DocumentTests/*"

# HTML converter tests, including the whole scenario corpus
dotnet run --project src/Krilla.Html.Tests --configuration Release

# One corpus category
dotnet run --project src/Krilla.Html.Tests --configuration Release -- --treenode-filter "/*/*/BlockCorpusTests/*"

# Regenerate the browser references. Explicit, and never run as part of a test run — see below.
dotnet run --project src/Krilla.Html.RefGen -- --treenode-filter "/*/*/ReferenceGenerator/*"

# One scenario or one category, via an environment variable. The measure-first workflow stands up a
# throwaway scenario to probe the browser for a number, and regenerating the other hundred to read
# it back is most of a minute per probe. A name matching nothing is an error, not an empty run.
KRILLA_REFGEN=block/calc,text/ dotnet run --project src/Krilla.Html.RefGen -- --treenode-filter "/*/*/ReferenceGenerator/*"

# Benchmarks. Release only — BenchmarkDotNet refuses to run against a debug build — and a filter
# is required, since with none it prompts for one interactively.
dotnet run --project src/Krilla.Html.Benchmarks --configuration Release -- --filter "*"

# Rust tests
cargo test --manifest-path rust/Cargo.toml

# Rust tests under Miri. This is the check that matters for src/document.rs; run it after
# any change to the lifetime-erasure code.
cargo +nightly miri test --manifest-path rust/Cargo.toml
```

Unlike the other Papyrine repositories, this one does not reference SponsorCheck, so a `Release` build needs no GitHub token and packs without extra arguments.

Two MSBuild switches exist for CI and are worth knowing locally:

- `-p:KrillaSkipCargo=true` — the native already exists; do not shell out to cargo. Used wherever the binary was built separately with specific `RUSTFLAGS` that a rebuild would drop.
- `-p:KrillaRequireAllNatives=true` — a missing RID becomes an error instead of a warning. Set only in the release pack job, so a partial matrix can never produce a publishable package.

## CI

GitHub Actions throughout. Unlike the rest of Papyrine, whose builds run on a single OS, the managed layer here needs testing on Linux and macOS too.

Four workflows, each with a distinct job:

- **`.github/workflows/build.yml`** — builds and tests the managed side on Linux, Windows and macOS (an Intel runner except for tags, which use arm64). Deliberately lets `dotnet build` drive cargo through `KrillaBuildNative` rather than invoking it directly, so the MSBuild wiring itself gets exercised on all three platforms. Also calls `native.yml`, packs all nine natives into one package (the `nupkgs` artifact), runs `IntegrationTests` against the real nupkg on three runners plus Alpine and Ubuntu 22.04 containers (and on a fourth, osx-arm64, for tags only, arm64 macOS runners being too scarce to wait for on every push), and on a tag publishes via nuget.org Trusted Publishing (OIDC) from a `publish` job in the `nuget` environment. Uploads `*.received.*` on failure, without which a snapshot mismatch on a platform nobody has locally is close to undebuggable.
- **`.github/workflows/rust.yml`** — fmt, clippy (warnings are errors), tests, Miri, `cargo deny`, and a check that `THIRD-PARTY-NOTICES.md` is current. Runs on every push touching `rust/`. Also greps for `#[unsafe(no_mangle)]` outside `guard.rs`: a hand-written export would bypass the `catch_unwind` boundary and silently reintroduce process-abort-on-panic.
- **`.github/workflows/native.yml`** — the nine-RID cross-compilation matrix, called by `build.yml` (also `workflow_dispatch`). Each leg verifies its own output; eight do it statically, and `browser-wasm` cannot — being usable is a property of the LINK rather than of the file — so that leg builds a C driver against the archive and runs it under node. See the header comment for why each check exists.
- **`.github/workflows/retry-unstarted-jobs.yml`** — runs after a failed `build.yml` run and re-runs its failed jobs, up to three times, when a job never got a hosted runner. Leaves the run alone when a job that did start failed, or when a newer run of the branch exists, since `build.yml`'s `cancel-in-progress` would cancel that one. On a tag, a re-run that passes goes on to publish. Triggers only from the copy on `main`, so a change to it cannot be tried from a pull request.

`IntegrationTests/` consumes the *packed* package rather than a project reference, which is the only way to test that `runtimes/<rid>/native/` resolves at all. Its `nuget.config` pins `Krilla` to the local `../nugets` feed via `packageSourceMapping` — without that, NuGet sees the same version in both feeds and reliably picks nuget.org on CI, testing the last release instead of the current build.

## Licensing

The package is a binary distribution of ~94 statically linked crates, so their licences are an obligation on everyone who ships it. `rust/deny.toml` gates what may enter the tree; `rust/about.toml` + `about.hbs` generate `src/Krilla/THIRD-PARTY-NOTICES.md`, which is committed and CI-checked for drift.

Two `RUSTSEC` advisories are ignored in `deny.toml`, both *unmaintained* notices rather than vulnerabilities, on crates krilla chose (`ttf-parser`, `rustybuzz`) with no upgrade available. They are ignored individually rather than by disabling the advisories check, so a real vulnerability anywhere still fails the build.

## Architecture

### The native shim (`rust/crates/krilla-capi`)

- **`document.rs`** is the only module containing unsafe code, and the only one whose correctness rests on an argument rather than the type system. krilla models PDF construction as nested mutable borrows (`Document -> Page<'a> -> Surface<'a>`), which C cannot express, so one handle owns the whole chain with the lifetimes erased. Invariants I1–I4 are stated in the module header. **Verify changes here with Miri**, not review: Stacked Borrows violations are invisible to reading.
- **`guard.rs`** owns the ABI boundary. Every export goes through the `ffi!`/`ffi_doc!` macros, which wrap the body in `catch_unwind` and poison the document on a panic. `#[unsafe(no_mangle)]` appears *only* in this file's macro definitions; a hand-written export would silently reintroduce process-abort-on-panic.
- **`handle.rs`** carries the ownership rules R1–R6 that the rest of the crate's `// SAFETY:` comments cite by number.
- **`types.rs`** holds the `#[repr(C)]` structs, each with a `const` layout assertion. `api/` holds the exports, kept separate so the unsafe core stays small.

### Traps in krilla that the shim has to work around

These are not documented upstream and were found by reading the source. Do not remove the guards:

- **`Surface`'s `Drop` asserts** an empty push stack, no remaining sub-builders, and no open marked-content section. A panic inside `drop` during unwinding aborts the process regardless of `catch_unwind`, so `close_page` tracks push depth and tagged state itself and rebalances before dropping.
- **`Surface::pop`** unwraps an empty stack. `document.pop()` checks first.
- **`draw_glyphs`** slices the run text by byte range and panics off a UTF-8 character boundary. Validated in `api/text.rs`.
- **`Image::from_rgba8`** panics when the buffer length is not `width * height * 4`. Checked in `api/image.rs`.
- **Glyph advances must be pre-divided by units-per-em.** krilla does not check this and produces plausible but mis-spaced output. `Surface.DrawGlyphs` normalises, so the trap is unreachable from C#.

### The managed side (`src/Krilla`)

Mirrors Morph.PDFium: `KrillaNative.*.cs` partials of one `static partial class` in the global namespace, `[LibraryImport]` throughout, public types in the `Krilla` namespace, blittable mirrors in `Interop/`. The assembly sets `DisableRuntimeMarshalling`, so every ABI struct must stay plain-old-data.

`AbiTests` loops `krilla_abi_sizeof` over every mirrored struct. A layout disagreement between Rust and C# is the one bug class here that corrupts memory rather than throwing, so that test earns its keep.

`Fonts/FontRepository` is the font database krilla lacks, entirely managed: `FontFileReader` reads only the table directory and `name`/`OS/2`/`head` out of each file at their offsets, because a system scan touches hundreds of files and some collections are tens of megabytes. Its tests run against `TestFonts`, which builds a directory from the Liberation fonts in `Krilla.Html.Tests/Fonts` — including a `.ttc` assembled at test time, since no freely licensed collection is small enough to commit. Liberation's regular and bold share most advances, so a test telling two faces apart does it by path and index, not by measuring.

### The HTML converter (`src/Krilla.Html`)

Three stages, each inspectable on its own: AngleSharp parses and runs the cascade, `Layout/` turns the styled tree into positioned boxes, and `Painting/PdfPainter` draws those boxes through `Krilla.Surface`. Implemented: block and inline layout, inline-block, tables, floats, relative and absolute positioning, the box model including `box-sizing`, collapsing margins, line breaking, alignment, pagination including forced page breaks, `overflow` clipping and the block formatting context that comes with it, `visibility`, `text-transform`, letter and word spacing, the `font-size` keywords, all three text decorations, `vertical-align` on inline boxes, dashed, dotted and double borders, `border-radius`, `opacity`, `transform`, `z-index` and the stacking contexts that come with it, linear and
radial gradients, `outline`, `object-fit`, `caption-side`, `list-style-position`, both border models including `border-collapse`, raster and SVG images, links, and list markers. Grid lays out as a plain block — deliberately, so unimplemented CSS shows up in the corpus as a geometry difference rather than as missing content nothing measures.

And, from the paged-media and structure work: a document's `@page` rules decide the paper unless
`HtmlOptions.HonourPageRules` says otherwise, media queries resolve against PRINT, sided forced
breaks insert the blank page they ask for, generated content works (`::before`, `::after`, `content`
with `attr()`, `counter()`, `counters()`, `url()` and the quote keywords, plus `counter-reset`,
`counter-increment` and `quotes`), and the PDF gets an outline from the document's headings, a named
destination per `id`, and its title and language from the document. Content repeats per page:
`@page`'s sixteen margin boxes carry running headers, footers and page numbers, a `position: fixed`
box is drawn on every page, and a table's `<thead>` is re-drawn at the top of every page the table
continues onto. `@page` page selectors work — `:first`, `:left`, `:right` and `:blank` — and
`orphans` and `widows` constrain where a page breaks, ON by default because the browser honours
them too.

Also implemented, and each measured against Chrome the same way: `calc()` and the viewport units,
`vertical-align` given a length or a percentage, the inline box model (background, padding, border
and horizontal margins, one fragment per line), raster background images with `background-repeat`,
`-position`, `-size`, `-clip` and `-origin`, soft hyphens, `overflow-wrap`/`word-break`, tabs under
`pre`, `text-decoration-color` and `-style`, `object-position`, `empty-cells`,
`list-style-image`, `aspect-ratio`, `text-shadow` and `box-shadow` (offsets only), the `ex` and
`ch` units, auto margins centring an absolute box, the four bevelled border styles,
`text-decoration-thickness` and `text-underline-offset`, `rgba()` on `color` and `background-color`,
and `<col>`/`<colgroup>` widths.

And, from the tenth round: a table cell aligned on its row's baseline, an absolute box stretched
between `top` and `bottom`, a percentage `height`/`min-height`/`max-height` against a definite
containing block, `break-before`/`break-after: avoid`, a `tfoot` repeated at the foot of every page
its table continues onto, `rgba()` on a border, an outline, a decoration and a collapsed table's
grid lines, an `inset` box shadow, and `display: block` on a `::before` or `::after`.

And from the eleventh, which was mostly about declarations the parser was swallowing: `string-set`
and `string()` for running headers, the `page` property and the named `@page` rules it selects,
`word-wrap` beside `overflow-wrap`, the logical box properties (`margin-inline`, `padding-block`,
`inline-size` and the rest), `list-style-type: lower-greek` and a literal string, a gradient as an
inline element's background, and a percentage height on an inline-block or a float.

And from the twelfth, which came out of an audit run against the CASCADE rather than against the
diagnostic table: `background-repeat: round` and `space`, `border-radius` on an inline element, a
gradient reaching an inline element's padding, the individual transform properties (`translate`,
`rotate` and `scale`), the `white-space` longhands (`white-space-collapse` and `text-wrap`),
`white-space: nowrap` on an inline element rather than only on its block, `text-align-last`,
`counter-set`, coverage-driven font fallback per character, and twenty-three more properties the
audit found reaching nothing and reported by nothing.

And from the thirteenth, which was mostly about the MARKUP rather than the cascade: HTML's
presentational attributes are mapped onto CSS — by AngleSharp.Css itself since 1.6, with
`PresentationalHints` completing and correcting it (`<table width>`, `cellpadding`, `cellspacing`,
`border`, `bgcolor`, `align`, `valign`, `nowrap`, `<hr>`'s four, `<font>`'s three, `<body bgcolor>`
and `text`, `<img align/border/hspace/vspace>`, and `type` on both kinds of list), an `<svg>`
written into the document is drawn, a `<wbr>` offers a line break, an inline image takes its whole
box model, `caption-side` is read off the caption, a declared cell width is squeezed rather than
growing its table, a cleared first child keeps its margin out of its parent's, and
`HtmlOptions.Tagged` produces a PDF with a logical structure tree and everything else marked as an
artifact.

And from the fourteenth, which was about what a document says that the PAGE does not show. The tag
tree became a reading order rather than a listing: an element's own text keeps its place among its
children's, an `<a href>` is a `Link` holding both its words and the annotation over them, a list
item holds an `LBody`, a repeated `position: fixed` box is an artifact after the first sheet, and
`<code>`, `<strong>` and `<em>` reach their own roles instead of falling to `Span`. `Krilla`'s own
`Tag` had to be fixed for the first of those — content and children were kept in two lists and
joined children-last. Beside it, two measured bevel rules — a table derives its shades from
`currentColor` where a block takes a fixed pair, and a colour too dark to darken steps up instead —
and the diagnostics reached below the declaration level for the first time: a script this engine
offers no line break inside, text it cannot reorder, a character no registered face covers, and a
document's own `@font-face` rules.

And from the fifteenth, which stayed inside the tag tree and was about what a reader is told beyond
a role. A table cell now says how far it reaches and which header cells describe it — the span read
from the LAYOUT rather than off the attribute, since `rowspan="0"` is a number only the grid knows,
and the `headers` association wired in a second pass so a reference to a cell that produced no
content is dropped rather than left dangling. A counter list marker became the item's `Lbl` where a
bullet stays an artifact. And ARIA is read for the first time: `role` outranks the element that
carries it, `aria-label` and `aria-labelledby` name it, `aria-describedby` describes it,
`<abbr title>` expands it, and a table's `summary` reaches `/Summary`.

And from the sixteenth, which was one feature rather than a sweep: FLEXBOX, in full. All four
directions, all three wrapping modes, `flex-grow`, `flex-shrink` and `flex-basis` with the whole of
CSS Flexbox §9.7's flexible-length resolution behind them, `justify-content`, `align-items`,
`align-content` and `align-self`, `order`, `gap`, auto margins on both axes, baseline alignment, and
the automatic minimum size that stops a shrinking item collapsing below its own longest word.
`inline-flex` joins a line the way an inline-block does. It cost four AngleSharp workarounds and one
fix to a scan that had been quietly broken by comments for as long as it had existed.

Three structural points worth knowing before changing anything:

- **Layout needs the native, for shaping only.** `FontFace` reads its metrics out of the font bytes in managed code and `ImageData` reads image sizes from file headers, but `FontFace.Shape` calls through to krilla's rustybuzz. That crossing is unavoidable — measuring text correctly means shaping it — and it ended the earlier property that layout ran without a Rust toolchain.
- **Nothing applies its own vertical margins.** `BlockLayout.Layout` is handed the top of the border box; the caller consults `LeadingMargin` first. Margins collapse through nesting, so the margin above a box may have come from a grandchild, and only the ancestor placing it can know the final value.
- **An absolute box is positioned in a second pass.** `AbsoluteLayout` runs after flow, because an absolute box is measured against an ancestor that is sized by flowing the very children that may declare it. `LayoutBox.Positioned` holds them against the box that DECLARED them — which is what knows their static position, where flow would have put them and where they go when their offsets are auto — while the containing block is found by walking the ancestor chain in that second pass. A relative box is moved in the same pass, so nothing in flow ever sees its offset.
- **A float is out of flow but not out of the tree.** `LayoutBox.Floats` holds them, apart from `Children`, each with the index of the in-flow child it was declared before — a float starts at the flow position it was written at, not at the top of its container. Keeping them out of `Children` preserves the rule that a block container is all-block or all-inline, which a float inside a paragraph would otherwise break. `Descendants()`, `Translate` and the painter all still walk them.
- **Images do not fetch over the network**, and that is a security default rather than a missing feature — converting an untrusted document would otherwise issue requests to whatever hosts it names. `HtmlOptions.ImageResolver` is where a caller takes that decision explicitly, and `LocalImages`/`WebImages` (`ImagePolicy`) bound what any resolver may load. The policy is checked in `ImageStore.Resolve` *before* the resolver runs, which is the whole point: a caller-supplied resolver that fetches is the one with something to constrain, and a refused source is never requested. `data:` is ungated — its bytes are already in the document.
- **`OnDiagnostic` reports only the deliberate sites, never every unrecognised declaration.** The signal worth having is "recognised, and not rendered the way a browser would" — `display: grid`, a presentational attribute, an image that resolved to nothing. Reporting unknown CSS too would bury that under the `cursor` and `content` an ordinary stylesheet carries, and would cost the invariant its meaning: **a conversion that reports nothing laid out every construct in the document the way a browser would.** `UnsupportedCss` holds the table of what to report and `UnsupportedAttributes` the presentational attributes; both run only when `DocumentContext.Reports` is true, because the scan costs a cascade lookup per property per element and a caller who is not subscribed should not pay for it. Two rules keep the false-positive rate at zero, and both were arrived at by finding the false positives first: a value that is a **no-op** is silent (`float: none` in a reset stylesheet renders exactly as asked), and so is anything the **default stylesheet** supplies rather than the document. Origin cannot be tested directly; `ComputeCascadedStyle` does not expose it, the same limitation `Inputs/flatten.css` works around — and there is nothing exempted by name any more. `hr` was the single case that needed it, exempted from border-style reporting because AngleSharp's built-in sheet makes every plain `<hr>` `inset`; implementing the four bevelled styles removed the entry that would have fired, and with it the exemption. **An exemption by element name is a sign the property is unimplemented, not a sign the report is wrong**, which is worth knowing before adding a second one.

### The corpus (`src/Krilla.Html.Tests/Inputs`)

One directory per scenario, holding `input.html`, `input.css`, `notes.md`, and the committed browser reference: `reference_0001.png` and `reference.boxes.json`. Structure borrowed from `Morph/src/Tests/Inputs`, which solved the same problem for DOCX.

Two shared stylesheets are prepended, and the split matters. `reset.css` is what makes the two engines **comparable at all** — it pins the fonts both sides load — and every scenario gets it. It used to disable kerning and ligatures too; shaping removed that concession, which is what lets the `text/` category measure them. `flatten.css` removes the default stylesheet so a scenario measures the layout algorithm rather than the defaults table, and a scenario opts out of it with a `no-flatten` marker file. The `ua/` category is exactly the scenarios that do opt out, because they exist to measure those defaults.

A generic font family cannot be pinned: the reference generator binds real family names through `@font-face`, and a generic is not legal as an `@font-face` family, so Chromium resolves `monospace` against whatever the host has installed. `reset.css` therefore names `Liberation Mono` on `pre`/`code`/`kbd`/`samp` directly. The consequence is that "does `<pre>` default to monospace" is a question this corpus cannot ask — its margins and white-space handling are still measured.

It records two independent measurements, and **asserts neither**:

- **`reference.boxes.json`** — the browser's `getBoundingClientRect()` per element, against our box tree. Integer-exact, localising ("this paragraph is 14px low" is a defect report), and — the practical reason it leads — computable without the native library, so it works on a machine with no Rust toolchain.
- **`reference_0001.png`** — pixels, via AbsoluteError and SSIM.

**Box geometry currently sits at zero across all 326 scenarios, with nothing unmatched**, and 274
read SSIM 1.0000. Several got there by finding a defect first, which is the argument for adding a
scenario for anything the engine implements rather than only for what it implements well:
`block/anonymous` found trailing inline content hoisted above a block sibling, `position/fixed`
found a fixed box resolved against the nearest positioned ancestor, `table/empty` found edge spacing
on a section with no columns, `page/table_break` found a break taken at the line inside a table row,
`inline/vertical_align_length` found that the corpus could not see an inline element at all, and
`text/word_break` found a word moved to a fresh line and then never offered for splitting, and
`position/z_index` found an absolute box inside a stacking context painted twice — once where it
belonged and once flattened onto the page, `flex/direction` found a column container's items at zero
width, and `page/flex_break` refuted the rule it was written to confirm. Each is written up in its own `notes.md`. The remaining pixel residuals each have a named cause rather than
a mystery: `block/border_styles` (0.9999) is the corner of a double border, `block/border_radius_sides`
(0.9996) the seam where two edges of a rounded one meet,
PDFium truncating krilla's fractional `/W` glyph widths, which is `text/kerning` (0.9945), `text/ligatures`
(0.9982) and nearly every page of text, measured and written up below,
`block/bevelled_borders` and `table/bevelled_borders` (0.9990) are antialiasing where two
colours meet on a mitre, `text/decoration_style`, `text/underline_offset` and the two in `link/` are
`text-decoration-skip-ink`, and `image/inline_flow` (0.9999) is antialiasing on an image edge at a
fractional position. Some are the browser's rather than this engine's: `table/cell_baseline`
(0.9926), `table/cell_baseline_empty` (0.9872), `table/floats` (0.9955), `flex/min_height` (0.9992) and one row of
`table/rowspan_heights` (0.9997), where Chromium's printer disagrees with its own layout; `page/tall_image`
(0.9750), where its printer drops a margin the same layout keeps; `image/faded` (0.9998), where it writes a
picture between two pixels; and `block/background_repeat`
(0.9842), where it blurs a spaced background's tile edges. A scenario reading SSIM 1.0000 is not necessarily
pixel-identical. A hundred and eighty-eight are identical outright, compared pixel by pixel. `AE` shows most of
the others, but it is rounded, and leaves out a difference of a few dozen pixels.

**The unmatched count is an assertion, not a statistic.** `BaselineHealthTests.EveryElementIsMeasured`
requires every element the browser laid out to have a box on this side. It closes the same hole
`ScenariosHaveReferences` closes one level up: a scenario with a reference still measures nothing
about an element this engine generates no box for, and the comparison counts it unmatched and
carries on green. Inline elements, empty ones included, inline images, inline-blocks and `<br>` all
report their geometry now, so the count really is zero and anything putting an element out of reach again has to be a
deliberate edit to that test.

That the pixels go to *exactly* identical is worth understanding, because it is a consequence of a design choice and not a given. A Chromium **screenshot** would be rasterised by Skia and compared against a PDFium render of our PDF, and two rasterisers disagree about glyph edges no matter how correct the layout is — which would put a floor somewhere around 0.90–0.97 on any text-heavy page. Printing the reference instead means both sides are rasterised by PDFium, and that floor disappears entirely. **Do not switch the reference to a screenshot**; it would cost every exact match in the corpus and replace a hard signal with a fuzzy one.

Because the metrics are exact, a regression is unambiguous: anything below 1.0000 that was at 1.0000 is a real change, not noise.

Both land in `result.verified.json`, so a fidelity change shows up as a snapshot diff that has to be consciously accepted. `compare.md` per scenario and `compare-all.md` at the root are generated for reading side by side.

`reference_*.png` comes from Chromium's **printer**, not a screenshot. A full-page screenshot sliced into page-height strips would cut a line of text in half at every boundary, while both Chromium's printer and `Paginator` break between lines — so a sliced reference would report a difference at every page break that came from how the reference was made.

Regenerating is deliberate and separate (`Krilla.Html.RefGen`, `[Explicit]`, its own project). A reference regenerated during a test run would move the target to wherever the render landed, and the suite could never fail. Run it after adding a scenario or changing `Inputs/reset.css` — never to make a failing comparison pass. It needs Chromium once:

```bash
dotnet tool install --global Microsoft.Playwright.CLI && playwright install chromium
```

## Traps in AngleSharp.Css that Krilla.Html works around

Found by measuring against a browser, not by reading. Each cost a whole category of the corpus until it was understood.

- **AngleSharp's default stylesheet is the HTML 4.01 one**, not the modern rendering rules browsers implement. Ten of twelve common elements disagreed with Chrome: every heading below `h1` has the wrong margin, `h4` and `p` carry no font size, and `ul`/`ol` have no `padding-left` at all — so an unstyled document had no list indentation whatsoever. `UserAgentStyles.Corrections` is appended via `ICssDefaultStyleSheetProvider.AppendDefault`, which puts it in the **same user-agent origin** so author rules still beat it, and a later rule of equal specificity wins so it overrides rather than merely coexists. The provider is per-configuration, so appending per conversion does not accumulate.
- **`ComputeCurrentStyle` resolves percentages against the render device's viewport.** `width: 25%` inside a 600px container comes back as `204px` — a quarter of the *page*. A percentage resolves against a containing block, which is a layout result AngleSharp cannot know. So `StyleResolver` reads `IStyleCollection.ComputeCascadedStyle` instead, which leaves `25%` and `0.5em` as written, and `CssLength` carries them into layout to be resolved where the answer exists. Do not "simplify" this back to the computed style.
- **AngleSharp compares specificity across cascade origins.** CSS resolves origin *before* specificity, so an author `* { margin: 0 }` beats a UA `p { margin: 1.12em 0 }` outright and a browser zeroes it. AngleSharp lets the UA rule win on specificity, so `body` keeps its 8px margin and every paragraph keeps a 17.92px one. `Inputs/reset.css` enumerates element names to match the UA selectors' specificity. This is a real limitation for consumers too, not just a corpus quirk.
- **AngleSharp has no `display` for the inline elements.** It reports an empty string for `b`, `i`, `span` and the rest. Reading that as `block` puts every piece of emphasised text on a line of its own, which is a whole-paragraph error from a missing default. `Styling/UserAgentStyles.cs` supplies them.
- **AngleSharp does not resolve the `font-size` keywords**, so `medium`, `large`, `smaller` and the rest arrive at `ResolveFontSize` as written rather than as lengths. The trap is in what an unparseable value falls back to: `CssLength.Zero` is an **absolute** length, so it took the `LengthKind.Absolute` branch and returned a font size of 0 — which is not a smaller size, it is an invisible one, and `font-size: large` therefore deleted the text of the element carrying it. The fallback is `CssLength.None` so the `_` branch can catch it. Any new parse whose fallback is meant to mean "unparseable" needs a kind the switch above it does not otherwise handle. `<small>` and `<big>` never hit this, because the cascade resolves the default stylesheet's sizes for those into real lengths first — which is what kept it hidden.
- **AngleSharp rewrites a gradient's corner keyword as a flat `45deg`.** `to top right` names an angle that depends on the box's proportions — the gradient line is perpendicular to the diagonal joining the other two corners, so in a wide, short box it is nearly `to top`. The cascade collapses it to 45° before the engine sees it, which is right only for a square box. It cannot be reported either, being indistinguishable from an angle the author wrote. `GradientPaint.Resolve` keeps the correct resolution against the day the value survives, and `block/gradients` had the row that measured it removed for this reason.
- **AngleSharp DROPS some declarations rather than passing the value through**, which is a different failure from mis-resolving one and a worse one to debug: the cascaded style comes back *empty*, indistinguishable from a property nobody declared. So the value can be neither honoured nor reported, and the gap is invisible from this side. Found so far: the `revert` keyword, `text-overflow`, the `min-content`/`max-content`/`fit-content` sizing keywords, `recto` and `verso` on both break spellings, `aspect-ratio` given a single number rather than a ratio, `overflow-wrap: anywhere`, `content` given a `string()`, and the whole of `@page` except its margins — its `size`, its selector, and its margin box at-rules, which have no object at all. `unset` survives, and `calc()` and the viewport units survive verbatim — so the rule is not "anything modern". The ones worth working around were `@page`'s, recovered from the stylesheet's own text because a page size is a whole-document difference and a running header is the reason most documents have the rule; the rest are recorded and left.
- **A COMMENT defeats every scan of a stylesheet's own text**, and it defeated them silently. Three
  things read CSS as text rather than through the object model — `CssSource.Declarations` for the
  properties the parser drops, `CssSource.Declaration` for a margin box's `content`, and
  `PageRules`' brace-matching walk over `@page` — and a comment can break all three: it can hold a
  brace and move a block's extent, hold a colon and change what a declaration's value looks like,
  and, the one that actually bit, sit ABOVE a rule and become part of that rule's selector.
  `Prelude` reads back from a block's opening brace to the previous `;`, `{` or `}`, so a documented
  rule is matched against a selector list with a paragraph of English in front of it, and it matches
  nothing. Which means the scans worked on an undocumented stylesheet and stopped working on a
  documented one — and a stylesheet worth recovering a declaration from is exactly the kind that
  carries comments. `CssSource.WithoutComments` strips them, replacing each with a SPACE because a
  CSS comment separates tokens (`a/**/b` is two identifiers). It still reads no strings, so a `/*`
  inside a quoted value starts a comment; that exposure is narrowed rather than removed, the
  alternative being a second CSS parser.
- **AngleSharp applies presentational attributes — to the HTML Standard's letter, which is not always what a browser draws.** HTML maps `<table width>`, `<td bgcolor>`, `<p align>` and the rest onto CSS below every author rule, and since 1.6 AngleSharp.Css does that mapping itself: author-origin declarations of specificity zero, ahead of every author rule, so a hint really is a hint. Before it, they reached the cascade as nothing at all and `PresentationalHints` did all of it. Every attribute was re-measured against Chrome after the upgrade, and AngleSharp's answer is the browser's for nearly all of them — better than the hand-written mapping it replaced on six. Where it is not, `PresentationalHints` now writes into the declaration `ComputeCascadedStyle` just returned — a fresh mutable object per call rather than a view onto the cascade, which is the whole reason this is possible — and *Traps in the presentational attributes* lists what that still covers. Documents converted to PDF come disproportionately from reporting tools and mail merges, which emit exactly this markup.

## Traps found by importing an external test

`ua/acid1` is the CSS1 conformance test, imported from the W3C suite rather than written here. It is the only scenario in the corpus that nobody designed, and that is exactly what it is for: it found three defects on its first render that fifty-three hand-written scenarios had passed over, because each was invisible in the conditions those scenarios establish.

- **The root element's background propagates to the CANVAS**, covering the whole page rather than the root box alone (CSS 2.1 §14.2). When the root has none, `body`'s is taken instead and body then paints none — which is what makes `body { background: … }` colour a page. `Inputs/reset.css` paints the root white onto a page that was already white, so the corpus could never see this: Acid1 paints it blue and two thirds of the page was wrong.
- **`line-height` has to be inherited explicitly**, like every other inherited property, since the cascaded style carries no inherited values. It was the one that had been missed, so `body { line-height: 1.6 }` — how nearly every stylesheet sets line spacing — applied to `body` and to nothing inside it. A unitless value inherits AS THE NUMBER and is re-resolved against each descendant's own font size; inheriting the resolved pixels instead would give 32px text the spacing computed for its 16px ancestor.
- **`initial` is a no-op for every property in the `UnsupportedCss` table**, and reporting it is a false positive. It arrives far more often than authors write it, because a shorthand that omits a component sets that component to `initial` — `border: 0` produces a `border-style: initial` nobody typed. Not applied to `display` or `font-size`, whose initial values (`inline`, `medium`) this engine does not honour.

The lesson generalises past the three: a corpus written alongside an engine tests what its author already knows to doubt. One import, of markup written by someone else for a different purpose, reached three blind spots at once. `notes.md` records the two edits made to the source — the font family, and the removal of the form widgets the test itself exempts.

## Traps in deep nesting

`NestingTests` holds these. The corpus cannot: no scenario is more than a few levels deep.

- **Running out of stack ends the process, and no caller can catch it.** Building the boxes, laying them
  out, painting them, tagging them and writing the PDF all go a few calls deeper for every level. A level
  takes from 2 KB for a `<b>` to 24 KB for an `inline-table`, and a thread starts with 1 or 1.5 MB. So
  some 65 tables in one another were enough, which is a document of 1 KB.
- **There can be no more than 513 levels, which is Chromium's own limit.** What is deeper goes after its
  parent instead of in it. AngleSharp's parser does that at 512, so it takes a document that a program put
  together to need `Nesting` for it. 513 of the heaviest kind take 13 MB.
- **A document more than 24 levels deep is converted on a `DeepStack`**, a thread with 64 MB. Rewriting
  every recursion as a loop would be the other way, and each stage has several. A stack is reserved and
  not used, and starting the thread takes a tenth of a millisecond. `OnDiagnostic` and `ImageResolver` are
  then called on that thread, and what they throw still reaches the caller.
- **So is an SVG of more than 512 bytes**, in `Krilla` itself. usvg goes a call deeper for every level when
  it parses, draws and frees, at 3 KB each, and takes 1,024 of them. An ordinary `<img>` with a `data:` URI
  was enough to end the process.
- **The native library keeps its last error for each THREAD**, so a status has to be checked on the one that
  made the call.
- **A new recursion needs no guard, but a new way in does.** `HtmlConverter.Convert` and
  `BoxDump.MeasureAsync` go through `Nesting.Run`, and nothing else is public.
- **In a browser there is only the one thread**, so there the limit is all there is.
- **What a box is asked about everything inside it is asked again by every box round it.** So the answer is
  kept on the box: `LayoutBox.SelfCollapsing`, `Intrinsic`, `Measured` and `Extents`. 500 `<div>`s allocated
  2.4 GB without the first. The same goes for a walk that enumerates inside an enumeration, and for a list
  or a path that is copied at every level.
- **Collecting garbage walks every stack there is.** Deep conversions side by side take far longer than one
  after another, which is why those tests are not run in parallel.
- **A layer that is refused leaves the ones pushed just before it open**, and closing the page then complains
  of those instead. The native library takes 1,024 of them.

## Traps in margin collapsing

`float/clearance` measures these, exact on all 27 boxes and pixel-identical.

- **A box with no height, no border and no padding does not SEPARATE the margin above it from the
  margin below.** The two join one collapsed set which is applied once, and applying it twice is
  what an empty `<div>` between two paragraphs used to do: with 40px above and a 50px margin of its
  own, everything after it sat 90px down where 50 belongs. The box keeps the position the PARTIAL
  collapse gave it, which is what a browser reports for it, and the flow position returns to where
  the margin started.
- **A box with a formatting context of its own keeps its children's margins INSIDE it**, at both ends
  (§8.3.1). None of them did. `LayoutChildren` skipped the first margin as one the ancestor had
  applied and let the last one out for whoever came next to apply, and nobody does either for a
  float, an inline-block, an absolute box, a flex item or a cell, so both were lost: a `<p>` in a
  table cell had no margin at all. An `overflow` box moved them outside itself instead, and a flex
  container applied its items' margins twice. Whether a box is one is known two ways, and both are
  needed. An in-flow one is asked, through `LayoutBox.EstablishesContext`; the rest are recognised by
  being laid out with no float context, which `LayoutChildren` is told as `contains`.
  `block/context_margins` measures each kind of box and what follows it. Every earlier scenario
  passed either way, `flatten.css` having removed the default margins that would have shown it.
- **A cell's content height has to be RECORDED, not read back off its children.** A margin kept
  inside belongs to no box, so measuring to the last child's border edge centres the cell's content
  too low by half of it. `LayoutBox.FlowHeight` carries it.
- **A last child's margin gets out only where the box's height is its CONTENT's.** A `min-height`
  that raises the height or a `max-height` that lowers it stops the margin, which is then lost: the
  box's height is the limit, and nothing is added inside it. An `aspect-ratio` stops it even where it
  asks for exactly the content's height. `block/limited_height_margins` measures it.
- **A PERCENTAGE height holds margins apart too, where it is definite.** `IsSelfCollapsing` resolved
  every height against zero, so an empty box at `height: 50%` counted as having none and the next box
  was drawn on top of it. The margin walks are handed the containing height for that alone.
  `block/percent_height_flow` measures it.
- **What comes out of the two ends of such a box is the same set**, every margin in it. The walks for
  the two each went through all of it, so empty blocks inside one another took twice as long with every
  level. `WholeMargin` goes through it once.
- **The same walk already collapsed through such a box when an ANCESTOR asked for its leading
  margin.** `LeadingMargin` and `TrailingMargin` both step over a self-collapsing child; it was only
  the sequential placement in `LayoutChildren` that did not, which is why the defect needed a box
  with nothing in it between two boxes with margins and survived a hundred scenarios.
- **A cleared FIRST child keeps its margin out of its parent's**, which is the last clause of
  §8.3.1: a box's top margin collapses with its first in-flow child's only when the element has no
  top border, no top padding, AND THE CHILD HAS NO CLEARANCE. That clause reached nothing, so the
  parent sat 20px low and came out 20px short on the arrangement `float/clearance` now carries. Its
  awkwardness is real: whether the child HAS clearance depends on where the floats end, and a float
  declared in the same parent is placed while that parent is laid out — after the parent's position
  was settled by the very margin the rule changes, which is why §9.5.2 is written in terms of a
  *hypothetical* position. So the question is only asked where the answer cannot change underneath
  it. While a margin is still escaping through the parent's top edge, a float declared at or before
  the child in that same parent turns the test off, because the ancestor asked the same question
  without it and the two must agree or the margin is applied twice; once the escaping run has ended
  the context is up to date and the full answer is used.
- **CLEARANCE takes a box out of that rule**, which is §8.3.1's own wording — two margins are
  adjoining only when no clearance separates them — so the test is on the clearance actually TAKEN
  rather than on the declaration. A cleared box that clears nothing collapses through like any
  other.
- **Clearance itself was already right in every ordinary arrangement**, including the one the todo
  suspected: a cleared box whose own margin already carries it past the float keeps that margin in
  full rather than being pulled back to the float's bottom. Measured, and the useful half of the
  result.


## Traps in floats

Every rule here was measured out of headless Chrome before it was written, because CSS 2.1 §9.5 states most of them loosely enough to admit more than one reading. `FloatGeometryTests` keeps the nineteen arrangements the rules were derived from; the `float/` corpus scenarios measure the same behaviour in pixels.

- **A float shortens LINE boxes, never block boxes.** A block in normal flow beside a float keeps its full width and simply overlaps it — only the lines inside it wrap. This is the single most surprising thing about floats and the easiest to get plausibly wrong: narrowing the block looks right on a page of prose and is wrong the moment the block has a background. `float/basic` measures it with `#block`.
- **Everything is measured to the MARGIN box.** Line shortening, float-against-float placement, and `clear` all use it. A float with `margin-right: 20px` holds text 20px further away, and `clear` past a float with a bottom margin lands below the margin, not the border. `FloatContext` stores margin boxes for this reason and nothing in it deals in border boxes.
- **The flow position is BELOW the margin of the block before it.** That margin is still pending when a float is met, since it may yet collapse with the next block's, and a float started at the block's border edge instead sits too high by all of it. The same number is an absolute box's static position. `float/flow_position` measures both this and the next one.
- **A float with no height still goes beside the float before it.** The band is half-open, so a zero-height query overlaps nothing and the float landed at the left edge under its neighbour. `FloatContext.Place` asks about a thin slice instead; the float itself still takes up no room.
- **What is declared after the last child has an index equal to the number of CHILDREN.** The last
  flush was handed the number of floats, so it placed them only where the two counts happened to
  agree, and a float or an absolute box after two siblings came out at the corner of the page with no
  size. `float/trailing` measures it.
- **The flow position is where the margin box goes, not the border box.** Adding the top margin when choosing the position AND again when translating the box into place puts a float with `margin-top: 10px` twenty pixels down. It cost a debugging round; `float/basic` would not have caught it, because its floats have no margins.
- **A line is shortened by the floats its box OVERLAPS, not by those under its top edge.** The two readings agree on every arrangement where floats begin and end on line boundaries, which is nearly all of them, and diverge when a float starts midway down a line. The discriminating case is the last in `FloatGeometryTests`: sampling at the top alone puts that line 150px too far left. The band is sampled over the strut height, since the real line height is not known until the line has been filled.
- **A box that establishes a formatting context grows to contain its floats; nothing else does.** In `float/basic` the root reaches 304px to enclose a float hanging out of a wrapper that ends at 260px, and the wrapper stays 260px. `BlockLayout` keys this off whether it created the `FloatContext` rather than off a separate flag, which makes the root, a float, and a table cell all behave correctly for the same reason.
- **A float counts towards the width of a box sized by its content.** Floats were left out of
  `IntrinsicWidths`, so a cell holding only a float got a column of no width. Floats in a row add up,
  and so do they and the text after them up to its first line break, or an `overflow` box after them,
  which goes beside them. An ordinary block overlaps a float, so the two do not add up. For the least
  width each float is on a row of its own. `table/float_columns` measures it.
- **The margin of an `overflow` box beside a float is measured from the CONTAINER**, with the float
  inside it, so it does nothing until it reaches past the float. The margin on the other side does
  come out of the width. A negative one counts as nothing, and an `auto` one takes what is left.
  `float/context_margins` and `float/beside_margins` measure it.
- **A line goes into the first gap it fits, by width AND by height.** A line whose first word was too
  wide stayed beside the float and stuck out of it. `FloatContext.Openings` lists the gaps from the
  top down, and a line that moves is filled again for the gap it moves to. No line starts higher than
  the one before it. `float/line_descends` measures sixty arrangements.
- **Only a line that may break moves.** With `white-space: nowrap` on the BLOCK it stays and overflows,
  and with it on an element inside the block it moves. `break-all` and `break-word` cut the word
  beside the float instead.
- **A table goes beside a float, and so does everything else with a formatting context**: a flex
  container, an image, and an `<hr>`, which is `overflow: hidden` in Chromium's own sheet. A table was
  drawn over the float. `LayoutBox.AvoidsFloats` is the one test, and `float/beside` measures it.
- **A box that does not fit where its top margin puts it stops collapsing that margin** with its
  parent's.
- **A float starts no higher than the float before it**, even where a gap higher up would hold it.
  `float/full_width` measures it, with floats as wide as their container.
- **A second float descends; it does not shrink and it does not overlap.** `FloatContext.Place` walks the candidate positions — the requested top, then each float bottom below it — and takes the first that fits. Handing each float the next free position along one axis passes the side-by-side case and fails the drop-below one, which is why `float/stacking` contains both.
- **Right floats stack right to left**, so the float written first in the source sits furthest right.
- **A float starts no higher than the LINE it was written on.** All the floats of a paragraph were placed
  before its first line. `BoxBuilder` keeps one that is among words in the inline items as well as in
  `LayoutBox.Floats`, `LayoutBox.IsOnLine` says so, and `InlineLayout.Floats` places it while the line is
  filled. `float/in_paragraph` and the four beside it measure a hundred and eighty arrangements.
- **It goes beside its line if there is room next to what is on that already**, and otherwise under it. The
  space before it does not count, and the padding of an element that ends right after it does. Once one of
  a line has gone under, the later ones do as well. So does one that `clear` would move down.
- **One that comes before any word of a line goes in before the line is measured**, so it can be as wide as
  it likes. An element with padding, a marker or a picture in front of it counts as a word.
- **What the float leaves no room for goes down, and the float stays**, except where they cannot be parted:
  inside a word, inside `nowrap`, or at the start of the element that the word is in.
- **For the width of a box sized by its content a float counts on its own line**, up to the next `<br>`.
- **What comes after a `<br>` with `clear` begins below the floats**, and the block goes down to there where nothing
  does. But one that an inline element ENDS with clears nothing, which is Chromium's own rule and no
  specification's. `float/clear_break` and the two beside it measure it.
- **A float goes on to the end of the paper and overleaf from there**, whatever line the next page starts at.
  See *Traps in what is beside a page break*.
- **A float too wide to fit anywhere is placed at the top and allowed to overflow**, rather than descending forever looking for room that does not exist. The paragraph beside it then has no band at all, and its lines descend below it instead of being drawn in zero width.

## Traps in positioning

Measured out of Chrome before being written, the same as the float rules. `PositionGeometryTests` keeps the twelve arrangements they were derived from; the `position/` corpus scenarios measure them in pixels.

- **The containing block is the ancestor's PADDING box.** Not its border box and not its content box. A parent with neither border nor padding cannot distinguish the three, which is why `position/absolute` gives its frame both — an absolute box at `top: 0; left: 0` lands inside the border and outside the padding.
- **A static ancestor in between contributes nothing.** Its position, margins and padding are skipped entirely on the way to the nearest positioned ancestor. Walking to the DOM parent instead is a plausible reading of "containing block" and is wrong by exactly that ancestor's offset, which is what `position/anchors` measures with a 30px margin.
- **A percentage offset resolves per axis**: `left` and `right` against the containing block's WIDTH, `top` and `bottom` against its HEIGHT. Relative positioning is the same, with one exception below. A square container hides the difference, so `position/anchors` deliberately uses one that is not square.
- **The available width for shrink-to-fit is what the OFFSETS leave**, not the whole containing block. CSS 2.1 §10.3.7 subtracts both offsets before the shrink-to-fit minimum, so a box at `left: 50%` wraps where the same content at `left: 0` does not. Passing the full width makes every offset box one line too short and as much too wide — caught by `position/anchors`, not by any probe case, because the probe cases had short text.
- **With no offset the room starts at the STATIC position**, so a box further along its line wraps
  sooner. In a flex container it does not: the whole container counts, whatever the alignment.
- **A FIXED box skips every ancestor, positioned or not.** Its containing block is the initial one, which in paged media is the page. That is the single thing distinguishing it from an absolute box, so `AbsoluteLayout` carries the initial containing block down alongside the accumulated one — treating the two alike is wrong by exactly the nearest positioned ancestor's offset, which is invisible whenever there is none. `position/fixed` is the scenario that has one.
- **A FIXED box is drawn on EVERY page, and that is a painting rule rather than a layout one.** CSS 2.1 §9.6.1 says so and Chromium's printer agrees, which `page/fixed_repeat` measures across three sheets. It costs one transform: everything on a page is painted through a translate that has already subtracted the page's top, so adding the top back puts the box at the same place on every sheet. The corpus can only see it in PIXELS — the box harvest runs against one continuous layout, so the browser reports such a box exactly once and an engine drawing it on page one alone matches the geometry comparison perfectly.
- **A fixed box with `top` and `bottom` both auto is the exception, and is painted once.** Its position is its STATIC position, which is a position in the DOCUMENT rather than on a page — so repeating it would add each page's own top to a coordinate that already includes it, and a box whose flow position is on page three would fall off the bottom of every page and vanish. Chromium does something else again: it draws such a box where flow put it, across a page boundary if that is where it falls, and ALSO repeats it at that page-relative offset on every later page, so a straddling box appears twice on the page after it. Measured, deliberately not matched, and reported by `UnsupportedCss.Fixed` — which is why that entry narrowed rather than disappearing.
- **`position: fixed` establishes a stacking context**, which CSS Position 3 says outright and which is also what holds the subtree together here: anything flattened out of it onto the page would be painted without the per-page translate, at its page-one position, on every page.
- **An AUTO margin means something on an absolute box that it means nowhere else on one.** With an offset at each end and a definite size between them the box is over-constrained, and CSS 2.1 §10.3.7 makes the auto margins absorb the slack — both auto centres it, one auto takes the whole remainder. That is one of the two standard centring idioms and it resolved to zero for a long time, under a comment saying centring "is not a case this distinguishes yet". `position/auto_margins` measures all six arrangements.
- **Negative slack is NOT split.** A box wider than the gap its offsets leave keeps the whole overflow on the end margin and stays against the start edge. Splitting it pulls the box half its overflow off the start edge, which reads as a centring bug in exactly the case where centring was impossible.
- **BOTH axes stretch, which is what makes the auto-margin rule symmetric.** An auto width spans `left` to `right` and an auto height spans `top` to `bottom` — CSS 2.1 §10.6.4 solves the equation for the height rather than for a margin — so in either case the box already fills the gap and there is no slack for a margin to absorb. `Definite` gates the auto-margin branch on a declared size for exactly that reason, and it is the same test on both axes.
- **The gap the offsets leave is a MARGIN-box extent.** The box's own padding and border sit inside it, so the surround comes OUT of the stretched height rather than being added to it — true whatever `box-sizing` says, the number never having been a declared one for that property to reinterpret.
- **`bottom` and `right` name the edge the box moves AWAY from.** In relative positioning `bottom: 5px` lifts a box; in absolute positioning it measures the gap from the containing block's bottom edge, so the box has to be sized before it can be placed.
- **A relative offset is recorded during flow and applied after it**, by the same pass that places absolute boxes. It changes no measurement: siblings sit where they would have, the parent keeps its height, and the float context keeps the pre-offset entry for any float inside, content outside flowing as though the offset never happened.
- **Applying it at the end of `BlockLayout.Layout` is right only for a box laid out where it belongs.** A float, an inline-block and a table cell are laid out at the origin and then moved by the difference between their place and where they are, and that difference includes the offset, so it was cancelled. It also reached what a parent reads out of the subtree: the baseline of an inline-block or a flex item, and the content a cell centres. `position/relative_atomic` measures both halves.
- **A row and a row group take an offset too, and neither goes through `BlockLayout.Layout`.** `TableLayout.PlaceRowBoxes` records theirs. A percentage on a row or a cell is of the ROW, which leaves out the spacing at either end, and one on a group is of the table with it.
- **A percentage `top` or `bottom` on a RELATIVE box is `auto` unless the containing block's height is definite.** `min-height` does not make it so, and `bottom` then takes over from a `top` that came to nothing. On a cell, a row or a group it is always `auto`, a row's declared height included. This resolved against the width for a long time under a comment saying the specification asked for that, which is true of `margin-top` and not of `top`. `position/relative_percent` measures it.
- **A static position is where the MARGIN box goes.** So an absolute box with no offsets still honours its margins on each axis that has none, negative and percentage ones included. The margin of the block before it counts in full and does not collapse with its own. `position/static_margins` measures it.
- **A static position is on the LINE the box was written on.** Where it would have been inline it goes
  where the next character would, level with the top of the line; otherwise under that line, at the edge
  of the block. `ComputedStyle.WasInline` keeps which, `absolute` having made a block of it.
  `position/static_inline`, `position/static_display` and `position/static_around` measure it.
- **A table is not stretched between two offsets**, on either axis. `auto` margins centre it, and it
  shrinks to the room its offsets leave. `position/absolute_table` measures it.
- **A STATIC POSITION has to move with the box that declared it.** It is a coordinate written down during flow and read after it, so `LayoutBox.Translate` moves it by name. Left alone, an absolute box with no offsets went to wherever its container was first laid out, which for a float, a flex item, an inline-block or a cell is the page origin. `position/static_moved` measures eleven arrangements of one.
- **`sticky` is not `relative`.** Its offsets are limits on how near the edge a box may come, so in print `top: 56px` moves a box only when it starts within 56px of the top of the first page. Read as relative it moved every one of them, which went unnoticed on a header cell only because a cell's offset was lost.
- **What a sticky box is limited BY is the first page, for the whole document**, or the content box of the nearest ancestor with an `overflow`. So a `bottom` limit pulls a box on page two up onto page one. It never leaves its containing block, measured to its margin box, and for a cell, a row or a group that block is the TABLE. Where the two ends disagree the start wins. `AbsoluteLayout.Stick` applies it and `position/sticky_limits` measures it.
- **Positioned boxes are painted from the root, not where they were declared.** They belong to the page's stacking layer rather than to their parent's flow position, and painting one inside its declaring parent buries it under any later sibling. That burial is the normal case rather than a corner one, because the box an absolute is anchored to is frequently an ancestor of the sibling that covers it. `PdfPainter.Hoist` collects them — RELATIVE boxes too, which stay in flow and are still out of Appendix E's steps 3 and 7. It flattens the whole page into one list rather than nesting, which is Appendix E's own rule: a positioned descendant of a float, or of another positioned box, belongs to the parent stacking context.
- **A FLOAT and an INLINE-BLOCK are collected too**, when positioned, faded or transformed. Each has a phase of its own in Appendix E, and painting it there puts it under a later sibling it has been moved onto. `ComputedStyle.PaintsApart` is the one test, so the walk that collects a box and the phase that skips it cannot disagree.
- **A FLEX ITEM is painted whole**, in `order` order, the way an inline-block is, so the text of one is
  under the background of the next. `flex/paint_order` measures it.
- **Two boxes at one level settle by document order, which the box tree does not record.** Children, floats, inline-blocks and absolute boxes hang off four lists, and a walk visiting one list at a time puts an absolute box over a relative one written after it. `LayoutBox.Order` is counted as the tree is built, on `DocumentContext` because conversions run concurrently. `position/paint_order` measures ties across all four.
- **Paint order is CSS 2.1 Appendix E, not document order**: in-flow blocks, then floats, then inline content, then everything positioned. It only becomes visible once boxes overlap, which is exactly what positioning is for — `position/relative` went from SSIM 0.9969 to 1.0000 on this change alone, with its geometry already exact.
- **And Appendix E is a set of PHASES over the whole page, not an order within each box.** Every background and border in a layer goes down in tree order, then every float, then every line — so an earlier sibling's overflowing text sits on top of a later sibling's background rather than under it. Applying the same sequence box by box is indistinguishable while nothing overlaps, which is why it survived so long: making the phases global left all 69 existing scenarios pixel-identical and changed only the order of the operators in their PDFs. `block/overflow_paint` is the case that tells them apart, with a box overflowed by `max-height` and a float taller than the box that declared it.
- **A block-level replaced element's content paints with the inline content, not with the backgrounds.** Appendix E step 7 rather than step 3: an image hanging out of a short box sits over a later sibling for the same reason that box's text does.

- **Where a line breaks at an absolute box, it stays above only if it comes straight after the break**, and
  if the space there had room. After a float or an empty element it goes down with the word.
  `position/static_wrapped` measures it.

## Traps in stacking order

`position/z_index` measures these, and is both pixel-identical and geometry-exact against Chrome.
Nothing here moves a box, so the geometry staying at zero is what says the property changed painting
alone.

- **`z-index` was READ NOWHERE and was absent from the diagnostic table**, so a document stacking its
  boxes deliberately came out in tree order in silence. Found by diffing what `StyleResolver` reads
  against what `UnsupportedCss` lists — the same audit that found `min-height` and `list-style-type`,
  and the same shape: a considered-looking comment (`// z-index is not implemented.`) beside the
  fallback, which is exactly where an unreported gap hides.
- **`z-index: 0` is not the no-op it reads as.** Any integer on a positioned box — zero included —
  establishes a stacking context and confines the positioned boxes inside it; only `auto` does not.
  So `ZIndex` is `int?` rather than `int`, and null is a different thing from zero at both of the
  places it is read. `position/z_index`'s `#zero` row is the only place the corpus can see it.
- **A level is measured against SIBLINGS, not against the page.** A descendant at `z-index: 100`
  inside a context at 1 stays under a sibling context at 2. Comparing levels globally is the
  plausible reading and puts the descendant on top.
- **A negative context paints between a box's own background and its content**, which is what makes
  `z-index: -1` disappear behind the background of the very box that declares it. Those two were one
  walk — `Backgrounds` painted a box's decoration and then descended — so honouring it meant lifting
  Appendix E step 1 out of the layer walk into `PaintStack`. That lift is the whole structural change
  the property cost; the sort was the easy half.
- **Ties fall back to TREE order.** `auto` and `0` share step 6, so the sort is on the level and then
  on `LayoutBox.Order`. Leaving the second key out is correct on every arrangement where no two boxes
  share a level, which is nearly all of them — hence the `#tie` row, which renders identically with
  or without the property implemented and exists only to pin this.
- **`Hoist` guarded its CHILD walk against descending into a context and not its `Positioned`
  one** — and an absolute box hangs off the box that declared it, so `Positioned` is the branch
  nearly every one of them arrives through. Everything positioned inside a context was collected
  twice: once inside it, and once flattened onto the page where its level was compared against the
  page's. Invisible before this, because the only contexts were `opacity` and `transform` boxes and
  no scenario nested an absolute inside one. `position/z_index`'s last two rows found it on their
  first render.
- **An unpositioned box that takes a context through `opacity` or `transform` sorts where `auto`
  sorts.** CSS Color says exactly that: paint it where a positioned box at `z-index: 0` would go.
  Which is why `StackingOrder` gates on `IsPositioned` rather than reading `ZIndex` directly — an
  integer on a static box is ignored by CSS itself, so it is silent rather than reported.

## Traps in text layout

Three of these were found the same way: a scenario sat at SSIM ~0.93 while its box geometry was exact, meaning layout was right and painting was wrong. That combination is the signature of a rasterisation-level bug, and it is worth recognising.

- **Half-leading must be FLOORED, and the descent derived by subtraction.** With integer ascent and descent the exact half lands on .5 constantly — 16px text in a 24px line gives 3.5 — and a baseline at 17.5 rasterises one whole pixel lower than one at 17. Every glyph in the corpus was a pixel low until this was floored. `Below` is then `lineHeight - Above` rather than a second floor, or each line loses a pixel and the drift compounds into a wrong page count.
- **A baseline is the line's top on a whole pixel PLUS the offset on a whole pixel**, not the sum
  rounded. An inline background is rounded edge by edge. `inline/fractional_lines` measures both.
- **A piece of text is as wide as its glyphs rounded UP to 1/64 of a pixel**, and what follows starts
  there. A piece is what one element has on a line without a break in it, so the words in it are summed as
  they are, and rounding each of them comes out too wide. A tab and a `<br>` end one.
  `LineAdvance` adds them up and `LayoutGrid` has the rounding. Text after another element used to be up to
  1/64 to the left for each one before it. `text/piece_widths` measures it.
- **A change of face does not end a piece**, and neither does a space widened to justify the line. Each run in
  one is positioned by itself, and `TextRun.GoesOn` says which belong together. Dashes, which are fitted to
  the piece, used to start again at every word of a justified line. `text/piece_runs` measures it.
- **What hangs off the end is rounded DOWN.** A preserved space where a line wraps is in the same piece as
  the word before it, so the word is as wide as the two together less that.
- **A line takes 1/64 of a pixel more than it has room for**, whatever is on it. And a LENGTH is rounded down to
  1/64 where a piece of text is rounded up: padding, `text-indent`, the width of an image or an inline-block.
  `text/line_fit` measures it.
- **Text is kerned ACROSS an element boundary** where both sides are in one font, `<span>A</span>V` being as wide
  as `AV`. A margin, a border or a padding between them ends that, and so do a `vertical-align`, a box, a `<wbr>` and
  another letter spacing. An empty element, a colour and a position do not. A FLOAT between two letters ends it too,
  and so does an absolute box, which `text/float_kerning` measures. `InlineLayout.Shaping` shapes everything that
  goes together as one. `text/element_kerning` measures it.
- **A LIGATURE goes across an element boundary as well.** The first element has all of its width and the second one
  none. This said that no ligature does. Liberation has none for Latin text, and `fi` in it is two letters, so
  nothing showed it. `Fonts/Ligatures.ttf` was made for this, by the script beside it, with one ligature of each
  kind that CSS turns on and off.
- **A line that ends inside a ligature draws its letters apart**, with `break-all`, a soft hyphen or a `<wbr>`.
  `ShapedText.Kerning` has the difference in width and `InlineLayout.Parted` shapes what is left for the next line.
  `text/ligature_breaks` measures both.
- **`font-variant-ligatures` turns on and off three kinds that are on and two that are not**, and any
  `letter-spacing` turns all five off, whatever was asked for. `ComputedStyle.Features` is what the shaper is told.
  `font-variant: none` is dropped by AngleSharp and read from the stylesheet. `text/ligature_kinds` measures it.
- **The last letter of a line is kerned with the space the line DROPS, but only where the width does not matter.**
  On a line aligned left it is. On one aligned any other way it is not, nor in an element with a background, a
  border, a shadow or a decoration. What decides is the element the letter is in, and where the space is in the next
  element the letter keeps its kerning always. A line that breaks without a space never kerns across the break.
  `text/line_end_kerning` and `text/line_end_widths` measure it.
- **It keeps its kerning in two more cases.** One is where the padding after the space is what does not fit. The
  other is where every letter back to the start is kerned with the next, `VA ` being one, since a browser shapes a
  line's end again from the last place where that changes nothing. `inline/closing_edge_kerning` measures both.
- **A justified line is stretched at every space, tab and NO-BREAK space**, and not at the white space that hangs off
  its end, nor at a tab or a no-break space that is the last thing in the text. Under `pre-wrap` what hangs was
  counted, so the last word stopped short. `text/justify_preserved` and `text/no_break_spaces` measure it.
- **`line-height: normal` needs the font's metrics rounded to whole pixels *before* summing.** Liberation Sans at 16px gives 14.48 + 3.39 + 0.52, which is 18.4 unrounded but 14 + 3 + 1 = 18 the way a browser does it. Four tenths of a pixel per line is invisible on one line and a whole line of drift down a page. This is the one place the engine imitates a specific implementation rather than a specification — CSS defines `normal` as UA-defined, so there is no correct value to compute and agreeing with the reference browser is the useful choice.
- **A page break can be needed where no line offers one.** `Paginator` breaks before a line that would straddle the boundary, but a block taller than the page contains no lines at all — so there is no candidate anywhere inside it, the break lands after the whole block, and everything between the page edge and the block's end is never drawn. `NextTop` falls back to breaking at the page edge for exactly that case.
- **A page ends where the next one begins, not at the bottom of the paper.** `Paginator` moves a straddling line whole to the next page, so the last line on a page can end well short of the sheet. `PdfPainter.Paint` therefore takes `pageEnd` separately from the page box: painting down to the paper instead draws that line here clipped in half AND again overleaf in full.
- **A table ROW is unbreakable, the way a line is everywhere else.** Breaking at a line inside a cell lands the break below the cell's top padding, so the row resumes overleaf missing it and everything after it on the page sits high by exactly that. `Paginator.Unbreakable` yields a row's border box in place of the lines inside it.
- **A box moved WHOLE to the next page is not the same as one the break falls inside, and the painter must not treat them alike.** The moved box paints nothing here — `PdfPainter.PaintBox` culls on its top edge — while the box the break falls inside is fragmented, and a browser fills the rest of the page with that fragment. Clipping the page at `pageEnd` handles the first and breaks the second: `page/multi_page_flow` keeps its paragraph background to the paper's edge with a line moved overleaf, and lost 1.6% of its pixels to a clip before the two cases were separated.
- **Leading white space is only trimmed where white space collapses.** Under `pre` the indentation *is* leading spaces, and applying the `normal` trimming rule left-aligns every deliberately indented line.
- **`text-indent` NARROWS the first line's band; it does not shift it.** Shifting is indistinguishable on a left-aligned line and wrong on a centred one, which is centred in what the indent leaves. It is applied by the block that generates the line rather than by the one carrying the declaration, because the property inherits — applying it where it is declared makes `body { text-indent: 2em }` indent the first paragraph and no other. `IntrinsicWidths` adds it too, or a shrink-to-fit box is sized with no room for it and wraps a line that was meant to fit.

## Traps around links

- **A link annotation is NOT painted through the transform stack.** krilla queues annotations and applies them when the page closes, so they never see the scale and translate the rest of the page is drawn through. `PdfPainter` converts to page points itself, and that conversion is the only place two coordinate spaces coexist on one page.
- **One annotation per line fragment, not one per anchor.** A PDF link is a rectangle, so an anchor that wraps needs one per line — a single box round the lot would make the blank space at each line end clickable, and on a short line would cover text that is not part of the link.
- **Fragment links resolve after pagination**, because a fragment names an element while a PDF internal link names a page and a point on it. `LinkTargets` is built once the page tops are known.
- **A fragment is an `id` first and then an `<a name>`.** `LinkTargets` read boxes only, so an `id` on an
  inline element made no link. It asks `BoxDump` for the rectangle, which knows them all.
- **`#` alone and `#top` are the top of the document**, unless an element has `top` for its `id`. Neither
  names an element, so they made no link.
- **An unresolved fragment produces no annotation at all**, rather than one aimed at page one. A link that silently goes somewhere wrong is worse than a link that is not there.
- **Neither corpus measurement can see a link.** An annotation carries no appearance stream, so the pixel comparison is blind to it, and it is not an element box, so the geometry comparison is too. `CorpusRunner` reads them back out of the produced PDF and snapshots them — and the box and pixel numbers staying at zero alongside is the separate check that adding links disturbed no layout.

## Traps around inline-block

The second atomic inline, and everything awkward about it comes from having a box tree where an
image has a rectangle. `inline/inline_block` and `inline/inline_block_sizing` measure the rules
below; both are exact against Chrome.

- **Its baseline is its LAST in-flow line's, not its first** (CSS 2.1 §10.8.1). A two-line
  inline-block hangs UPWARD so the text beside it lines up with its second line, which is the
  opposite of what reading "aligns on the baseline" suggests. Taking the first line's puts the box
  a whole line too low, and looks entirely plausible on the one-line case that is most of them.
- **With no in-flow line box it falls back to the bottom MARGIN edge** — which is exactly an
  image's rule, reached from the other direction. An empty one, or one holding nothing but an
  image, therefore behaves like the atomic inline the engine already had.
- **A table in it is no line box**, so an inline-block with only a table falls back too. A flex item or a
  cell takes the table's first row instead. `BoxBaseline` has both readings.
- **An `inline-table` is on the line by its FIRST row.** With no cell aligned by its text that is the
  bottom of the lowest cell's content, and with no row at all the bottom margin edge.
  `table/inline_table` and `table/inline_table_baseline` measure it.
- **It is measured to its MARGIN box on the line**, the same rule floats follow. `Token.Width` is
  the margin box, so a row of them wraps on the margins rather than the borders.
- **Its margins come out of the room it has**, which they did not. A percentage is still of the
  container. `inline/inline_block_margins` measures it.
- **It is laid out in `InlineLayout`, not `BlockLayout`.** A line cannot be filled until the box's
  size is known, and its size is a whole layout of its own — including a fresh `FloatContext`,
  since it establishes its own block formatting context and so contains its floats.
- **It is always given an ASSIGNED width, never the ordinary horizontal resolution.** That path
  reads `margin: auto` as a request to centre, which is what it means for a block in flow and not
  what it means here: an auto margin on an inline-block is zero.
- **`Intrinsic` must not lay it out.** The intrinsic pass runs to decide a column's width, so
  sizing the box against a width nobody has settled is both wasted and wrong — hence `Tokenize`'s
  `measuring` flag, and `Token.MinWidth` alongside `Token.Width`, since a box already sized to the
  room available cannot report how far it could be squeezed.
- **It hangs off the LINE, not off `Children`** (`LineBox.Boxes`), which keeps the rule that a
  block container is all-block or all-inline — the same reason `LayoutBox.Floats` is a list of its
  own. Everything walking the tree has to reach it through there: `Descendants`, the painter,
  `AbsoluteLayout` and `PdfPainter.Hoist` all do, and each was a separate line of code. Miss one
  and an absolute box inside an inline-block is never placed, or a fragment link into one resolves
  to nothing.

## Traps around replaced elements

- **`<img>` is inline-level.** Defaulting it to block puts a picture on a line of its own, so an image mid-sentence drops below the paragraph text. It lives in `UserAgentStyles`' inline set alongside `<b>` and `<span>`, despite being replaced rather than textual.
- **A replaced box is never self-collapsing.** `IsSelfCollapsing` tests for a zero height, and an image sized from its aspect ratio has `height: auto`, which reads as zero — so without an explicit exclusion the image's own bottom margin collapses through it and pushes it down by that margin.
- **An atomic inline sits its bottom edge on the baseline**, so a tall image pushes the line's top upward rather than growing it downward. That is what `vertical-align: baseline` means for a replaced element, and it is why an image taller than the line still leaves the text where it was.
- **An atomic inline takes its WHOLE box model, vertical margins included.** A run of text takes
  the horizontal half of it — vertical padding on a `<span>` overflows the line rather than growing
  it — and a replaced element takes all of it: its MARGIN box is what sits on the line, and the
  bottom of that box is what rests on the baseline. None of it applied. The advance was the CONTENT
  width and the rectangle recorded was the content box, so a border reserved no space, was never
  drawn, and was invisible to the box comparison as well — both sides were reporting a box that
  agreed by accident whenever there was no surround to disagree about, and every image in the corpus
  before `image/inline_surround` had none.
- **The content rectangle is carried rather than derived.** A marker image's style is the LIST
  ITEM's, so deflating by that surround would shrink the bullet and painting its background would
  draw the item's own a second time. `InlineImage.Decorated` separates the two, and `block/list_image`
  is what noticed: its PDF grew a redundant fill while its pixels stayed identical.
- **A percentage width resolves against the CONTAINER, not against what is left of it.** `width: 50%` on an image in a 600px block is 300px of picture whatever padding the image carries — taking the image's own padding and border off the 600 first makes a padded image narrower than an unpadded one asking for the same share. Measured; `image/percent_width` keeps it, in both box-sizing modes, and its heights are what check that the aspect ratio is applied to the content box on both.
- **The vertical surround is its own quantity, not the horizontal one.** `box-sizing: border-box` takes the padding and border out of a declared `height` as well as a declared `width`, and the two pairs differ the moment the padding is not uniform — so deflating a height by the horizontal pair feeds a wrong number into the aspect ratio and the WIDTH comes out wrong too, on the axis nobody declared. `image/percent_width`'s `#ratio` is 250x120 against the 170x120 that mistake produces.
- **Clamping a width has to rescale an auto height.** `max-width: 100%` on a photograph in a narrow container must shrink both dimensions; rescaling only the width is how images end up distorted in responsive layouts. `ReplacedSizing` does it, and `image/max_width` exists to catch a regression.
- **`border-radius` clips a picture to its CONTENT box**, the radii less the border and the padding. It did nothing.
  A background image and an `overflow` box are clipped by the same curve. `image/rounded` measures it.
- **And so does clamping a HEIGHT**, which it did not, so `max-height` on a photograph squashed it.
  With neither dimension given, CSS 2.1 §10.4's table decides: of two limits on one side the one
  broken by more wins and the other dimension follows, and two pulling opposite ways are both kept and
  distort. With one given, it takes its own limits first, the other follows from the ratio and then
  takes its own, without changing the first. An `aspect-ratio` replaces the picture's, and under
  `border-box` is of the border box. `image/limits` and `image/limits_sized` measure it.
- **A percentage width on an image is `auto` while its container is being sized from it.** It was taken
  of nothing, so a picture with `width: 100%` in a float was not drawn. It counts at its own size
  towards the most the container wants and as nothing towards the least, which is what lets
  `max-width: 100%` keep it inside a narrow column. An SVG with only a `viewBox` asks for nothing at
  all, and for 300px where it has a percentage width. `image/shrink_to_fit` measures it.
- **`min-width` and `max-width` count beside a declared `width` when a parent is sized by its content.**
  `IntrinsicWidths` returned the declaration as it stood. A percentage limit counts for nothing there
  and applies afterwards. `block/limited_widths` measures it.
- **A percentage limit counts on a box sized by its content too**, once that size is known.
  `block/percent_limits` measures it on floats, inline-blocks, tables, flex containers and absolute boxes.
- **Corpus options are per scenario, not shared.** `CorpusRunner.Options(directory)` sets the base URL a relative `src` resolves against. Calling the parameterless overload for a scenario silently drops every image and reports the absence as a layout difference — which is exactly how a wrong `BoxFidelityTests` baseline nearly got promoted.
- **`OS/2` bit 7 (`USE_TYPO_METRICS`) changes which vertical metrics win.** When set, `sTypo*` beats `hhea`. Browsers honour it, so `OpenTypeMetrics` does too; ignoring it puts every line box a few percent out, which compounds into a wrong page count.
- **Text is shaped, not summed.** `krilla_font_shape` exposes the rustybuzz krilla already links, so advances carry kerning and ligatures. Reusing krilla's shaper rather than adding a second one is the point: two shapers would eventually disagree, and a measurement that disagrees with the drawing is worse than no measurement. `ShapedText` shapes each inline item once and answers sub-range questions by summing known advances — shaping per candidate substring instead would make laying out a paragraph quadratic in its length.
- **`krilla_font_new` keeps the font bytes.** krilla's `Font` will not give them back (`font_data`, `index` and `variation_coordinates` are all `pub(crate)`), and shaping needs them. The same `Arc` goes to krilla, so this shares one allocation rather than holding a second copy of every font file.
- **A glyph run is freed by `krilla_glyphs_free`, not `krilla_buffer_free`.** A glyph is 40 bytes with 8-byte alignment, so returning it through the `u8` path would hand the allocator the wrong layout.
- **Whitespace-only inline content generates no box.** The newline between two block elements is collapsible whitespace, and wrapping it in an anonymous block gives every indented document a blank line before each section.
- **An anonymous block is one per contiguous RUN, not one per container.** `BoxBuilder.CloseRun` closes a run at a block-level sibling and appends it, so the children stay in source order. Gathering every run into a single block and putting it first is cheaper and is right until a container has text AFTER a block child, at which point the document is reordered — which is what `block/anonymous` measures. A float or an absolute box does NOT close a run: it is out of flow, so the text either side of it is one paragraph flowing around it, and that is also what keeps the child index each out-of-flow box recorded correct without any shifting afterwards.
- **A run with no text in it can still be content.** `HasContent` looked for text, images and forced
  breaks, so an inline-block alone between two blocks was dropped with everything in it. It counts
  however small it is, and so do a `<wbr>` and an empty inline element with a horizontal margin, border
  or padding, each of which makes a line. `inline/inline_block_alone` measures it.
- **Text in an anonymous block is still its container's own text.** It has no selector, which is what
  tells it from an inline element's in `InlineLayout.IsElement`. Told apart by its style alone, a cell's
  `middle` moved the text beside a block by half an x-height.
- **An anonymous block INHERITS**, `text-indent`, `text-align-last` and `visibility` included. The indent
  is for the first run of the container only, but for every flex item. `block/anonymous_inherit` measures
  it.
- **An image that krilla cannot decode is one that does not resolve.** krilla decodes when the document is
  finished, so a broken SVG or a truncated PNG failed the whole conversion. `ImageData.CanDraw` draws it
  into a document of its own first. A truncated JPEG passes, krilla copying those as they are.

## Traps around list markers

There is no specification for any of this. CSS says a marker is placed "outside the principal box" and leaves every offset to the user agent, so — as with `line-height: normal` — there is no correct value to compute and agreeing with the reference browser is the only useful target. Every number in `ListMarkers` was measured out of headless Chromium across seventeen font sizes and three families, and each reproduces Chrome exactly at all of them.

- **The arithmetic is integer, and the truncation is the point.** A symbol's side is `(ascent * 2 / 3 + 1) / 2` and its top is `ascent - 3 * (ascent - ascent * 2 / 3) / 2` above the baseline, both in whole pixels off the whole-pixel ascent. No rounded float expression reproduces the uneven steps this produces — 14px and 15px text share a four-pixel bullet, then 15px and 16px share a five-pixel one.
- **Chrome's marker geometry is device-scale dependent.** The same page at a device scale factor of 8 puts its bullets somewhere else entirely, because the whole-pixel rounding happens in device pixels. Probe it at one device pixel per CSS pixel or the numbers you measure will not be the ones the corpus needs.
- **A marker hangs off the item's BORDER edge, not its content edge.** So `padding-left` on an `<li>` indents its text and leaves the bullet where it was. Measured, and not what a reading of "outside the principal box" suggests.
- **A marker sits on the item's first line, but is sized by the item's own font.** The two come from different places: the baseline is a layout result and may be several blocks down and below a margin that collapsed through, while the size follows the `<li>`'s own ascent. An item whose only child is 32px text still gets the bullet its own 16px style asks for. That is why `ListMarkers.Place` runs at the END of `BlockLayout.Layout`, after the subtree.
- **An `outside` marker is moved by a float beside the line, and not by an indent or an alignment.** An
  `inside` one is moved by all three, being part of the line's content. `block/inside_markers`
  measures both. It has to be a float from BEFORE the item. One inside the item moves the text and leaves
  the marker where it was, which `block/marker_images_floats` measures.
- **An `inside` marker is the first thing on the item's first line**, ahead of a `::before`. Where the item
  starts with a block it gets a line of its own above it. `block/inside_marker_blocks` measures it.
- **A number is text and a bullet is not.** The space after a number is dropped at the end of a line,
  widened when the line is justified, and takes `letter-spacing` and `word-spacing`. The gap after a
  bullet or an image is only a width. `block/inside_marker_text` measures it.
- **An item with nothing in it is a line tall.** So is one with only white space or an empty `<b>`, the
  marker needing a line to stand on. It had no height, and the next item was drawn over it.
  `block/empty_items` measures it.
- **A counter marker's text is `N. ` — with the trailing space — right-aligned so the END of the advance lands on the edge.** Dropping the space moves every number four and a half pixels right at 16px. It is shaped through `ShapedText` like any other run, so the glyphs painted are the ones measured.
- **`circle` must be STROKED, not filled as a ring of two contours.** Both give the same nominal shape, but the corpus reference is Chrome's PDF rasterised by PDFium, so constructing the shape the way Chrome does is what makes the pixels agree — an annulus left a visible thickness difference along the top and bottom arcs, and stroking removed it. This is the general lesson the corpus keeps teaching: matching the browser's construction beats matching its description.
- **A uniform border must be one ring, not four mitred trapezia**, and a rounded one a STROKED ring. Two antialiased edges meeting on a mitre diagonal do not composite to full coverage, so every corner pixel comes out part transparent — about six pixels per corner, measured. Browsers have the same special case for the same reason. `PaintBorders` mitres only when the four edges do not share a colour, which is the only time the diagonal is visible anyway.

## Traps in the presentational attributes

HTML defines `<table width>`, `<td bgcolor>`, `<p align>` and the rest as declarations in an origin
of their own, above the user-agent sheet and below every author rule. AngleSharp.Css 1.6 maps them
itself, as author declarations of specificity zero that precede every author rule — which is the
origin HTML asks for, so the value test this engine used to fake it with is gone along with most
of the mapping. `ua/presentational`, `ua/presentational_text` and `ua/presentational_images`
measure every attribute against Chrome, all three geometry-exact; with AngleSharp's mapping alone
they are up to 54px out, and with the hand-written mapping the upgrade replaced, 106px.
`ua/presentational_row_groups` measures a row group's `valign` reaching its cells, and
`ua/align_blocks` what `align` does to a block inside the element carrying it.

- **The defaults move with AngleSharp, and an upgrade does not say so.** 1.6.0 gave the row groups
  the HTML Standard's `vertical-align: middle` where 1.0.2 gave `inherit`, and a hint written
  against the old string silently stopped applying — the same shape that made `<td align="right">`
  left-aligned. Both corrections below are value tests against AngleSharp's own output, so re-run
  the `ua/presentational*` scenarios on every AngleSharp.Css bump; they are what notice.

- **AngleSharp's mapping is the HTML Standard's rendering section, and the largest place Chrome
  disagrees with it is the bordered table.** `<table border>` becomes `1px outset gray` on the table and `1px inset
  gray` on every cell; Chrome derives the bevel from `currentColor` instead, which is what makes a
  plain `<table border="1">` `#a8a8a8` over `#545454` rather than `#d4d4d4` over `#2c2c2c` — every
  bordered table in every legacy document. It also draws a table carrying `bordercolor` SOLID, and
  reads `border="5%"` as five pixels where AngleSharp reads one.
- **That is CORRECTED, which is a value test of a different kind.** Where the cascade holds exactly
  AngleSharp's own string, `PresentationalHints` overwrites it — `outset`, `inset`, and grey as the
  cascade serialises it, `rgba(128, 128, 128, 1)`. The constant is the weak point: a change to that
  serialisation silently turns the correction off, and `#bevelled` in `ua/presentational` is what
  notices. An author who restates exactly grey or `outset` on a bordered table loses to the
  attribute, origin not being exposed.
- **A colour written without its HASH reaches nothing through AngleSharp**, because it hands the
  value to the CSS parser, and a standards-mode CSS parser refuses `cc3333`. For a `bordercolor`
  that loses the whole `border` shorthand, so the table has no border at all. The fallback is HTML's
  LEGACY colour parse rather than a hash put back: three digits pad out, so `fff` is `#0f0f0f`, and
  eight lose their alpha, so `dde6f0aa` is `#dd6faa` — both measured. Only six come out the way the
  hash would have them. A value the legacy parse reads only by turning other characters into zeroes
  (`chucknorris`, `#c00000` in a browser) is still reported rather than painted.
- **AngleSharp is STRICTER than a browser about digits.** `<font size="5px">` and `<hr size="9px">`
  reach nothing through it, where Chrome reads the leading digits. And an `<hr size>` of one or less,
  or of nothing readable at all — `"0"`, `"abc"`, empty — is a ONE-pixel rule in Chrome, its bottom
  border dropped, which neither AngleSharp nor the old mapping did.
- **Two things AngleSharp applies are things Chrome IGNORES, and they are reported rather than
  undone.** `<table align="middle">` centres the table, and a list type from the other kind of list
  — `<ol type="disc">`, `<ul type="a">` — replaces the list's own. A value test cannot separate
  either from an author rule common in its own right (`table { margin: 0 auto }`, `ol { list-style:
  none }`), so undoing them would break more documents than it fixes.
- **What AngleSharp does not map at all is small**: `<caption align>`, whose `top` and `bottom`
  choose `caption-side`; `<img align="center">` and `"abscenter"`, a browser's aliases for `middle`
  and `absmiddle`; `<br clear>`, whose `all` is `both`; and `height` on a row group.
- **`-webkit-baseline-middle` is a value of the CASCADE, not an author's spelling.** AngleSharp
  maps `<img align="middle">` onto it, as Chromium does, and it parsed as nothing and fell back to
  baseline. It puts the picture's middle ON the baseline, which is CSS `middle` without the half
  x-height — a 32px image 16px down rather than 12 — so it is `VerticalAlignKind.BaselineMiddle`
  rather than an alias. The `-webkit-` alignment keywords on `text-align` arrived by the same route.
- **The old mapping was WRONG on six**, each found by measuring after the upgrade rather than by
  reading: `width="0"` on a table or cell, which a browser ignores and the old mapping turned into a
  table one word wide; a percentage `cellspacing`, likewise ignored; `<caption align="left">`, which
  leaves a caption centred; a `<font face>` the CSS parser cannot read, which a browser drops WHOLE
  rather than quoting each name into a family; `<menu type>`, which no browser reads; and the
  hashless colours above. Hand-written mapping inherits the reading of whoever wrote it; this is the
  general case of a residual with a stated cause still being a guess until something measures it.
- **`<font>` was BLOCK-LEVEL**, and that is the largest thing the round found. AngleSharp's sheet
  gives it no `display`, so every run it wrapped went on a line of its own — a whole-document
  difference in exactly the documents that still contain one, and invisible until six `<font size>`
  spans came out on six lines. `big`, `tt`, `strike`, `acronym` and `nobr` were in the same state.
- **`<hr size="9">` is nine pixels tall, not eleven.** A rule is a zero-height box drawn entirely by
  its 1px border, so `size` asks for a thicker BOX and the two border pixels come out of it. It
  comes out of the coloured case too, where HTML's own wording reads as though a coloured rule keeps
  the whole number.
- **`<hr noshade>` is a solid GREY bar** — not the element's colour, not the shades a carved rule
  derives from one, and FILLED rather than outlined. Without the fill a literal reading of
  `border-style: solid` gives a nine-pixel white bar with a hairline round it.
- **`<font size>` is a table of seven keywords**, and the relative form counts from 3 rather than
  from the parent, which is what stops a nested `size="+1"` growing without bound. `size="7"` is
  `xxx-large`, a keyword the table did not have: nobody writes it in a stylesheet, and the attribute
  is where documents ask for it.
- **An attribute is reported exactly when it is not rendered the way a browser renders it.** What is
  left in `UnsupportedAttributes` is the attributes that reach no property at all — `rules` and
  `frame` on a table, and body's three link colours, which need a `:link` of their own to land on —
  while `PresentationalHints` reports a colour only the legacy parse reads and the two things the
  cascade applies where a browser ignores them.
- **A value that names NOTHING is silent, and used to be reported.** `align="char"`, `type="q"`,
  `width="abc"`, `<caption align="left">`, a `face` the CSS parser refuses: measured one at a time,
  Chrome ignores every one of them exactly as this does, so the output is already the browser's and
  a report is a false positive — the no-op rule `float: none` follows, applied to markup. It went
  unnoticed for as long as no corpus scenario carried such a value, and
  `DiagnosticTests.TheCorpusReportsNothing` caught it the moment one did, which is that test working
  as designed.

`align` needs more than a mapping, and the rest of this section is about it. AngleSharp.Css 1.5
started mapping it on `div`, `td`, `th`, `tr` and the row groups onto
`text-align: -webkit-left|-webkit-center|-webkit-right`, which is what Chromium does — and in
Chromium those keywords align more than text. `ua/align_blocks` measures that half, geometry-exact
and pixel-identical, and every rule below was probed out of the browser one arrangement at a time
before any of it was written:

- **A `-webkit-` keyword aligns a narrower BLOCK child as well as the text.** That is what centres a
  table inside `<div align="center">`, `<center>` or `<td align="center">` — how legacy HTML centres
  anything — and the plain keyword does not do it: `text-align: center` centres the text and leaves
  the table at the left edge. Neither the parse nor the margin resolution knew, so every such table
  was at the left edge with nothing reporting it. `ComputedStyle.BlockAlign` carries the
  distinction, inherited with `text-align`, and it is the CONTAINER's value that places a box —
  `BlockLayout.Place` hands it to the margin resolution — so a child declaring `text-align: left`
  for itself is still centred.
- **An `auto` margin on EITHER side switches it off.** Only a box whose two horizontal margins were
  both given is aligned; `margin-right: auto` keeps a child of a centred div at the left edge, and an
  `<hr>` inside `<div align="right">` stays centred, its user-agent margins being `auto`.
- **The author's margins are KEPT, and it is the MARGIN box that is aligned.** What is left after
  both margins is added to the left one: half of it to centre, all of it to align right. So
  `margin-left: 40px` on a 200px child of an 800px centred container puts it at 320, where centring
  the border box gives 300 and honouring the margin alone gives 40. Only what is left OVER is
  shared — a box wider than its container stays at its left margin.
- **An HTML `<table>` RESETS a `-webkit-` keyword to the initial value**, inherited or declared —
  Chromium's style adjuster, not CSS. So a table inside `<div align="center">` is centred, while a
  table in one of its cells sits at the cell's left edge and the cells' TEXT is left-aligned, where
  `<div style="text-align: center">` would centre that text. By element rather than by `display`:
  a `div` with `display: table` keeps the keyword. The one rule here no reading of anything
  predicts, found by a probe that expected the opposite.
- **Only an in-flow block child is aligned.** A float, an absolute box, a flex item and a table
  cell are each placed by a rule of their own and none of them moves. `align` on a heading gives the
  plain keyword in Chromium, and a `th`'s user-agent centring is `-internal-center`, which centres
  text and aligns no block.
- **AngleSharp gives `<p align>` the PLAIN keyword, and Chromium the `-webkit-` one.** A paragraph
  reaches a block child only through `display`, but it does: `<p align="center">` centres a
  `display: block` span and `<h3 align="center">` does not. So the plain value the attribute produced
  is overwritten as a correction — `Hints.Set`'s `replacing` argument, the same route the bordered
  table's takes — and that carries a correction's limitation: `<p align="center" style="text-align: center">` aligns the
  span here and not in Chromium, the author's declaration and AngleSharp's mapping arriving as the
  same string. Confined to the paragraph, because `div` and the table parts already arrive with the
  `-webkit-` keyword and need nothing replaced; widening it would make an author's
  `text-align: center` on a `<div align="center">` centre the tables it was written to leave alone.
- **`<center>` was the plain keyword too**, in AngleSharp's sheet and in `UserAgentStyles.Corrections`
  both, so a table inside one stayed at the left edge. It is `-webkit-center` now, Chromium's own rule.

## Traps in what the corpus's pixels actually measure

`text/kerning` sat at SSIM 0.9945 for a long time with its cause recorded as **sub-pixel glyph
positioning**, suspected to be accumulated float error against Chrome's 1/64px `LayoutUnit`, and
the todo recommended positioning each glyph from a rounded-to-1/64 running origin. Every part of
that was wrong, and the recommended experiment would have changed nothing. Thirty-odd other
scenarios had been given the same cause by analogy.

- **The glyph positions the two PDFs ASK FOR are identical.** Computed out of both content streams,
  the worst disagreement anywhere on the page is six MILLIONTHS of a pixel. So is every outline,
  byte for byte, hinting instructions included — and `gasp`, the one table Chromium's subset carries
  and krilla's does not, changes nothing: hiding it from Chromium's own file renders identically.
- **PDFium TRUNCATES a fractional `/W` glyph width to an integer.** Chromium's printer writes an
  explicit `Td` before every glyph, so its file does not care; krilla writes one `TJ` array per run
  and leans on `/W` for the base advance, so ours does. Liberation Sans at 2048 units per em gives
  widths like 666.9922 and 943.84766, every glyph loses up to a thousandth of an em, and the loss
  ACCUMULATES along the run.
- **Proved by writing the widths already FLOORED**, which renders byte-identically to the
  unmodified file — zero differing pixels, which is only possible if PDFium was flooring them
  anyway. That is the test worth copying: not "does my fix improve it" but "does the file the
  renderer is BEHAVING as though it read render the same as the file it was given".
- **PDFium truncates for BOTH producers, so what matters is where Skia stops relying on `/W`.** Where
  Chromium leans on the widths exactly as krilla does, both truncate identically and the renders MATCH,
  which is why `ua/paragraphs` is pixel-identical. Where Skia writes a position of its own, it is immune
  and krilla is not. It writes one for every glyph of KERNED text, which is why the two scenarios written
  to exercise kerning and ligatures are the worst.
- **It is the cause nearly everywhere else too**, and this said for a long time that it was not. Reading
  where PDFium itself puts each glyph of both files (`FPDFText_GetCharOrigin`) settled it: of the 117
  scenarios looked at that differ from the browser, 66 have letters in another third of a pixel, and nearly
  all of those letters are a hundredth or two to the left. Two earlier attempts went by the ink and by the
  widths, and both were wrong.
- **It is upstream and there is nothing to do here.** krilla writes the fractional width and derives
  its `TJ` kerning adjustments from the full-precision advance, so the two agree and the PDF is
  correct for any renderer that honours `/W`. PDFium is the lossy one — and PDFium is what Chrome
  views PDFs with, so it is worth reporting rather than shrugging at. The fix is to write `/W` as
  integers AND derive the adjustments from those integers. Rounding the widths WITHOUT recomputing
  the adjustments makes almost every scenario worse, measured, because it moves the intended
  positions instead of the rendered ones.
- **PDFium draws a glyph at the third of a pixel at or below its position**, which is how a hundredth of a
  pixel shows. A letter that belongs at 8.000 and comes out at 7.987 is drawn a whole third to the left.
- **The lesson is one this file already recorded and the corpus did not apply.** `ua/hr`'s notes had
  called a residual "the shading of Chrome's `inset` against a solid line" when the truth was that
  the rule was not drawn at all, and the entry above it says so: **a residual with a stated cause is
  still a guess until something measures the cause.** Repeating a plausible cause across thirty
  scenarios does not make it evidence — it makes one guess look like a pattern.

## Traps in flexbox

The scenarios in `flex/` and `page/flex_break` are all geometry-exact against Chrome. Unlike almost everything else here, flexbox IS specified in usable detail, so the rules
below are the specification's rather than measurements taken off a browser — and the corpus is what
says the specification was read correctly, which on four counts it had not been.

- **A flex container does NOT take over from `BlockLayout` the way a table does.** Its own box is an
  ordinary block box — same width resolution, same margins, same `min-height` clamp, same relative
  offset, same list marker — and only the ARRANGEMENT of its children differs. So `FlexLayout`
  replaces one step of `BlockLayout.Layout`, the step that stacks the children, and inherits every
  other rule already measured against Chrome. A table cannot do that, its own width being a result
  of sizing its columns. Getting this the other way round means restating twenty rules and
  rediscovering their traps.
- **Everything is written in MAIN and CROSS terms, mapped once.** The axes are settled at the top of
  `Layout` and nothing below asks which `flex-direction` is in force, which is what lets one
  implementation carry all four — and what keeps `column` from being the afterthought it usually is.
  The mapping back to a rectangle happens in `Place` and nowhere else, which is also the only place
  the two REVERSE directions mean anything: a reversed axis is a subtraction there, and
  `wrap-reverse` is the same subtraction on the cross axis, so the two compose without either
  knowing about the other.
- **A column item's CROSS size is its width, and it has to be settled whether or not its main size
  was declared.** It was settled only on the branch that needed it to measure a natural height, so
  every column item with a declared HEIGHT came out at a width of zero — a whole column of invisible
  boxes, in the arrangement most likely to be written. `flex/column` could not see it, every item
  there being sized by its content; `flex/direction` found it on its first render.
- **§9.7's loop freezes the items whose own CLAMP moved them**, not the items whose size exceeds
  their base. Reading the total violation's sign against each item's size instead freezes every item
  that grew at all, so the first pass freezes the lot and the space a cap released goes nowhere.
- **And the remaining free space is measured against each unfrozen item's BASE size**, never against
  whatever the previous pass clamped it to. Counting the clamped size makes the space a clamp
  released invisible a second time — the pass that freed sixty pixels by capping one item then has
  sixty to share rather than the four hundred and sixty that are really left. Both of these are one
  line each and both are entirely plausible readings; `flex/basic`'s `#bounds` is the row that
  separates them, and it needs an item hitting a maximum AND an item hitting a minimum in the same
  line.
- **Growing and shrinking are not symmetric.** Growing shares the free space in proportion to the
  grow factors alone; shrinking scales each factor by the item's own INNER base size first, so a
  wide item gives up more than a narrow one carrying the same `flex-shrink`. Without the scaling a
  row of differently sized items loses the same number of pixels from each and the small ones vanish
  first. It is the one place the algorithm leaves border boxes, and §9.7 says so explicitly.
- **The automatic minimum size is what makes `flex-shrink` usable**, and it is reached through a
  property whose value is `auto` rather than through anything the document wrote. `min-width`'s
  initial value IS `auto`, so changing the engine's default from zero to `auto` is a correction
  rather than a hack — and it disturbed nothing, because every site that reads the property goes
  through `ResolveOrNull` or tests for an absolute length and `auto` falls out of both. Its two
  halves are the CONTENT size suggestion (the min-content size) and the SPECIFIED one (the declared
  main size), and it is the SMALLER of them: reading it as the content minimum alone makes a
  deliberately narrow item wide again. In a column the first of them takes a layout of its own with
  the declared height left out, which `NaturalHeight` does only where the container can squeeze the
  item. A picture keeps the height it declared, and an item with an `overflow` has no minimum at all.
  `flex/automatic_minimum` measures it.
- **An image keeps its proportions through a stretch, a grow and a shrink.** Whatever its width comes to,
  a height it did not declare follows from the ratio, and the other way about. An image stretched
  across a column kept its own height, 190x32 where Chromium has 190x95. Three things stop it: a
  WRAPPING column sizes the item by its content and stretches it afterwards, a row stretches an image
  only from a definite height, and an SVG with only a `viewBox` does not shrink below the room there
  is. `flex/image_stretch` and `flex/image_sizes` measure it.
- **A `flex-basis` smaller than the content is raised to it in a column with no height.** A box with an
  `aspect-ratio` that is not stretched takes its width from the height it was flexed to.
  `flex/ratio_basis` measures both, and names the one case left out, where Chromium's printed page
  disagrees with its own layout.
- **A `min-height` or a `max-height` on the container is part of the arrangement**, not a clamp
  applied after it. Items are aligned, justified, grown and wrapped in the height the limits leave, so
  `min-height` with `align-items: center` centres. It is still not a DEFINITE height: a percentage in
  an item is of nothing, where one in an item stretched across a row is of that item's height.
  `flex/min_height` measures it.
- **What a column item grows or shrinks to is definite only sometimes**: where the container has a
  height, or where the item's own basis is one, `flex: 1 1 0px` included and `flex: 1` not, its basis
  being a percentage. `BlockLayout.Layout` takes the other kind as `loose`.
- **Lines share out the container's height BEFORE items stretch**, so a stretched item in a wrapped
  row takes in what its line was given.
- **An item is ASKED what it comes to and laid out only once.** A column wants the height of each item
  before it can flex any of them, and then lays it out at another. Doing both doubled the work with every
  container inside another, and one 24 deep took over a minute. `FlexLayout.Extent` keeps every answer
  on the box, and `Place` lays an item out with the last sizing it was given. `NestingTests` holds it,
  along with the row that is stretched, the ratio that is asked about first, and the empty block.
- **A flex LINE is not a table row, and that was measured rather than reasoned.** It looks like one
  — items side by side, so a break through the middle seems certain to leave the shorter items'
  backgrounds on the page before and their content on the page after — and it was written as an
  unbreakable unit on exactly that argument. Chromium FRAGMENTS a row container at the page edge
  instead, which is CSS Flexbox §11's own rule, its items being broken in parallel. Deleting the
  rule took `page/flex_break`'s first page from 0.9683 to identical, because the ordinary
  line-based candidates already give the browser's answer.
- **Every child of a flex container is an ITEM, including a run of bare text.** So a flex container's
  inline content has to be closed into anonymous items even with no block sibling to close it at;
  without that the container is an inline container, the flex layout sees no children whatever, and
  the text vanishes. Whitespace-only runs still generate nothing, or every indented document would
  grow blank columns.
- **A flex item is blockified and does not float.** `float` and `clear` create neither floating nor
  clearance for one (§3), and honouring the declaration takes the box into `LayoutBox.Floats`, at
  which point the flex container arranges everything except it and NOTHING places it — silent
  content loss from one declaration CSS says to ignore. Blockification changes only the outer half
  of the display, so an `inline-flex` item becomes a `flex` rather than a block.
- **An auto margin absorbs ALL the free space before `justify-content` is consulted**, on both axes.
  A container declaring `space-between` beside an item declaring `margin-left: auto` honours the
  margin and packs everything else to the start, which is why the two are so often written together
  by mistake.
- **Negative free space goes to the END rather than being shared.** `space-between` on an
  overflowing line packs to the start and the first item stays visible — the same rule
  `position/auto_margins` records for an over-constrained absolute box, reached from a different
  specification.
- **`align-content` reaches nothing on a single-line container**, which is CSS's own rule and the one
  thing about the property that surprises people: centring a lone line is `align-items`' business.
  A `flex-wrap: wrap` container holding one line is still MULTI-line, though, so the gate is on the
  wrapping mode rather than on the line count.
- **`align-items: baseline` needs the cross axis to be the block axis**, a baseline being a
  horizontal line, so in a column container it behaves as `flex-start`. That is CSS's own fallback
  rather than a simplification. An item with no line box has its baseline SYNTHESISED from its
  border box, so an empty item aligns by its bottom border edge instead of dropping out of the
  group.
- **A line's cross size is the deepest baseline plus the furthest descent below any baseline**, a
  sum no single item accounts for — the same rule a table row's height follows, reached from a
  different specification.
- **`order` is a VISUAL reordering, so the box tree keeps document order** and the algorithm sorts a
  view of it. That is what keeps the tag tree, the box dump and the link resolution reading the
  document rather than the picture. The sort has to be STABLE, ties falling back to document order —
  the same requirement `z-index` carries, and unstable is correct on every arrangement where no two
  items share a value.
- **An absolute child with no offsets goes where the container would put a sole ITEM**, by its margin
  box. So `justify-content` and `align-items` both reach it, `align-self` too, and `align-content`
  does not. The child's size is not known until the second pass, so what flow records is a SHARE of
  the room, and it records it once the container has its final height. `flex/absolute_static` measures
  it.
- **An item's position is also how far it moves**, every item being laid out with an assigned main
  size and so starting at the origin. A relatively positioned one starts there too, its offset being
  added after flow.
- **A flex container's intrinsic width is the SUM of its children where a block's is the largest of
  them**, which is what an `inline-flex` on a line, a shrink-to-fit float and a table cell all need.
  Reading one as the other makes an inline-flex chip exactly one item wide, and nothing about the
  arrangement inside it looks wrong.

## Traps in the flex properties, which AngleSharp mostly does not pass through

Four workarounds, and each was found by putting one declaration at a time through the cascade and
printing what came back — the same audit `CLAUDE.md` recommends below, run before a line of layout
was written rather than after.

- **The `flex` shorthand's omitted components come back present-but-EMPTY, and empty means the
  SHORTHAND's default rather than the property's.** `flex: 1` is `1 1 0%`, and it arrives as
  `flex-grow: 1` beside two empty strings — so reading those as undeclared gives a basis of `auto`,
  which sizes the item by its own content instead of letting it share the line equally. That is the
  whole of what `flex: 1` is written for, and it is a different layout rather than a different
  number. An empty string is not distinguishable from an absent property by value, and `GetProperty`
  is no help — it returns an object for every property in CSS — so the block is ENUMERATED. Only for
  a flex item, which is what keeps the scan off the rest of the document.
- **`flex: none` is dropped entirely** — no longhand comes back at all — so it is recovered from the
  stylesheet's own text. `flex: initial` needs none of that: it arrives as three literal `initial`s
  and expands to the values they fall back to anyway.
- **`gap`'s two values are TRANSPOSED.** CSS writes it `gap: <row-gap> <column-gap>`; the cascade
  hands the first back as `column-gap` and the second as `row-gap`, which is the picture rotated.
  It cannot be recognised from the cascade either, being byte-for-byte what an author writing both
  longhands column-first produces, so the shorthand is recovered from the source. The ONE-value form
  is right as it stands, leaving `row-gap` empty, which means "the same as the other".
- **The CSS Box Alignment keywords are dropped**: `start`, `end`, `normal` and `space-evenly` on all
  of `justify-content`, `align-items`, `align-content` and `align-self`. Only the Flexbox Level 1
  spellings survive. Those are worth escaping rather than recording, being what a stylesheet written
  this decade uses — so the source is consulted where the cascade said nothing, which is the one
  case a dropped declaration can be inferred from. It carries one limitation of its own: a document
  mixing a dropped keyword with a surviving one in two rules leaves the surviving one winning the
  cascade, so the source is never consulted and the author's real answer is still lost.
- **Which gap is which depends on the direction.** For a row container the gap between items is
  `column-gap` and the gap between lines is `row-gap`; for a column container the two exchange. The
  properties name an AXIS, not a role.

## Traps in tables

Like list markers, almost none of this is specified in usable detail. CSS 2.1 §17.5.2 describes the automatic column algorithm as a sketch and explicitly leaves the distribution to the user agent, so `TableLayout`'s numbers were measured out of Chrome across thirty-two constructed cases rather than derived. They reproduce it to within a hundredth of a pixel on every one.

- **The column algorithm is two rules, not one, and which applies depends on the table's width.** Above its max-content width, each column gets a share proportional to its max-content width. Between min-content and max-content, each column gets its min-content width plus a share of the slack proportional to how much it could grow. Using either rule alone is visibly wrong in the other regime, and both look plausible in isolation.
- **Those are for columns with neither a width nor a percentage.** Percentages are served first, then
  widths, then the rest, and what is left over goes the other way: to the rest if there are any, then to
  the widths, then to the percentages. `TableColumns` has all of it and `table/mixed_columns` measures it.
- **A percentage column widens a table that declares no width.** The table is as wide as makes the column
  that percentage of it, and as makes the others what the percentages leave. At 100% it fills its
  container. The first percentages win once they come to more than 100, where the fixed layout scales
  them. `table/percent_columns` measures it.
- **It does not while the table is only being MEASURED for a cell or a flex container round it**, or a
  column of 100% would make every table outside as wide as the page. `table/percent_columns_inside`
  measures it.
- **A column that no cell STARTS in is no column**, in the automatic layout: it has no width and no gap beside it.
  It got a share of both. A `<col>` with a width makes it one, even past the last cell, and a `<col>` with none or
  `0` does not. A width on a cell that goes across such a column is not the width of the one that is left.
  `TableGrid.Merge` takes them out and `table/unstarted_columns` measures it. In the fixed layout all are columns.
- **A colspan shortfall is shared by those same rules.** For columns with no width of their own the first is proportional to content. Sharing a wide spanning cell's extra width equally puts it into columns that had almost nothing in them.
- **A rowspan shortfall goes to the first of these that there are**: the rows after its first that another
  spanning cell starts in, equally; the rows with some height that declared none, in proportion to it; the
  rows with some height; the last row. It was shared equally over all of them. Cells are taken by the row
  they END in, and the later start first. `table/rowspan_heights` measures it.
- **A part of a table that is absolute is no part of it.** It takes no column and no room, and
  the cells either side of it meet. Its static position is after the cell before it, at the top of the row.
  It went to the left edge of the table. `table/absolute_parts` measures it.
- **A floated one is a block float in a cell**, one made for it or the one the words beside it are in. So is
  any other float that is a child of a table, a group or a row. That cell counts it in its width and has its
  baseline at the bottom of it. `table/floats` measures it.
- **A declared width on a table is a BORDER-box width, and that is a user-agent RULE rather than a rule of table layout.** `UserAgentStyles.Corrections` gives tables `box-sizing: border-box`, so `width: 300px` with a 10px border leaves 280 for content — and an author who writes `box-sizing: content-box` on a table gets 320, which is what Chrome does and what proves the rule is where it is. `TableLayout.ResolveWidth` therefore goes through `box-sizing` like every other declared width instead of subtracting the border unconditionally. It is also a minimum rather than an instruction — a table never renders narrower than its columns' min-content widths, whatever the declaration says.
- **A percentage column width means different things to the two algorithms.** Automatic layout treats it as the whole column, border and padding included, because it competes with content widths that are measured that way. Fixed layout adds the padding on top, because there is no content to compete with and the percentage is the cell's own `width`. The difference is exactly the cell's padding, which is small enough to look like a rounding error.
- **In the fixed layout a `<col>` with a width wins over the first row's cell**, `0` included. A cell across
  columns splits its width equally over the ones with none. `table/fixed_columns` measures it.
- **A table as a flex item takes the size it is given**, on both axes. `flex/table_items` measures it.
- **A table is never narrower than its caption's longest word** — the caption's min-content width, not its maximum. Two captions sharing a longest word produce tables of exactly the same width however different their lengths.
- **A row's BASELINE and a row's HEIGHT come from different cells.** The baseline is the furthest any `vertical-align: baseline` cell carries its own first baseline below its border-box top; the height is that plus the furthest any of them reaches BELOW it. A one-line cell, a two-line cell and a 32px cell make a row 60px tall where the same three top-aligned need 44, and no single cell accounts for the number.
- **A cell with no line at all has its baseline at the bottom of its CONTENT.** The padding under that, and what is left of a height the cell declared, are below the baseline. Taking the cell's bottom edge instead is right only without either. `table/cell_baseline_empty` measures it.
- **Baseline is the property's initial value and NOT the usual case.** The user-agent sheet gives the row groups `middle`, and rows and cells `inherit`, so a cell only reaches `baseline` by asking — which is why implementing it moved no other scenario in the corpus. A `display: table-cell` on anything else starts at `baseline`, nothing declaring otherwise.
- **Chromium's PRINTER does not apply it.** It reserves the taller row the alignment demands and then leaves the content against the top of it, disagreeing with the same browser's `getBoundingClientRect()` by exactly the offset. `table/cell_baseline` is geometry-exact and pixel-different for that reason, and the disagreement is one-sided: the box geometry agrees with CSS 2.1 §17.5.4 and the print render agrees with nothing, including its own row height.
- **A cell's content is centred, and it is the CONTENT that is centred rather than the cell's height.** The user-agent sheet puts `vertical-align: middle` on the row groups and `inherit` on the cells, so the default is middle rather than the `baseline` the property's initial value suggests. And a cell with `height: 100px` holding one line is a hundred pixels tall with eighteen pixels of content: centring the used height leaves the text against the top edge, looking exactly as though vertical alignment were not implemented.
- **A column's widths are in whole 1/64ths of a pixel, rounded UP from what was measured.** A hundredth lost on the way is enough for the last word in the widest cell to stop fitting, which wraps it and makes the table a whole line taller.
- **A width declared on a CELL is a preference, not a floor.** It pins the column when there is
  room and is SQUEEZED when there is not, and the column still may never go below what its content
  needs: measured, a cell asking for 700px in a table declaring 300px comes out at 232.41, with the
  column beside it at its own min-content and the table exactly 300 wide. The shortfall comes out of
  the pinned columns in proportion to what each can give up. `table/declared_cell_widths` keeps all four
  arrangements. It holds with no width on the table too, where the CONTAINER is too narrow.
- **In a column with a width, other cells count only by their longest word.** The rest of their content
  does not widen it, whichever row comes first.
- **`caption-side` is read off the CAPTION and inherits.** It was read off the table's own style,
  which is where a stylesheet usually writes it and not where CSS puts the property — so
  `caption { caption-side: bottom }` was silently a no-op, and with it `<caption align="bottom">`,
  which maps onto exactly that declaration.
- **A caption is `-webkit-center`, not `center`**, so a block narrower than the caption is centred in
  it as well as the text. An author's plain `text-align: center` puts that block back at the left
  edge, which is the same rule `align` follows. `table/caption_block` measures it.
- **A caption is outside the table's FRAME and inside its BOX.** The background, the border, its
  radius and the shadow go round the grid alone. The outline, the rectangle a browser reports and the
  containing block of an absolute child take in the caption. `LayoutBox.Frame` is the first of those
  and `BorderBox` the second. The caption is as wide as the grid's border box. `table/caption_frame`
  measures it.
- **A table can have more than one caption**, and a browser lays out all of them: in document order on
  the side each asks for, margins added rather than collapsed, the table at least as wide as the widest.
  Only one was kept, so the others were lost with their content. `table/captions` measures it.
- **A declared height is the least height of the GRID**, the caption being extra, and content wins
  over it. What the rows do not need goes to the `tbody`s in proportion to their heights, and to a
  head or a foot only when there is no body. Inside a section it goes to percentage rows first, then
  to rows with no height of their own, then to all of them. A percentage on a row is of its section's
  FINAL height. A flex container stretches a table and a `top` with a `bottom` does not.
  `table/height` measures thirty-six arrangements.
- **A row group has a height too**, by property or by attribute, and it is the least height of that
  group. Its rows share what they do not need by the rules above. Out of the table's height,
  percentage groups are served first, then groups with no height, then those with one. A percentage
  group in a table with no height is `auto`. It gives a percentage in a cell nothing to be of.
  `table/group_height` and `table/group_shares` measure sixty arrangements.
- **A share is in whole 1/64ths of a pixel, the remainder going to the last**, on rows as on columns.
- **`min-height` and `max-height` do nothing on a cell, a row or a group**, which CSS 2.1 §10.7 leaves
  undefined. On the table they count. `table/cell_limits` measures it.
- **`min-width` and `max-width` count on a table**, down to the longest words of its columns and no
  further. In the fixed layout a cell's `max-width` counts too and its `min-width` does not.
  `table/limits` and `block/limited_widths` measure them.
- **A group with no rows is still a section.** It is shared with like the others, so an only `tbody`
  with nothing in it takes all of the extra height and an empty one beside a full one takes none, its
  height being zero. The gaps are beside ROWS, so it has none of its own. Its background is never
  painted, whatever height it gets. `table/empty_sections` measures it.
- **A row's or a group's background is painted BEHIND EACH CELL and nowhere else.** Painted as one
  rectangle, the row below covered the bottom of a cell spanning both, its border included. So the
  gaps between cells are bare, a spanning cell has its first row's background all the way down, and
  the CELL's `visibility` decides. A gradient or an image is still positioned in the row, and repeats
  below it. A `border-radius` on a row does nothing to its background. A shadow is the exception and
  goes round the whole row. `PdfPainter.Through` lists the cells and `table/row_backgrounds` measures
  them.
- **A percentage height in a cell is settled by a SECOND layout of the cell.** The rows are sized with
  every such percentage `auto`, and then the cell is laid out again at the height it ended up with.
  `TableLayout.FillCells` does that only where the cell's height is definite, which is Chromium's rule
  and not a guessable one: a `height` on the table of any kind, or one in pixels on the cell. A
  row's height, a `min-height`, a stretching flex container and a taller neighbour all fail to make it
  so. The rows keep their heights, so what comes out too tall hangs out of the bottom.
  `table/percent_content` measures it.
- **That second layout doubles the work at every level of nesting** unless the first is remembered,
  which is what `LayoutBox.Measured` is for. Tables filling tables fourteen deep took two seconds
  without it.
- **A percentage padding on a cell is of the ROW, except while the rows are being sized**, when
  Chromium takes it of the table. The two differ by the spacing at either end. It was taken of the
  cell's own width when aligning its content. `table/percent_padding` measures it.
- **An empty table occupies nothing**, not two pixels square. With no columns there is nothing for the edge spacing to be outside of.
- **A table lays out its children by ROLE rather than in order**, so a child with no table role is not merely misplaced — it is never positioned or painted at all. Unreachable from HTML, whose parser moves stray content out of tables, and reachable from `display: table` in a stylesheet. `BoxBuilder.TableFixup` wraps such children in anonymous rows and cells.
- **A table part with no table round it gets one, sized by its content.** `display: table-cell` on a
  `div` filled its container. Parts with only white space or a `display: none` between them share a
  table, and text or a block separates them. In an inline element the table is on the line. A floated
  part and a flex item are plain blocks instead. `text-align: center` does not move the table, where
  `align="center"` does. `table/stray_cells` measures it.

## Traps in repeating a table header and footer

`page/table_header` measures these against Chromium over three sheets, exact on all 99 boxes;
`page/header_band` measures that nothing else is in the band, over six, and `page/absolute_header` a
positioned table, both pixel-identical. `RunningContentTests` keeps the cases a browser reference
cannot express, each of which is about something NOT being repeated.

- **What ENDED on the page before lands in the band.** Room for the header is made by pushing the
  whole slice down, so what was off the top of the sheet no longer is, and the row before the break
  ends exactly at the page's top. In flow, under a filled header, it is painted over and nothing
  shows, which is how it lasted: it takes a header with no fill, or a table that paints after its
  header, to see it. `PageSlice.Ended` culls it.
- **That cull applies only on a page with a band.** Without one the paper does the cutting, and
  what hangs out of its own box is meant to survive it: Chromium paints an outline, an offset
  shadow and the descenders of a tightly set line onto the next sheet. Culling the box everywhere
  is the tidier rule, left every `page/` scenario pixel-identical, and lost all three.
- **What the break falls INSIDE resumes below the band.** A `tbody` with a fill of its own and a
  cell spanning rows either side of the break do not end at it, so they are clipped rather than
  culled. The TABLE is the exception, and so is everything it is inside: their backgrounds and side
  borders do run on behind the header.
- **A box that STARTS on the page is not clipped**, because the first continued row's outline does
  reach up over the header in a browser.
- **The band starts at the TABLE's top edge, not the header's, when the borders collapse.**
  Measured: Chromium lands the first continued row 61.5px down a page whose header group is 61px
  tall, and the half pixel is the top rule the table draws above it. Reserving the header's own
  height instead puts every horizontal rule on the continuation page one device pixel high — 0.9185
  against 0.9934 — which looks like an antialiasing residual and is an off-by-one. A CAPTION is
  excluded from the band, or a captioned table would carry the caption's height as blank space at
  the top of every page it continues onto.
- **With SEPARATED borders it starts at the header.** The table's own top border, its padding and
  the gap above the header are not there again overleaf: the header is flush with the top of the
  sheet, with one `border-spacing` under it.
- **A header repeats on a page that begins past the header's END**, not past the table's top. The two
  differ by half a rule or by a border and a gap, and a header that did not fit is itself the row
  the page begins at, so the second reading drew it twice, once above itself.
- **An absolute table repeats its header in its OWN pages**, and moves nothing beside it. The band moved the
  whole slice, so the header was left out where there was anything beside the table.
- **It is a PAINTING change, and the corpus can only see it in pixels.** The box harvest runs
  against one continuous layout, so the browser reports the `thead` exactly once and an engine
  drawing it on page one alone matches the geometry comparison perfectly. Nothing in the tree moves:
  `Paginator` shortens the slice by the band and `PdfPainter` pushes the document below it, so the
  header box is the original drawn a second time through a translate.
- **A collapsed table's grid lines are not in the header's subtree.** They belong to the table, so
  re-drawing the group alone leaves it as unruled cells — `PaintHeaderLines` copies the lines lying
  WITHIN the band, and only those. The vertical ones are one per ROW and run half a crossing rule
  past each end of it, so the last row of the page before always reaches into the band by that much
  and has to be cut at the page's top rather than culled.
- **Those lines were painted UNDER every cell background**, which `page/table_header` found on its
  first render. Under the collapsing model a cell's border box includes half of every rule around
  it, so a cell background reaches the middle of the line — and a header row with a fill of its own
  erased the rule beneath it entirely. CSS 2.1 Appendix E puts the collapsed borders after the
  backgrounds of all the table's elements; the fix moved them out of `Decorate` and to the end of
  the `Backgrounds` walk, and left every other scenario identical. Invisible until now because
  `table/collapse` measures six arrangements of rules and fills no cell.
- **The header is drawn at the end of its own TABLE's content**, in whichever stacking layer that
  is. It used to be drawn once for the page, between the in-flow layer and the positioned content,
  which is the same place for a table in flow: before the page puts it under the root element's own
  background, which every stylesheet that colours the page paints over the whole sheet, and after it
  puts it over a fixed running header it should sit below. For a `position: relative` table it is the
  wrong place, that table's own rows being painted later. It also fades with a table in an
  `opacity` box, which the page-level copy did not.
- **A grid line now has to be culled against the page.** It used to be drawn wherever it fell and
  clipped away by the page box, which was the same thing until a continuation page could push its
  content down: a line from the page BEFORE then lands inside the band, which is where it does not
  belong.
- **Reserving is bounded at half the page.** A header taller than that turns a continuation page
  into mostly header, and one taller than the page leaves the slice nothing to advance through, so
  the page count would follow the length of the document rather than its height.
- **A repeated FOOTER is drawn where the page's content ENDED, not flush with the paper.** Measured:
  Chromium puts it immediately below the last row that fitted, so a page whose last row ends 941px
  down carries the footer at 941 and leaves the remaining 55px blank BELOW it. The band is reserved
  out of the page's height — which is what moves the break earlier — and then drawn at the position
  the break landed on. `PageSlice.End` is exactly that position, so the footer needs no bookkeeping
  of its own.
- **The footer's reservation looks circular and is not.** Whether a footer repeats depends on where
  the page ends, and where the page ends depends on what is reserved. Reserving can only move the
  end EARLIER, though, and a table that continued past the later end continues past the earlier one
  too — so one refinement settles it.
- **`RepeatedRows` carries both, and the differences are two lines.** Under collapsed borders the
  band runs from the table's top edge to the group's bottom for a header and from the group's top to
  the table's bottom for a footer, and the translate goes to the page's origin rather than to its
  end. The caption exclusion, the half-page bound, the collapsed grid lines and the place in the
  paint order are all shared, which is what says the two really are one feature reflected.

## Traps in percentage heights

`block/percent_height` measures these, exact on all 19 boxes and pixel-identical on both pages.

- **A percentage height resolving as `auto` is CORRECT whenever the containing height is
  indefinite**, which it is throughout a paginated document — and that is why the property could be
  left unimplemented for so long without a scenario noticing. `#loose` is the row that keeps it
  honest: an auto frame, where the percentage still behaves as auto and an implementation resolving
  against the page or the viewport gives a different answer.
- **The answer has to exist BEFORE the subtree is laid out**, which is the whole shape of the
  change. A definite height is one the box was TOLD — declared, resolved against its own containing
  block, or handed down by an absolute box's offsets — rather than one its content came to, so it
  can be settled early and passed down. A height that came from a percentage is definite in turn,
  which is what chains.
- **It resolves against the containing block's CONTENT height.** A frame with `height: 200px` and
  20px of padding is a 240px border box, and its child at `50%` is 100px in both — a percentage of
  the border box would give 120.
- **`min-height` and `max-height` take one the same way**, and are resolved in the same place. A
  percentage that has nothing to resolve against behaves as though the property were not there,
  which is CSS 2.1 §10.7's own rule rather than an omission.
- **An absolutely positioned box always has a basis.** Its containing block is a rectangle that has
  already been laid out, so a percentage height on one resolves even when nothing declared a height
  anywhere.
- **A height out of an `aspect-ratio` is definite**, so a child's percentage is of it, and stays of it
  where the content then makes the box taller.
- **An `aspect-ratio` gives a LEAST height only while `height` and `min-height` are both `auto` and
  `overflow` is `visible`.** Writing `min-height: 0` turns that off, and so does a percentage that
  comes to nothing, so what is tested is the declaration rather than its value. A flex container with
  only a ratio is arranged twice, its items being aligned in a height that depends on theirs.
  `block/aspect_ratio_content` measures both.
- **An `aspect-ratio` gives a WIDTH where only the height is definite**, and the box then fills
  nothing: its margins take the slack. It is no narrower than its longest word, until an `overflow` or
  any `min-width` says otherwise. With no height at all, a `min-height` and a `max-height` still bound
  the width through the ratio, so `max-height: 40px` at `2 / 1` stops a block at 80px.
  `RatioSizing` answers both, and every site that sizes a box asks it. `block/aspect_ratio_width`,
  `block/aspect_ratio_limits` and `flex/aspect_ratio` measure it.
- **The ratio is of the box `box-sizing` names**, so a padded `content-box` at 100px and `2 / 1` is
  120x60 with 10px and 5px of padding. The border box was used under both.


## Traps in box-sizing

`block/box_sizing` and `image/percent_width` measure these, both exact against Chrome.

- **A percentage padding goes ROUND the content of a box sized by it.** `IntrinsicWidths` takes one as
  nothing, its container being what is worked out, so a box measured that way and then padded had too
  little room and wrapped. Where the caller knows the container it passes the width in.
  `block/shrink_padding` measures it.

- **It applies to all six of `width`, `height` and the two min/max pairs**, not to `width` and `height` alone. So `max-width: 400px` under `border-box` caps the BORDER box, and the clamp has to happen before the auto margins are resolved — otherwise `max-width` with `margin: 0 auto`, the standard centring idiom, centres a box that is padding-and-border wider than it asked to be.
- **A declared size narrower than the box's own padding and border floors the content at zero**, leaving the box exactly as wide as its surround. Not negative, and not the declared value either: `width: 30px` with 50px of surround is a 50px box, which is what Chrome gives.
- **Eight sites turn a declared width or height into a used one, and only two of them are in `BlockLayout`.** A float's shrink-to-fit, an inline-block's assigned width, a table's own width, a table column's fixed width, the intrinsic pass and replaced sizing each resolve one themselves. `ComputedStyle.ContentSize` exists so that the property is applied in one place and a new site is a one-line call rather than a rediscovery; adding a site that skips it fails nothing, which is the usual problem.
- **The corpus's `flatten.css` has to restate `table { box-sizing: content-box }`** even though its `*` rule already says so. This is the AngleSharp origin trap in its purest form: in a browser the author `*` rule beats the user-agent `table` rule outright, and here the UA rule wins on specificity — so without the restatement a table with both a width and a border would be laid out border-box on one side and content-box on the other, and the difference would read as a table-layout defect.

## Traps in outlines, captions, object-fit and inside markers

`block/outline`, `block/outline_order`, `table/caption_side`, `image/object_fit` and
`block/list_position` measure these. All five are geometry-exact; `table/caption_side` and
`image/object_fit` are pixel-identical.

- **An outline takes no space**, which is the whole property — a border in its place would shift the page every time focus moved. The scenario's last row exists to catch an outline that reserves space, since that moves every box below it.
- **`outline-offset` moves the ring's INNER edge, not its centre.** A 3px outline at offset 4 on a box at y=38 paints rows 31 to 33, so the gap is the offset and all the ink is outside it. The centre reading is off by half the width and invisible until measured.
- **An outline is painted LAST in its layer**, after the text and the floats, which is step 10 of Appendix
  E. It went down with its own box, and the next background covered it. A box's own is over its
  descendants', what is positioned is over both, and `overflow` clips it on an ancestor and not on the box
  itself.
- **Its width is rounded DOWN to a whole pixel, but to no less than one**, and its offset towards zero.
  It follows a `border-radius`, and inside the box it gets no further than the middle.
- **One goes round an inline element, and round an image or a box in a line.** All of the element has one
  outline: where its lines touch it is a single ring with steps in it, and where they do not it is several.
  What is inside counts with its border box and where it has been moved to, floats and images included, and
  an absolute box or a block does not. A `border-radius` rounds the corners of the whole shape.
  `Contour` is the shape, and `inline/outline` and `inline/outline_content` measure it.
- **An unsupported outline style draws NOTHING, where an unsupported border style draws solid.** An outline is decoration with no layout consequence, so the wrong ring is worse than none; a border has already reserved its space and something must fill it.
- **A bottom caption sits after the grid's TRAILING edge spacing, which the grid already added.** Giving it a gap of its own doubles it. Measured: Chrome puts a bottom caption exactly as far under the last row as a top one sits above the first.
- **`object-fit` never changes the box**, only what is drawn inside it — so the geometry comparison confirms it for free, and the four values need an image whose aspect ratio differs from the box's or they are indistinguishable. Measured with 64x32 in 160x60: `fill` 160x60, `contain` 120x60 centred, `cover` 160x80 clipped, `none` 64x32 centred.
- **The `inside` marker advance cannot be read off the ink.** The first glyph's left side bearing grows with the font size, which makes a clean rule look like a drifting one — the measurement has to come from a span's own rectangle. This cost a round.
- **An `inside` symbol marker's advance is `side + font-size + 1`**, in whole pixels off the whole-pixel ascent, and no fraction of the em fits: the ratio drifts from 1.375 to 1.325 between 16px and 40px because the symbol's own side moves in `SymbolSize`'s uneven steps. Measured exact at six sizes from 12px to 40px. A counter's advance is just the shaped width of `N. `, the same string the outside marker uses.
- **An `inside` marker and `text-indent` ADD.** The marker is on the line, and the indent is what the line starts with.

## Traps in the collapsing border model

`table/collapse` measures these, and is pixel-identical to Chrome.

- **One line per boundary, centred on it, and every box's used border is HALF the line.** The table's own box therefore reaches half a line beyond its outermost cells. 2px uniform on 80px cells with 6px padding gives 94px cells inside a 190px table; 3px gives cells at x=1.5.
- **The widest border wins a shared edge**, then style, then origin — cell over row over row group over table. A 6px cell against 2px neighbours comes out 98px wide against their 96px; a 4px table border against 2px cells puts the cells 2px inside the table box.
- **A row group has borders where it meets another GROUP, not only at the table's edges.** Both take part, after the cells and the rows, and the one above wins a full tie. A group with no rows is between nothing and contributes none. A rule there can have uprights on one side only, so it runs past a crossing by half the wider of the two. `table/collapse_group_borders` measures it.
- **The halving has to run BEFORE anything measures a cell.** The column algorithm sizes columns from cell border-box widths, so resolving afterwards sizes the table with one set of borders and paints it with another. And only ONCE, a flex item being laid out more than once, so `BoxBuilder` does it as the tree is built. Rewriting the boxes' styles is what lets the rest of table layout stay untouched.
- **The lines are painted once, never as two halves.** Two cells each drawing their own half seam at any odd width — 3px gives two 1.5px halves meeting on a half pixel, which antialiases into a visible join down every line. `#odd` is in the scenario for exactly this.
- **One line owns a CROSSING and the others stop at its side.** It is the edge that no other beats: by width, then by style, then by what the border is on, then by which box comes first in the document. Both edges of one box go through. Drawn through one another, two lines cover a crossing twice, which shows as soon as one is translucent. Painting the horizontals last regardless puts the wrong colour on all four corners of a framed table. `table/collapse_crossings` measures it.
- **Where two cells tie, the edge between them is that of the one first in the DOCUMENT**, which is not always the one above or to the left.
- **A pattern is fitted to ONE row or column at a time**, dashes and dots alike, and goes round a cell that spans. An `inset` rule is drawn as `ridge` and an `outset` one as `groove`. A double one is two lines of a third of the width, and solid under 3px. All of them were drawn solid. `table/collapse_styles` measures it.
- **A cell painted APART keeps its background off the rules.** Its border box reaches the middle of every rule around it, which nothing shows while the rules go down last. Position or fade the cell, its row or its group and it is painted after them, and covered half of each. Chrome fills each cell's PADDING box there, for a row's background as much as for a cell's, so `CollapsedBorders` marks those boxes and `PdfPainter.Through` gives their padding boxes. `table/collapse_layers` measures it, and its unmoved rows are the common case: a sticky header in a ruled table.
- **The rules move with the table and with a row GROUP, and with nothing else.** They are the table's
  and hang off no box under it, so `LayoutBox.Translate` carries them by name. A relatively positioned
  group takes its own along, where a moved row or cell, a sticky group and a transformed one leave
  theirs in the table. A rule between two groups belongs to the one ABOVE it, so it goes with a moved
  head and stays when the foot leaves. `position/relative_collapsed` and `table/collapse_group_moved`
  measure them.
- **Rewriting a box's `ComputedStyle` breaks the reference identity line layout depends on.** A text node takes its parent's style INSTANCE, and that shared reference is what tells a block's own text from an inline box of its own — which is what keeps a cell's inherited `vertical-align: middle` from shifting the cell's text. Every collapsed cell came out 0.77px too tall, half an x-height, until `CollapsedBorders.Rewrite` repointed the inline items alongside the style. Anything else that replaces a style has to do the same.
- **`border-style: hidden` cannot be honoured.** CSS gives it absolute priority at a shared edge, beating even a wider border. `StyleResolver` folds `hidden` into a zero width before anything downstream sees it, so it is indistinguishable from an absent border and loses on width. Reported, and only inside a collapsed table, since everywhere else the two really are the same.

## Traps in transforms

`block/transform` measures these, and is both pixel-identical and geometry-exact against Chrome.

- **`getBoundingClientRect()` returns the VISUAL rectangle**, so a rotated 60x40 tile comes back as the 71.96x64.6 box enclosing it. The corpus compares against that rect, so a transformed element is either exempted from the geometry comparison or reported transformed on this side. The second was taken: `BoxDump` computes the visual box, which turns the comparison into a real check of the matrix arithmetic instead of a hole in it.
- **`BoxDump.Collect` walks recursively for that reason.** A transform applies to a box AND its descendants, so a transformed box inside another carries both, and a flat walk over `Descendants()` has nowhere to keep the matrix that says so. The painter gets the same composition free by nesting its pushes.
- **Functions compose left to right, which means the RIGHTMOST reaches a point first.** `translate(30px) rotate(15deg)` rotates the box about its origin and then moves it, rather than moving it and rotating about where it started. The two differ by where the pivot lands and both look reasonable, which is why `block/transform` has a row for it.
- **The origin is the centre of the border box**, so the whole matrix is conjugated by it — moved there, applied, moved back. Every function turns about the coordinate system's zero, and CSS turns them about the box.
- **A transform changes painting and not layout.** The box keeps the space it was given and its siblings sit where they would have, the same bargain `position: relative` strikes.
- **It creates a stacking context**, so it reuses the machinery `opacity` built. The transform is pushed OUTSIDE the fade, so a box carrying both is faded and then drawn through the transform.
- **The three-dimensional functions are left unparsed rather than flattened.** `rotate3d` has a two-dimensional shadow that would put the box somewhere plausible and wrong, so the whole transform is dropped and reported.
- **The cascade does NOT normalise `transform`** — values arrive verbatim, unlike a gradient's corner keyword. It does reorder `transform-origin` so the horizontal component comes first, which is what lets the two be read positionally.
- **`translate`, `rotate` and `scale` are not shorthands for `transform`** and reach no longhand of it, so a document written in the modern spelling moved nothing. CSS Transforms 2 §3 composes them AHEAD of it in a fixed order — translate, then rotate, then scale, whatever order the declarations were written in — which makes them a PREFIX on the function list rather than a second matrix, and lets `transform-origin` and everything else downstream apply to the composite without knowing they exist.
- **A percentage on `scale` is a FACTOR**, not a fraction of anything: `scale: 150%` and `scale: 1.5` are the same declaration. It is the one place in the value layer where a percentage does not resolve against a box.
- **All four properties compose into ONE matrix, so refusing one drops the rest.** A three-dimensional `rotate` loses the `translate` beside it exactly as a `rotate3d()` inside `transform` loses the `scale()` beside that, which is why every declared one reports: the report is about the matrix, not about the function that named a third axis.
- **A one-value `translate` leaves the vertical alone and a one-value `scale` scales both axes.** The identities differ — no movement is zero and no scaling is one — so the two properties cannot share a "missing component" rule.

## Traps in gradients

`block/gradients` measures these. Geometry is exact and no pixel differs by more than two of 255.

- **The default direction is `to bottom`, not `to right`**, and interpolation is plain linear sRGB — the midpoint of two stops comes back as the exact arithmetic mean of their channels.
- **The gradient line's length is `|W·sin A| + |H·cos A|`**, which is what makes a 45° gradient put its start colour exactly on one corner and its end exactly on the opposite one whatever the box's proportions. It is the one piece of the geometry that is not obvious, and one sampled pixel confirms it: 177 measured against 177.2 predicted.
- **A radial gradient defaults to an ELLIPSE sized `farthest-corner`**, whose radii work out at exactly √2 times the half-width and half-height. So the left edge of a 200×60 box sits at 0.7071 along the ramp rather than at its end.
- **A browser TILES the gradient, and its box is the PADDING box.** `background-repeat` defaults to `repeat` and the paint reaches the BORDER box, so the strip under a border carries the end of the previous tile — bluish at the left border of a red-to-blue ramp, which is the opposite of what padding the edge colour gives. An axis-aligned ramp is uniform perpendicular to its own axis, so repeating along that axis IS the two-dimensional tiling; that is used only where the paint actually reaches past the gradient's box, since repeating inside it wraps the last column back to the start colour.
- **A hard stop cannot be expressed directly.** A PDF shading's stitching function needs strictly increasing bounds, so two stops at one offset leave a zero-width step that is dropped and the edge becomes a ramp across the whole box. Nudging the second onto the next representable float keeps it within a sub-pixel.
- **The background colour and image are two LAYERS**, not alternatives: the colour goes down first and a translucent ramp shows it through.
- **A gradient's `AE` is high and means nothing.** A smooth ramp has thousands of pixels a shade apart from the browser's quantisation of the same ramp, and `AE` counts any nonzero difference. SSIM and the maximum per-pixel delta are the numbers to read here.

## Traps in opacity

`block/opacity` measures these, and is pixel-identical to Chrome.

- **`opacity` is not a fill alpha, and the difference is measurable.** The box and everything under it are drawn into a group and the GROUP is faded, so two overlapping children of a half-opaque parent show the same shade in the overlap as anywhere else. Fading each fill on its own darkens it. That is the whole reason the property needs a stacking context.
- **The group has to be ISOLATED as well as faded.** Without the isolation krilla applies the alpha to each drawing operation as it goes down rather than to the finished group, which produces exactly the darkened overlap above.
- **A box with opacity below 1 leaves its parent's phases and paints with the positioned content.** So a faded box written FIRST covers an opaque sibling written after it. Document order gives the opposite answer and looks entirely reasonable until it is rendered — `block/opacity`'s last row is the one that tells them apart.
- **`PaintContext` recurses only for a box that establishes a context.** A positioned box's own positioned descendants are already flattened to the page by the walk that found it, so recursing there paints every one of them twice. That is how this first ran, and the four `position/` and `page/absolute_break` scenarios reported it at once.
- **`Hoist` must not descend INTO a stacking context.** Whatever is positioned inside a faded box belongs to that box's group; flattening it to the page paints it at full strength beside its faded siblings.
- **A faded PICTURE that starts between two units of the browser's PDF is a pixel out in the browser's.** Its file has
  300 units to the inch. It puts the group on a whole one and leaves the rest on the picture in it, and PDFium then
  draws that a pixel too large and cuts it off at the group. Moving the rest to the group, in the browser's own
  file, gives this engine's page exactly. `image/faded` measures it. The size of the group has nothing to do with it.
- **A float or an inline-block carrying opacity is hoisted like any other box**, and paints over whatever comes after it. It was faded in its own phase, which looks the same until something overlaps it.

## Traps in decorations, sizing keywords and borders

`text/font_size_keywords`, `text/decorations`, `inline/vertical_align`, `block/border_styles` and
`block/border_radius` measure these. All five are exact on geometry, and `text/decorations` is
pixel-identical.

- **The `font-size` keyword table is not a series.** 9, 10, 13, 16, 18, 24 and 32 pixels: one-pixel steps at the small end and eight-pixel steps at the large end, so no single ratio reproduces it. It is anchored on a CONSTANT rather than on the root element, which is what CSS asks for and what a browser does — the table follows the reader's preferred size, so `font-size: large` stays 18px however the document sizes `html`. The two relative keywords are the parent's size over or times 1.2, and resolve against the INHERITED size: `smaller` inside a `large` parent is 15px, not 13.333.
- **`initial` on `font-size` is `medium`**, and now resolves rather than reporting. It arrives far more often than anyone writes it, since a shorthand that omits a component sets that component to it.
- **A decoration is the DECLARING element's, and one line runs through all the text in it.** It was drawn for
  each piece of text by that text's own font, so an underline had a step in it under a `<sup>`.
  `ComputedStyle.Decorations` is every one that reaches the text, each with the size, thickness, style and
  colour of the element it came from, and `DecorationPainter` draws them. `text/decoration_nested` and
  `text/decoration_sizes` measure all of this.
- **None of the numbers comes out of the font.** The thickness T is a tenth of the font size, and at least
  one. An underline is `max(1, ceil(T / 2))` below the element's baseline. The other two are
  measured from the top of the TEXT they cross: an overline is T above it, and a strike has its middle two
  thirds of the element's ascent below it. So a strike over a smaller word is too low, and a browser's is
  too. This said for a long time that the numbers were `post`'s and `OS/2`'s, which give the same answer at
  16px and at no other size.
- **A solid line is as thick as the whole part of T**, and a patterned one is stroked at exactly T. So a
  dashed underline is 1.6px thick at 16px. That was taken for twice the thickness of a solid one.
- **The second line of a double one is T + 1 further on**, not twice the thickness.
- **A pattern is fitted to the text and starts again with each piece of it.** Dots up to 3px are square and
  are not fitted, so the last one is cut.
- **`text-decoration: none` inside an underlined element takes nothing away**, and neither does a colour or
  a thickness on its own. A second line inside is drawn over the first.
- **A THICKNESS in the shorthand made AngleSharp drop all of it**, so `underline 4px` drew nothing.
  `DecorationShorthand` reads it from the stylesheet and from `style`, with order, specificity and `!important`
  compared, which the other recovered declarations do not have. A percentage is of the font size. `from-font` is
  the one number that does come out of the font, and it is not rounded, so its underline is as far down as the
  unrounded thickness says. `text/decoration_shorthand` measures it.
- **It is not handed on to what stands on its own**: a float, an absolute box, an inline-block, an
  inline-flex or an inline-table. A block inside does get it, and goes by its own font size.
- **An `inside` number is underlined with the text and a bullet is not.**
- **`vertical-align`'s super and sub offsets are not font metrics.** Measured across three sizes they are linear in the font SIZE with an intercept of exactly one pixel — `size / 3 + 1` up and `size / 5 + 1` down. This face's OS/2 superscript offset is 7.63px at 16px where the browser uses 6.33, so reading the font would have been confidently wrong.
- **Every `vertical-align` keyword measures against the PARENT's font**, not the aligned box's own. Giving the box its own `font-size: 10px` inside a 32px paragraph moves it not at all — which matters, because the default stylesheet makes every `<sup>` smaller than its parent. The parent is the inline element round it where there is one.
- **An element is moved with whatever is round it, and everything inside it with it.** Only the element
  with the declaration was moved, so `x<sup><b>2</b></sup>` drew the 2 on the baseline. `InlineLevel` is
  the nesting on one line, and each level counts towards the line's height at its own baseline.
  `inline/vertical_align_nested` measures it.
- **`top` and `bottom` wait for everything else on the line.** They are of the line, or of the nearest
  element round them that has one of the two itself. The tallest decides which way the line grows, and
  the first of two that are equal. `inline/vertical_align_top` measures it.
- **One quirk of Chromium's is left out**: a background on an element nested in a small `top` or `bottom`
  one moves the text round it by a few pixels.
- **`middle` reads the x-height unrounded** where `text-top` and `text-bottom` read the ascent and descent rounded. The ratio holds at 0.5283 of the size at 16, 24 and 32 pixels, which is this face's `sxHeight` over its em.
- **`vertical-align` is NOT inherited**, and was here for a long time so that a cell could have its table's `middle`. Every inline element then carried it as well, and a flag had to say whether it was declared. The user-agent sheet does it instead: `inherit` on `td`, `th` and `tr`, and `middle` on the row groups.
- **Chrome truncates lengths onto a 1/64 pixel grid**, so `16/3 + 1` is stored as 6.328125 rather than 6.3333. A fortieth of a pixel, and still visible: the line it sizes ends on a fractional row and the background painted to that row comes out a different shade. Quantising took `inline/vertical_align` from 0.9969 to 0.9989.
- **No border-style geometry is specified.** Measured: a dash is twice the border's width with a gap of its width, or under 3px three widths with a gap of two, a dot is the width across and repeats at twice it, and a double border is two bands a third of the width each. Which is why `border: 1px double` is indistinguishable from solid.
- **That period is what the pattern ASKS for, not what it gets.** The gap is adjusted so a whole number of dashes fits the side and the last one ends on the corner: two counts bracket the side — the most that fit at the requested gap, and one more — and whichever leaves a gap nearer the one asked for wins. A 266px side takes 30 six-pixel dashes at a gap of 2.97 rather than 29 at 3.29. A side has one gap FEWER than it has dashes, because both ends carry a dash; dividing by the dash count instead leaves the side ending on a gap, which is a whole period out at the far corner and reads as a phase error rather than a counting one.
- **A border's width is rounded DOWN to a whole pixel, but to no less than one**, where it is more than
  nothing. So `1pt` is 1px. Padding and `border-spacing` are not rounded. A collapsed rule is rounded
  before it is halved, and a decoration's thickness to the nearest. `block/border_widths` measures it.
- **A dot up to 3px is a square and a larger one a circle.** The circle is FILLED. Asking for a dash of no
  length under a round cap looks the same and is not: PDFium draws such a dash a tenth of a pixel long, so
  each dot is that much further out than the one before. `block/dotted_borders` measures it.
- **Square dots are fitted in WHOLE pixels.** The dot and the space are both as wide as the border, and what the
  length leaves over goes to the ends, a pixel at a time. Which end depends on the width and on what is left, and
  no formula was found: `PdfPainter.SquareDots` is a table out of `block/dot_fitting`, which has every length from
  40 to 51.
- **An `<hr>` is grey**, by a rule in the browser's own sheet, so a border of the author's with no colour is
  grey on one, in coloured text too.
- **A patterned edge does not mitre with one that is LIKE it**, and both paint the corner. Beside a dashed or dotted edge of another colour, width or kind each is cut on the diagonal, and beside a solid or a bevelled one it is not cut at all, that one being painted over it. An edge cut at one end only goes a tenth of a pixel past the diagonal. `block/patterned_corners` measures it.
- **A border that is translucent and has one alpha all round is painted opaque and faded as ONE.** Edge by edge its corners were painted twice.
- **A rounded corner is SEVERAL curves, as many as its size needs.** Skia cuts the quarter circle into 1, 2, 4,
  8 or 16 until each is within a fiftieth of a pixel, or a twelfth for a clip.
  PDFium flattens each curve on its own and allows itself half a pixel, so one curve for the whole corner is
  up to 17 levels out. `CornerCurve` has the numbers. This said that a single one at kappa was what a browser
  draws, and `block/border_radius` was 450 pixels out.
- **A ring of even width is STROKED along its middle**, and not filled between two contours. That is a
  uniform rounded border, and an outline round one rectangle. An outline of any other shape is filled
  through two clips.
- **A background under a rounded border goes only as far as the MIDDLE of the border**, where the border hides it
  all the way round: opaque, solid or bevelled, and on all four sides. Filled to the edge of the box it shows in the
  antialiasing. Under a double one it goes a sixth of the way in. Under any other border the two are drawn as a
  group inside one rounded clip. An INLINE element's does go to the outer edge. `block/rounded_backgrounds`
  measures it.
- **An over-large radius scales the WHOLE box, not each side.** `border-radius: 999px` on a box 40px tall scales every radius by one factor, the smallest that makes each side fit. Clamping per side gives a rectangle with mismatched circular ends where a browser gives a pill.
- **An inner radius is the outer one less the edge it runs along, floored at zero**, which is what makes a thick rounded border read as a ring rather than a tube.

## Traps in the bevelled border styles

`block/bevelled_borders` and `table/bevelled_borders` measure these and `ua/hr` is pixel-identical
because of them. CSS specifies
none of the shading — it says the box should look carved into or raised out of the canvas and leaves
every colour to the user agent — so, as with `line-height: normal` and every number in
`ListMarkers`, there is no correct value to compute and agreeing with the reference browser is the
only useful target.

- **`<hr>` was not drawn AT ALL, and the corpus said the residual was shading.** `ua/hr`'s notes
  recorded 0.9911 as "the shading of Chrome's `inset` against a solid line". The truth was worse and
  simpler: `border: 1px inset` — what the default stylesheet writes — sets `border-color: initial`,
  `initial` was not read as `currentColor`, the colour parsed to null, `HasBorder` went false, and
  the rule left no ink. **A residual with a stated cause is still a guess until something measures
  the cause**, which is what reading the actual pixels out of the two PNGs did in about a minute.
- **The two shades scale by a factor taken from the BRIGHTEST channel**, which moves the lightness
  while keeping the hue, and both truncate through a scale of 255.99998 rather than rounding — so
  `#3366cc` lightens to `#3f7fff`, whose red is 63 where rounding 63.75 gives 64. Verified against
  Chromium at five bases and three border widths. White and black are hardcoded in Chromium rather
  than computed, one having no brightest channel to scale down and the other none to scale up.
- **An UNDECLARED colour ignores the element's colour entirely** and takes a fixed `#9a9a9a` over
  `#eeeeee`. Four arrangements were measured and all four agree — `color: gray`, `color: black`, an
  explicit `border-color: currentColor`, and a plain `<hr>`. It is the one rule here that no
  derivation predicts, and it is why `ComputedStyle` carries a per-side flag saying the colour came
  from `currentColor`: the cascade cannot otherwise tell a declared grey from a resolved one, and a
  box declaring `border-color: gray` gets the derivation instead.
- **A TABLE is EXEMPT from that rule, and derives like anything declared.** A table, a row, a row
  group and a cell all take the colour `currentColor` resolved to: `color: #808080` gives
  `#d4d4d4` over `#2c2c2c`, `color: #cc3333` gives `#ff3f3f` over `#781e1e`, and the initial black
  gives `#a8a8a8` over `#545454` — where a `div` in each of those three states gets the same fixed
  greys. Measured, and it is the element rather than the declaration: a table with an explicit
  `border-color: currentcolor` derives, and a `div` with the same declaration does not. Settled in
  `StyleResolver` by refusing the flag to anything laid out by the table algorithm, and written on
  the DISPLAY so `display: table` on a `div` follows it. It matters more than its obscurity
  suggests, `<table border="1">` mapping onto exactly this.
- **A colour too dark to DARKEN steps up instead, on both halves.** Darkening black leaves black, so
  the bevel would be one colour and disappear. Chromium lightens once where the dark shade belongs
  and twice where the light one does, which is where `#545454` and `#a8a8a8` come from — the first
  is Blink's own lightened-black constant and the second is that lightened again.
- **That threshold is on relative LUMINANCE, not on the brightest channel**, which one probe
  settled: `#212121` takes the ordinary pair and `#000021` steps up, and the two share a brightest
  channel of 33. Bracketed by measurement to between 0.014444 (`#202020`, which steps up) and
  0.014552 (`#00007c`, which does not) — a band 0.7% wide, inside which any constant reproduces all
  forty-odd colours sampled, and Chromium's own number is not recoverable from outside it. Worth
  knowing that the first reading of this defect recorded it as a table-specific pair of constants
  that "no single base colour produces"; it is neither table-specific nor a constant.
- **A groove is not one bevel in two shades.** Its outer half is an `inset` edge and its inner half
  an `outset` one, which is what puts dark over light on the top and light over dark on the bottom;
  a ridge is those two exchanged. Shading one band from light to dark is the plausible reading and
  gives a different picture on every side.
- **The style precedence in a collapsed table had all four in one bucket.** CSS 2.1 §17.6.2 orders
  `double` over `solid` over `dashed` over `dotted` over `ridge` over `outset` over `groove` over
  `inset`; `Rank` stopped at `dashed` and swept the rest into one, which was correct only while the
  bevelled styles did not exist. Nothing failed, because the tie is observable only where two edges
  of equal width meet with different bevelled styles.
- **The mitre is where the residual is.** Every differing pixel in either scenario is on a corner
  diagonal, two per row, because two antialiased edges meeting there do not composite to full
  coverage — the same reason `PaintUniformBorder` paints a uniform border as one ring. Chromium
  covers the same pixel fully with a 50/50 blend of the two colours.

## Traps in overflow, visibility and text spacing

Five properties that were read and not honoured, each measured out of Chrome before being written.
`block/visibility`, `block/overflow_hidden`, `float/overflow_bfc`, `text/text_transform`,
`text/letter_spacing` and `text/word_spacing` measure them, and all six are exact on geometry.

- **`visibility: hidden` is not `display: none`, and the box still occupies its line.** Reading it as removing the box closes the gap it left and moves everything below up by its height — which the geometry comparison catches at once, and which is why the scenario leads with the plainest possible arrangement.
- **The visibility check has to be per RUN, not per box.** The property inherits and hiding is only not-painting, so a descendant setting `visible` inside a hidden parent is drawn — one line can hold hidden and visible text at once, and a box-level test paints all of it or none.
- **An `overflow` clip is pushed inside each PHASE, not once around the box.** Painting the subtree as one unit under a single clip is what a stacking context does and `overflow` does not create one: it would put the box's text down during the background phase, where a later sibling's background could cover it — the defect `block/overflow_paint` exists to catch. Each phase visits a subtree as one contiguous stretch, so a clip held across that stretch preserves the global phase order.
- **A clip pushed around a box's phases does not reach what is painted OUTSIDE them.** A float has a phase of its own and a positioned box is painted from the root, so both escaped an `overflow: hidden` ancestor entirely. Each now carries its `ClipChain` along.
- **An absolute box takes only the clips at or above its nearest positioned ancestor.** A static `overflow` box between the two lets it out, which is CSS's own rule, and a fixed box takes none. Everything else takes every ancestor's. `block/overflow_positioned` measures all of it.
- **`body`'s `overflow` belongs to the PAGE** when the root has none, and the root's always does. So `body { overflow: hidden }` clips nothing on paper. It has to be a flag on the box rather than a rewritten style, line layout depending on the style's identity.
- **The clip is to the PADDING box**, so a box with padding shows content inside the padding and cuts at the inner edge of its border.
- **An `overflow` box is placed BESIDE an outside float, not overlapping it.** This is the exception to the most surprising float rule — an ordinary block keeps its full width and lets the float overlap it. It is also the reason the property gets written at all: a float with a text block beside it is the pre-flexbox media object, and `overflow: hidden` on the text block is how that was done. Chrome narrows AND shifts the border box: 120px float, container at x=120 with width 696.
- **The float band must be probed as an infinitesimally thin slice, not a zero-height one.** `FloatContext.Band` treats its range as half-open, so a zero-height query overlaps nothing and every box comes back full width. That is exactly how `float/overflow_bfc` failed on its first run.
- **The band is sampled at the box's TOP EDGE and holds for its whole height.** The container is 60px tall beside a 90px float and stays narrow; nothing re-widens below the float's bottom.
- **`text-transform: capitalize` does not capitalise after an apostrophe or a digit.** `page-break o'clock 3rd (bracketed) "quoted"` becomes `Page-Break O'clock 3rd (Bracketed) "Quoted"`. The obvious rule — a word starts after any non-letter — gives `O'Clock` and `3Rd` and is wrong in two cases out of five. The rule that reproduces Chrome is per preceding character: a letter starts a word unless what precedes it is a letter, a digit, or an apostrophe.
- **Casing is applied after white-space processing and before shaping.** It changes the advances, so it cannot be a painting concern — upper-casing makes a line half again as wide and wraps a paragraph a line earlier.
- **`letter-spacing` counts after the LAST character too.** Seven characters at 3px are 21px wider, not 18px. Only a shrink-wrapped box can show this, which is why every row in `text/letter_spacing` is an inline-block.
- **`letter-spacing` is per CHARACTER, not per glyph.** The extra advance is attributed to the glyph covering the characters it is owed to, which keeps the painted width equal to the measured one however the shaper grouped the text. This said that a ligature survives it, which was read off `office` in a face with no ligatures. None does. A character with no width gets none, U+200B and a combining mark being two.
- **`word-spacing` is per SPACE, not per word.** Three words and two spaces at 10px gain 20px, not 30px. `text/word_spacing`'s one-word row is what makes the two readings distinguishable, since they otherwise differ by one increment everywhere and both look plausible.
- **`word-spacing` is on a no-break space too**, and tab stops are as far apart as so many spaces with both spacings on them.
- **Both spacings belong inside `ShapedText`.** They change the answer to every question it exists to answer, and adding them afterwards at some call sites and not others is the shape that bug takes.

## Traps in line breaking

`inline/hyphen_breaks` and `inline/word_joins` measure these, both exact against Chrome on
geometry and pixels; `table/hyphen_columns` measures what they do to intrinsic widths. Every rule
was measured one arrangement at a time rather than read off UAX #14, and that was worth doing —
the exceptions a careful reading of the specification suggests turn out not to exist.

- **A break opportunity is a property of a TOKEN, not of the gap between two of them.** Line breaking used to treat adjacency as an opportunity, which was invisible while a space was the only thing that ever produced two tokens. It stops being invisible the moment anything else does: `<span>abc</span><span>def</span>` is one word to a browser and this engine split it at the element boundary. So a hyphen fix that merely emitted more tokens would have inherited the bug and rendered the hyphen case correctly by accident. `Token.BreaksBefore` carries it instead.
- **There is no numeric exception, and no leading-dash exception.** `1234567890-1234567890` wraps at the hyphen, and `-abcdefghij` puts the dash alone on the line above. Both are what UAX #14's numeric-sequence rules and a reading of "don't break a word open at its start" would suggest suppressing, and Chrome suppresses neither.
- **Whether a line breaks depends on the character after as well as the one before.** This said that every
  hyphen with something after it offers a break, and `one-)two` does not. `BreaksBetween` is the rule, taken
  from every pair of the characters up to U+00FF and from U+2000 to U+205F, and it agrees with Chromium on all
  83,000 of them. It has places that were missing, after `?` and `…` and in front of an em dash.
  `inline/break_pairs` measures some of them.
- **It breaks after U+2000 to U+200A and after U+200B, but not after U+2007.** To everything else those are
  letters. One stays at the end of a line and counts towards its width, and neither `justify` nor `word-spacing`
  widens it. `text/unicode_spaces` measures it.
- **`break-all` has a table of its own, and it does not cut everywhere.** It keeps a comma and a closing bracket with
  what is before them, and an opening one with what is after. `CutsBetween` is the rule, taken from the same pairs as
  the other. It is not that one with more in it: nothing breaks between a dash and a letter that is not ASCII.
  `text/break_all_cuts` measures it.
- **The text BEFORE the end of an element decides whether a line may break there**, for `break-all` and for
  `break-word`.
- **Where `break-all` has no place to cut, the group sticks out whole.** `overflow-wrap: break-word` beside it cuts it
  anywhere.
- **`overflow-wrap: break-word` fills the line AGAIN with a cut allowed between any two letters**, over all the elements
  that the word goes through. It takes the last cut that fits, and the first there is if none does.
  `text/break_word_cuts` measures it.
- **`word-break` and `overflow-wrap` inherit by themselves.** So `overflow-wrap: normal` inside `break-all` turns nothing
  off. `word-break: break-word` is `overflow-wrap: anywhere`, which makes a column as narrow as its widest letter.
  `overflow-wrap: break-word` makes no column narrower. `text/break_widths` measures it.
- **A run of dashes needs no rule.** Every dash offers an opportunity and greedy line breaking takes the last that fits, so `a--b` keeps both dashes on the line above by arithmetic. Writing a rule for the run produces the same answer and hides that.
- **A dash at the end of an inline element still breaks the next one.** `<span>page-</span><span>break</span>` breaks where `<span>page</span><span>break</span>` does not, so breakability crosses the element boundary even though the boundary itself is not an opportunity. That is what makes `breakable` and `trailing`, the last character, variables carried across items in `Tokenize` rather than reset per item.
- **A break IS allowed before an atomic inline with no space.** Measured, and it is the rule that keeps the element-boundary fix from over-correcting: "adjacency is never an opportunity" would glue an image to the word before it.
- **The en and em dashes break; U+2011 does not, and the solidus only in front of a letter that is not ASCII.** The non-breaking hyphen is the whole point of that character. The solidus is worth knowing because a URL is the obvious thing a reader expects to wrap, and Chrome does not wrap one.
- **Splitting happens at TOKENISATION, over one shaped run.** Each segment's width is a sub-range of the same `ShapedText`, so the segments sum to exactly what the whole word measured and the kerning across the dash survives. Shaping the segments separately would lose both.
- **A break opportunity changes MIN-CONTENT width, and nothing fails when that is missed.** A hyphenated word's minimum is its longest segment, so a table column sized from the whole word comes out too wide and a cell that should have wrapped does not. `table/hyphen_columns` is 23px wide and one line short without the reset in `Intrinsic` — and no other scenario in the corpus moves at all, which is exactly why it needed a scenario of its own.
- **Soft hyphen is a break opportunity that paints a hyphen only where the break falls**, which is a conditional glyph rather than a break rule. Implemented since, and measured by `text/soft_hyphen`; the section below records what it cost.
- **Whether a line may break is a property of the TOKEN at the opportunity, not of the block.** The
  fill loop read `box.Style.Wraps` once, so `white-space: nowrap` on an inline element suppressed
  nothing — and that is the common half of how the property is written, a held phrase inside a
  sentence being the reason anyone reaches for it. The intrinsic-width pass already read the token's
  own style, so the two halves of the engine disagreed about where a line could break and only the
  one nothing measured was right.
- **An unbreakable run ends at a space only where the space is an OPPORTUNITY.** Inside a `nowrap`
  element a space is content like any other, so `UnbreakableWidths` has to reach past it — a run
  that stopped there is measured short of the group it exists to hold together.
- **A `<wbr>` is a break opportunity and nothing else.** It carries no characters, so it reached
  the tokeniser as an empty run and was dropped — a document using it wrapped exactly as one
  without it, which is the only thing HTML has for saying "this word may be split here" and the
  reason a long URL or a generated identifier carries one. It produces no token: it says the next
  one may start a line, which is what `breakable` already carries, so it behaves like a hyphen
  without drawing one. `getBoundingClientRect()` returns 0,0,0,0 for it — not a zero-width box
  where the element sits, but no box at all — so the dump reports the same, from the inline ITEMS
  because there is no token to hang it off.
- **Two spaces collapse across an element boundary, and the FIRST stays.** `a<i> </i> b` has one, inside
  the `<i>`, whatever padding stands between them. A space after an opening tag at the start of a line
  goes, and so does one before a closing tag at the end. `inline/edge_spaces` measures it.
- **A PRESERVED space at the end of a line stays.** It counts towards the width and is aligned with the
  text. Where the line wraps at it, it hangs off the end instead. All of the white space there does, tabs
  included, whichever elements it is in. `text/hanging_spaces` measures it.
- **What closes an element stays on the line with what is before it.** After a space the word is fitted WITHOUT
  the padding, the space goes, and the padding is kept, room or not. The line broke in front of it. After a dash,
  a `<wbr>` or a picture the padding is part of what has to fit. For the least width of a box it counts with the
  word before the space. `inline/closing_edges` and `inline/closing_edge_widths` measure it.
- **So does an element with padding and nothing in it**, unless it is inside one that goes down.
- **An opening edge followed by its own space has two places to break**: before the edge, where what comes before
  fits and the edge does not, and otherwise at the space.
- **A space inside `nowrap` is no opportunity for the text after it**, though that text wraps. A dash is.
  `inline/nowrap_edges` measures it.
- **A space that will be dropped is not part of an unbreakable run**, or of what a box asks for, even
  under `nowrap`. Counted, `cd ef ` in a box sized by it did not fit its own box and wrapped.
- **A change of FACE inside a word is not a break opportunity either.** Coverage-driven fallback
  splits a word into one token per face, and two adjacent tokens are exactly the arrangement
  `inline/word_joins` proved a line must not break between — so the fallback would have
  reintroduced that defect by another route. Only the first of the pieces carries `BreaksBefore`
  and only the last can hyphenate.

## Traps in page breaks

`page/break_before`, `page/break_after` and `page/break_inside` measure these, all three exact
against Chrome on geometry and the first two pixel-identical.

- **A forced break ADDS a page; it does not choose where an existing one ends.** Every other rule in `Paginator` moves a boundary the document height had already made necessary, so the loop ran while `top + pageHeight < documentHeight` — which is exactly the condition a forced break in a short document fails. Three boxes totalling 144px on a 1056px page still want two pages if one of them said so, and the property can be read, resolved and looked up correctly and still produce one page with nothing in the box geometry to say so.
- **`break-after` resolves to the top of the NEXT in-flow box, not to the declaring box's bottom edge.** Measured: with a 40px margin between them, Chrome starts the next page at the following box's top and the margin is gone entirely — not drawn at the foot of the page before, not drawn at the head of the page after. Breaking at the bottom edge instead puts every box on that page 40px low under a band of margin. `page/break_after` carries a margin for exactly this reason, and a version without one passes against either implementation.
- **The next in-flow box is not the next SIBLING.** A `break-after` on a box that is its parent's last child belongs to whatever follows the parent, which is why `ForcedBreaks` walks pre-order and keeps a subtree end per box rather than looking sideways.
- **A break at the start of the document, and a break after the end of it, are both dropped.** `page-break-before: always` on a section wrapper matches the first section as readily as the rest, so honouring it literally opens every such document with a blank page. A browser does emit a trailing blank page for a `break-after` on the last box; this does not, on the grounds that a blank final page is the less useful of the two answers.
- **`break-inside: avoid` is a table row reached from the other direction.** A row is an unbreakable unit by rule and an `avoid` box is one by request, and they are the same thing to the slice — a rectangle that moves whole. Which means the too-tall case was already answered: `NextTop`'s height guard lets it overflow rather than descending forever looking for room, the same guard a too-tall row uses.
- **`avoid` at a box EDGE is a different request from `avoid` INSIDE a box, and only the second is implementable here.** `break-inside` names a rectangle to keep together; `break-before: avoid` asks for a break to be moved somewhere earlier, and the slice has no notion of rejecting a candidate in favour of one further back. It stays in the diagnostic table.
- **Breaks on out-of-flow boxes are ignored, structurally.** `ForcedBreaks` walks `Children` alone, so a float or an absolute box contributes nothing — which is also CSS's rule, since neither is at a flow position a page could start at. It is worth knowing that this is a property of the walk rather than an explicit test, because a walk extended to `Floats` or `Positioned` for some other reason would silently change it.
- **An `avoid` at a box edge moves the break to a RECORDED destination, not to a searched one.** The nearest earlier break opportunity is a LINE inside the box, and breaking there splits the very box the property was written to keep whole — background above the break and text below. So `break-after: avoid` points at the declaring box's own top edge and `break-before: avoid` at whatever precedes it in document order, and the two chain, so a run of headings each kept with what follows walks back to the first of them.
- **`avoid` is a preference, and a move that would empty the page is refused.** A break has to happen somewhere; the alternative to taking it here is not taking it at all. A forced break at the same position wins outright, which is CSS's own precedence.
- **A trailing margin is not content, and an empty box is.** The root element's margins never
  collapse (CSS 2.1 §8.3.1), so the bottom margin of whatever ended the document is trapped inside
  the root's box — `body { margin-bottom: 30px }` makes the root thirty pixels taller than anything
  in it, and pagination measuring the root's own edge printed a second page with nothing on it. It
  measures the deepest BOX now, which is why the walk is over boxes rather than over ink: an empty
  box a thousand pixels tall takes the pages it asks for.
- **A unit taller than the page is MOVED to a fresh sheet, unless it already starts at the page's
  top.** The second half is what makes it terminate, and the first is what a browser does with a
  picture or a table row that fits nowhere. An inline image is the case that exposed it: the
  block-level one was already right through `Paginator.Unbreakable`, but an inline image hangs off
  a line and so arrived as a line, which was stepped over and sliced.
- **Both spellings have to be read.** The cascade does not alias them: a `page-break-after` declaration comes back under that name and nothing comes back under `break-after`. Reading one and not the other halves the documents the feature works on, while every test written in the spelling that was read still passes. The legacy spelling is the one that matters more in practice, being what reporting tools and mail merges emit.

## Traps in what is beside a page break

`page/absolute_edges` and `page/float_edges` measure these, both exact and pixel-identical on all their pages.
`page/height_edges`, `page/height_pages`, `page/float_pages`, `page/whole_pages`, `page/flex_pages`,
`page/relative_pages` and `page/absolute_percent` measure what a page that ends moves.

- **A page ends at the first line with no room, and the paper goes on for a few pixels.** What is beside that
  line uses them, and overleaf it goes on from the end of the PAPER. So one place where a page begins is not
  enough: cut there, a float or an absolute box had the same strip on both pages. `PageFlows` gives each of
  them pages of its own, and `PdfPainter.Enter` goes over to those.
- **An absolute box is counted in whole pages from its containing block.** `top: 1100px` is 44px down the second
  page, however early the first one ends. `bottom` is counted from where the block ends.
- **It breaks at its own lines and moves none of those beside it.** The lines of an absolute box used to end the
  page for the whole document.
- **Nothing can move the box itself**, so what it begins with is broken where the paper ends: a table row, and a
  box that asks not to be. One that comes after something else in it is moved whole. A picture is cut only
  where it is the absolute box. A line and a picture inside are always moved.
- **Its background stays on the first page** where its first line has no room there, and so does the background
  of what it begins with. `PageFlow.Held` lists those.
- **At the very place where a page begins, what is out of flow stays on the page BEFORE**, unless it is on the
  line that was moved or in a block that was.
- **A box with a `height` has that much on all its pages together.** `PageFlow.Shortened` takes off what was left
  empty under its last line.
- **There are two ways to say how far down something is**, in the document and on PAPER. Every page is as tall as
  the paper there, whatever is on it. The document is one long page still, and `PageEnds` finds where the pages end
  WHILE it is laid out. `Down` and `Up` go from one to the other.
- **A float is on paper, and what is beside it or after it is moved to suit.** So is what follows a box with a
  height. A block is laid out again when a page turns out to end in it, and its lines are when a float beside them
  goes over that.
- **`BoxDump` does none of this**, a browser reporting its rectangles from one long page too. So the corpus sees it
  in pixels only.
- **A block whose first line has no room goes overleaf with its padding**, and so does every block that begins with
  it. `PageUnit.Lead` is where the outermost of them begins.
- **A float that has no room goes to the next page and the text stays.** It has none where nothing in it may be
  broken, or where its first line does not fit.
- **After a `<br>` that clears a float which goes on overleaf, that page begins with an empty line.** So what comes next is
  no higher than one line down. `page/clear_break` measures it.
- **The items of a flex row are broken each by itself**, and the container ends where the last one does. One at the
  top of its line whose first line has no room takes the whole line along.
- **A relative offset is for each page by itself**, and the pages are found without it. A box moved up from the top
  of a page is at the foot of the one before.
- **A percentage on an absolute box is of the height on paper.**
- **What a browser fits anew on every page is left out**: a table or an `overflow` box beside a float, the second of
  two floats side by side, and what is inside a flex item. So is that `widows` does not count the lines after such
  a `<br>`. So is a line that an offset takes over the edge of the
  paper, which a browser cuts in two.

## Traps in the inline box model

`inline/backgrounds` and `inline/padded` measure these, both exact on geometry and both at SSIM
1.0000. Nothing here was reachable before text runs started carrying the selector of the element
they came from, which is the point the section below about measurement makes.

- **An inline element generates no box, so the corpus could not see one at all.** Eighteen elements
  across six scenarios were counted `unmatched` and looked measured while being measured by nothing
  but pixels. `TextRun.Selector` plus a union of its fragments in `BoxDump` fixed that, and the fix
  immediately found the engine painting no background on an inline element — which is what a new
  measurement is for.
- **The rectangle around inline text is the FONT box, not the line box.** Baseline less the
  whole-pixel ascent, as tall as that ascent plus the whole-pixel descent: 17px for 16px Liberation
  Sans and 14px for the same face at 12px, which is not a fixed ratio of the size. A generous
  `line-height` moves the fragments apart without making any of them taller, so filling the line box
  is indistinguishable at the common line heights and wrong at every other.
- **A background is one rectangle per LINE FRAGMENT.** One rectangle round the whole element colours
  the blank space at the end of each line and the indent at the start of the next.
- **An enclosing inline element is reported and painted at ITS OWN height.** A run carries the style
  of the INNERMOST element it sits in, so without recording the ancestry there is nothing to paint an
  outer highlight from and it comes out with a hole where the nested word sits. And the outer's box
  is its own font box rather than the union with the inner's.
- **An element round an image or an inline-block has a rectangle too**, as tall as its own font and as
  wide as the margin box of what it holds, and its background is painted behind that. It carried no
  text, so it was reported by nothing and its background was missing. `inline/enclosing` measures it.
- **An EMPTY inline element has a rectangle with no width**, where its content would be: after a space
  that is waiting if more follows on the line, and before it if not. It makes a line taller that is
  there anyway and never makes one, so blocks either side still collapse their margins.
  `TokenKind.Empty` carries it and `inline/empty_elements` measures it.
- **An outline on an empty inline element is a ring round that rectangle.** So is one round a space that is gone, or
  round nothing but a `<br>`. Where there is no line there is none. `inline/empty_outline` measures it.
- **An element with no WORDS on a line is painted where it stands among them**, and not before them all. The
  background of what comes next covers the part of an italic letter that hangs over it. `inline/overhang`
  measures it.
- **An edge of no width says nothing about how TALL an element is.** One with a border above or below only has two of
  those, so `BoxDump` takes the height from the text as well.
- **Ancestors are reachable without extra bookkeeping, because a selector path is its own ancestry.**
  Every prefix of `body > p > b > i` names an enclosing element. Prefixes that turn out to be
  block-level are filtered by having produced a box of their own.
- **Horizontal padding on an inline element is LAYOUT, not painting.** It advances the text after it,
  so it decides where every later word on the line goes. Vertical padding is painting alone: it
  overflows the line box rather than growing it, so two lines of a padded inline overlap each other's
  padding rather than being pushed apart.
- **The left border goes on the fragment holding the element's opening edge and the right on its
  closing one, and neither anywhere else.** A padded inline that wraps is open at the break, because
  the element did not end there.
- **The horizontal margins apply and the vertical pair does not**, which is CSS's own rule. The
  margin is advance outside the border box, so it is carried in the edge token's width and taken off
  again when the box is placed.
- **An inline fill has to be SNAPPED to whole pixels.** A fragment from 49.81 to 127.21 is painted
  over columns 50 to 126 with hard edges at both ends. Left fractional it picked up one whole extra
  column of colour at every fragment's right edge, because the rasteriser reading the PDF snaps
  outward where the browser snaps to nearest. That column was the whole of the difference between
  0.9999 and 1.0000.
- **A fit test has to measure the whole UNBREAKABLE RUN, not the token at the opportunity.** Padding
  exposed this: the leading edge fitted, the word after it could not break, and the line overran its
  band. The two readings agree wherever a break opportunity is followed by something that offers one
  of its own, which is nearly always.
- **An element's background is painted whole, a rectangle for each line, and then its words.** It was painted
  a run at a time, each just before its own text. The next run's then covered whatever part of a letter
  hung over the edge, and a rounded corner came out as a notch at each boundary inside the phrase.
  `InlineFragments` is one element's part of one line. The outer element's is painted before the inner one's.
- **A fragment that does not carry the element's opening edge loses its two LEFT corners**, and one
  that does not carry the closing edge loses the pair on the right. Which is the same rule the
  square path already followed for the side borders: a break is not an edge of the element, so
  nothing is drawn there.
- **`position`, `opacity` and `z-index` do what they do on a box.** `position: relative` had no effect on an inline
  element, so a superscript made with `top: -.5em` stayed on the baseline. `InlineLayout.Apart.cs` takes the
  element out of the line into a `LinePart` of its own, which is moved and painted like a box, and the line
  keeps the room. What is round it is laid out as though nothing had moved. `inline/relative` and
  `inline/relative_layers` measure it. `transform` does nothing to an inline element.
- **A positioned one is the containing block of an absolute box inside it**, which used to go past it to the
  nearest block. On one line that is its padding box. On several it runs from the START of the first line to
  the END of the last, so its right edge can be left of its left edge, and its width is then nothing.
  `inline/relative_absolute` measures it.
- **A gradient's box is the element's PADDING box laid end to end, not its runs.** A fragment
  reaches past its first and last run by whatever surround the element carries, so anchoring the
  ramp on the run left the padding strip unpainted AND made the ramp that much shorter than the
  browser's — the phase wrong everywhere, not only at the ends. `InlineRamps` measured runs and is
  gone; `InlineFragments` answers both questions.
- **A rounded inline border is a RING where its edges agree on a colour and one MITRE SECTOR per
  edge, cut to that same ring, where they do not.** `UnsupportedCss` cannot reuse
  `PaintsBorderAsRing` to decide which: that requires all four edges present, and a fragment in the
  middle of a wrapped element has no left or right border at all.
- **A band along each side cannot draw a rounded INNER corner, and no clip can rescue it.** Part of
  the ring at a corner lies past the inner rectangle's corner and still short of the inner ARC: at a
  10px radius over a 4px border, in a box cornered at (14, 208), the point (19, 214) is in the ring
  and outside every band. A clip only takes area AWAY — so clipping the bands to the ring, which is
  the obvious fix and the one this reached for first, left the corner exactly as square as before
  and changed not one pixel of the render. The bands had to become SECTORS, each bounded by the
  diagonals joining its two outer corners to the inner ones beside them. It reads as a corner
  problem and is a COVERAGE one.
- **That diagonal is also where a browser divides a corner between two colours**, so the sectors
  settled a second difference nobody had attributed: the bands OVERLAPPED at each corner and the
  last drawn took the whole of it, which put the right edge's colour on both right-hand corners. A
  sector runs until it leaves the box across its own axis or meets the sector facing it, whichever
  comes first — the second bound being what stops the quadrilateral folding through itself on a box
  narrower than its own borders are deep.
- **What is left is the mitre seam**, two antialiased sectors meeting on a diagonal not compositing
  to full coverage: eight pixels at a tenth of a shade, the same residual and the same cause as
  `block/bevelled_borders`. Which is why `PaintUniformBorder` still exists — where the edges DO
  agree, one ring has no internal seam at all.

## Traps in the value layer

`block/calc`, `block/viewport_units`, `inline/vertical_align_length` and `text/ex_ch` measure these,
all four exact on geometry.

- **`ex` and `ch` need a FACE, not a size**, and the value layer threaded a bare `float` — so both
  were approximated at half an em, with nowhere to put the answer. `CssFont` carries the size
  alongside the x-height and the advance of `0`, and `StyleResolver` settles the family, the weight
  and the slope before parsing any length. Deliberately NOT an implicit conversion from `float`: an
  implicit one would let a call site pass a size where a font belongs and silently go back to
  approximating, which is the failure it replaced.
- **Neither is half an em, and they are not the same quantity as each other.** Liberation Sans is
  0.5283 of the em at the x-height and 0.5561 at the advance of `0`, so `20ex` and `20ch` differ by
  11px in one face at 20px.
- **`ex` alone cannot show that the value follows the face.** All four Liberation faces share an
  x-height ratio, so the sans, the bold and the monospace rows of `text/ex_ch` come out identical;
  `ch` is what separates them, at 0.6 of the em in the monospace face. A scenario measuring only
  `ex` would pass an implementation that read the size and ignored the family.
- **`font-size: 3ex` resolves against the PARENT's face**, the same rule `em` follows, because the
  face after the declaration is what is being computed. `ResolveFontSize` is handed the parent's
  font rather than one built from a size it does not have yet.
- **A named string's value is settled where the ELEMENT is and read where the PAGE is.** `string-set`
  captures the element's own text, which the box builder has, while `string()`'s answer depends on
  which sheet is asking, which only pagination knows — so the two are collected in different passes
  and meet in `RunningStrings`. The rule is `first`: the value assigned by the first element on the
  page, and otherwise whatever was carried forward, which is what makes a page holding no heading
  keep the previous one.
- **A named page is matched by EXTENT, not by assignment**, which gives `page: cover` CSS's
  inheritance without any of its own: a sheet belongs to the innermost box whose extent covers where
  that sheet begins, so every descendant of a named box is on named pages for exactly as long as the
  box lasts. A name outranks every pseudo-class, and an unnamed rule still reaches a named sheet —
  only a rule for the same slot is beaten.
- **`@page` cannot have a face at all.** Its geometry is settled before the cascade can be read, and
  which face the root resolves to is a cascade result — so a page sized or margined in `ex` takes
  the approximation, and that is circular rather than lazy.

- **AngleSharp hands `calc()` back verbatim**, exactly as it does a bare percentage, so evaluating it
  falls to this engine. Before that it fell through to the "unparseable" fallback and the property
  took its default — which for a `width` means the box fills its container, a whole-page difference
  no diagnostic reported. **A value nothing recognises is a value nothing can report**, which is the
  general lesson: the diagnostic table cannot cover a syntax the resolver does not parse.
- **Only a MIXED `calc()` needs a kind of its own.** All-absolute folds to a length and purely
  proportional folds to a percentage, so the twenty-odd sites deciding whether a length is definite
  by testing for an absolute one keep answering correctly without knowing the syntax exists. A mixed
  one is not definite — it depends on the containing block exactly as a percentage does.
- **Whitespace around `+` and `-` inside `calc()` is REQUIRED**, which is CSS's rule rather than a
  shortcut. Without it `calc(2e-5px)` and `calc(10px -5px)` cannot be told apart.
- **A viewport unit is not a percentage.** It does not depend on the containing block, so it resolves
  during parsing and never reaches layout as anything but an absolute length. In paged media the
  viewport is the page's CONTENT box, which is what a browser printing to PDF resolves against.
- **`vertical-align`'s percentage resolves against the element's own `line-height`**, not its font
  size. At a 24px line, `25%` lands a box exactly where `6px` does. And unlike every keyword — which
  measures against the PARENT's font — a length is ordinary value resolution against the element that
  declared it, so `0.5em` on a 12px span inside a 16px paragraph is 6px rather than 8.
- **AngleSharp DROPS three things rather than passing them through**, and each is a case that cannot
  be honoured or reported because it never arrives: `revert`, `text-overflow`, and the
  `min-content`/`max-content`/`fit-content` sizing keywords. `unset` does arrive, and is a no-op for
  everything in the diagnostic table for the same reason `initial` is.

## Traps in the white-space longhands and the last line

`text/white_space_longhands` and `text/align_last` measure these, both exact against Chrome.

- **`white-space` and its longhands do not meet.** It is a shorthand for `white-space-collapse` and
  `text-wrap` in CSS Text 4, and AngleSharp expands neither into the other: the longhands come back
  empty for a document that writes the shorthand, and the shorthand comes back empty for one that
  writes the longhands. Both are read, the shorthand first because a document writing it means it.
  The same shape as `word-wrap` beside `overflow-wrap` and `page-break-before` beside
  `break-before`.
- **The five values of the shorthand are the five combinations this engine distinguishes**, which is
  what lets the longhands fold onto the same enum rather than needing an axis of their own.
- **An absent longhand falls back to what the element INHERITED, not to its own initial value.**
  `text-wrap: nowrap` inside a preserving block keeps the preserving half; reading the absent one as
  its initial value silently undoes the half nobody mentioned.
- **`text-align-last` names the last line of the block AND the line before a forced break**, which
  is exactly the set the line breaker already marks — so the property costs one branch rather than a
  pass.
- **Its `auto` is a value in its own right, not a synonym for `text-align`.** It hands the decision
  back with the carve-out CSS makes for it, that the last line of a justified block aligns to the
  start edge rather than being stretched, and a DECLARED value replaces the whole of that rule.
  Which is what lets `text-align-last: justify` stretch the one line the default exempts.

## Traps in font fallback

`FontFallbackTests` measures these. The corpus mostly cannot: the reference generator binds the bundled
families through `@font-face`, so a character none of them covers is resolved by Chromium against
whatever the HOST has installed — which is exactly what the corpus exists to keep out of its
numbers.

- **Family resolution and coverage are different questions.** `FontSet.Resolve` answers a
  `font-family` list and nothing else, so a character outside the face it chose was drawn as
  `.notdef` — a document in Greek set in a face with no Greek came out as a row of boxes, silently,
  with the resolution having done exactly what it was asked. Coverage is asked per CHARACTER, so the
  answer is a list of runs rather than a face.
- **The rest of the element's OWN stack is searched before anything else registered**, which is what
  a font stack is for. Only then does it fall through to every registered family in REGISTRATION
  order, which has to be recorded separately: a dictionary's order is an implementation detail, and
  "which face draws this character" has to be the same answer on two machines.
- **A character nothing covers keeps the DECLARED face.** The `.notdef` belongs in the face the
  document asked for rather than in whichever face was looked at last — and it keeps the run from
  splitting for no reason.
- **The box goes by the element's own face**, whatever a character is drawn in. So do its background, its
  outline and a strike through it. The other face counts towards the height of the line only where
  `line-height` is `normal`. A line with a declared one came out a pixel too tall. `text/piece_runs` measures
  it with a character that only one of two bundled faces has, which is how the corpus can see this much.
- **Each run is shaped over its OWN substring rather than sliced out of one shaping.** A shaper
  works in one face, and the kerning it would find across a boundary where the face changes is not
  kerning any face defines.
- **The common case has to stay one run over the whole item.** It is the same single shaping this
  did before coverage was consulted at all, which is what says a corpus made entirely of Latin
  cannot have moved — and it has not.

## Traps in soft hyphens, word breaking and tabs

`text/soft_hyphen`, `text/word_break` and `text/tabs` measure these. All three are exact on geometry
and pixel-identical to Chrome.

- **A soft hyphen must be stripped BEFORE shaping.** This face maps U+00AD onto a real hyphen glyph
  with a real advance, so a word carrying two of them measured wider than the same word without and
  drew hyphens no break called for. Stripped, an unbroken word measures exactly what it would with
  nothing in it — which is the whole property, and what `text/soft_hyphen`'s `#wide` row asserts by
  matching `#none` to the hundredth of a pixel.
- **The drawn hyphen belongs to the ELEMENT that broke.** Chrome reports the span 5.33px wider than
  the text inside it, so the hyphen run carries the selector and the inline ancestry and a background
  reaches under it. The opposite was assumed first and measurement said otherwise.
- **The hyphen has to fit on the line it ends.** Where it does not, the line is filled again in the room less
  the hyphen, and if nothing fits then it sticks out. It counts in the least width of a box as well.
  `text/soft_hyphen_room` measures it.
- **`break-word` and `break-all` differ, and a single long word cannot tell them apart.** The row
  that does — ordinary words before a long one — found a defect: the long word was MOVED to a fresh
  line by the ordinary break rule and added there directly, so nothing afterwards asked whether it
  could be cut. A word moved to a fresh line has to fall through to the splitting loop.
- **A `break-all` word is cut on the line it STARTS on**, even where it would fit whole on the next. It went down
  first and was cut there, which is `break-word`. `text/break_all_words` measures it.
- **Splitting walks outward rather than binary-searching**, because `ShapedText` answers a sub-range
  by summing advances it already holds: the walk costs one width query and yields every candidate on
  the way. A cut takes at least one character on an empty line whatever the width, or a character
  wider than the box loops forever.
- **No hyphen is drawn at a forced cut.** The break came from the box rather than from the text.
- **A tab's width is not known when it is measured.** Where the stop falls depends on how far along
  the line the tab already sits, so the token carries the STOP SPACING and the advance is settled
  while the line is being filled — the one place a token's width field means something other than
  how wide it is.
- **Tab stops are at multiples of `tab-size` SPACE ADVANCES from the line's start edge**, and a tab
  already exactly on one advances to the NEXT rather than to nothing. Nine characters followed by a
  tab reach 16 rather than 12.
- **A tab has to be kept out of run merging.** Its text range is contiguous with the words either
  side, so it joined their run and the tab CHARACTER was drawn as a glyph — at the glyph's own
  advance rather than the distance to the stop, which moved every glyph after it inside the run. It
  is excluded from the unbreakable-run widths for the mirror-image reason.

## Traps in background images

`block/background_image` measures these across sixteen rows and is pixel-identical to Chrome.

- **A stylesheet `url()` goes through the same `ImageStore` an `<img src>` goes through.** That is the
  point rather than a convenience: a stylesheet is the part of a document a reader is least likely to
  have read, so it would be a poor place to leave the image policy unenforced.
- **Two rectangles, and they are not the same one.** The image is POSITIONED against the padding box
  and PAINTED out to the border box, so the strip under a border carries the tail of the previous
  tile rather than the head of the first. Which means a repeat has to be BACKED UP to the last tile
  reaching into the painted area rather than started at the positioned one.
- **A percentage position does not offset by a fraction of the box.** It aligns that fraction of the
  IMAGE with the same fraction of the box, so `25%` on a 64px image in a 200px box lands at 34 rather
  than 50. `center` is exactly `50%` under the same rule and `right` exactly `100%`, which is what
  puts an image's far edge on the box's far edge rather than off it.
- **The origin is snapped to whole pixels.** `75%` of the 38px left over is 28.5 and Chrome starts the
  tile on row 29 rather than straddling two rows at half coverage. Same construction argument as the
  inline background fill, and the last pixel between 0.9991 and 1.0000.
- **`background-clip` and `background-origin` move those two rectangles independently**, so
  `content-box` clipping makes the image look CUT along the content edge rather than moved — its
  position still came from the padding box.
- **The tile count is bounded at 512 per axis.** A `background-size` resolving to a fraction of a
  pixel would otherwise ask for hundreds of thousands of draws.
- **`round` and `space` answer the same question from opposite ends**, and both are a step and a
  start rather than a separate walk. `round` rescales the tile so a whole number fills the
  positioning area — the NEAREST count rather than the largest that fits, so a tile is as often
  stretched as squeezed — and `space` keeps the tile and shares the remainder out, pinning the first
  and last to the edges, which is why `background-position` is ignored on a spaced axis.
- **`space` falls back to `no-repeat` where fewer than two whole tiles fit**, and that is the common
  case rather than a corner one: the property is usually written for an image nobody measured
  against its box. With one tile there is no gap to share, so the position is honoured again.
- **Rounding ONE axis of an image whose other axis is `auto` rescales that other axis**, which is
  CSS Backgrounds 3 §3.6's third step. Without it a rounded axis distorts the picture, which is the
  one thing `round` is not meant to do while it has a free axis to spend.
- **Chromium's printer blurs a spaced background and cannot be matched.** It draws one through a
  filtered shader, so every tile edge in the reference is smeared across two pixels. Measured with a
  probe rather than assumed: a box fitting three tiles with NO gap renders crisply, and the same box
  with a 4px gap at integer positions does not — so the trigger is the spacing putting the paint on
  a different code path, not a fractional position.
- **On an INLINE element the picture is placed in all of its lines laid end to end**, as a gradient is, so one that
  does not repeat is on the first line only. It was not painted. `inline/background_picture` measures it.
- **What a browser writes for a picture that is cut or repeated can be a pixel off**, and that is where the
  differences left are. It cuts the shown part out of the picture with a fraction of a pixel, and draws the last row
  of one on past its end where a single row of tiles is needed.
- **`object-position` is the same rule as `background-position`**, and it has to apply AFTER
  `object-fit`: under `cover` the slack goes negative and the offset chooses which band of the image
  survives the clip.

## Traps in list marker images

`block/list_image` measures these, exact on geometry.

- **`list-style-image` is a LAYOUT change, not a painting one.** An item whose marker is a 32px image
  is 39px tall, not 24: the marker is an atomic inline on the item's first line, bottom edge on the
  baseline, so it grows the line exactly as an inline image of that height does. That is why the
  image is prepended to the item's own inline content rather than handed to `ListMarkers` — a marker
  drawn beside the item could not have grown it.
- **`outside` takes no advance and `inside` takes the image's width PLUS the marker gap.** Both use
  the same seven pixels a symbol marker leaves, which is the same constant because it is the same
  gap. Reading the inside advance as the width alone is seven pixels out, and the pixels invite that
  mistake: the item's background becomes visible exactly at the image's right edge, so the image
  looks like the whole advance until the TEXT is measured instead of the fill.
- **A marker image with no size is fitted into a square of half the whole-pixel ascent**, 7px at 16px
  and 14.5px at 32px. It is not an em, which was the guess. `image/svg_sizes` measures it.
- **An image that does not resolve falls back to the counter style**, which is what Chrome does — so
  the check is on the RESOLVED image rather than on the declaration, and the counter marker has to
  stay in the box tree to be fallen back to.
- **On an item that starts with a block an `outside` image has a line of its own**, beside the first line in
  the item however deep that is, with the two baselines level. Where the image reaches higher it is the
  content that moves down. An item with no line in it at all is as tall as the marker's. It was not drawn.
  `block/marker_images` and `block/marker_images_small` measure it. An `inside` one gets a line above.
- **On an item that starts with words only its FIRST line moves down**, with the floats that are beside it. The
  lines after that are laid out as though those floats had not moved. `block/marker_images_words` measures it.

## Traps in paged media

`PageRuleTests`, `RunConstraintTests` and `SidedBreakTests` cover these. The corpus cannot: its page
size is fixed so the reference and the render rasterise to the same dimensions, and a scenario
changing it would suppress SSIM rather than report a difference.

- **A PDF is PRINT, and media queries have to resolve that way.** Against `Screen`, a document's
  `@media print` block — the one written for this conversion — was excluded while its `@media screen`
  block was applied. The corpus reference already came from Chromium's printer for its page renders;
  its box harvest now emulates print media too, so the two halves of one reference agree about which
  rules apply. Regenerating all references changed nothing, which is what says the fix was free.
- **It was NOT free in the engine, because AngleSharp's print defaults are the HTML 4.01 sample
  sheet.** `h1 { page-break-before: always }`, headings avoiding a break after, lists avoiding one
  before — rules no browser implements. The corpus said so within a second: `ua/headings` grew a
  second page against a reference that has one, and a readme sample went from one page to two. All
  three are neutralised in `UserAgentStyles.Corrections`, which exists for exactly this.
- **`@page` decides the paper by DEFAULT.** A document declaring A4 means it, and printing it onto
  Letter is a whole-document difference with nothing to explain it. The geometry has to be settled
  BEFORE the cascade is read, or a document declaring its own paper is laid out against the wrong
  rectangle — a viewport unit is the cheapest way to see that.
- **AngleSharp keeps `@page`'s margins and DROPS its `size`.** The rule's own `CssText` comes back
  without it and `Style.GetPropertyValue("size")` is empty, so that one declaration is recovered from
  the stylesheet's own text. A scan of CSS source is not something to reach for twice, and it is
  bounded on purpose: only inside `@page` blocks, only a `size` declaration, stopping at the first
  closing brace, and reporting anything it cannot read.
- **One length in `size` is a SQUARE page**, which is the specification's rule and not what an author
  writing a width expects. Two lengths are not turned by an orientation keyword — they are already in
  the order the author wanted — while a keyword alone turns whatever paper the caller chose.
- **`orphans` and `widows` are ON by default, and the note here said for a long time that they
  were off because CHROMIUM DOES NOT IMPLEMENT THEM. That was wrong.** It does: a four-line
  paragraph whose natural break would leave one line above is moved whole to the next sheet, at the
  initial counts and at raised ones. Nothing in the corpus could tell, because every scenario that
  broke inside a paragraph happened to break where both counts permit — which is why
  `page/orphans_widows` exists now, and why with the constraint off it produces TWO pages against
  the browser's three.
- **Too few above and too few below are answered differently, and that is the whole rule.** Too few
  ABOVE can only be fixed by moving the run whole, since moving the break earlier takes more lines
  off the top. Too few BELOW is fixed by moving the break to the line that leaves exactly `widows`
  below it — but only when that still leaves `orphans` above. `page/orphans_widows` carries one of
  each, and a scenario with only one of them would pass an engine that got the other completely
  wrong.
- **A run too short to satisfy both counts KEEPS its break rather than moving whole.** Measured, and
  the opposite of what this did first: moving the run overleaf is the tidier answer and is what a
  print engine is usually described as doing, and Chromium splits. Under the initial two and two
  that means every three-line paragraph, which is what `page/break_between_lines` holds — two lines
  above the break and one below, under a `widows: 2` that forbids exactly that. Getting this wrong
  is what made turning the switch on look like a fidelity loss.
- **A move must ADVANCE the page top**, both when the whole run goes overleaf and when the break
  moves earlier, or the loop that produces page tops never ends.
- **A sided break inserts a blank page, which is a page COUNT difference.** `right` lands its content
  on an odd page and `left` on an even one, counting page one as a right-hand sheet. The rule that
  drops a break at the very start of the document applies to them too, or `right` on the first element
  opens with a blank page and lands the content on an even one anyway.

## Traps in page margin boxes

`PageMarginBoxTests` covers these. The corpus cannot: **Chromium implements none of `@page`'s
margin boxes**, so a reference generated from a document declaring an `@top-center` comes back with
an empty margin — a scenario would record the browser's absence as the target and fail the moment
the feature worked. The same shape as `orphans` and `widows`, and resolved the other way, because
a running header is not a fidelity question: no browser produces one, so there is nothing to
disagree with.

- **AngleSharp drops the whole of this.** Not just `size`, which was already known: the SELECTOR
  comes back empty and a margin box at-rule has no object at all. So the `@page` scan is now a
  brace-matching one over the stylesheet's own source, yielding each block's selector and body, and
  everything is recovered from that — which is also why it is ONE scan rather than one per thing
  recovered. Depth counting rather than a search for the next `}` is what lets a margin box be
  found at all: a nested at-rule has braces of its own and the first close belongs to it.
- **The scan cannot see the rule tree above it**, so an `@page` inside an `@media` block is read
  whatever the query says. A PDF resolves media queries against PRINT, so the block that matters —
  `@media print` — is the one this gets right by accident.
- **A margin box is built PER PAGE**, which `counter(page)` forces: it has a different answer on
  every sheet, so its content, its layout and its width are all settled while that sheet is painted.
  `counter(page)` and `counter(pages)` are special-cased there and nowhere else; a DOCUMENT counter
  has no value on a page, the page not being a position in the tree, and is reported.
- **It is laid out in the PAGE's coordinates, not the document's**, and painted outside the clip
  everything else goes through. That clip is the content box, which is the whole point of a margin
  box — it sits where nothing in the document can reach.
- **Its declarations are carried by an element that is never in the document.** That is what keeps
  it out of the cascade, as CSS asks: its parent is the page context rather than the body, so
  `body { color: grey }` leaves the footer black. `element.GetStyle()` gives the inline declaration
  with shorthands expanded, which is exactly the margin box's own declarations and nothing else.
- **The FONT FAMILY is the one concession, and it is not inheritance.** The page context has no
  font, and the only other answer is `FontSet.Fallback` — which in a set of Liberation faces is the
  MONOSPACE one, so a running header came out in a typewriter font. The root element's family is
  used instead: a document has exactly one obvious answer to what its text looks like.
- **Two rules for one slot are CONCATENATED, not merged property by property.** A declaration block
  resolves later declarations over earlier ones, so joining the blocks in cascade order and parsing
  the result once IS the cascade — and is the cascade for shorthands too, which merging by property
  name would have to reimplement.
- **`:first` and `:blank` outrank `:left` and `:right`, which outrank no selector at all.** CSS
  Paged Media's own order, and what every "no header on the title page" stylesheet depends on: the
  bare `@page` rule is written first and must not win back the page `:first` named.
- **A NAMED page selects nothing.** `@page cover` matches the elements carrying `page: cover`, a
  property this engine does not read — so applying it to every page instead would put a cover
  sheet's header on all of them, which is worse than the header being absent and much harder to
  attribute. Dropped, and reported.
- **`content` decides whether the box exists**, which is CSS's rule and a useful one: `content: none`
  on a selector is how a stylesheet takes the header off a page, and it takes the box's border and
  background with it.
- **A selector cannot vary the GEOMETRY.** `@page :first { margin-top: 3in }` is read for its margin
  and applied to every page: a page whose content area differs from the rest is a different layout
  rather than a different painting, and the document is laid out once.
- **The three boxes in a strip are not divided between.** CSS Paged Media §5.3 computes each one's
  max-content and min-content widths and distributes the remainder; each is given the whole strip
  here and placed by its own alignment instead. The two agree wherever one box in a strip has
  content, which is nearly always, and differ only when two long ones share a strip — where this
  lets them overlap rather than wrapping them early. Not reported, because there is no browser to
  measure the difference against and nothing an author could act on.
- **`string()` cannot be reported.** It is CSS's own running-header mechanism, paired with
  `string-set`, and it is not implemented — but the reason it is silent is that AngleSharp DROPS the
  declaration carrying it, so `content` comes back empty and is indistinguishable from a margin box
  that declared none. The same shape as `revert` and `text-overflow`.

## Traps in generated content and counters

`block/generated` is pixel-identical and `block/counters` geometry-exact. AngleSharp hands the whole
`content` grammar back verbatim, which was the pleasant surprise — but some things about its cascade
and its serialisation had to be worked around, and all were found by measuring.

- **Ask the document's own style collection for a pseudo-element's style, and not AngleSharp's
  `GetCascadedStyle`.** That one takes the device the document was opened on, which is a screen, so a
  `::before` in `@media print` was missing and one in `@media screen` was not. It also has the
  pseudo-element inherit from its host's PARENT, so the arrow after a blue link in a grey paragraph was
  grey, and works out the style of every ancestor to do so. `DocumentContext.Cascade` asks for the
  pseudo-element as it does for an element, and what comes back is what its own rules declare and nothing
  else. Three workarounds for the other answer went with it. `block/generated_media` and
  `inline/generated_inherit` measure it, `text-transform` too, which did not reach generated text at all.
- **A BLOCK pseudo's run must not carry the generated flag.** The flag tells the painter that a run has a background to fill despite having no element to name one — and a block pseudo's box has already filled it, so the flag fills it twice and draws the box's border a second time inside its own padding. Its runs are the block's own text, which is what they are.
- **One that is not `display: inline` is a BOX, wherever its host is**, laid out as an element of that style would be: absolute, floated, an inline-block, a flex item, a block in a `span`. All but a block in a block used to go into the line with the text. `block/generated_boxes` measures it.
- **One with an empty `content` is an empty inline element**, with a place on the line, a height that counts and an outline.
- **The text of one painted apart belongs to its HOST in the tag tree.** It has no element of its own, so the painter carries the owner to it. `NothingIsPaintedOutsideASpan` found it.
- **`counters(section, ".")` comes back as `counters(section .)`**, comma gone, while
  `counter(chapter, upper-roman)` keeps its. Splitting arguments on commas alone read the whole of the
  first as one argument and silently dropped every nested counter.
- **Generated content is INLINE CONTENT OF THE HOST**, which is what makes a `::before` share the
  host's first line. It goes into the same list the host's own text goes into, so the run-closing that
  turns mixed content into anonymous blocks applies to it for free.
- **An INLINE host reaches none of that by the obvious route.** An inline element contributes runs to
  the line being built rather than a box of its own, so it never passes through the method that
  generates content — `<q>` had no quotation marks at all until that branch got its own call, and
  `q::before` is where a browser's quotes come from.
- **The painter needs a FLAG, not a test.** It filled a run's own background only when the run had a
  selector, and generated content has no element to name one. Testing the style INSTANCE against the
  block's — the reference identity `InlineLayout.IsElement` starts from — looks equivalent and is wrong inside an
  anonymous block, whose style is a fresh instance while its text keeps the parent's, so every
  anonymous run painted its parent's background twice.
- **A counter lasts for the element that made it AND ITS LATER SIBLINGS**, so it ends with the parent. It ended with
  the element here, and an `h5` after the `h4` that reset its counter started again. Reset by a later sibling it
  starts over, and reset inside an element that has it already it nests, which is what makes `counters()` produce
  `1.1` and `1.2`. An increment or a set makes one where there is none. The reset applies before the increment, CSS's
  order and observable: an element doing both to one counter gives 1 rather than 0. `block/counter_scope` measures it.
- **A `::before` changes counters too**, if it has `content`, and so do an `<img>` and a `<br>`. A `<wbr>` and what is
  `display: none` do not.
- **`counter-set` creates no SCOPE, and that is the whole of what separates it from `counter-reset`.**
  Setting a counter already in scope changes the one that is there where resetting it nests a second
  inside it, so a `counters()` after a set reads one level and after a reset reads two. The order is
  reset, then increment, then set — an element doing all three to one counter ends on the value it
  SET, and any other order gives a different number.

## Traps in shadows and rgba

`block/shadows` measures these.

- **Only an OFFSET is drawn — no blur and no spread — and the two limits have different causes.** A
  blur needs a Gaussian, which a PDF content stream cannot express for an arbitrary shape, and a text
  shadow's blur follows glyph outlines so no gradient stands in for it. A blurred shadow drawn sharp
  is a hard dark copy where a soft halo belongs, so it is not drawn at all — the rule an unsupported
  outline style already follows.
- **A spread is UNREACHABLE rather than unimplementable.** AngleSharp elides a zero blur, so
  `6px 6px 0 4px` — offset, no blur, spread four — comes back as `6px 6px 4px`, byte-for-byte what a
  real four-pixel blur comes back as. A three-length value therefore has to be read as a blur:
  reading it as a spread would draw a hard shadow wherever an author asked for a soft one, which is
  much the worse of the two mistakes. The first version of the scenario had spread rows and they
  measured wrong for exactly this reason.
- **Layers paint FARTHEST FIRST**, so the one written first ends up on top. Invisible until two of
  them overlap, which is the only time anyone writes two.
- **An OUTER shadow is never under its own box.** It is clipped to outside the border box, so a box
  with no background, a translucent one or a gap in a dashed border shows what is behind the box there
  and not the shadow. This said the opposite for a long time, that a translucent background shows the
  shadow through, and `block/shadows` recorded the difference as antialiasing. Under an opaque
  background colour Chromium clips one pixel further in, which only shows where `background-clip` keeps
  the colour from the edge. `block/shadow_clip` measures it.
- **That scenario is how `rgba()` was found not to be honoured at all.** `Krilla.Color` has no fourth channel — krilla models opacity as a fill property — so the alpha travels alongside the colour, and every property carrying one needs somewhere to put it: the four border sides, the outline, the decoration and a collapsed table's grid lines all do now.
- **The one-ring shortcut has to agree about the OPACITY as well as the colour.** Four mitred trapezia at one alpha are not the same picture as one ring at that alpha — the diagonals antialias against each other and composite to more than either — so `UniformColor` compares the four alphas before taking it.
- **A decoration's opacity follows the DECORATION, not the text**, the same rule its colour already followed. An element declaring a translucent underline and then a different `color` for its words draws the rule at the opacity the rule was given.
- **A translucent colour has to be measured over something SATURATED.** Over white it is merely a lighter version of itself and a property that lost its alpha reads as a slightly wrong shade; over a saturated backdrop it is a different colour entirely. `block/translucent` uses one for that reason, and that is how the next rule was found.
- **An alpha is one of 255 steps, a half rounded UP, written to FOUR decimals.** Chromium keeps a colour that way, so `0.5` is written as `.502`. PDFium cuts what it reads down to a step, so `0.5` as it stands comes out one step lower. That was recorded for a long time as the two rounding a composite differently. With three decimals half the steps came out one lower. `opacity` is not a colour and is not stepped. `CssValues.ParseAlpha` has it, and `block/alpha_steps` measures it.
- **An INSET shadow is a subtraction rather than a halo**, which is why it can be drawn where a blurred one cannot: the padding box, less the same rectangle moved by the offset. It starts at the inside of the box's BORDER — measured — and paints over the background and under the border.
- **What is filled for an inset shadow goes PAST its clip**, a pixel beyond the padding box on every side. Filled up to the padding box and no further, a rounded edge is antialiased twice, and a faint ring is left on the sides with no shadow.
- **An INLINE element casts a shadow too**, behind each of its lines. It is cut at the exact edge of the border, opaque background or not, and stops at the end of a line the element goes on over. An inset one has no band there. `inline/shadows` measures it.
- **A shadow with no colour takes the element's `color`.**

## Traps in column definitions

`table/columns` measures these, exact on all sixty-three boxes.

- **`<col>` and `<colgroup>` were reported as reaching nothing**, so a table sized entirely through its
  column definitions — how reporting tools and mail merges write one — got automatic widths. The
  widths ride on the table as a positional list, since a column definition generates no box.
- **The defect was invisible in one of the two forms.** A `<colgroup span="2">` with no children
  worked immediately and every `<col>` was ignored, because the branch recognising a column definition
  returns before the ordinary child walk — so the `<col>` elements were never visited.
- **Static mutable state raced.** The pending widths lived in a static field on the box builder, which
  is static and reached by concurrent conversions: `BoxFidelityTests` walks the corpus in a loop while
  `CorpusTests` runs it in parallel, and the two reported different geometry for the same scenario
  from the same reference. They live on `DocumentContext` now, beside the counters.
- **A surplus among all-pinned columns is shared in proportion to the WIDTHS; a shortfall in
  proportion to what each column can GIVE UP** — its width less its min-content width. Four tenths of
  a pixel apart on the measured arrangement, and the whole of what separates the two readings.
- **A declared column width is what the table ASKS for and never the least it can be.** So a table with a
  width keeps it and squeezes its columns, and one that shrink-wraps is as wide as they ask while there
  is room. This said the second case raised the floor, which only looked right with room to spare.
- **The division residue goes to the LAST column, on Chrome's 1/64 pixel grid.** Two identical columns
  come out 83.28 and 83.31 — three hundredths apart, because the second is handed what the division
  left over. Sharing it evenly leaves them identical.
- **A `<col>` has a rectangle a browser reports** — its column's extent by the height of the row area
  — so it has to be reported here too, or every column definition counts as an element this engine did
  not produce. One whose column has no width has no height, and is where the column before it ends. One past the
  last column is at the corner of its `<colgroup>` or of the table.

## Traps in SVG

`image/svg` and `image/inline_svg` measure these, exact on geometry and pixel-identical to Chrome.
`krilla-svg` does the drawing, so the engine's share is deciding how big the picture is and where
it goes — which is where most of these live.

- **The `svg` cargo feature was on by default and exported NOTHING**, for as long as it had
  existed. Nothing in `krilla-capi/src` named `krilla_svg`, no managed P/Invoke reached it, and the
  crate was pulled in for zero functionality — while `resvg`, `usvg`, `fontdb` and `tiny-skia`
  stayed in the shipped `THIRD-PARTY-NOTICES.md` and in `deny.toml`'s advisory ignores, because
  `cargo about` and `cargo deny` read the dependency graph rather than the linked output. The size
  comment beside the feature claimed it was the biggest contributor to the binary, and measuring
  said otherwise: turning it off saved 2,560 bytes, because with nothing calling in, LTO stripped
  the lot. Wiring it up made the claim true — 4,347,392 bytes to 6,118,912 on win-x64, about
  1.7 MB on each of the eight native RIDs. **A dependency's cost is a property of something calling it**,
  which is worth knowing before trusting any size note written next to a feature flag.
- **usvg's stock `<image href>` resolver READS FILES OFF DISK.** Its `resolve_string` joins a
  non-data href to `resources_dir` — the process's working directory when that is unset, as it is
  here — and embeds whatever it finds. An SVG is content and frequently comes from somewhere
  untrusted, so shipping that would have put an arbitrary file read, and then an exfiltration
  primitive, behind an `<img src="x.svg">`. `hardened()` replaces the resolver with one that
  resolves nothing and leaves the data resolver alone, which is the rule `ImageStore` already
  follows: a `data:` URI's bytes are already in the document.
- **A test for that has to name something usvg would ACCEPT.** The first version pointed the href
  at the crate's own `Cargo.toml` and asserted its bytes were absent from the output — and passed
  with the resolver fully live, because usvg sniffs the format first and drops anything that is not
  an image. Both tests are differential now: two documents differing only in whether the file the
  href names exists, so identical output is the assertion. Verified by removing the hardening and
  watching them fail.
- **An SVG with only a `viewBox` has an aspect ratio and NO intrinsic size.** SVG's own
  specification defaults the root `width` and `height` to `100%` rather than leaving them absent,
  so what looks like an absent size is a percentage — and it resolves against the containing block.
  Chrome makes such an image 816 wide at the top level and 400 inside a 400px paragraph: the full
  content width, inline and block-level alike. Reading the viewBox extent as a size instead gives
  40, and CSS 2.1's rule for a replaced element with no intrinsic width gives the default object
  size's 300; both are plausible and both are wrong. `ImageData.HasIntrinsicSize` is the one bit
  that distinguishes them, and a null `Ratio` is the other.
- **The other combinations each have a rule**, and `image/svg_sizes` measures them. A `viewBox` and one
  side give the other side by the ratio. No `viewBox` gives 300 or 150 for whatever is missing, and no
  ratio. `preserveAspectRatio="none"` takes the ratio away unless both sides are given. A percentage
  counts as missing.
- **The box is the drawing's VIEWPORT, so a drawing is fitted and not stretched.** An SVG with a
  `viewBox` in a box of another shape goes inside it the way its `preserveAspectRatio` says, `slice`
  included, and what lies outside the `viewBox` shows in the strips. `SvgHeader` used to copy usvg's
  sizes, its 100x100 for a drawing that says nothing included, so that the two would agree. It gives
  the root element the size of the box and usvg does the fitting. `image/svg_fit` measures it, in
  images, in the document and in backgrounds.
- **An `<svg>` in the document is not an `<img>`.** `object-fit` does nothing to it, its `viewBox` keeps
  its ratio even with `none`, one with no `viewBox` is drawn unscaled, and it shrinks in a flex
  container where the `<img>` does not.
- **An `<svg>` written INTO the document laid out as a block full of blocks.** `<rect>` and
  `<circle>` have no CSS `display`, so each became a block box with no content and a drawing
  rendered as a stack of empty rectangles with the picture nowhere on the page — silently, since
  every element involved was one the engine believed it had laid out. It is a replaced element: its
  markup is serialised and handed to the same path an `<img src="x.svg">` takes, and
  `AddInlineSvg` returns before `AddChildren`, which is the point.
- **The namespace declaration has to be ADDED.** An HTML parser puts an `<svg>` into the SVG
  namespace by POSITION rather than by declaration, so a document almost never writes the `xmlns`
  that a standalone SVG parser then requires.
- **The reference harvest has to skip what is inside one.** `getBoundingClientRect()` answers for an
  `<rect>` as readily as for a `<div>`, so the browser reports a box for every shape in the drawing
  and there is nothing on this side to compare them against. The generator skips any element with an
  `ownerSVGElement`, which is the same argument it already makes for `display: none`.
- **A block-level replaced element is UNBREAKABLE, and nothing had noticed.** A page break landed
  inside a picture and drew its top on the page before. Invisible until an image grew close to a
  page tall, and every image in the corpus before this was a 64x32 swatch. It is the same thing to
  the slice as a table row or a `break-inside: avoid` box, so it was one condition in
  `Paginator.Unbreakable` — and all 119 existing scenarios stayed identical, which is what says the
  case really was unreachable rather than merely unmeasured. The INLINE case is not fixed: an
  inline image taller than a page goes through the line breaker rather than through
  `Paginator.Unbreakable`, and is still sliced at the page edge where Chrome moves it whole.

## Traps in the tagged PDF

`HtmlOptions.Tagged` builds a logical structure tree and marks everything else as an artifact.
`TaggedPdfTests` measures it; the corpus cannot, because a tag tree carries no ink and is not an
element box — the same position `link/` is in, and the same answer.

- **The painter cannot produce the tree directly.** Content goes down in Appendix E's phases rather
  than in document order, a positioned box is painted from the root rather than where it was
  declared, and a repeated table header is drawn again on every page — so the sequence a reader
  would follow is not the sequence the painter emits. Each span is recorded against the SELECTOR of
  the element it came from and the tree is built afterwards by walking the DOM, which is reading
  order by construction.
- **A run's selector is the innermost INLINE element's, and null for a block's own text.** That is
  what `BoxDump` wants and the opposite of what this wants: the first version tagged the `<b>`
  inside a paragraph and nothing else, so a document of headings, lists and tables produced a tree
  holding two paragraphs. The containing box is threaded down as the owner, and an anonymous block
  passes its own ancestor's through.
- **Marked content does not NEST**, which is why the artifact spans are so many and so small: a
  phase that interleaves text with decoration has to open and close one per piece. It is also why
  the first attempt failed on every scenario — `TagSpan` is a struct, and disposing one by hand and
  again at scope exit ends a section twice, which krilla refuses outright.
- **A repeated table header must not record a SECOND span.** It is the same boxes drawn again, so
  the slice `PaintRepeats` passes carries no tags and the whole repeat is one artifact. A screen
  reader meeting both would read a continued table's header once per page, where the point of the
  tree is that it is read once. A running margin box goes the same way, and so does a repeated
  `position: fixed` box — reached from the other direction, since that one goes through the ORDINARY
  walk on every page and so has to be asked which sheet this is. It asks the TAGS rather than the
  page, because no page index reaches `PaintContext` or the slice, and the box is one instance laid
  out once and drawn per sheet in order — so the first sighting is page one by construction.
- **`sh` and `Do` are not ink, for the purpose of checking that nothing is untagged.** Both
  REFERENCE content held in a stream of its own — a shading, and the form XObject krilla emits for
  an isolated transparency group — so the ink is checked where it is written rather than where it
  is invoked. But what a form draws IS inside a span where the `Do` that draws it is, which is ISO 32000's
  rule, so a stream is let off where every `Do` naming it is in one. A border faded as a group is drawn that way.
  `WhatIsOutsideASpanIsFound` keeps the check able to fail.
- **Tagging must change no ink**, and that is asserted rather than assumed: every corpus scenario is
  rendered twice, tagged and not, and compared. The artifact spans are bracketed THROUGH the
  painting rather than around it, so an opening on the wrong side of a clip or a transform would
  move something.
- **`Krilla`'s own `Tag` could not express reading order at all**, and that had to be fixed before
  the tree could have any. `Add(TagIdentifier)` pushed to the native tag immediately while
  `Add(Tag)` buffered the child until `Flatten` — so every child landed after everything its parent
  said itself, whatever order the two were added in. Both go into ONE list now and both are pushed
  in `Flatten`. It is a defect of the wrapper rather than of the converter, and invisible until a
  parent had content of its own to interleave.
- **Spans are ordered by where their text was WRITTEN, not by when it was painted.** The two agree
  for a run of text and its inline children, and for nothing Appendix E gives a phase of its own: a
  float goes down ahead of the text it follows, and a positioned or faded box after all of the text
  around it. So a text node and a picture each take a number off `DocumentContext.NextOrder` as they
  are collected, on the count the boxes are on, and their spans carry it. The sort has to be STABLE,
  one text node leaving a span per line.
- **An `<a href>` is a `Link` holding the annotation as well as the words**, which needed the
  anchor's own selector carried on the run: a run takes the INNERMOST inline element's path, so an
  anchor wrapping a `<b>` is named by nothing the run carries. `AnchorLink` carries both, and
  `Surface.AddTaggedLink` grew the internal-destination overload a `#fragment` needs.
- **A list item wants `LI > LBody`**, and a `Lbl` beside it for a COUNTER marker only. A disc, a
  circle and a square are drawn as shapes and stay artifacts: a reader announcing "bullet" before
  every item would be announcing what the list's own tag already said, where "3." says which item
  this is. The two are recorded in different dictionaries rather than sorted apart afterwards,
  because they hang from different nodes of the item — and the marker is painted at the END of
  block layout, from outside the walk that puts the item's own text down, so the split costs
  nothing.
- **An item's marker comes AHEAD of its own content**, so `First` has to consider it. Without that,
  an item whose text is entirely inside child elements reports its beginning as the child's and
  sorts among its parent's spans by the wrong number.
- **A cell's SPAN is a layout result and its HEADERS are not**, which is why they are collected from
  different places. `rowspan="0"` means "to the end of the rows" and a span reaching past the last
  row is clamped to it, both resolved by `TableGrid` while the table is placed — so reading the
  attribute would let a reader be told a cell covers three rows while the page shows two.
  `TableAssociations` builds the grid a SECOND time for this, which cannot drift because
  `TableGrid.Build` is a pure function of the box tree. A `headers` attribute is nothing but the
  author's own words and is read from the DOM.
- **A dangling `/Headers` is worse than no association at all.** PDF resolves the array through the
  document's id tree, so a reference to an id nothing published lands a reader on nowhere, where an
  absent one falls back to the cell's own column. Which cells published an id is only known once the
  walk has run — a `headers` attribute may name a cell the walk has not reached, and a cell that
  produced no content produces no tag — so the wiring is a second pass over the tree rather than
  part of building it.
- **krilla refuses a span on anything that is not a cell**, so whether a `<td>` IS one has to come
  from the TAG rather than from the element's name: `role="presentation"` makes it a `NonStruct`,
  and setting a span on that throws. `TagNode` carries the answer, for the same reason it carries
  whether the tag is a list item.
- **krilla prefixes a tag id with `U`**, so an HTML `id="pop"` appears in the PDF as `/ID(Upop)` and
  in `/Headers[(Upop)]`. Consistent on both sides, so nothing here has to know — worth knowing only
  because grepping a PDF for the document's own id finds nothing.
- **`role` is a LIST, and the first RECOGNISED one wins.** It is a fallback chain written for
  readers that do not know the newest name, so taking the first entry rather than the first match
  would drop `role="doc-footnote note"` on the floor. An unrecognised role falls back to the
  element's own meaning rather than to nothing, which is ARIA's own rule and the safe direction:
  `role="tooltip"` on a paragraph should still produce a paragraph.
- **`role="presentation"` is `NonStruct`**, which says the same thing from PDF's side: the element's
  own semantics are removed and its content stays where it was.
- **`aria-label` beats `aria-labelledby` here, and ARIA's own name computation has it the other way
  round.** Deliberate: `aria-labelledby` resolves to the referenced elements' TEXT, which is exactly
  what a PDF reader already has, so an explicit label is the one saying something the page does not.
- **`/Alt` is the only field a reader is given**, so a name and a description share it — an element
  carrying both writes `name. description`. An `aria-describedby` that reached nowhere would be a
  conversion silently dropping the attribute.
- **`<abbr title>` and `<th abbr>` point in OPPOSITE directions.** `title` is the LONG form of a
  short word, which is exactly PDF's `/E`; `abbr` is the SHORT form of a long header, which PDF 2.0
  has `/Short` for and krilla does not expose. Writing the second into `/E` would have a reader
  announce the short form in place of the long — the opposite of what the field means — so it goes
  to `/Alt` instead.

## The diagnostic table is only as good as its audit

`UnsupportedCss` reports what the engine reads and does not honour, and the invariant it carries — **a conversion that reports nothing laid out every construct in the document the way a browser would** — is false the moment a property is neither read nor listed. Five were found the first time, by diffing what `StyleResolver` reads against what the table lists rather than by anything failing: `min-height`, `max-height` and `text-indent` were implemented in response, and `box-shadow` and `caption-side` were added to the table. Re-run that audit when adding properties; nothing fails on its own if an entry is missed, which is exactly the problem.

The audit is a two-line shell pipeline — every property name `StyleResolver` reads, against every string `UnsupportedCss` mentions — and the difference is the properties the engine claims to honour. Reading that list is the work: each entry has to be *honoured for every value it takes*, not merely read. Two passes have each found two, and none of the four failed anything.

**That pipeline has a blind spot of its own, and it is the larger one.** It compares two lists the engine wrote, so it finds a property the engine claims and gets wrong — and it cannot find one that neither file mentions at all. Enumerating what `ComputeCascadedStyle` actually hands back is the pass that finds those, and it is a different exercise: put one declaration at a time through the cascade and print every property that comes out. The last one found twenty-three, of which the three worth naming are `translate`, `rotate` and `scale`. They are not shorthands for `transform` and reach no longhand of it, so a document written in the modern spelling moved nothing and was told nothing — and they were implemented rather than reported, which is what the pass is for. It also found `white-space-collapse` and `text-wrap`, the longhands `white-space` is being replaced by, and `text-align-last` and `counter-set`, all of which arrived from the cascade and reached nothing.

The most recent found a value-by-value gap in two of the properties added alongside it: an `aspect-ratio` given the two-value `auto <ratio>` form resolves to nothing, and a `background-position` or `object-position` given the four-component `right 10px bottom 5px` form had its first two components read positionally — a plausible answer in the wrong place, which is the worst kind. Both are reported now.

The pass before found:

- An unrecognised **`list-style-type`** silently became a disc. `lower-greek`, `armenian`, `georgian` and the CJK styles all came out as bullets with no report — the same shape as the `display` fallback, which *is* reported, and the source comment even acknowledged the fallback without anyone noticing the missing entry.
- **`white-space: break-spaces`** silently inherited. It preserves white space and wraps like `pre-wrap`, differing only in that a run of trailing spaces may itself be broken.

Both are now reported, and the lesson generalises: a value-by-value fallback with a reasoned comment beside it is exactly where an unreported gap hides, because the comment makes the code look considered.

**Neither audit looks at the MARKUP**, and that is the third blind spot. Both compare CSS against CSS, so an element the engine lays out wrongly reports nothing unless a property was involved — and there is no declaration to hang a report on, so it could not report even in principle. Reading `UserAgentStyles` against the HTML Standard's rendering section is the pass that finds those, and it found two in one sitting: `<font>` had no `display` at all, so every run it wrapped went on a line of its own, and `<wbr>` reached the tokeniser as an empty run and offered no break. Both are whole-document differences in the documents that use them.

**The fourth blind spot is the TEXT**, and it is the one that stayed open longest, because closing it needed a report with no site in the cascade at all rather than another entry in a table. Line breaking, bidirectional reordering and font coverage are properties of the CHARACTERS, so both audits are structurally unable to see them — a document in Japanese or Arabic converted silently and wrongly however carefully its stylesheet was scanned. `UnsupportedText` scans a text node as the box builder collects it, and reports three things: a script the engine offers no break opportunity inside, so a paragraph of it is one unbreakable word; a script it lays out left to right and so gets backwards; and a character no registered face covers, which is drawn as `.notdef`. `HtmlDiagnosticKind.UnsupportedText` is what carries them. A `@font-face` rule is the document-level member of the same family — it declares a family rather than using a property, so nothing scanning declarations could ever have found it — and is reported before the tree is built.

**Its false positives are not the ones you would guess, and the corpus found all of them at once.** A tab, a newline and a soft hyphen are covered by no face, because none of them is a glyph — the first two are consumed by white-space processing and the third is stripped before shaping — so `text/tabs`, both `inline/white_space` rows and `inline/white_space_pre` all reported on the first run, every one of them pixel-identical to Chrome. What is left is one genuine report, on `inline/hyphen_breaks`: no Liberation face covers U+2011, so it really is a `.notdef` here, and the scenario is pixel-identical only because the reference browser is pinned to the same files and draws the same `.notdef`. Outside the corpus a browser reaches a system face and the document differs, which is exactly what the report is for.

The other thing the audit cannot see is a syntax the resolver does not PARSE. `calc()` was the case: it fell through to the unparseable fallback, the property took its default, and no diagnostic could fire because nothing recognised the value as one the engine was getting wrong. **A value nothing recognises is a value nothing can report.**

The presentational attributes left the table wholesale, which is the largest single removal it has had: `<table width>`, `cellpadding`, `cellspacing`, `border`, `bgcolor`, `align`, `valign`, `nowrap`, `<hr>`'s four, `<font>`'s three, `<img align/border/hspace/vspace>` and `type` on both kinds of list are all mapped onto CSS now — by AngleSharp.Css itself since 1.6, with `PresentationalHints` supplying what its mapping refuses and correcting the bordered table and the paragraph `align` it gets wrong. What is left in `UnsupportedAttributes` reaches no property at all — `rules` and `frame` on a table, and body's three link colours — and `PresentationalHints` reports a colour only the legacy parse reads, `<table align="middle">`, and a list `type` that belongs to the other kind of list. A value that names nothing is no longer reported: Chrome ignores each one as this does, which makes the report a false positive.

Still reported rather than implemented: `column-count` and `column-width`, `writing-mode`, `direction`, `unicode-bidi`, `font-variant-caps`, `font-variant-numeric`, `font-feature-settings`, `font-stretch`, `font-size-adjust`, `font-kerning`, `text-justify`, `line-break`, `text-wrap: balance` and `pretty`, `white-space-collapse: preserve-spaces`, `mix-blend-mode` and `background-blend-mode`, `isolation`, `background-attachment`, `border-image-source`, `mask-image`, `content-visibility`, `initial-letter`, `perspective` and `transform-style`, a wavy text decoration, `word-break: keep-all`, a blurred or spread shadow, automatic hyphenation, a `position: fixed` box with neither `top` nor `bottom` given, `visibility: collapse` on a table row, an unrecognised `list-style-type`, an unresolved `list-style-image`, a `content` value that names something unreadable, a named `@page` selector, and a rounded corner on a DASHED, DOTTED or DOUBLE border.

The INNER corner of a rounded inline element whose border edges disagree about a colour used to end that list, having narrowed onto it from the whole corner. It is gone too: the edges that cannot be drawn as one ring are drawn as one mitre sector each, cut to that same ring, and `inline/border_radius` reads SSIM 1.0000 and reports nothing. `white-space: break-spaces` came off the list the other way — not implemented, but found to be unreachable: AngleSharp drops it from both the shorthand and the longhand, so nothing can see it to report it.

`border-style` came off it entirely, which is the first property to leave the table by having every value it takes honoured rather than by having one value reasoned about — the four bevelled styles were the last four, and `hr`'s by-name exemption went with them. `break-before` and `break-after` followed, and their test is now an assertion of ABSENCE: every value either takes is honoured, so the case that used to prove the report fires proves it does not.

`display: flex` and `inline-flex` left the same way, which is the largest single value to leave the `displays` allowlist: a document arranging itself with flexbox is laid out with flexbox now, so the entry that used to lead `UnsupportedLayoutIsReported` moved to `ImplementedPropertiesStopReporting` to assert its silence. `display: grid` is what is left of that entry. Worth knowing that the flex round added NOTHING to the table — every value of every flex property is honoured, and what could not be honoured could not be reported either, AngleSharp having dropped the declaration before anything here could see it.

Two entries came OFF that list by being measured rather than implemented, which is its own kind of result. `border-style: hidden` inside a collapsed table was documented as unimplementable — the width was folded to zero before anything could tell it from an absent border — and became a two-line change once `hidden` was kept as a style of its own; `table/collapse` is pixel-identical with it. And `visibility: collapse` on a table row was written, measured, and reverted: Chrome disagrees with ITSELF, its screen layout zeroing the row's track while its printed page puts everything after it twenty pixels further down, so no engine behaviour can be exact on both of the corpus's measurements.

One difference is deliberately NOT reported: Chrome interrupts an underline around a descender (`text-decoration-skip-ink`, default `auto`), which needs glyph outlines rather than advances. It is a default rather than a declaration, so a report would fire on every underlined document ever converted. `text/decoration_style` records it as a named residual instead — which is the right home for a difference that no author asked for.

## Traps in a rounded border whose edges disagree

`block/border_radius_sides` measures these. The INLINE half of this problem is a separate piece of
work with its own scenario and its own notes; what is left here is a block whose four edges are not
one uniform ring.

- **A radius was honoured on the fill and lost on the frame.** A border is painted as one rounded
  ring only where every edge is solid and the same colour. Anything else fell back to four mitred
  trapezia, which have square corners — so a callout with `border-left` and a radius came out with a
  rounded background inside a square frame.
- **It is drawn by CLIPPING, not by building the curve into each edge.** That would mean splitting
  an arc at the corner and solving for where two edges of different widths hand over, per corner and
  per band. Instead the trapezium a mitred edge already fills becomes the clip, and the whole
  rounded ring is drawn through it in that side's colour.
- **The clip's own diagonal is the answer to the hard part.** It runs from the outer corner to the
  inner one, which is where a browser transitions between two adjacent colours — so the split comes
  out right without being computed. `#widths` is the row that holds it: with edges of 3, 12, 6 and 9
  pixels no corner splits at 45°.
- **A band generalises for free.** A groove is two bands per side, and each is the same ring taken
  between two nested rounded rectangles, so `Deflate` at the band's own fractions was the whole of
  it.
- **Square borders keep the polygon path untouched**, which is what leaves every existing scenario
  identical: the clip is reached only when a radius is actually asked for.
- **A side reaches as far in as the curves beside it do, and no further.** A curved corner goes further in than its
  side is wide, and with nothing on the next side that part is this side's as well. Cut at the inner corner, a
  callout's bar ended too soon. Taken right across the box, it left a faint line round the corners on the far side.
- **What is left is a seam where two sides meet**, SSIM 0.9996, the same mechanism `block/bevelled_borders` records
  for two antialiased fills meeting on a diagonal. What is still reported is a **patterned** edge: a dashed, dotted or
  double edge is drawn along its own centre line, where Chromium follows the curve.

## Traps in the WebAssembly target

`browser-wasm` is the ninth RID and the only one that is a different KIND of artifact rather
than another platform. Every rule below was measured — against emcc 3.1.56, the version the
.NET 10 wasm workload carries, and several of them against 6.0.2 as well. The ones worth
reading twice are the four where the build SUCCEEDS and the result is wrong anyway.

### Getting it linked at all

- **It is LINKED, not loaded, and that decides everything else.** WebAssembly has no dynamic
  loader for a P/Invoke to search, so the shim ships as a static archive that the consumer's
  own Emscripten link step pulls into their `.wasm`. Hence the `.a` in the RID table, hence
  `Static="true"` keeping it out of the copy-next-to-the-assembly path, and hence this being
  the only RID for which the package ships build logic at all.
- **The archive must be named for the P/Invoke MODULE, not by cargo's convention.** The
  WebAssembly SDK derives the module name from the file name with `%(FileName)`: extension off,
  `lib` prefix LEFT ON (`WasmApp.Common.targets`, and the same line is why .NET's own imports
  are spelled `libSystem.Native`). Ship cargo's `libkrilla_capi.a` and the module registers as
  `libkrilla_capi`, matches no `DllImport` in this package, and wasm-ld strips **every byte of
  the archive as unreferenced**. Nothing fails: the build is green, the app publishes, and the
  first P/Invoke dies. It was caught by SIZE and by nothing else — the relinked runtime came to
  2,900,201 bytes without Krilla and 2,906,631 with it, where correctly named it is 18,483,830
  before optimisation. **If a wasm build "works" and the module did not grow, nothing linked.**
- **A `NativeFileReference` declared by a referenced project or package does NOT reach the
  consuming app** (dotnet/runtime#114724, open). Declaring the item inside `Krilla.csproj`
  compiles perfectly and links nothing, so it is declared in `buildTransitive/Krilla.targets`,
  which NuGet imports into the CONSUMER's own evaluation, where it is their item and the gap
  never applies.
- **That file is a `.targets` and not a `.props`.** `$(RuntimeIdentifier)` is settled by the
  WebAssembly SDK, and a `buildTransitive` `.props` is imported before that has happened, so
  the condition would read an empty string.

### Exceptions

- **`panic = "unwind"` survives, which is the whole reason the target is viable.** rustc sets
  `PanicStrategy::Unwind` for `wasm32-unknown-emscripten`, so `guard.rs`'s `catch_unwind`
  boundary works unchanged. Had it been `abort`, supporting this target would have meant
  shipping a build that kills the browser runtime on exactly the failures the shim exists to
  contain.
- **It is implemented with NATIVE wasm exception handling, and `-fexceptions` does not fix
  it.** The archive references the `__cpp_exception` tag, so a default link fails with
  `wasm-ld: error: undefined symbol: __cpp_exception`. The obvious remedy is the wrong one:
  `-fexceptions` selects *Emscripten's* JS exceptions, a different scheme, and the link fails
  identically. `-fwasm-exceptions` is what works. Both were measured, in that order.
- **.NET links with wasm EH on by default, and its two branches line up exactly with that.**
  `BrowserWasmApp.targets` defaults `WasmEnableExceptionHandling` to true and passes
  `-fwasm-exceptions`; set it false and it passes `-fexceptions`. Those are two different
  exception implementations rather than on and off, and only the first defines that tag, so
  `buildTransitive/Krilla.targets` raises its own error first — the linker's message names
  neither this package nor the property responsible.
- **From .NET 11 that link asks for the STANDARD instructions, and rustc emits the LEGACY
  ones.** .NET 11's `BrowserWasmApp.targets` passes `-s WASM_LEGACY_EXCEPTIONS=0` beside
  `-fwasm-exceptions`, so the runtime's own code uses `try_table`, while rustc still emits the
  older `try`, `delegate` and `rethrow`. Since Emscripten 4.0.2 the standard form comes from
  LLVM's backend rather than from Binaryen's translator, so nothing converts an object compiled
  the other way, and wasm-ld puts both into one module. Chromium refuses that module outright —
  `CompileError: ... module uses a mix of legacy and new exception handling instructions` — so
  the build is green, the app publishes, and Blazor never starts: every Playwright test timed
  out waiting for the page. Measured on the RC2 link: the archive is 8,284 legacy `try` and no
  `try_table`, the runtime's only exception handling is one `try_table` in
  `libmono-wasm-eh-wasm.a`, and .NET 10 never set the flag, which is why the same archive
  worked there.
- **The fix is a translation AFTER the link, in the consumer's build.**
  `KrillaTranslateWasmExceptions` runs Binaryen's `--translate-to-exnref` over
  `dotnet.native.wasm` whenever `$(_WasmDefaultFlags)` asks for `WASM_LEGACY_EXCEPTIONS=0`. The
  archive cannot settle it on its own, because the consumer's SDK chooses the form: an archive
  in the standard form would mix with .NET 10's legacy runtime the same way in reverse.
- **It cannot ride on the SDK's post-link `wasm-opt`.** `_RunWasmOptPostLink` runs only when
  `WasmRunWasmOpt` is true, which defaults from `WasmNativeStrip` — on in a Release build, and
  measured to run zero times in a Debug one. A flag added through `WasmOptConfigurationFlags`
  would therefore fix the published site and leave `dotnet run` broken. The target runs after
  every link instead, writes `krilla-exnref.stamp` beside the module so an up-to-date link is
  not translated twice, and passes `-g` so a Debug module keeps its function names.
- **Two things can hide a regression here, and a green build proves nothing.** The target leans
  on three SDK internals — `_WasmDefaultFlags`, `_WasmIntermediateOutputPath` and `_ExeExt` —
  so a rename makes the condition read false and the original failure comes back silently. And
  `native.yml`'s check links with emcc 3.1.56's default, which is legacy and matches the archive
  by construction, while `IntegrationTests/WasmConsumer` links nothing at all. The Playwright
  tests in `Krilla.Web.Tests` are what caught this, and the only thing here that loads a
  .NET-linked module in a browser.

### Two wasm-opt calls, and neither is the other

- **`wasm-opt` runs TWICE with different feature sets, and both had to be dealt with.** The
  link-time call derives `--enable-<feature>` from the module's own `target_features`. The
  post-link `_RunWasmOptPostLink`, which exists only to strip DWARF, HARDCODES
  `--enable-simd --enable-exception-handling --enable-bulk-memory` and appends
  `@(WasmOptConfigurationFlags)`. rustc's output also uses sign-ext, non-trapping float casts,
  multivalue and reference types, so that second call rejected the module with a bare
  `Fatal: error validating input` naming nothing whatsoever. The five missing flags are added
  through `WasmOptConfigurationFlags`, the extension point the SDK provides for exactly this,
  and every one of them already appears in the first call.
- **The archive declares two features the consumer's binaryen may never have heard of.** rustc
  emits `bulk-memory-opt` and `call-indirect-overlong`; the binaryen in Emscripten 3.1.56 —
  .NET 9 and .NET 10 — knows neither name and exits with
  `Unknown option '--enable-bulk-memory-opt'`. `.github/scripts/wasm-baseline-features.py`
  drops those declarations after the build.
- **No build flag can do that job.** Both features are implied by LLVM rather than chosen, so
  `-C target-feature=-bulk-memory-opt` warns that the name is unknown and changes nothing, and
  `-C target-cpu=mvp` leaves them on as well — and rustup's precompiled `std` and
  `compiler_builtins` carry them however this crate is compiled. Verified by reading the
  emitted `target_features` sections, not inferred from the flags.
- **The declarations are REMOVED, not marked disallowed, and that difference is the whole
  design.** The section's prefixes are `+` used, `-` disallowed, `=` required. Flipping to `-`
  also fixes 3.1.56 — and then wasm-ld refuses to link the archive against Emscripten 6.0.2,
  whose own objects use the feature: `Target feature 'bulk-memory-opt' used in ... is
  disallowed by ...`. Removing the entry says nothing either way, so the old toolchain emits no
  flag it cannot parse and the new one unions the feature in from its own objects. One archive,
  both toolchains, measured on each.
- **Removing the whole section is a third option and a wrong one.** `+bulk-memory` goes with it
  and binaryen rejects the module with "Bulk memory operations require bulk memory".
- **This is a .NET 9/10 problem, and it self-heals.** .NET 8 ships Emscripten 3.1.34, 9 and 10
  ship 3.1.56, and .NET 11 ships 6.0.2, whose binaryen knows both feature names and needs no
  declarations dropped. That is true of THIS problem only: 6.0.2 brings an exception-handling
  trap of its own, under *Exceptions* above, which is the reverse case — .NET 11 consumers break
  and .NET 10 ones do not. Note which side of the boundary this one is on: the failing
  `wasm-opt` is the CONSUMER's, so moving this repository to a newer SDK would fix nothing for
  anybody — it would only stop our own tests from seeing it.
- **`-O2` in the archive's own check is load-bearing rather than thoroughness.** emcc skips
  wasm-opt entirely at `-O0`, so the first version of that check linked cleanly and proved
  nothing. The whole class of failure above is invisible below `-O2`.

### The rest

- **It is the only 32-bit target, and exactly ONE struct changes.** `KrillaStroke` is the only
  `#[repr(C)]` struct carrying a pointer, so it goes from 40 bytes / align 8 to 32 / align 4.
  Everything else is identical, `KrillaGlyph` included, whose `u64` keeps its 8-byte alignment
  on wasm32 and so keeps the same 40-byte layout and the same tail padding.
- **Nothing on the managed side needed changing, and that was worth checking rather than
  assuming.** The mirrors already spell those two fields `IntPtr` and `nuint`, pointer-sized on
  both widths. Verified: the linked archive reports `sizeof(KrillaStroke) == 32`, and
  `AbiTests` compares that against `Unsafe.SizeOf<T>()` on whatever it is running on.
- **A single blanket assertion was the entire compile blocker.** `assert!(size_of::<usize>() ==
  8, "only 64-bit targets are shipped")` — every dependency in the tree compiled for wasm32
  without complaint, `fontdb`, `memmap2`, `usvg` and `resvg` included, and the crate's own
  one-line statement about the world was what stopped it. The pointer-bearing assertions are now
  `#[cfg(target_pointer_width)]`-split so BOTH widths are pinned.
- **`staticlib` is requested per invocation**, via `cargo rustc --crate-type staticlib`, and
  deliberately not added to the crate's `crate-type` list — which would make all eight other legs
  and every local `cargo build` link a second artifact under fat LTO for nothing.
- **The `.a` must be kept OUT of the consumer's output.** NuGet's RID asset resolution copies
  anything under `runtimes/<rid>/native/` beside the app, which is right for the eight loadable
  RIDs and pointless here: the bytes are already inside the `.wasm`. Left alone it adds about ten
  megabytes to every publish, deployed and never read. Removing it takes two targets rather than
  one, because the build list and the publish list are settled at different times.
- **`%(Static)` has to be QUALIFIED**, a second MSBuild rule alongside the MSB4190 one already
  recorded for `%(Identity)`: only one row defines the metadata, and an unqualified reference
  over a list where the others do not is MSB4096.
- **The emscripten version is not ours to choose.** The consumer's link runs the workload's emcc
  over our archive, so `native.yml` pins the version the workload carries and it must move in
  step with it, from `sdk-manifests/<ver>/microsoft.net.workload.emscripten.current`.
- **The wasm leg cannot verify itself statically, and that is the point.** Whether the archive is
  usable is a property of the link, so `native.yml` builds a C driver against it, links it the
  way .NET does, and runs it under node — which also makes it the only leg proving krilla WORKS
  on its target rather than merely compiles for it, by serializing a document and checking the
  PDF magic. `rust.yml` carries the cheap half on every push: `cargo check` needs no linker, so
  the 32-bit ABI assertions are gated without emsdk.
- **A browser-wasm project cannot even RESTORE without the `wasm-tools` workload.** NETSDK1147
  comes from the SDK's own workload import, before anything in this package is reached, so any CI
  leg touching `IntegrationTests/WasmConsumer` has to install it first — and that project is
  deliberately absent from `IntegrationTests.slnx`, or `dotnet build IntegrationTests` in the
  other smoke jobs would demand the workload on runners with no use for it.
- **An SDK 11 preview restores that same project WITHOUT the workload, and it made a probe lie.**
  The first probe of this feature ran in a scratch directory with no `global.json`, therefore
  under the preview, and reported success for a configuration this repository does not use. A
  probe that resolves its own SDK can be measuring a different product; copying `global.json`
  next to it is the cheap fix.

## Things that will surprise you

- **The RID table is duplicated in three places** and all three must stay in sync: `src/Krilla.Native.props` (the MSBuild table), `.github/workflows/native.yml` (the build matrix), and `readme.md` (documented support). `build.yml`'s package-contents check enumerates them a fourth time, and being a list of strings rather than a table it is the one that drifts silently — a missing RID there means the check passes over exactly the hole it exists to find.
- **Every allocation crossing the ABI is freed by the side that made it.** The Windows natives build with `+crt-static` — required, or the DLL imports `VCRUNTIME140.dll`, which is not present on a clean Windows install — and that gives the library its own heap. Freeing a Rust allocation from managed code corrupts it.
- **`.editorconfig` at the repo root is generated**, overwritten by ProjectDefaults on every build. Never hand-edit it. `rust/.editorconfig` sets `root = true` to keep it out of the Rust tree.
- **`Krilla.Native.targets` must never be packed** into `build/` or `buildTransitive/`. It shells out to cargo, and packing it would make every consumer's restore require rustup.
- **`%(Identity)` is illegal in a project-scope ItemGroup condition** (MSB4190), which is why `KrillaResolveHostNative` is a target rather than plain evaluation.
- **`build.yml` produces a host-RID-only package** and must never publish it. The publishable one is the `pack` job's `nupkgs` artifact in the same workflow, built from the full nine-RID matrix.
- **SBOM under-reports.** `Microsoft.Sbom.Targets` sees no dependencies while ~110 Rust crates are statically linked; a separate Rust SBOM ships alongside.
- **`CorpusLayout.cs` is compiled into two projects**, via a linked `<Compile>` in `Krilla.Html.RefGen.csproj`. It holds the page size and DPI that the browser producing a reference and the test comparing against it must agree on exactly. A disagreement does not fail loudly — it silently suppresses SSIM and skews the error metric, because the two images stop being the same size. It locates itself with `[CallerFilePath]` rather than ProjectDefaults' generated `ProjectFiles`, which would point at RefGen's directory in one of the two.
- **The Liberation fonts in `src/Krilla.Html.Tests/Fonts` are load-bearing, not fixtures.** krilla has no font database, so both the converter and the reference browser load these exact files; without that, text reflows between machines and every recorded metric becomes noise. They are metric-compatible with Arial, which also means many glyphs have *identical* advances in regular and bold — a single-character width comparison between weights will fail against a perfectly correct font set.
- **A corpus scenario needs `Krilla.Html.RefGen` run before it measures anything.** Without a reference it still runs and still snapshots, but both comparisons are null, so it looks like a passing test while measuring nothing. `BaselineHealthTests.ScenariosHaveReferences` is what stops one being added and forgotten.
- **MarkdownSnippets must stay out of `rust/target`.** Two projects reference MarkdownSnippets, their scans run concurrently during a solution build, and both would open `rust/target/.cargo-artifact-lock` — which fails the build with "another process has locked a portion of the file". Since 28.4.4 MarkdownSnippets skips any directory holding a `CACHEDIR.TAG`, which cargo writes into `target`, so no `mdsnippets.json` exclusion is needed. It only reproduces once the native has been built, so a clean checkout will not show a regression.
- **The showcase specimen's page baseline is compared by SSIM, so it can drift without failing.** `VerifierSettings.UseSsimForPng()` applies to it as well as to the corpus, and a change confined to one inline element passed as "equal" while the committed PNG — the image the readme shows — no longer matched the render. The corpus is the real gate; when a change alters the specimen, delete `ShowcaseTests.Specimen#page_0001.verified.png` and let it be regenerated rather than trusting the comparison to notice.
- **The PAGE's own shift is snapped too, and that is what makes every other snap work.** Every rectangle is snapped in LAYOUT units, which lands on a device pixel only if the page's own offset is a whole number of them — and a page begins at an unbreakable unit's top edge, which under `border-collapse` is half a rule below a whole pixel. Such a page came out antialiased down both sides of every edge: SSIM 0.9286 with the geometry exact, which is the signature of a rasterisation problem rather than a layout one. Invisible until `page/table_footer`, because a repeated HEADER's band carries the same half pixel and cancels it.
- **Everything that fills a rectangle is SNAPPED to whole pixels**: a block background, an inline fill, a background image, a border, an image draw, and a collapsed table's rule. All of them because that is what the browser fills. They were found in that order, each by a different scenario, and the last two took four scenarios to pixel-identical at once — `table/columns`, `table/spacing_borders`, `inline/inline_block` and `ua/acid1`. The rules came much later, a row that takes a share of a height being what puts one between two pixels, and took `page/table_header`'s second page from 0.9921 to 0.9986. Snapping in LAYOUT units does not guarantee whole DEVICE pixels, though — coordinates round-trip through PDF points, so a fractional width can still leave a faint extra column, which is why `PageRuleTests` asserts a measured box rather than where the ink stops.
- **A border is snapped at each EDGE, never by rounding its width.** A 3px border at x=10.5 stays 3px wide; rounding the width instead makes it 2 or 4 depending on where it fell. Table columns make that case common, being fractional by nature.
- **The OUTER rectangle has to be snapped along with the inner one.** Snapping only the padding box leaves a uniform border a fraction wider on one side than the other, which is worse than leaving both fractional: it turns a soft edge into an asymmetric one. Doing both is what took `table/columns` and `table/spacing_borders` from 0.9999 to identical, where snapping the inner edge alone had moved them only from 0.9997.
- **`BaselineHealthTests`' degeneracy threshold is 1, not Morph's 16.** Morph reasons that a rendered page always carries anti-aliased text and so has hundreds of colours. This corpus deliberately contains flat-fill scenarios with three colours total, precisely so they carry no rasterisation noise — anything above two fails them. The guard is correspondingly narrower, which it can afford to be because every page here is also compared against a browser reference.

## Package Management

Central Package Management; versions live in `src/Directory.Packages.props`. Rust dependencies are pinned exactly (`=0.8.2`) because the test suite compares PDF bytes, so a patch bump is a deliberate, baseline-regenerating change.
