# P2.16 Tallies: execution log

Issue [#96](https://github.com/Maviray/pdf/issues/96). Plan: [2026-12-04-issue-96-tallies.md](../plans/2026-12-04-issue-96-tallies.md).

The maintainer approved the plan on 2026-12-04. The branch `feature/96-tallies` is cut from `develop` at `8b61c0d`, the merge of P2.15. The plan was built in one session, with one fresh reviewer for the whole branch at the end.

## 2026-12-04

- **Task 1, tallies in the passes** (`23ecef1`):
  - **Red:** a build failure. With the types in place but no tallies passed, the three engine tests failed. Then 43 of 43 passed, with the plan's predicted numbers:
    - 7, 7 and 2 on three pages, with running sums of 0, 7 and 14;
    - a tally swinging between 7 and 6, named with its page;
    - an overflow before page 3.
  - **Mutants:** 4 of 4 failed a test:
    - no tallies given;
    - the running sum skipping a page;
    - tallies left out of the pass's `Matches`;
    - tallies left out of `PageInfo.Matches`.
  - **Rulings:**
    - The running sums are computed as the pass reaches each page, so an overflow is named only for a page the pass reaches.
    - The plan's mutant "this pass's tallies given" can't be written, because a page's own amounts aren't known before it is drawn. "No tallies given" ran in its place.
- **Task 2, the `Tally` element** (`2207756` and `4d4b190`):
  - **Red:** a build failure, then 5 of 14 tests failed against a stub that recorded on every draw and kept its name in paths.
    - The path test passed the stub at first, because `Content > Tally > Tall` starts with `Content > Tall`. Its block was renamed, and the path mutant fails it now.
  - **Mutants:** 4 of 4 failed a test:
    - recorded in `Measure`;
    - recorded on every part;
    - the path keeping `Tally`;
    - the node setting the flag.
  - **The suite didn't pass at `2207756`:**
    - The tally document tests were a partial class for a generated regex, which the repository's source rule forbids.
    - The command that ran the suite also committed, without stopping on the failure.
    - `4d4b190` replaced the generated regex with a static one.
  - **Rulings:**
    - **The document tests print `key=value` without spaces,** because `pdftotext` dropped the narrow spaces around `=`.
    - **A condition inside a tally hid only the content.** The review overturned this one.
- **Whole-branch review** by a fresh reviewer: ready with fixes, with no critical finding, two important and seven minor.
  - **It confirmed:**
    - the suite;
    - the gate and sampler hashes;
    - the API's growth;
    - probes, which this branch's tests don't hold:
      - a `Row` item that finishes while its neighbour splits;
      - a table-row cell that finishes while its neighbour splits;
      - a nested `Tally(Tally(...))` over 7 pages;
      - a tally in a table's header row;
      - unread tallies changing no byte.
- **Fixed** (`fbf6b76`):
  - **A tally of 0 that was there in one pass and gone in the next** counted as a change. At the cap, the error's search found no key that differed and threw `InvalidOperationException`. Sums now compare with a missing key as 0, as `PageInfo.Tally` reads them.
    - **Red, then green:** `AZeroTallyThatComesAndGoesSettles`.
  - **A condition right inside a tally counted the hidden amount,** against CO-06. `.Tally(...).ShowWhen(...)` builds exactly that. A tally whose child is a `ShowWhen` that hides it now records nothing. A condition deeper inside, under another container, hides only the content, and the docs say so.
    - **Red, then green:** `AConditionDirectlyInsideItHidesItsAmount` and `AConditionDirectlyInsideTheTallyHidesItsAmountToo`.
- **Rulings on what the reviewer set aside:**
  - **Tallies are compared when settling even if nothing reads them,** as CO-04 requires. Reads aren't tracked.
  - **An overflow that nothing reads still throws,** as CO-06 says. It needs sums beyond 7.9e28.
  - **`Tally > Padding > ShowWhen(false)` counts its amount,** because the tally's child, the padding, is drawn.
  - **`Tally.Draw` measures its child again before drawing,** as `Row` and `TableRow` do. Cost is left to the P3 benchmarks.
  - **`TallyBefore` is 0 on a page the pass before didn't reach,** as CO-04 has it.
  - **The design document's catalog already names `Tally`** (draft v0.10). Tallies inside layers are P2.17's.
- **Deferred minors:**
  - **Missing tests** for a `Row` item or a table-row cell that finishes while its neighbour splits, a nested tally, and a table header row, all of which the reviewer's probes cover.
  - **Two loose assertions:** `Contains("f=1")` and `Contains("net=1")` would also match larger numbers.
  - **No test changes only the sums before a page** in `PageTallies.Matches`.
  - **Sums compare by value, so 1.5 equals 1.50.** A component that prints the raw decimal could print another scale in the render pass than in the settled pass.
  - **`2207756` is a red commit,** and Task 2 spans two commits.
  - **`RunPass` copies a dictionary that the recorder no longer needs.**
  - **`Element.Path`'s doc** doesn't mention elements that add no name.
- **The suite** on `fbf6b76`, in Release with every validator required: 2,392 of 2,392.
- **The gate files** keep the SHA-256 values of the [0.4.0 index](../../0.4.0/README.md):
  - hello-world `78781de5…`;
  - fonts `90b7fac5…`;
  - text `58c1f7f4…`;
  - invoice `d2af5e50…`;
  - e-invoice `364a879d…`.
- **Pull request [#100](https://github.com/Maviray/pdf/pull/100)** into `develop`.
  - **Build run [47297758750](https://github.com/Maviray/pdf/actions/runs/47297758750)** on `0156444` passed 2,392 of 2,392 tests in Release, and the text tests without ICU 306 of 306.
  - **Its five gate files** have the 0.4.0 index's SHA-256 values, the same on Linux as on Windows.
