# P2.17 Layers: execution log

Issue [#97](https://github.com/Maviray/pdf/issues/97). Plan: [2026-12-04-issue-97-layers.md](../plans/2026-12-04-issue-97-layers.md).

The maintainer approved the plan on 2026-12-04. The branch `feature/97-layers` is cut from `develop` at `36cc5d7`, the merge of P2.16. The plan was built in one session, with one fresh reviewer for the whole branch at the end.

## 2026-12-04

- **Task 1, the `Layers` element** (`9b0071f`):
  - **Red:** a build failure, then 5 of 7 tests failed against a stub that drew the main layer alone. The element passed 7 of 7 with the plan's sizes:
    - as the content, the other layers get 495 × 742 on both pages, the last included;
    - in a Column item, 495 × 740 on page 1 and 495 × 460 on page 2.
  - **Mutants:** 4 of 4 failed a test:
    - the other layers laid out at the main layer's measured size;
    - a layer that doesn't fit drawn anyway;
    - the other layers not reset after a page;
    - the main layer drawn first.
  - **Rulings:**
    - **`AnotherLayerDrawsAgainOnEveryPage` was added.** The plan's tests used layers with no state, so the reset mutant couldn't fail any of them.
    - **The error for a layer that doesn't fit names the innermost source** of its measurement, with the source's reason when it gives one, as L-05 names errors.
- **Task 2, `Layers` in the fluent API** (`f9ff8d6`):
  - **Red:** a build failure, then 10 of 10 tests failed against a stub that threw.
  - **The public API grows by exactly** `ContainerExtensions.Layers` and `LayersBuilder` with `Layer()` and `Main()`.
  - **The document tests** show, over three pages of text:
    - a 60 pt `KOPIE` at the same box on every page, by `pdftotext -bbox`;
    - a page component writing `Seite n` on each page;
    - a tally adding on every page, read by a footer component;
    - a condition showing on pages 2 and 3 only.
  - **Mutants:** 3 of 3 failed a test:
    - the count of main layers unchecked;
    - the layers built in reverse order;
    - `Main` named `Layer n` in paths.
  - **Rulings:**
    - **Two tests the plan didn't name were added:** one for the order of the layers, one for the name `Main` in an error's path. Without them, two of the mutants rested on document tests that see neither directly.
    - **The background and border around a stack, and the checks at the call, are tested with the recording canvas,** not through a PDF. Rectangle sizes per page are exact there, and `pdftotext` can't see them.
  - **A wrong expectation, corrected before the commit:** the background inside a 1 pt border is 493 pt wide, not 495.
- **Whole-branch review** by a fresh reviewer: ready with fixes, with no critical finding, one important and three minor.
  - **It confirmed** the five Review Focus items, by the tests and by probes this branch doesn't hold:
    - a main layer ending in a page break, in the content slot;
    - a Layers item in a Row that finishes before its neighbour;
    - Layers nested in another layer;
    - a layer that splits, and a padded one, failing to fit;
    - a tally in a layer, recorded once per page in every pass;
    - a relaxed `KeepTogether` main layer.
- **Fixed** (`ad5e0f1`):
  - **The other layers were laid out in a space with no height when the main layer drew nothing there.** The run threw for valid documents:
    - a Column item whose main layer is shown on the last page only, because the first pass tells no page it is the last;
    - a header whose main layer is shown on the first page only;
    - a Column item whose main layer ends with a page break.

    Layers now draws the main layer alone in a space with no height.
    - **Red, then green:** `ItDrawsNoOtherLayerInASpaceWithNoHeight`, `ALastPageMainLayerInAColumnItemGetsItsStamp` and `AHiddenMainLayerInAHeaderTakesItsOtherLayersWithIt`.
    - **Ruling:** the check is on the height of the space, not on the main layer's measured height. A background layer in a taller Row item or table cell still draws. The cost: a stack whose main layer is empty, in a Column item, draws no other layer instead of throwing.
- **Rulings on what the reviewer set aside:**
  - **A layer must fit wherever the main layer breaks,** as CO-07 decides. A 60 pt watermark over a short last part in a Column item throws, and the error names the layer and its space.
  - **A `LayersBuilder` kept past its callback** bypasses the count check, as Column and Row builders accept late calls.
  - **After a caught count error,** building throws from the element, as other calls leave their node set when their callback fails.
  - **The main layer alone sizes the stack,** as CO-07 says, so a wider layer in an Auto row item throws at draw time.
  - **In the content slot, a watermark draws on a trailing page** that holds only a page break's second part. The page exists.
- **Deferred minors:**
  - **The error for a layer that doesn't fit** reports the space of the Layers, not the source's, and doesn't say what the source needs.
  - **No test pins that error's text,** nor a layer that splits.
  - **The public docs don't say** that a watermark stands at the same place only when Layers is the content slot's direct child.
- **The suite** on `ad5e0f1`, in Release with every validator required: 2,413 of 2,413.
- **The gate files** keep the SHA-256 values of the [0.4.0 index](../../0.4.0/README.md):
  - hello-world `78781de5…`;
  - fonts `90b7fac5…`;
  - text `58c1f7f4…`;
  - invoice `d2af5e50…`;
  - e-invoice `364a879d…`.
- **Pull request [#101](https://github.com/Maviray/pdf/pull/101)** into `develop`.
  - **Build run [47303434332](https://github.com/Maviray/pdf/actions/runs/47303434332)** on `213a5aa` passed 2,413 of 2,413 tests in Release, and the text tests without ICU 306 of 306.
  - **Its five gate files** have the 0.4.0 index's SHA-256 values, the same on Linux as on Windows.
- **Follow-up, after P2.18,** on `fix/97-layers-watermark-docs`. The maintainer asked for the public docs' caveat before the release:
  - **It closes the third deferred minor above,** and the caveat that [P2.18's log](2026-12-04-issue-98-composition-gate.md) left out of its branch.
  - **`ContainerExtensions.Layers` gains remarks:** a watermark stands at the same place on every page only as the content slot's direct child, and only while the header and the footer keep their heights from page to page. An item a page condition shows on some pages only should have a fixed height. A watermark hung from the top with a padding moves only with the header.
  - **`LayersBuilder.Layer()`** points to those remarks.
  - **Only doc comments change,** so every generated file keeps its bytes.
  - **Pull request [#103](https://github.com/Maviray/pdf/pull/103)** into `develop`. **Build run [47316719976](https://github.com/Maviray/pdf/actions/runs/47316719976)** on `a804d97` passed 2,415 of 2,415 tests in Release, and the text tests without ICU 306 of 306. The five gate files and the composition sampler keep their values, the same on Linux as on Windows.
