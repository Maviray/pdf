# P2.10 Relax keep-together one element at a time: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** when a page can't place its content, keep-together is relaxed one element at a time: the `KeepTogether` or `RequireSpace` that can't fit first, then the next. A group that would fit on the next page moves there whole, even inside or beside one that is too tall for a page, and only the ones that split raise `KeepTogetherBroken` (TB-12, which replaces part of TB-08).

**Architecture:**
- **`PageContext`** holds the elements relaxed on its page, or all of them, where today it holds one flag (ruling 1).
- **`KeepTogether`** and **`RequireSpace`** ask whether they are relaxed, not whether the page is.
- **The paging loop** relaxes the source of the content's `None` and measures again, while that source keeps together and isn't relaxed yet. When the content is still `None`, it relaxes every one, as today (ruling 2).

**Tech Stack:** .NET 10, C#, xUnit v3 on Microsoft.Testing.Platform; qpdf and poppler.

**Spec:** [P2 Tables](../specs/2026-12-02-p2-tables-design.md), decisions TB-07, TB-08 and the new TB-12; L-04 and L-05 of the [P1 layout spec](../../0.1.0/specs/2026-11-23-p1-layout-design.md). Work item [#78](https://github.com/Maviray/pdf/issues/78). Branch `feature/78-relax-one-at-a-time`, cut from `develop` at `32cf22b`, the merge of #76.

## Global Constraints

- No runtime dependencies, no native code, trimming- and AOT-safe, `net10.0` only, one type per file, tests first, only the fluent API public, XML docs on every public member, clean-room.
- The element protocol is L-03's, unchanged: `Measure` has no side effects. What is relaxed stays a property of the page (P2.8 plan, ruling 1).
- The public API doesn't change: `PublicApi.txt` stays as it is.
- A document without a `KeepTogether` or `RequireSpace` is written byte for byte as before (TB-09). So is one whose content never fails to fit, such as both invoices. The log records the gate files' SHA-256 values from CI.
- Each task ends with one commit, subject `#78 <summary>`. The records are the last commit.

## Rulings made while planning

1. **`PageContext` relaxes elements, not the page.**
   - `bool Relaxes(Element element)`: whether keep-together is relaxed for that element on this page.
   - `PageContext Relaxed()`: every element relaxed, as TB-08 had it.
   - `PageContext Relaxed(Element element)`: the same page, with that element relaxed too.
   - The set compares elements by reference. `KeepTogetherRelaxed` goes.
2. **The loop relaxes the source of the `None` (L-05).** For a `KeepTogether` or `RequireSpace` that can't fit, that is the element itself (P2.8 plan, ruling 6). A Column passes up its first item's `None`, a Row any item's, and a `KeepTogether` its child's, so the source reaches the loop unchanged.
   - A table names its header or a row as the source when they are why (P2.7 plan, rulings 2 and 3). Then nothing it names can be relaxed, and the loop relaxes every element, as today.
   - *Amended after the review:* where what can't fit is a `KeepTogether` or `RequireSpace` not yet relaxed, `Table.NoRoom` passes the row's own `None` up, so the group is relaxed below the header. The fallback stays, as a safety net, pinned by a test element that names itself as the source.
   - Each round relaxes an element not yet relaxed, so the loop ends. A page is measured at most once for each `KeepTogether` and `RequireSpace` on its way to the first thing it can place, and once more.
3. **`Element.KeepsTogether`,** a virtual property, false but on `KeepTogether` and `RequireSpace`, tells the loop which sources it may relax. The layout namespace doesn't refer to element types, and relaxing any source would measure the page once more for nothing where a table's header is why.
4. **The diagnostics don't change.** Only relaxed elements raise them, so a group that moves to the next page whole raises nothing.
5. **Relaxing the outermost first,** the other approach the P2.8 review named, is rejected: it still relaxes neighbours at the same depth, such as the items of a Row, and it needs the depth of every element.

## Review Focus

1. **A group inside one that is too tall for a page** moves to the next page whole, and raises nothing (Task 1).
2. **A group beside one that is too tall,** in another item of a Row, keeps together (Task 1).
3. **A table's header named as the source:** every element is relaxed, and the row splits below the header as today (Task 1).
4. **Nested ones that both can't fit** both split, and both are reported (Task 1).
5. **Content that can't fit even relaxed** fails with L-04's error, naming the innermost element, as today (Task 1, the existing test).

---

### Task 1: Relax one element at a time

**Files:**
- Modify: `src/Maviray.Pdf/Layout/PageContext.cs`, `Element.cs`, `LayoutEngine.cs`; `src/Maviray.Pdf/Elements/KeepTogether.cs`, `RequireSpace.cs`
- Test: `tests/Maviray.Pdf.Tests/Layout/PageContextTests.cs`, `KeepTogetherPagingTests.cs`; `tests/Maviray.Pdf.Tests/Elements/KeepTogetherTests.cs`, `RequireSpaceTests.cs`

**Interfaces, produced:** `PageContext.Relaxes(Element)`, `PageContext.Relaxed()`, `PageContext.Relaxed(Element)` and `Element.KeepsTogether` (ruling 1 and 3).

- [ ] **Step 1: the failing tests.** Pages are 495 × 742 pt inside the margins, so 74 lines of 10 pt fit.
  - **`PageContextTests`:**
    - `RelaxedForOneElementRelaxesOnlyIt`: `page.Relaxed(a)` relaxes `a`, not `b`; `page` relaxes neither.
    - `RelaxingAddsUp`: `page.Relaxed(a).Relaxed(b)` relaxes both.
    - `RelaxedRelaxesEveryElement`: `page.Relaxed()` relaxes `a` and `b`.
    - `RelaxedKeepsEverythingElse`: as today, for both overloads.
  - **`KeepTogetherTests` and `RequireSpaceTests`,** `RelaxedForAnotherElementItStillKeepsTogether`: on `Strict.Relaxed(other)`, `KeepTogether(Lines(100))` is `None`, and `RequireSpace(900, Lines(100))` too. `RelaxedItIsItsChild` passes for `Strict.Relaxed(element)` as well as `Strict.Relaxed()`.
  - **`KeepTogetherPagingTests`:**
    - `AGroupInsideOneThatSplitsMovesOnWhole`: `KeepTogether(Column[Lines(70), KeepTogether(Lines(10))])` gives pages of 70 and 10. One diagnostic, `Page 1 > Content > KeepTogether`. Today: 74 and 6, and two.
    - `AHeadingInsideOneThatSplitsMovesOn`: `KeepTogether(Column[Lines(70), RequireSpace(60, Lines(10))])` gives 70 and 10, and one diagnostic, the outer one's.
    - `AGroupBesideOneThatSplitsStaysWhole`: a Row of two flexible items, `KeepTogether(Lines(100))` and `Column[Lines(70), KeepTogether(Lines(10))]`, gives pages of 74 + 70 and 26 + 10 calls, and one diagnostic, `Page 1 > Content > Row > Flex 1 > KeepTogether`.
    - `WhenATablesHeaderIsWhyEveryElementIsRelaxed`: a table with a 40 pt header and one row, `KeepTogether(Lines(72))`. Its 720 pt fit a page but not below the header, so the table names the header. Pages of 1 + 70 and 1 + 2, and one diagnostic, `Page 1 > Content > Table > Row 1 > Cell 1 > KeepTogether`. This passes today; it pins the fallback.
    - Rename `NestedOnesRelaxAtOnce` to `NestedOnesThatCantFitBothSplit`, with its assertions unchanged.
- [ ] **Step 2: run them.** Expected: the page tests and the element tests fail to compile for the missing members. Once stubbed, the three new paging tests fail with today's 74 and 6.
- [ ] **Step 3: implement** rulings 1 to 3. The loop in `LayoutEngine.RunPage`:
  ```csharp
  while (content.Fit == Fit.None && content.Source.KeepsTogether && !contentPage.Relaxes(content.Source))
  {
      contentPage = contentPage.Relaxed(content.Source);
      content = set.Content.Measure(space, contentPage);
  }

  if (content.Fit == Fit.None)
  {
      contentPage = page.Relaxed();
      content = set.Content.Measure(space, contentPage);
  }
  ```
  The doc comments of `PageContext`, `KeepTogether`, `RequireSpace` and the loop cite TB-12.
- [ ] **Step 4: run the keep-together, table and page tests, then the whole suite.** Expected: all pass.
- [ ] **Step 5: mutants,** each run against the paging tests and restored, then touched (memory: a restored file keeps its old mtime). Each must fail a test:
  1. The loop relaxes every element at once, as today.
  2. The loop has no fallback.
  3. `KeepTogether` asks whether its child is relaxed, `page.Relaxes(_child)`, rather than itself.
  4. `RequireSpace` likewise.
  5. `Relaxed(element)` relaxes every element.
- [ ] **Step 6: commit** `#78 relax keep-together one element at a time`.

### Task 2: The records

**Files:** the spec, this plan, the log `execution-logs/2026-12-02-issue-78-relax-one-at-a-time.md`, and the release index.

- [ ] **The spec:**
  - **TB-12, "Relaxing one at a time",** after TB-11: what the loop does (ruling 2), that only relaxed elements report (ruling 4), and the approaches: by source (chosen), outermost first (ruling 5), and every one at once (TB-08, which splits groups that would fit).
  - **TB-08** keeps its text, and gets one line: `*Amended 2026-12-02, by TB-12:* a page relaxes one element at a time, the one that can't fit first, and every one only when that can't place the content.`
  - **"Decisions carry ids TB-01 to TB-12"**, and a work-items row for P2.10.
- [ ] **The index:** a row for #78, in review.
- [ ] **The log:** the red and green runs, the mutants, the review, and the CI run with the gate files' SHA-256 values.
- [ ] **Commit** `#78 add the P2.10 plan, the spec's TB-12 and the execution log`, push, and open the PR into `develop`. If #77 is merged by then, merge `develop` into the branch first: both change the release index.
