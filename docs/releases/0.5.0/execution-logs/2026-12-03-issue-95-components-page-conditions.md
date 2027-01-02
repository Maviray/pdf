# P2.15 Components and page conditions: execution log

Issue [#95](https://github.com/Maviray/pdf/issues/95). Plan: [2026-12-03-issue-95-components-page-conditions.md](../plans/2026-12-03-issue-95-components-page-conditions.md).

The maintainer approved the spec in #94 and the plan on 2026-12-03. The branch `feature/95-components-page-conditions` is cut from `develop` at `ffafa1a`, the merge of the spec. The plan was built in one session, with one fresh reviewer for the whole branch at the end.

## 2026-12-03

- **Task 1, settling the page count and each set's last page** (`f7ecb81`):
  - **Red** as a build failure, on the missing `PageInfo`. The first green run then passed all 31 engine and context tests, with the plan's predicted page counts, numbers of draws and both messages:
    - a footer hidden on the last page settles in two layout passes;
    - a header shown from a count of 2 settles in three, at 4, 6 and 6 pages;
    - a footer shown only on the last page swings between 1 and 2 pages;
    - a second set makes the first set's last page swing while the count stays 3, and the message names set 1.
  - **Mutants:** 5 of 5 failed a test:
    - `IsLast` from the document's last page;
    - `IsLast` never;
    - a cap of three for every document;
    - "settled" on the count alone;
    - the canvas opened before the passes.
  - **Rulings:**
    - The plan's mutant "`IsLast` from the current pass" can't be written, because a pass doesn't know where a set ends before it gets there. Two others ran in its place.
    - What a pass ended with is a `PassEnd` record of its own. A document with a page count alone compares the count only, as 0.4.0 did.
- **Task 2, `ShowWhen`** (`bb041e2`):
  - **Red:** a build failure, then 9 of 14 tests failed against a stub that ignored its condition. The real element passed 14 of 14.
  - **Mutants:** 4 of 4 failed a test:
    - the condition asked again after the child started;
    - a hidden item measured at its child's size;
    - `Reset` keeping it left out;
    - the node not setting the flag.

    The first didn't build at first, because dropping the field left it unused (CS0414), and it was rewritten.
- **Task 3, components** (`5d06cb2`):
  - **Red:** a build failure, then 5 of 14 tests failed against a stub that composed on every measurement and passed splits through.
  - **Mutants:** 4 of 4 that can be observed failed a test:
    - composed on every measurement;
    - a split child taken as its fit;
    - the composition kept across pages;
    - the image check left out.
  - **Rulings:**
    - **The page component keeps its composition while the page's values stay the same,** and `Reset` resets that content to its start instead of dropping it. Plan ruling 6 dropped it, keyed on the page number. But L-03's contract wants `Reset` to bring back the first measurement, its source included, and a component keeps no state, so the same values compose the same content. A page with other values composes again.
    - **The plan's mutant "the image check after the writer opens" is equivalent.** The writer's output buffers its first 64 KiB, and disposing it doesn't flush, so nothing reaches the stream either way. The mutant "the image check left out" ran instead. The same buffer means a failure in the layout passes already wrote nothing in 0.4.0. Task 1's order makes it so without relying on the buffer.
  - **The suite,** in Release with every validator required: 2,366 of 2,366.
- **Whole-branch review** by a fresh reviewer: ready with fixes, with no critical finding, two important and five minor.
  - **It confirmed:**
    - the suite;
    - the gate and image sampler hashes;
    - 16 probes in an export: one composition per page per pass, and nothing lost or drawn twice in a Row, a split table row, `KeepTogether`, `RequireSpace` or a nested component.
  - **It accepted both of Task 3's rulings.**
- **Fixed** (`bdb9153`):
  - **Composed images piled up in the PDF/A check's list,** a copy per page and pass for the whole save, against NFR-05. `PlacedImages` now keeps one per distinct file, by digest.
    - **Red, then green:** `AnImageAPageComponentPlacesOnEveryPageIsHeldOnce` held 9 copies, three pages times three passes.
  - **Page components in the page header and in a table's header row** now have tests, as the spec's work-item table asks. Both pass, and the mutant that keeps one composition across pages fails both.
- **Rulings on what the reviewer set aside:**
  - **`IComponent` and `Component` are also another library's names.** They are generic, and CO-01 chose them.
  - **A condition or component that keeps state** is the caller's error (CO-03, CO-05). The public docs say so.
  - **A CMYK image composed only under values that never settle is still refused,** as one under `ShowWhen(_ => false)` is.
  - **Reading an image again in every composition** is CO-03's cost, left to the P3 benchmarks.
  - **A table at an infinite width** composes its page components with the current page's values. That is TB-02's width rule, and they compose again where they land.
  - **`KeepTogether` around `ShowWhen`** asks the condition where the `KeepTogether` is reached, as CO-05 has it.
  - **A class that is both kinds of component** makes `Component(x)` ambiguous. A cast picks one.
  - **`IsLast` is keyed on document page numbers.** CO-04 defines it per page, and the passes converge or report it.
  - **CO-04's sentence on a page the pass before didn't reach** holds for `IsLast`, and later the tallies, but not for `Count`. `Count` stays the pass before's, as the `PageCount` span's did in 0.4.0. The spec's sentence is narrowed.
- **Deferred minors:**
  - **A hidden Row item keeps its share of the Row:** an `Auto` item keeps the spacing on both sides, 20 pt between its neighbours at a spacing of 10, and a `Fixed` or `Flex` item keeps its width.
  - **The second PDF/A check reruns every rule,** and it also runs for documents that only use `ShowWhen`.
  - **`ShowWhen`'s public doc leaves out a case,** CO-05's "true, but nothing fits there: asked again on the next page".
  - **`LayoutNeeds`' `PageInfo` flag** shares its type's name. `UsesPageInfo` would match `PageSet`.
- **The suite** on `bdb9153`, in Release with every validator required: 2,369 of 2,369.
- **The gate files** keep the SHA-256 values of the [0.4.0 index](../../0.4.0/README.md):
  - hello-world `78781de5…`;
  - fonts `90b7fac5…`;
  - text `58c1f7f4…`;
  - invoice `d2af5e50…`;
  - e-invoice `364a879d…`.
- **Pull request [#99](https://github.com/Maviray/pdf/pull/99)** into `develop`.
  - **Build run [47217868883](https://github.com/Maviray/pdf/actions/runs/47217868883)** on `2aec426` passed 2,369 of 2,369 tests in Release, and the text tests without ICU 306 of 306.
  - **Its five gate files** have the 0.4.0 index's SHA-256 values, the same on Linux as on Windows.
