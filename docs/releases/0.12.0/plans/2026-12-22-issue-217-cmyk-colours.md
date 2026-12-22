# P4.3 CMYK colours: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `Color.FromCmyk` gives a colour in percent that paints text, span backgrounds, underlines and strikethroughs, backgrounds, borders, lines, the canvas, shadows and the page with `k` and `K` and the values given, and PDF/A refuses it where it is drawn (NA-01's colour, CM-01 to CM-03).

**Architecture:**
- **`Color`** holds its three bytes, or a `CmykColor` for a CMYK colour, so it stays small; an RGB colour behaves as now.
- **`DeviceColor`,** either an `RgbColor` or a `CmykColor`, takes `RgbColor`'s place wherever a document's colour travels: from the fluent nodes through the elements and canvases to `ContentStreamBuilder`, which writes `rg` and `RG`, or `k` and `K`, and to `ImageResources`' shadow images.
- **`CmykRefusal`** throws PDF/A's `LayoutException`, in the render pass, from each element that draws a CMYK colour, and for a page's colour.

**Tech Stack:** .NET 10, C#; xUnit v3 on Microsoft.Testing.Platform; qpdf, veraPDF and poppler, as the suite already runs them.

**Spec:** [P4 object streams, colour profiles and CMYK](../specs/2026-12-21-p4-object-streams-colour-design.md):
- NA-01's colour, and CM-01 to CM-03;
- RG-01, and RG-02's item on the error cases of CM-03;
- the work item's row.

Work item [#217](https://github.com/Maviray/pdf/issues/217). Branch `feature/217-cmyk-colours`, cut from `develop` at `db5dfcd`, the merge of #216's minors in [#222](https://github.com/Maviray/pdf/pull/222). Worktree `scratchpad/w217`.

## Global Constraints

- **Nothing changes for a document without CMYK colours** (RG-01): every file is written as on `db5dfcd`, byte for byte, and runs the same passes. No gate document uses a CMYK colour, so:
  - the fourteen gate files keep the hashes in `scratchpad/p0110/expected.txt`;
  - the sixteen files with object streams keep theirs in `scratchpad/p215/expected-os.txt`;
  - the allocation guard keeps its ceilings.
- **Every other refusal keeps its message.** PDF/A gains one, for a CMYK colour (ruling 7).
- **`PublicApi.txt`** gains exactly six lines, in `readonly struct Maviray.Pdf.Color`'s block, in the order the listing's writer gives: `bool IsCmyk { get; }`, `double C { get; }`, `double K { get; }`, `double M { get; }`, `double Y { get; }` and `static Maviray.Pdf.Color FromCmyk(double c, double m, double y, double k)`.
- **Numbers** in content streams are written by D-03's rule, through `ContentStreamBuilder`'s `Operands`, so never as `-0`.
- **The process rules hold:**
  - one type per file;
  - tests first;
  - `TreatWarningsAsErrors`;
  - XML docs as the surrounding code has them;
  - clean-room: ISO 32000-1, 8.6.4.4 (`DeviceCMYK`), 8.6.6.3 (`Indexed`) and 8.6.8 with its table 74 (`k` and `K`); ISO 19005-2, 6.2.4.3 (device colours under an output intent). Other writers are not read;
  - a test's added lines stay ASCII, checked with `git diff -- tests | grep '^+' | LC_ALL=C grep -c $'[\x80-\xff]'`.
- **Tests run** through the scratchpad's `t35.sh`, with `WT` set to `scratchpad/w217` and `LOGDIR` to `scratchpad/p217`. `scratchpad/p217/cls.sh <log> <Namespace.Class>...` runs classes. `scratchpad/p217/gate14.sh` and `os16.sh` compare the gate files.
- **The baseline** on `db5dfcd`, in Release, is expected to be #222's local run: 4,508 tests, 4,506 passed and 2 skipped on Windows (`FontCatalogTests.LinksToFilesAreRead` and `ANamedPipeDoesntHoldUpTheSearch`). Task 1 runs it first, and the count it finds is the one later tasks compare with.
- **The allocation guard,** `dotnet run -c Release --no-build --project benchmarks/Maviray.Pdf.Benchmarks -- guard` in the worktree, runs with the baseline and after Tasks 1 and 2. Its four figures go into the log beside the baseline's, and each stays within its ceiling. `Color` grows from 3 bytes to 16, and the internal colour from 24 to 32, so the figures may rise a little; a rise of more than 1% in a scenario is explained in the log.
- **Each task ends with one commit,** `#217 <summary>`. The records are the last commit.
- **Mutants** are restored from a saved copy, and the file touched, before the next.
- **Review minors** go to the maintainer as deferred, with a question. Only critical and important findings enter the fix pass.

## Rulings made while planning

1. **`CmykColor`,** in `src/Maviray.Pdf/Writer/CmykColor.cs`: `internal sealed record CmykColor`, a class, so that `Color` holds a reference and stays 16 bytes.
   - `CmykColor(double cyan, double magenta, double yellow, double black)`: each a finite number from 0 to 100, or `ArgumentOutOfRangeException` naming it, with `A CMYK value must be from 0 to 100.`
   - Each is kept as given in `Cyan`, `Magenta`, `Yellow` and `Black`, except `-0`, which is kept as `0`, so that it prints and hashes as `0`.
   - `ToString()` gives `cmyk(c, m, y, k)`, each value as `double` gives it in the invariant culture (CM-01).
   - It holds percent, where `RgbColor` holds fractions, so that `k`'s operands and a shadow's bytes are each one step from the values given (CM-02).
2. **`Color`** (NA-01, CM-01) holds `_r`, `_g` and `_b`, and `CmykColor? _cmyk`, which is null for an RGB colour, so `default(Color)` is still RGB black.
   - **`FromCmyk(double c, double m, double y, double k)`:** each a finite number from 0 to 100, or `ArgumentOutOfRangeException` with the parameter's name and `A CMYK value is a percentage: a number from 0 to 100.`
   - **`IsCmyk`,** and **`C`, `M`, `Y` and `K`,** the values given.
   - **The other kind's components** throw `InvalidOperationException`:
     - `R`, `G` and `B` on a CMYK colour: `{the colour} is a CMYK colour, so it has no R, G and B. Read C, M, Y and K, or check IsCmyk first.`;
     - `C`, `M`, `Y` and `K` on an RGB colour: `{the colour} is an RGB colour, so it has no C, M, Y and K. Read R, G and B, or check IsCmyk first.`
   - **Equality:** both RGB with the same bytes, or both CMYK with the same four values. An RGB colour's hash code is as now, and a CMYK colour's is its `CmykColor`'s.
   - **`ToString`:** `#RRGGBB` for RGB, as now, and the `CmykColor`'s for CMYK.
   - **XML docs:**
     - the struct's summary: "A colour in RGB, each component from 0 to 255, or in CMYK, each value a percentage from 0 to 100.";
     - `FromCmyk`'s: "A colour from its cyan, magenta, yellow and black values in percent, as print shops give them, such as <c>FromCmyk(100, 50, 0, 10)</c>. The PDF holds the values as given, for print; a viewer shows them as it turns CMYK into RGB. A document that conforms to PDF/A can't draw one: saving it throws <see cref="LayoutException"/> where it is drawn.";
     - the components' exceptions name the kind that has them.
3. **`DeviceColor`,** in `src/Maviray.Pdf/Writer/DeviceColor.cs`: `internal readonly record struct DeviceColor`, an RGB or a CMYK colour as the writer paints it.
   - Constructors from `RgbColor` and from `CmykColor`, which throws `ArgumentNullException` for null, and implicit conversions from both.
   - `RgbColor Rgb`, its default for a CMYK colour; `CmykColor? Cmyk`; `bool IsCmyk`.
   - An RGB and a CMYK colour are never equal, and `default` is RGB black.
   - `Color.ToDevice()` replaces `Color.ToRgb()`: the `CmykColor`, or the bytes divided by 255, as now.
4. **Where a colour travels** (CM-02). Every `RgbColor` that carries a document's colour becomes `DeviceColor`:
   - `ICanvas.FillRectangle`, `FillPath` and `DrawShadow`, and `PdfCanvas`, `BoundsCanvas`, `PlaceCanvas` and `NullCanvas`;
   - `SpanPaint`, `VectorShape`, `CanvasShape` and `PageSet.Background`;
   - `Background`, `Border`, `HorizontalLine`, `VerticalLine`, `Shadow` and `TextElement`;
   - `ContentStreamBuilder.SetFillColor`, `SetStrokeColor` and `DrawShadow`, its graphics state's fill and stroke, and `ImageResources.UseShadow`.

   `RgbColor` stays the writer's RGB, unchanged. Test code that passes an `RgbColor` keeps compiling through the conversion. `RecordingCanvas`, `CanvasCall`, `FixedBlock` and the other test types that hold a colour take `DeviceColor`, `RgbColor?` in casts and type arguments becomes `DeviceColor?`, and `ToRgb()` becomes `ToDevice()`. These edits are mechanical: no test's values change.
5. **Painting** (CM-02). For a CMYK colour, `SetFillColor` writes `c m y k k`, and `SetStrokeColor` `c m y k K`, each value divided by 100; for an RGB colour, `rg` and `RG` as now. A colour equal to the one set is skipped, and an RGB colour never equals a CMYK one.
6. **A CMYK shadow** (CM-02). `UseShadow` gives its image the colour space `[/Indexed /DeviceCMYK 0 <cmyk>]`, whose four bytes are each `Math.Round(value * 255 / 100, MidpointRounding.AwayFromZero)`, and the key `shadow {digest} cmyk {hex}`. An RGB shadow keeps its key, its space and its bytes. A shadow with a blur of 0 is a fill, as now.
7. **PDF/A** (CM-03).
   - `DiagnosticSink` gains `refusesCmykColors` and `RefusesCmykColors`, as it has `refusesMissingGlyphs`, and `Document` sets both for a conformance. Only the render pass carries the sink, so a layout pass never refuses.
   - `internal static class CmykRefusal`, in `src/Maviray.Pdf/Layout/CmykRefusal.cs`:
     - `ThrowIfRefused(DeviceColor color, PageContext page, Element source, Size available)`: when `page.Diagnostics is { RefusesCmykColors: true }` and the colour is CMYK, throws `LayoutErrors.Error(page, source, reason, available)`;
     - `ThrowIfRefused(DeviceColor color, PageContext page)`, for the page's colour: the same, with the path `Page n`, as `LayoutEngine`'s page-number errors have it, and NaN for the space.
   - The reason: `PDF/A doesn't allow the CMYK colour {cmyk}: it needs the document's colours in RGB, to match its sRGB profile. Use an RGB colour, or leave the conformance unset.`
   - It is called before anything is drawn:
     - by `Background`, `Border`, `HorizontalLine`, `VerticalLine` and `Shadow`, for their colour;
     - by `CanvasElement`, for the first CMYK fill or stroke of its drawing, in drawing order, clips' items included, found when it is built;
     - by `TextElement`, beside `ThrowIfMissing`, for the colours that the runs of the lines it draws on the page paint: the text's for a run with glyphs, the underline's and the strikethrough's when the span has them, and the background's when it has one;
     - by `LayoutEngine`, for the page's colour, before it fills the page.
8. **`SettingsBuilder.Conformance`'s list** of refusals: its first item becomes "a character its font doesn't have, or a CMYK colour, with a <see cref="LayoutException"/> from the page that draws it;".
9. **The records.** The index gains a row for #217. The #216 log's #222 CI table gains the rows in `scratchpad/p222-ci-record.md`, after 51012764291's. The index's #216 row says "The review's minors merged, 2026-12-22, in [#222](https://github.com/Maviray/pdf/pull/222) as `db5dfcd`." where it says they are in review.

## Review Focus

1. **`-0` given to `FromCmyk`:** it prints, hashes and is written as `0`, and equals `FromCmyk(0, ...)` (Task 1: `NegativeZeroIsZero`, in `CmykColorTests` and `ColorTests`).
2. **An RGB and a CMYK colour that look alike, set in turn:** each is written, and none is skipped (Task 2: `AnRgbAndACmykColourAreNeverTheSame`).
3. **A shadow value whose byte falls on a half:** rounded away from zero, so 30 and 70 percent give 77 and 179 (Task 2: `ABlurredCmykShadowIsAnIndexedCmykImage`).
4. **A CMYK colour that is set but never drawn, in PDF/A:** an underline's colour with the underline turned off, and a span past `MaxLines`. The file is written, and passes veraPDF (Task 3: `AColourThatIsntDrawnIsntRefused`).
5. **A CMYK colour inside `Columns`,** which draw their child quietly to measure it, then for real: refused from the real draw, with the path of its column (Task 3: `ACmykColourInColumnsIsRefusedWithItsPath`).

---

### Task 1: The colour

**Files:**
- Create: `src/Maviray.Pdf/Writer/CmykColor.cs`; `tests/Maviray.Pdf.Tests/Writer/CmykColorTests.cs`.
- Modify: `src/Maviray.Pdf/Fluent/Color.cs` and `src/Maviray.Pdf/PublicApi.txt`; `tests/Maviray.Pdf.Tests/Fluent/ColorTests.cs`.

**Interfaces:**
- Produces: `CmykColor` (ruling 1); `Color.FromCmyk`, `IsCmyk`, `C`, `M`, `Y` and `K` (ruling 2).

- [ ] **Step 0: the baseline.** `t35.sh base -c Release`, then `gate14.sh`, `os16.sh` and the guard. Expected: 4,506 of 4,508 pass, two skipped; fourteen of fourteen gate files and sixteen of sixteen files with object streams match; each figure within its ceiling. The count and the figures are ledgered.

- [ ] **Step 1: the failing tests.**
  - **`CmykColorTests`:**

    | Test | It checks |
    | --- | --- |
    | `TheValuesAreKept` | `(12.5, 0.25, 99.999, 0)` and `(0, 0, 0, 100)`: each property its value |
    | `EachValueIsChecked` | A theory over each parameter and -0.001, 100.001, NaN and both infinities: `ArgumentOutOfRangeException`, with its name |
    | `NegativeZeroIsZero` | `(-0.0, 0, 0, 100)`: `double.IsNegative(Cyan)` is false, and it equals `(0, 0, 0, 100)`, with its hash code |
    | `ToStringGivesTheValues` | `cmyk(12.5, 0.25, 99.999, 0)`, also with the current culture `de-DE` |

  - **`ColorTests`:**

    | Test | It checks |
    | --- | --- |
    | `FromCmykKeepsTheValuesGiven` | `FromCmyk(100, 50, 0, 10)`: `IsCmyk`; `C`, `M`, `Y` and `K` are 100, 50, 0 and 10. `(12.5, 0.25, 99.999, 0)` keeps them exactly |
    | `ZeroAndAHundredAreAllowed` | `(0, 0, 0, 0)` and `(100, 100, 100, 100)` |
    | `FromCmykChecksEachValue` | A theory over `c`, `m`, `y` and `k` and -0.001, 100.001, NaN and both infinities: the exception's `ParamName` is the parameter's, and its message starts with ruling 2's |
    | `NegativeZeroIsZero` | `FromCmyk(-0.0, 0, 0, 100)` equals `FromCmyk(0, 0, 0, 100)`, with its hash code, and prints `cmyk(0, 0, 0, 100)` |
    | `RgbColoursArentCmyk` | `Black`, `White`, `FromRgb(1, 2, 3)`, `FromHex("#1F4E79")` and `default`: `IsCmyk` is false |
    | `ACmykColourHasNoRgbComponents` | `R`, `G` and `B` of `FromCmyk(100, 50, 0, 10)`: ruling 2's message, with `cmyk(100, 50, 0, 10)` |
    | `AnRgbColourHasNoCmykComponents` | `C`, `M`, `Y` and `K` of `FromHex("#1F4E79")`: ruling 2's message, with `#1F4E79` |
    | `CmykColoursAreEqualByTheirValues` | The same values: `Equals`, `Equals(object)`, `==` and equal hash codes; one value apart: `!=` |
    | `ACmykColourNeverEqualsAnRgbOne` | `FromCmyk(0, 0, 0, 100)` and `Black`; `FromCmyk(0, 0, 0, 0)`, `White` and `default`: never equal, either way |
    | `DefaultIsStillRgbBlack` | `default(Color) == Color.Black`, and `R`, `G` and `B` are 0 |
    | `ToStringGivesCmykValues` | `cmyk(100, 50, 0, 10)` and `cmyk(12.5, 0.25, 99.999, 0)`, also with the current culture `de-DE`; `#1F4E79` stays as it is |

  `PublicApiTests` fails until the listing has its six lines.
- [ ] **Step 2: run** both classes. Expected: the build fails, because there is no `FromCmyk` and no `CmykColor`.
- [ ] **Step 3: build** rulings 1 and 2. Write the listing with `MAVIRAY_PDF_WRITE_PUBLIC_API=true`, and check that it differs by the six lines.
- [ ] **Step 4: run** `ColorTests`, `CmykColorTests` and `PublicApiTests`. Expected: all pass. Then `dotnet build -c Release` of the solution. Expected: no warning.
- [ ] **Step 5: show the tests catch faults:**
  - `Equals` compares only the bytes. Expected: `ACmykColourNeverEqualsAnRgbOne` fails.
  - The check is `value < 0 || value > 100`, which lets NaN through. Expected: `FromCmykChecksEachValue` and `EachValueIsChecked` fail for NaN.
  - `ToString` uses the current culture. Expected: `ToStringGivesTheValues` fails under `de-DE`.
- [ ] **Step 6: the suite, the gates and the guard.** `t35.sh task1 -c Release`, `gate14.sh`, `os16.sh` and the guard. Expected: the baseline's count plus the new tests pass; every file matches; each figure within its ceiling.
- [ ] **Step 7: commit** `#217 give colours CMYK values, in percent`.

### Task 2: Painting in CMYK

**Files:**
- Create: `src/Maviray.Pdf/Writer/DeviceColor.cs`; `tests/Maviray.Pdf.Tests/Writer/DeviceColorTests.cs` and `tests/Maviray.Pdf.Tests/Fluent/CmykColorDocumentTests.cs`.
- Modify:
  - ruling 4's types, and `ImageResources.cs`;
  - `src/Maviray.Pdf/Fluent/Color.cs` (`ToDevice`), `CanvasShape.cs` and `PageBuilder.cs`, and the nodes `BackgroundNode`, `BorderNode`, `LineNode` and `ShadowNode`;
  - `tests/Maviray.Pdf.Tests/Writer/ContentStreamBuilderTests.cs`, `tests/Maviray.Pdf.Tests/Fluent/ShadowDocumentTests.cs` and `ColorTests.cs`, and the test types ruling 4 names.

**Interfaces:**
- Consumes: `CmykColor` and `Color.FromCmyk` (Task 1).
- Produces: `DeviceColor` and `Color.ToDevice()` (ruling 3); the signatures of ruling 4.

- [ ] **Step 1: the failing tests.**
  - **`DeviceColorTests`:** `AnRgbAndACmykColourAreNeverEqual` (RGB `(0, 0, 0)` and CMYK `(0, 0, 0, 0)`); `DefaultIsRgbBlack`; `EachKindKeepsItsColour`; `ANullCmykColourIsRefused`.
  - **`ColorTests`:** `TheComponentsMapOntoRgbColor` reads `ToDevice()`, and `ACmykColourMapsOntoItsValues` checks that `FromCmyk(100, 50, 0, 10).ToDevice()` is CMYK with those values.
  - **`ContentStreamBuilderTests`,** with `CmykColor(100, 50, 0, 10)`:

    | Test | It checks |
    | --- | --- |
    | `ACmykFillIsWrittenWithK` | `1 0.5 0 0.1 k\n` |
    | `ACmykStrokeIsWrittenWithK` | `1 0.5 0 0.1 K\n` |
    | `ACmykColourAlreadySetIsSkipped` | The fill set twice, and the stroke twice: one `k` and one `K` |
    | `AnRgbAndACmykColourAreNeverTheSame` | Fill RGB `(0, 0, 0)`, CMYK `(0, 0, 0, 0)`, then RGB `(0, 0, 0)`: `0 0 0 rg\n0 0 0 0 k\n0 0 0 rg\n`; the same for the stroke |
    | `CmykIsAllowedInsideText` | `BeginText().SetFillColor(cmyk).EndText()` writes `k` between `BT` and `ET` |

  - **`CmykColorDocumentTests`,** deterministic documents with `NoCompression`, in Noto Sans, whose pages' content streams are read from the bytes:

    | Test | It checks |
    | --- | --- |
    | `EachColourIsWrittenWhereItsRgbTwinIs` | A theory over twelve places: a text's colour; a span's background; a solid underline's colour; a wavy strikethrough's; `Background`; `Border`; `HorizontalLine`; `VerticalLine`; a canvas rectangle filled at an opacity of 0.5; a canvas line stroked; a shadow with a blur of 0; and the page's colour. The document with `FromCmyk(0, 100, 100, 0)` has the content of the one with `FromRgb(255, 0, 0)`, but `0 1 1 0 k` for `1 0 0 rg` and `0 1 1 0 K` for `1 0 0 RG`, and holds at least one of them |
    | `SolidBlackInkIsZeroZeroZeroOne` | `Background(FromCmyk(0, 0, 0, 100))`: `0 0 0 1 k` |
    | `TheValuesAreWrittenByTheWritersRule` | `FromCmyk(33.33333, 12.345, 0.004, 99.99999)`: `0.3333 0.1235 0 1 k` |
    | `BlendingStaysInRgb` | The canvas filled at 0.5: `/ca 0.5`, and the page's group keeps `/CS /DeviceRGB` |
    | `ACmykDocumentPassesQpdf` | The twelve places and a blurred shadow, with and without `ObjectStreams()`: `Qpdf.Check` passes |

  - **`ShadowDocumentTests`:**
    - `ABlurredCmykShadowIsAnIndexedCmykImage`: `Shadow(FromCmyk(30, 70, 0, 100), 6)` gives `/ColorSpace [/Indexed /DeviceCMYK 0 <4DB300FF>]`, since 76.5 and 178.5 round away from zero, and `Poppler.ListImages` gives the image as `index`;
    - `CmykShadowsShareImagesByColour`: three cards with that shadow, one with `FromCmyk(0, 0, 0, 100)` and one with RGB `Black`, all of one mask: three colour images and one mask.
- [ ] **Step 2: run** the four classes. Expected: the build fails, because there is no `DeviceColor`.
- [ ] **Step 3: build** rulings 3 to 6, and the mechanical test edits of ruling 4. `ContentStreamBuilder`'s and `UseShadow`'s summaries name CMYK.
- [ ] **Step 4: run** the four classes, `PdfCanvasTests`, `RgbColorTests` and `CardsDocumentTests`. Expected: all pass. Then the solution's Release build. Expected: no warning.
- [ ] **Step 5: show the tests catch faults:**
  - `SetStrokeColor` writes `k`. Expected: `ACmykStrokeIsWrittenWithK` fails, and the stroked rows of `EachColourIsWrittenWhereItsRgbTwinIs`.
  - The builder skips a colour whose `Rgb` is the one set. Expected: `AnRgbAndACmykColourAreNeverTheSame` fails.
  - A shadow's bytes round with `Math.Round`'s default. Expected: `ABlurredCmykShadowIsAnIndexedCmykImage` fails, with `4CB200FF`.
- [ ] **Step 6: the suite, the gates and the guard,** as Task 1's step 6.
- [ ] **Step 7: commit** `#217 paint CMYK colours with k and K, shadows included`.

### Task 3: PDF/A refuses a CMYK colour

**Files:**
- Create: `src/Maviray.Pdf/Layout/CmykRefusal.cs`; `tests/Maviray.Pdf.Tests/Fluent/CmykConformanceTests.cs`.
- Modify:
  - `src/Maviray.Pdf/Layout/DiagnosticSink.cs` and `LayoutEngine.cs`;
  - `src/Maviray.Pdf/Fluent/Document.cs` and `SettingsBuilder.cs`;
  - in `src/Maviray.Pdf/Elements/`: `Background.cs`, `Border.cs`, `HorizontalLine.cs`, `VerticalLine.cs`, `Shadow.cs`, `CanvasElement.cs` and `TextElement.cs`.

**Interfaces:**
- Consumes: `DeviceColor` and the elements' colours (Task 2).
- Produces: `CmykRefusal` and `DiagnosticSink.RefusesCmykColors` (ruling 7).

- [ ] **Step 1: the failing tests,** in `CmykConformanceTests`, with `FromCmyk(0, 100, 100, 0)` in PDF/A-2b unless the row says otherwise; each refusal is a `LayoutException` whose message is its path, a colon, and ruling 7's reason with `cmyk(0, 100, 100, 0)`:

  | Test | It checks |
  | --- | --- |
  | `EachPlaceACmykColourIsDrawnIsRefused` | The twelve places of Task 2, each straight in the page's content: `Page 1 > Content > Text` for the four in a text, then `Page 1 > Content > Background`, `> Border`, `> HorizontalLine`, `> VerticalLine`, `> Canvas` for both canvas rows, `> Shadow`, and `Page 1` for the page's colour |
  | `PdfA3bRefusesItToo` | The background, in PDF/A-3b |
  | `TheRefusalNamesThePageThatDrawsIt` | A column with a text, a page break, and the background: `Page 2 > Content > Column > Item 3 > Background` |
  | `ACmykColourInColumnsIsRefusedWithItsPath` | `Columns(2)` around the background: `Page 1 > Content > Columns > Background`, from the draw that writes it |
  | `AColourThatIsntDrawnIsntRefused` | A theory: `Underline(TextLineStyle.Solid, cmyk).Underline(false)`; and a text of three lines with `MaxLines(1)`, whose third line is a span in the CMYK colour. Each: the file is written, and `VeraPdf.Check` passes with `2b` |
  | `RgbColoursPassAsBefore` | The twelve places in `FromRgb(255, 0, 0)`, in PDF/A-2b: `VeraPdf.Check` passes |

  The paths are checked against the composition on the first green run; a path that differs only by a wrapper's name is ledgered and pinned as it is.
- [ ] **Step 2: run** the class. Expected: every refusal test fails, with no exception thrown, and the last two pass.
- [ ] **Step 3: build** rulings 7 and 8.
- [ ] **Step 4: run** the class, `ConformanceTests` and `CmykColorDocumentTests`. Expected: all pass. Then the solution's Release build. Expected: no warning.
- [ ] **Step 5: show the tests catch faults:**
  - `Border` doesn't call `CmykRefusal`. Expected: its row of `EachPlaceACmykColourIsDrawnIsRefused` fails.
  - `TextElement` checks a span's underline colour without its underline. Expected: `AColourThatIsntDrawnIsntRefused` fails for it.
  - `LayoutEngine` doesn't check the page's colour. Expected: its row fails.
- [ ] **Step 6: the suite and the gates,** as Task 1's step 6, without the guard.
- [ ] **Step 7: commit** `#217 refuse CMYK colours in PDF/A where they are drawn`.

### Task 4: The records

**Files:**
- Create: `docs/releases/0.12.0/execution-logs/<date>-issue-217-cmyk-colours.md`, dated the day the work is done.
- Modify: `docs/releases/0.12.0/README.md` and `docs/releases/0.12.0/execution-logs/2026-12-21-issue-216-colour-profiles.md`.

- [ ] **Step 1: the log,** in #216's log's form: each task's red and green runs; the mutants; each ruling made while building; the guard's figures beside the baseline's; the suite's count and the gate comparison.
- [ ] **Step 2: the records of #216** (ruling 9).
- [ ] **Step 3: the index.** A row for [#217](https://github.com/Maviray/pdf/issues/217), "P4.3 CMYK colours", says "In review", with links to this plan and its log. The status line keeps "in progress", updated to the day of the work.
- [ ] **Step 4: the full suite once more,** and the gates. Expected: all pass. Then commit `#217 record CMYK colours`, with this plan.
- [ ] **Step 5: CI.** The pull request changes nothing under `src/Maviray.Pdf/Fonts`, `src/Maviray.Pdf/Imaging`, the fuzz harness or its corpus, so Fuzz doesn't run, and Build is the only check. Expected: Build passes, with the guard within its ceilings, and the fourteen gate files and the sixteen with object streams in its `generated-pdfs` artifact keep their hashes, which `p217/ciread.sh` compares.
