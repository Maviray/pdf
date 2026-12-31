# P5.2 The list element: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `List` sets items one below the other, each with a bullet, a number or a letter, in any document. A list inside an item is a nested list.

**Architecture:**
- **A list is a column.** `ListElement` derives from `Column`, so spacing, page breaks and hidden items follow one piece of code. It only adds a name and the markers.
- **`ListItem`** holds an item's content, moved in by the indent, and draws the marker with the first part of it that takes height.
- **`ListMarkers`,** which a list's items share, knows what each marker says, where it stands, and how many were drawn.
- **Nothing else changes.** No existing document has a list, and `Column` does what it did.

**Tech Stack:** .NET 10, C#; xUnit v3 on Microsoft.Testing.Platform; qpdf and poppler, through the existing validators.

**Spec:** [P5 accessible PDF](../specs/2026-12-30-p5-accessible-pdf-design.md): LS-01, and P5.2's row under Work items. LS-02, a list's tags, is P5.5's.

Work item [#268](https://github.com/Maviray/pdf/issues/268). Branch `feature/268-list-element`, cut from `develop` at `e624e73`, the merge of [#277](https://github.com/Maviray/pdf/pull/277). Worktree `scratchpad/w268`.

## Global Constraints

- **Every gate file keeps its hash,** with and without object streams. The hashes are in `scratchpad/p0150/expected.txt` (20 files) and `expected-os.txt` (22). No render changes.
- **The allocation guard keeps its ceilings.**
- **The element protocol doesn't change** (L-03).
- **The public API grows by `List` and `ListBuilder` only,** with XML docs on every member.
- **The process rules hold:**
  - one type per file, no partial types; a small private type may stay nested;
  - tests first, and each check proved by a mutant that turns it red;
  - `TreatWarningsAsErrors`;
  - test sources stay ASCII, and new files have CRLF line endings.
- **Each task ends with one commit,** `#268 <summary>`. The records are the last commit.
- **Tests run** through the scratchpad's `t35.sh`, by the scripts of `scratchpad/p268` (`cl.sh`, `muts.sh`, `suite.sh`, `gate16.sh`, `os18.sh`). `suite.sh` runs the full suite in four parts side by side, and checks that no test is left out. Mutants run in copies of the worktree.
- **The baseline** on `e624e73`, in Release, is 7,028 tests on Windows, 7,026 passed and 2 skipped, 7,054 on Linux, and 558 without ICU.
- **Review minors** go to the maintainer as deferred, with a question. Only critical and important findings enter the fix pass.

## Rulings made while planning

A throwaway draft of the whole change was built on `e624e73` and run in full. The figures below are its own. LS-01 settles what a list looks like. These rulings fill in what it leaves open, and 1 to 3 are the ones a caller can notice.

1. **An indent that the widest marker doesn't fit in counts as unset.** A list with `Indent(20)` that grows to 100 numbers would otherwise print them over its items, or fail when it is saved. So its items move to the right by a few points, to where they would stand without the setting.
   - An indent that leaves the widest marker less than the usual gap is kept, and the gap shrinks.
   - *The other way:* refuse it with a `LayoutException`. A document would then fail by how much data it has.
2. **The indent leaves room for every number that the list could reach,** also where hidden items leave the last ones unused. Whether an item is hidden can depend on the page, and the items must stand at one edge on all pages. A list of ten items with one hidden goes from 1 to 9, and is indented as for 10.
3. **What is refused, and when:**
   - at the call: a marker that is null, empty or white space; a format that isn't defined; a start below 1; a length that is negative or not finite; a style function that returns null;
   - when the document is laid out, with a `LayoutException` that names the item: a number past 3,999 in Roman numerals or letters, or past 2,147,483,647, as for page numbers (PN-01); and a space narrower than the indent.
   - *Changed 2026-12-31, after the review:* the item doesn't fit in such a space, and the page reports that, with the item's own reason. A list that is centred or in an `Auto` item is drawn at the size it measured. Where only an item without a size fits at a page's foot, that is narrower than the indent, and the next item has to move on, not fail. For the same reason an item without height keeps a width that it has.
4. **The gap is half the markers' own font size,** which `MarkerStyle` can change. Numbers end that far before the items. Where the indent is set, that is also where they end, and bullets stay at the list's left edge.
5. **The marker is drawn with the first part of an item that takes height.** An item that begins with a page break has its marker on the next page, beside its content. The number is taken at that moment too, so only drawn items count.
6. **Where a marker doesn't fit at a page's foot, its item moves on whole,** although smaller content might have fitted.
7. **All markers count with the height of the tallest,** which differs from the others only where a fallback font writes some of them.
8. **Paths:** `List > Item 2 > Text` for the content, and `List > Item 2 > Marker > Text` for the marker, which a missing character's diagnostic names. The names of `Column` don't change.
9. **`Column` is no longer sealed.** It gains a protected constructor for a column under another name, whose items name themselves, and `internal static string ItemName(int index)`. *The other way:* a loop of the list's own. It would repeat `Column`'s rules on spacing, splits and finished items, and drift from them.
10. **`PageLabel` writes the numbers,** as it does for pages. The words "Roman numerals" and "letters" of the error for a page's number move from `LayoutEngine` into `PageLabel.Written(NumberFormat)`, so both errors use them. No message changes.
11. **The new tests,** 60 cases, 15 of them after the review:
    - `ListTests`, 33 cases, on a recording canvas: where bullets and numbers stand, in all five formats; set indents; the markers' style; spacing; items without height; lists with nothing to show; splits between and inside items; a marker that doesn't fit; a page break inside an item; nesting; reset; the element contract, also where a list starts with items without height; and every error;
    - `ListDocumentTests`, 18 cases, read back by poppler: reading order; the marker on its item's first baseline; a list in a page header, over several layout passes; a list in `Columns` and in an `Auto` item; centred, right, `Auto` and nested lists at a page's foot, and with an item that shows nothing; the diagnostic of a marker that the font lacks, and the error of a font that isn't registered;
    - `ListBuilderTests`, 7 cases: the order of the calls, units, and what each refuses;
    - `LayoutSamplesTests.AListIsNumberedAndNested`, 1 case, for the skill's sample;
    - `AutoHeightDifferentialTests`, 1 more case, a centred list.
12. **The mutants,** 32, each in a copy of the worktree, the last eight after the review. The table names tests that turn red; there can be more.

    | Mutant | Red |
    | --- | --- |
    | numbers at the left edge | `NumbersEndAtOneEdge`, 5 cases, `ASetIndentHoldsWhereTheWidestNumberFits`, 5 |
    | bullets at the right edge | `BulletsStandAtTheLeftEdge`, `ABulletStaysAtTheEdgeOfAWideIndent` |
    | the indent from the first number only | `TheIndentLeavesRoomForEveryNumber`, `NumbersEndAtOneEdge` |
    | a set indent that is always kept; an edge that may pass the list's own | `ASetIndentHoldsWhereTheWidestNumberFits`, 2 cases each |
    | the gap from the inherited size | `TheMarkersStyleSizesTheGapAndTheItems` |
    | the markers' style without the inherited one | `AMarkerSharesItsItemsFirstBaseline` |
    | the height of all numbers together | `ItSplitsBetweenItsItems` |
    | items without height count | `AnItemWithoutHeightGivesItsNumberToTheNext`, `AListWithNothingToShowTakesNoSpace` |
    | a marker before the content has height | `AMarkerWaitsForContentAfterAPageBreak` |
    | a marker on every page of its item | `ASplitItemHasItsMarkerWhereItStarts` |
    | an item lower than its marker; a marker that doesn't fit is ignored | `AnItemMovesOnWhereItsMarkerDoesntFit` |
    | the count, the mark, the marker or the content isn't reset, 4 mutants | `ItCountsFromItsStartOnEveryPageAndPass`, `ItFlowsThroughColumns` |
    | a marker is kept when its number changes | `ItCountsFromItsStartOnEveryPageAndPass` |
    | a page count inside isn't reported | `ItShowsAPageCountThatAnItemShows` |
    | a narrow space isn't refused, or is reported by the text inside, 2 mutants | `ASpaceNarrowerThanTheIndentIsRefused` |
    | the last number isn't checked, or a list that starts past it fails otherwise, 2 mutants | `ANumberPastTheLastIsRefused` |
    | `Numbered` leaves the bullet | `ALaterCallReplacesAnEarlierOne`, and 25 more |
    | an item without height has no width | `ItIsAsWideAsAnItemThatShowsNothing`, 3 cases, `ItKeepsTheContractWhereItStartsWithoutHeight` |
    | an item without a size is as wide as the indent | `AnAutoItemIsAsWideAsItsList`, `AListWithNothingToShowTakesNoSpace` |
    | a narrow space throws at once | `ItMovesOnWhereOnlyAnEmptyItemFits`, 6 cases, and 2 more |
    | content is asked at an infinite width | `ItMovesOnWithColumnsInIt` |
    | a width without height passes in a narrow space; the reason is lost, 2 mutants | `ASpaceNarrowerThanTheIndentIsRefused` |
    | the sizes needed are lost | `AHeadersListNarrowerThanItsIndentSaysWhatItNeeds` |
    | the element that measures the markers has no place | `AMarkersFontThatIsNotRegisteredIsNamedByItsPath` |

13. **The cost,** measured here, the best of four runs:

    | 3,900 items of one short text | Time | Allocated |
    | --- | --- | --- |
    | a column of texts | 119 ms | 32 MB |
    | a column of rows, each with a number and a text | 157 ms | 66 MB |
    | a list with bullets | 85 ms | 55 MB |
    | a numbered list | 93 ms | 67 MB |

    A list of 200 items takes 2 ms at any depth of nesting up to 16.
14. **The skill changes in the same pull request,** as CONTRIBUTING asks: a section "Lists" in `references/layout.md`, marked "(from 0.15.0)", with the sample; a row for 0.15.0 in `references/installing.md`; the word in `SKILL.md`'s table, which grows to 11,876 of 12,288 bytes; and `references/api.md`, written by its tool.
15. **No sampler changes.** P5.6's accessible sampler shows lists, so the viewer check covers them there. Until P5.5, `Accessible()` refuses a list (P5.3's row).
16. **The spec's LS-01** gains rulings 1 and 3's limits, as a dated note, since callers read about them there.
17. **The records:** #277's CI run, and the WebP fuzz job's second run, go into the 0.14.1 index, from `scratchpad/p277-ci-record.md`. The 0.15.0 index gains a row for #268, "P5.2 The list element", which says "In review", with links to this plan and its log.

## Review Focus

1. **A list whose items hide by the page,** such as one in a page header: its numbers must start again on each page, and in each layout pass (Task 1: `ItCountsFromItsStartOnEveryPageAndPass`).
2. **An item longer than a page,** whose text goes on over two breaks: one marker, and the same edge on every page (Task 1: `ASplitItemHasItsMarkerWhereItStarts`).
3. **A list that grows past what its indent allows** must stay readable, and not fail (Task 1: `ASetIndentHoldsWhereTheWidestNumberFits`).
4. **A list in a narrow place,** such as a table's cell or an `Auto` item with nothing to show, must not fail for want of an indent that it doesn't need (Task 1: `AnAutoItemIsAsWideAsItsList` and `AListWithNothingToShowTakesNoSpace`).
5. **A bullet that the document's font lacks** must be reported once, with the item that shows it (Task 1: `AMarkerItsFontLacksIsReported`).

---

### Task 1: The list

**Files:**
- Create: `src/Maviray.Pdf/Elements/ListElement.cs`, `ListItem.cs` and `ListMarkers.cs`; `src/Maviray.Pdf/Fluent/ListBuilder.cs`; `src/Maviray.Pdf/Fluent/Nodes/ListNode.cs`.
- Modify: `src/Maviray.Pdf/Elements/Column.cs`, `src/Maviray.Pdf/Fluent/ContainerExtensions.cs`, `src/Maviray.Pdf/Fluent/NumberFormat.cs` (its summary names lists too), `src/Maviray.Pdf/Layout/PageLabel.cs`, `src/Maviray.Pdf/Layout/LayoutEngine.cs`, `src/Maviray.Pdf/PublicApi.txt`, and `plugins/maviray-pdf/skills/maviray-pdf/references/api.md`.
- Test: `tests/Maviray.Pdf.Tests/Elements/ListTests.cs`, `Fluent/ListDocumentTests.cs` and `Fluent/ListBuilderTests.cs`.

**Interfaces:**
- Consumes: `Column`, `Slot`, `TextElement.LayoutAt(Size, PageContext)`, `PageLabel`, `LayoutErrors.Error`, `LayoutTolerance.Fits`.
- Produces:
  - `public static void List(this IContainer container, Action<ListBuilder> compose)`;
  - `ListBuilder`: `IContainer Item()`, `Bullet(string marker)`, `Numbered(NumberFormat format = NumberFormat.Decimal, int start = 1)`, `Spacing(double)`, `Spacing(double, Unit)`, `Indent(double)`, `Indent(double, Unit)`, `MarkerStyle(Func<TextStyle, TextStyle> style)`, of which all but `Item` return the builder;
  - internal, for P5.5's tags: `ListElement(IEnumerable<ListItem> items, double spacing, ListMarkers markers)`, `ListItem(string name, Element content, ListMarkers markers)`.

- [ ] **Step 1: the call and its checks,** with `ListNode` still building a plain `Column` of the items. Write the API listings by the command in CONTRIBUTING's section on the skill. Expected: it builds without a warning, and `PublicApiTests` and `ApiPageTests` pass.
- [ ] **Step 2: the failing tests,** the 44 of ruling 11's first three classes. Expected: 37 fail. Seven pass from the start, since a column does what they ask or the call already checks it: `AListWithNothingToShowTakesNoSpace`, `ItShowsAPageCountThatAnItemShows`, `KeepsTheContract`, `AnEmptyListKeepsTheContract`, `ItNeedsItsCompose`, `AListIsItsContainersOnlyContent` and `BadSettingsAreRefusedAtTheCall`. The mutants prove the ones that can break.
- [ ] **Step 3: the element,** by rulings 1 to 10. Expected: the 44 pass, and so do `ColumnTests`, `OnlyChildTests`, `PageLabelTests` and `PageNumbersDocumentTests`.
- [ ] **Step 4: the mutants** of ruling 12. Expected: as its table has them, none left over.
- [ ] **Step 5: look at it.** Draw a page of lists, numbered, nested, with a set indent, with a tall marker and over a page break, and look at it in poppler's and PDFium's renders. Expected: as LS-01 says.
- [ ] **Step 6: the suite and the gates,** by `suite.sh`. Expected: 7,072 tests, 7,070 passed and 2 skipped, 20 of 20 and 22 of 22. The allocation guard passes.
- [ ] **Step 7:** commit `#268 add the list element`.

### Task 2: The skill and the spec

**Files:**
- Modify: `plugins/maviray-pdf/skills/maviray-pdf/SKILL.md`, `references/layout.md` and `references/installing.md` there, `docs/releases/0.15.0/specs/2026-12-30-p5-accessible-pdf-design.md`.
- Test: `tests/Maviray.Pdf.Tests/Skill/LayoutSamplesTests.cs`.

**Interfaces:**
- Consumes: Task 1's calls.
- Produces: the sample `lists`, in the test and on the page.

- [ ] **Step 1: the failing test,** `AListIsNumberedAndNested`, with the sample between its marks. It saves the list, and compares the page's text: `1. Check the order number. 2. Compare the two addresses: * where the invoice goes * where the parcel goes 3. Sign, and send it back.`, with a bullet for each star. Expected: it passes, since Task 1 is done, and `SkillSamplesTests.EverySampleIsShown` fails, since no page shows the sample.
- [ ] **Step 2: the pages,** by ruling 14. Each statement of the new section is one that Task 1's tests check. Expected: the 13 classes of `Maviray.Pdf.Tests.Skill` pass.
- [ ] **Step 3: LS-01's note,** by ruling 16.
- [ ] **Step 4:** commit `#268 describe lists in the skill`.

### The final review

One fresh reviewer, on the most capable model, reads the whole branch, with this plan, the spec and the rulings. Critical and important findings enter one fix pass. Each fix is tested first, with the suite after. Minors go to the maintainer, with a question.

### Task 3: The records

**Files:**
- Create: `docs/releases/0.15.0/execution-logs/<date>-issue-268-list-element.md`, dated the day the work is done.
- Modify: `docs/releases/0.15.0/README.md` and `docs/releases/0.14.1/README.md`.

- [ ] **Step 1: the log:** each task's red and green runs, the mutants, the cost, the gate files, the review, every ruling, and the deferred minors.
- [ ] **Step 2: the indexes,** by ruling 17.
- [ ] **Step 3: the full suite once more,** and the gates. Expected: 7,088 tests, 7,086 passed and 2 skipped, 20 of 20 and 22 of 22. Then commit `#268 record the list element`, with this plan.
- [ ] **Step 4: ask the maintainer,** then push the branch and open the pull request into `develop`. Expected: Build passes with 7,114 tests and 558 without ICU. Fuzz doesn't run, since no parser changes. The CI record follows the pull request's run.
