# #151 P3.11 Hyphenation: execution log

Issue [#151](https://github.com/Maviray/pdf/issues/151). Plan: [2026-12-08-issue-151-hyphenation.md](../plans/2026-12-08-issue-151-hyphenation.md).

- **Approval:** the maintainer approved the plan on 2026-12-08 ("approved. lets go").
- **The branch:** `feature/151-hyphenation`, cut from `develop` at `d1057e3`, the merge of the 0.9.0 spec.
- **How it was built:** in one session, with one fresh reviewer for the whole branch at the end. Review minors go to the maintainer, with a question.
- **The baseline** on `d1057e3`, in Release: 2,991 of 2,991.

## 2026-12-08

- **Before Task 1, a ruling:** `LiangPatterns` carries the language of its patterns, and the paragraph lowercases each word by it. Task 2's `SpanStyle` carries only the patterns, and the patterns' language is what decides Turkish casing.
- **Task 1, the pattern reader and Liang's points** (`cfb5b0f`):
  - **Red:** the build failed on the namespace `Maviray.Pdf.Text.Hyphenation` and on `HyphenationPatterns`.
  - **A test's fix:** `HyphenationPatterns`' doc named `HyphenationRegistry`, which Task 2 adds, so it said it in `<c>` until Task 2 made it a reference again.
  - **Green:** 36 of 36. With globalization invariant, the text tests passed 419 of 425 in Debug, and the six allocation tests that run only in Release were skipped.
  - **The public API listing** gained `HyphenationPatterns`.
- **Task 2, the registry, a span's language and `Hyphenate`** (`0410eb8`):
  - **Red:** the build failed on `HyphenationRegistry`.
  - **Two tests' fixes:**
    - `TextStyleTests` built a `ResolvedTextStyle` with the old arguments, and gained the two new ones.
    - `Document.Create` runs its compose callback when the document is written, so the test of a null registry writes the document.
  - **Green:** 39 of 39, with `TextStyleTests`.
  - **The suite:** 3,037 of 3,037 in Release. The gate files keep their hashes.
- **Task 3, hyphenated lines** (`d0b7cd9`):
  - **Red:**
    - `HyphenationLayoutTests`: 8 of 10 failed, with one-line or cut layouts. `AnAuthorsSoftHyphenDecides` and `WhereNothingSplitsThePatternsChangeNothing` passed at once: they pin today's behaviour across the change.
    - `HyphenationDocumentTests`: 3 of 5 failed. `HyphenateFalseKeepsAStylesWordsWhole` and `NoMatchingPatternsWriteTheSameBytes` passed at once, for the same reason.
  - **Two tests' fixes:**
    - pdftotext's default mode joins a line that ends in a hyphen to the next, as `Poppler.ExtractText`'s doc says, so the document tests read its physical layout.
    - PDFium reads U+00AD at a line's end as U+FFFE, which Chromium names its soft-hyphen marker and leaves out when it copies. The copy check drops U+FFFE, as Chrome's viewer does.
  - **Rulings:**
    - **The layout tests use the synthetic test fonts,** not Noto Sans at 12 pt. A letter is 5 pt, a space 2.5 and the hyphen 3.2 at 10 pt, so each expected split can be checked by hand. The kerning test spaces letters by 1 pt at 16 pt, not 0.05 em: any spacing that isn't zero takes the same path. Noto Sans stays in the document tests.
    - **`WithoutPatternsNothingChanges` became `WhereNothingSplitsThePatternsChangeNothing`,** with the same glyphs with and without patterns at an infinite width. The document tests gained `HyphenateFalseKeepsAStylesWordsWhole`. In the layout, `Hyphenate(false)` is the same span style as no patterns, so the plan's comparison would compare a text with itself.
    - **A soft hyphen leaves its word to the author:** no point is kept in a run that the soft hyphen joins to other letters, across spans. The plan's ruling 8 said "between the break opportunities around the run", but a soft hyphen is itself one, so read literally each piece of the word would still take points.
    - **A letter is Unicode `L` or `M`,** by `Rune.GetUnicodeCategory`. The engine's character data has no general category, and .NET's needs no culture, so it answers the same with globalization invariant. A lone surrogate ends a run.
    - **A point where UAX #14 already allows a break stays an ordinary break,** with no hyphen. Only runs of ideographs have such breaks, and no patterns 0.9.0 plans cover them. **A run whose lowercasing changes its length** gets no points, since they would no longer fall between its own letters.
  - **Green:** 15 of 15.
  - **The mutants,** each restored and touched before the next:
    - "points before ligatures form": `NoPointInsideALigature` and `WhereNothingSplitsThePatternsChangeNothing` failed;
    - "no right minimum": `LiangPatternsTests.TheMinimumsDropPointsNearTheEnds` and `ThePatternsGiveLiangsPoints` for `hyph` failed;
    - "the hyphen copies out as U+2010": 7 tests failed, `TheHyphenIsTheSpansAndCopiesOutAsASoftHyphen` and the three PDF read-backs among them.
  - **The suite:** 3,052 of 3,052 in Release, with every validator and none skipped. With globalization invariant, the text tests passed 435 of 435 in Release. The ten gate files and the navigation sampler keep their hashes.
- **RG-01's comparison:** the Release suite ran on `d1057e3` too, 2,991 of 2,991, and each PDF both runs write was compared.
  - 348 of the 353 are the same. 234 are byte for byte, and 114 differ only in their dates, IDs and XMP UUIDs, which change with each run.
  - The other five come from theories that save every case under one file name, so the case that runs last wins: `EachProfileIsWritten`, `TheXmlIsByteForByteTheCallers`, `WebAddressesAreWrittenInAscii`, `SectionNamesFollowTheRules` and `VeraPdfRejectsAnIncompleteAttachment`.
  - The five new PDFs are `HyphenationDocumentTests`'.
- **The review:** one fresh reviewer, on Opus, read the whole branch, `d1057e3..d0b7cd9`.
  - **What it verified,** in worktrees of its own:
    - the Release suite, 3,052 of 3,052, and the text tests with globalization invariant, 435 of 435;
    - the five pattern files, read through `FromTex(Stream)`, give plan ruling 1's counts and minimums. They split `hy-phen-ation`, `as-so-ciate`, `ta-ble`, `uni-ver-sity`, `Sil-ben-tren-nung`, `Zah-lungs-be-din-gun-gen`, `Be-stel-lun-gen`, `пе-ре-нос` and `ki-tap-la-rı-mız`. A file reads in 2 to 18 ms, and German's table builds in 15 to 33 ms;
    - Review Focus 3, in both globalization modes: `Istanbul` lowercases to `ıstanbul` in Turkish and splits `Is-tan-bul`;
    - Review Focus 4, on Noto Sans, with kerning, ligatures and a letter spacing of 0.05 em, at widths from 20 to 200 pt in quarter points. In 1,736 hyphenated lines, the measured width less the hyphen's position is always 3.864 pt, U+2010's advance. Justified lines end at the edge, and centred lines' offsets are exact.
  - **Critical:** none.
  - **Important,** all three fixed, each by a test that failed first:
    - **Contents titles weren't hyphenated,** though plan ruling 9 said they would be. A heading wrapped at its points while its title in the contents didn't. The contents now passes the registry and the language to its entries (`0bd7e98`). `AContentsTitleHyphenatesAsItsHeadingDoes` failed first, with the title wrapped as `hyphenation`, `hyphenation`, `hyphenation . . . 2`.
    - **Lowercasing went through ICU.** `Rune.ToLowerInvariant` calls ICU unless globalization is invariant, which T-01 and the plan's own constraints rule out. Words are now lowercased by `LowercaseData`, 1,460 simple mappings generated from `UnicodeData.txt` 16.0.0 as the other Unicode tables are (`fa13737`). Three tests failed first:
      - `HyphenationCaseTests` with `İzmir` in English, which `Rune.ToLowerInvariant` left as it was;
      - a new source rule, `TextEngineCallsNoDotNetCasing`;
      - `CharacterModelTests.Lowercases`, on values read by a throwaway script.
    - **Every paragraph allocated a closure and a delegate,** with patterns or without. The point finder now takes the code point and ligature arrays (`51d5620`). The allocation guard, in bytes, base and head as the reviewer and the executor measured them:

      | Scenario | `d1057e3` | `d0b7cd9` | `51d5620` |
      | --- | --- | --- | --- |
      | invoice | 1,217,840 | 1,230,752 | 1,224,416 |
      | report | 142,067,056 | 142,156,472 | 142,119,376 |
      | table | 320,513,176 | 324,985,560 | 322,734,864 |
      | catalogue | 617,889,736 | 617,958,960 | 617,924,216 |

      The rest of the rise, 0.7 % at most, is the new fields the styles carry. Every scenario stays within its ceiling.
  - **Rulings in the fix pass:**
    - **The generated table replaces plan ruling 6's `Rune.ToLowerInvariant`** without a question to the maintainer. The reviewer offered an exception to T-01 instead, but that would change the approved spec, where the table keeps it. One change shows: U+0130 lowercases to `i` in every language, as `UnicodeData.txt` maps it. Invariant casing kept it.
    - **The closure's fix is verified by the guard,** not by a unit test. Its cost is the same for every paragraph, with patterns or without, so no comparison within one build isolates it.
  - **The executor's rulings:** it agreed with all of them. It agreed with the soft hyphen's with the caveat in the last minor below.
  - **Rulings on what the reviewer set aside:**
    - **Liang's speed over whole documents** is P3.12's to measure, as plan ruling 3 says.
    - **TeX features beyond the five files,** such as `\lccode` and `^^` notation, throw by plan ruling 2, with the line they stand on. P3.12 ships the five files unchanged.
    - **No casing beyond one code point at a time,** such as Greek final sigma or Dutch IJ. HY-01 lowercases per code point, and the four languages need nothing more.
    - **No break at a span boundary inside a word:** the spec makes a word a run of letters in one span, and Review Focus 2 pins it.
    - **Copying in Acrobat and Firefox** is RG-02's viewer check, in P3.16. **The line limit's ellipsis on a hyphenated line** is P3.14's.
  - **Minors, for the maintainer:**
    - **Exceptions aren't lowercased,** so a user's `\hyphenation{Ta-ble}` never matches `table`. The five files have no capitals in theirs.
    - **A string that starts with U+FEFF** fails `FromTex(string)` with "stands outside the file's blocks". The `Stream` overload drops the byte order mark.
    - **`hyphenmins` of 0 is accepted,** so an exception can put a point before a word or after its last letter. TeX treats a value below 1 as 1.
    - **The concurrency test may not overlap:** `Parallel.For(0, 2)` doesn't make two documents run at once. A `Barrier(2)` would.
    - **`MetadataBuilder.Language`'s doc** doesn't say the language now decides hyphenation for text without one of its own.
    - **The soft hyphen's check stops at a non-letter with no break around it,** so `hyphenation'abcd` and `hyphenation1cd`, with a soft hyphen before `cd`, still take points in `hyphenation`.
- **After the fixes:** 3,056 of 3,056 in Release, and the text tests with globalization invariant 438 of 438. The ten gate files and the navigation sampler keep their hashes.
- **Task 4, the records:** this log, the release index's rows for the spec and #151 to #156, the spec's status line, and #149's CI-record run in the 0.8.0 index.
- **CI** on pull request [#157](https://github.com/Maviray/pdf/pull/157):

  | Run | Commit | Result |
  | --- | --- | --- |
  | [48112260564](https://github.com/Maviray/pdf/actions/runs/48112260564) | `9379573` | Build passed: 3,082 of 3,082, 438 of 438 without ICU, and the allocation guard within its ceilings: invoice 1,224,384 bytes, report 141,981,048, table 322,443,424, catalogue 617,928,080 |
  | [48113343748](https://github.com/Maviray/pdf/actions/runs/48113343748) | `422d33a` | Build passed, on the CI record: 3,082 of 3,082, 438 of 438 without ICU, and the allocation guard within its ceilings: invoice 1,224,384 bytes, report 141,986,712, table 322,658,464, catalogue 617,936,336. Merged on 2026-12-09 as `f90ab82`, whose tree is `422d33a`'s |

## 2026-12-09, the minors

- **The request:** after merging #157, the maintainer asked for the review's six minors to be fixed in a follow-up pull request. The branch is `fix/151-review-minors`, cut from `develop` at `f90ab82`.
- **The fixes** (`c10b360`, `9c668d2`, `fa90663`, `10a4789`, `d146264`). Each new test failed on the old code, then passed:
  - **Exceptions are lowercased** by the patterns' language, as TeX lowercases them, so `\hyphenation{Ta-ble}` matches `table`. `AnExceptionIsLowercased` failed in both its halves: in English, `Ta-ble` gave `table` no points, and in Turkish, `I-rak` gave `ırak` none.
  - **A string that starts with U+FEFF** reads as a stream does: `FromTex(string)` skips the byte order mark. `AByteOrderMarkIsSkipped` failed with the error that the mark stands outside the file's blocks.
  - **A minimum below 1 counts as 1,** as in TeX, so no exception puts a point before a word's first letter or after its last. `AMinimumBelowOneIsOne` failed with minimums of 0 and 0.
  - **A soft hyphen leaves to the author the run between the break opportunities around it,** as the plan's ruling 8 says, not only the letters next to it. The opportunity after the soft hyphen is its own, so it doesn't bound the run. The check reads the breaks the paragraph found before adding points. `ASoftHyphenDecidesUpToTheBreaksAroundIt` failed for `hyphenation'ab` and `hyphenation1`, each followed by a soft hyphen and `cd`: both split `hyphenation`.
  - **The concurrency test starts both documents together.** Each runs on a thread of its own, and a `Barrier(2)` releases both at once, as `FontLayoutTests.ThreadsReadingTheLayoutTogetherShareIt` does. It passed at once: the fix is the test's, and no code changed under it.
  - **`MetadataBuilder.Language`'s doc** says the tag is also the language of text whose style sets none, so it decides that text's hyphenation.
- **The suite:** 3,061 of 3,061 in Release, and the text tests with globalization invariant 443 of 443. The ten gate files and the navigation sampler keep their hashes.
- **The records:** this section, #157's CI-record run in the table above, and the release index's row for #151.
- **CI** on pull request [#158](https://github.com/Maviray/pdf/pull/158):

  | Run | Commit | Result |
  | --- | --- | --- |
  | [48256962673](https://github.com/Maviray/pdf/actions/runs/48256962673) | `0d69570` | Build passed: 3,087 of 3,087, 443 of 443 without ICU, and the allocation guard within its ceilings: invoice 1,224,384 bytes, report 141,948,680, table 322,730,704, catalogue 617,918,728 |
  | [48258679057](https://github.com/Maviray/pdf/actions/runs/48258679057) | `7cb5bb7` | Build failed, on the CI record, in all four attempts, at the validator install, before any test ran: Ubuntu's snapshot archive answered 5xx, and 404 for files it holds ([#159](https://github.com/Maviray/pdf/issues/159)). [#160](https://github.com/Maviray/pdf/pull/160) made the install retry the archive, and `develop` was merged in after it, as `e620ee1`, for a fresh run |
  | [48421187068](https://github.com/Maviray/pdf/actions/runs/48421187068) | `e1e714c` | Build failed in both attempts, at the validator install, before any test ran: the snapshot archive stayed down for more than a day, longer than the retries last. [#162](https://github.com/Maviray/pdf/pull/162) took the packages from Ubuntu's archive instead ([#161](https://github.com/Maviray/pdf/issues/161)), and `develop` was merged in again after it, for a fresh run |
  | [48603359645](https://github.com/Maviray/pdf/actions/runs/48603359645) | `9ec02c6` | Build passed, its install taking 29 s from Ubuntu's archive: 3,087 of 3,087, 443 of 443 without ICU, and the allocation guard within its ceilings: invoice 1,224,384 bytes, report 141,976,440, table 322,472,720, catalogue 617,923,192 |
  | [48604697870](https://github.com/Maviray/pdf/actions/runs/48604697870) | `f31cced` | Build passed, on the CI record, its install taking 15 s from Ubuntu's archive: 3,087 of 3,087, 443 of 443 without ICU, and the allocation guard within its ceilings: invoice 1,224,384 bytes, report 142,098,616, table 322,758,584, catalogue 617,932,120 |
