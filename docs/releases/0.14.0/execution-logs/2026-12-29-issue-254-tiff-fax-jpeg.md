# #254 P4.14 TIFF, fax and JPEG: execution log

Issue [#254](https://github.com/Maviray/pdf/issues/254). Plan: [2026-12-29-issue-254-tiff-fax-jpeg.md](../plans/2026-12-29-issue-254-tiff-fax-jpeg.md).

- **Approval:** the maintainer approved the plan on 2026-12-29: all six tasks, with local commits, and a question before the branch is pushed.
- **The branch:** `feature/254-tiff-fax-jpeg`, cut from `develop` at `9820b9f`, the merge of [#261](https://github.com/Maviray/pdf/pull/261).
- **How it was built:** each task's tests ran first on stubs, and then on the code. One fresh reviewer read the whole branch at the end. Review minors go to the maintainer, with a question.
- **Its sources** are the text of ITU-T T.4, T.6 and T.81, of TIFF 6.0, and of Adobe's TIFF Technical Note 2. No other reader's source was read. Pillow, which has libtiff, tifffile and four PDF viewers are run as outside checks.
- **The baseline** on `9820b9f`, in Release on Windows: 6,523 tests, 6,521 passed and 2 skipped, `LinksToFilesAreRead` and `ANamedPipeDoesntHoldUpTheSearch`. The eighteen gate files keep 0.13.0's hashes, and the twenty files with object streams theirs.

## 2026-12-29

- **Task 1, `Image` reads fax pages** (`13c1b34`):
  - **Red:** 69 of 247 failed on stubs, all of them new cases.
  - **What was built:** `FaxCodes`, `FaxMode` and `TiffFaxData`, by rulings 1 to 3.
  - **Green:** 292 of 292 in the task's classes, with Pillow 13.0.0 and 12.1.1.
  - **The mutants:** 46. The ones that passed at first led to three new cases, `AnyNumberOfZerosFillsARow`, `ARunOfNothingIsNoChange` and a row without its line end whose rest is valid codes, and to one condition that did nothing and was taken out. All are caught.
  - **Rulings:**
    - **A run of 0 pixels inside a row is no change of colour** for the row below, as T.6 defines one. libtiff counts it as two. Such a page is coded again in any case (ruling 4). Cost if wrong: a page from an encoder that counts them shows wrong pixels.
    - **A pass code that reaches the end of a row is accepted,** as every viewer does, but the page isn't kept as it is, since T.6 has no such code. Cost if wrong: such a page is coded again without need.
    - **`TestTiffBuilder.Fax` takes a record,** not the plan's parameters, and `EachCodeIsTheStandards` became two tests. Cost if wrong: none.

- **Task 2, fax pages are written as fax** (`b52c4ea`):
  - **What was built:** `Group4Encoder`, `TiffSource` and `TiffFaxImage`, by rulings 4, 5 and 12, and the test images `texture-group4.tif` and `texture-group3.tif`.
  - **Green:** 238 of 238 in five classes, with both versions of Pillow, and the suite: 6,629 tests, 6,627 passed. The encoder gives libtiff's bytes.
  - **The mutants:** 24, of which 22 are caught. One led to `AGreyProfileGivesTheColours`, and one to a line that wasn't needed. The other two change nothing that can be seen.
  - **Real files:** 66 fax pages of other libraries' test files. 61 are read, and show libtiff's pixels in PDFium, poppler, MuPDF and pdf.js. `big_g4.tif`, 1 by 65,537 pixels, is written as its pixels, and the others as fax data. Five are refused: two that were damaged on purpose, `testfax4.tiff`, one without a photometric field, and `g3aoe.tif`.
  - **Rulings:**
    - **`g3aoe.tif` stays refused,** where the plan's Step 5 expected it to be read. Four of its rows lack their last code, which ruling 2 allows, but row 37 has only 1,326 of its 1,728 pixels, which is damage by the same ruling. Cost if wrong: a file that only libtiff can recover is refused, and the message names the row.
    - **`FaxChanges.cs` isn't in the plan's list.** It holds T.6's search in the row above, which the decoder and the encoder share. Cost if wrong: none.

- **Task 3, `Image` reads JPEG pages** (`289a2b3`):
  - **Red:** 92 of 356 failed on stubs, all of them new cases.
  - **What was built:** `TiffJpegTables`, `TiffJpegData`, `TiffLossyImage` and `LossyStreams`, by rulings 6, 7 and 10, and the test images `texture-jpeg.tif` and `texture-jpeg-cmyk.tif`. The core's reader learned to leave out what is only metadata, and its decoder to take the colours from the caller.
  - **Green:** 551 of 551 in twelve classes, and the suite: 6,725 tests, 6,723 passed.
  - **A lossy WebP's bytes don't change:** they are `develop`'s in 152 of 152 cases, four files in six sizes and three qualities, with exact pixels and without.
  - **The mutants:** 37, of which 36 are caught. The other one changes nothing that can be seen.
  - **Real files:** 31 JPEG pages have libtiff's samples, within 3 levels of 255 for YCbCr and 1 for the others, and at most 0.121 on average. Four lossless ones are refused by name, and eight files that are cut off are damage.
  - **Rulings:**
    - **`JpegDecoder.Decode` got a second overload, which throws,** so that a strip over the memory limit isn't called damaged. Cost if wrong: none.
    - **`EachFileMatchesPillow` allows what JD-03's own tests allow:** 1 level, 3 for YCbCr, and 5 where the chroma is interpolated, with a mean of 0.5. The plan said 1 for all. The two decoders round differently, as for JPEG files. Cost if wrong: a small error of colour goes unnoticed.
    - **`LossyStreams` spreads the colours under an alpha of 0** for a JPEG page, as #252 does for a WebP. Cost if wrong: none known.
    - **`JPEGTables` must begin with a start marker and finish with an end marker,** as Technical Note 2 has it. A restart interval, tables for arithmetic coding and metadata in it are left out. Cost if wrong: a file whose tables lack the end marker is refused.
    - **`pillow_check.py` no longer inverts a CMYK TIFF,** as Pillow inverts only a JPEG file's. Cost if wrong: none.
    - **A position in a message about a strip's JPEG** counts the page's tables before it. Cost if wrong: it is off by their length.

- **Task 4, JPEG pages go in unchanged** (`ee4e7af`):
  - **Red:** 40 of 63 failed on a stub: every page that should keep its data was still decoded.
  - **What was built:** `TiffWholeJpeg` and `TiffJpegImage`, by rulings 8, 9 and 11. `JpegImage.Scaled` was taken out of `Downsampled`.
  - **Green:** 497 of 497 in eleven classes, and the suite: 6,789 tests, 6,787 passed.
  - **The mutants:** 33, all caught. One passed at first, and `EveryConditionCounts` has a case for it now: a strip that is shorter than the first one's tables.
  - **Real files in the four viewers:** 22 pages keep their data, 10 of them in one part and 12 joined, and 10 are decoded. The colours are right in each. What differs from libtiff comes from the second compression, from chroma that a viewer interpolates across a joint of `quad-jpeg.tif`, from an alpha that Pillow drops, and from the viewers' own conversion of CMYK.
  - **Rulings:**
    - **`TiffJpegImage` puts its JPEG together at each call,** and isn't given one as the plan has it, so that the page's data isn't held twice. Cost if wrong: joining it again when it is written.
    - **The last strip may go on below the page only within its last row of MCUs.** Otherwise the page is decoded, as more MCUs than its size asks for could confuse a viewer. Cost if wrong: such a page is compressed twice.
    - **A restart interval in any strip means decoding,** even one of 0. Cost if wrong: as above.
    - **A page that is kept and lacks a table isn't found,** as for a JPEG file (IM-02). Cost if wrong: a viewer shows no picture where an exception could have been thrown.
    - **Only a page that has to be decoded by its fields is held to the limit from them:** one in planes, with a channel to drop, in several tiles, or with a side over 65,535. Any other is held to it when it turns out that it has to be decoded. Cost if wrong: none known.
    - **Two damage tests of Task 3 moved to pages that have to be decoded,** since the ones they had keep their data now. Cost if wrong: none.

- **Task 5, damage, time and the fuzz target** (`df9b1ac`):
  - **Red:** 4 of 183 failed: the three tests of the fuzz target and its seeds, and the one of the tables' length. The damage and timing tests check the earlier tasks from outside and passed at once, so mutants show that they can fail.
  - **What was built:** the target `tiff` checks a page whose JPEG goes in as it is like a JPEG file, and writes a decoded one with exact pixels too. The [fuzzing guide](../../../qa/guides/fuzzing.md) says so. Seven seeds are new.
  - **Time:** the largest page in JPEG tiles of 16 by 16 pixels, 349,281 of them, is read in 2 s with ordinary tables. With the 8,192 bytes of tables that ruling 7 allowed it took 11.1 s, and 1,048,576 tiles of one pixel took 29.9 s, since the tables are read again for each tile. They take 3.1 s and 6.3 s now.
  - **Damage:** six more files of 208 to 924 bytes, cut to every length, and with each byte set to 0x00, 0x7F, 0x80 and 0xFF.
  - **Random changes:** 4,538,684 changed seeds went through the target in a throwaway program, 3,283,275 of them accepted: no finding, and the slowest took 0.11 s.
  - **The real files:** 621, with copies among them. Nothing but the documented exceptions. The pages without fax or JPEG data have the samples that `develop` gives, byte for byte.
  - **The mutants:** 14, all caught. A code that goes on past the data's end is caught by `DataThatEndsEarlyIsDamage`, not by `DamagedTiffTests` as the plan has it.
  - **Rulings:**
    - **Of tables with the same number only the last is kept,** as T.81 has it, so that twelve are left at most, of 2,748 bytes. This replaces ruling 7's limit of 8,192 bytes, and its message. Where no table is replaced, the field's segments stay as they are. Cost if wrong: none known.
    - **A list with a table that isn't one,** too short, or with a number that T.81 doesn't have, is damage when the file is read, also for a page that keeps its data. Cost if wrong: a page that no viewer shows is refused.

- **The suite,** on `df9b1ac`: 6,825 tests in Release on Windows, 6,823 passed and the same 2 skipped, so 6,851 are expected on Linux. The eighteen gate files keep 0.13.0's hashes, and the twenty files with object streams theirs (RG-01). The solution builds with no warning.

- **The final review,** by a fresh reviewer for the whole branch, at `b684b4b`: nothing critical, one important finding and three minors. Its verdict was to merge once the important one is fixed.
  - **What it ran,** on its own copy: 6,240 fax pages from an encoder of its own, and 2,520 JPEG pages, all with the right samples; every twelfth fax page in the four viewers; a scan of 60 pages, whose PDF is 25 KB larger than its TIFF and has the same pixels; 6,048 documents on the base and on the branch, which differ only where the new pages are drawn (RG-01); the real files; veraPDF for both PDF/A levels; the suite; 1,350,941 random changes, with no finding; and sixteen mutants, of which one passed (the third minor).
  - **Important: two line ends in a row inside Group 3 data were taken for the end of the page,** as ruling 2 has it. With one line end too many, or one row lost, a page of 100 rows was accepted with 30 of them, and the rest was white. Nothing told the caller, against IF-02. T.4 says that a page ends with six line ends in a row (4.1.4 and 4.2.4).
    - **Fixed** in `f460507`: only six line ends are the end, or fewer where nothing but zeros follows them. A row after fewer is damage, and the message names it.
    - **Red and green:** `RowsAfterFewerThanSixLineEndsAreDamage` failed before the fix for all three kinds of Group 3, and passes now.
    - **The mutants:** 7, all caught.
    - **The real files** give the same samples as before the fix, byte for byte. Another 4,029,581 changed seeds went through the target, 2,756,700 of them accepted: no finding, and the slowest took 0.16 s.
    - **Ruling: a page with one line end too many is refused,** also where all its rows are there. An empty row can't be told from a lost one. Cost if wrong: such a page is refused, where most viewers show it.
  - **One minor needs no change:** the copy of Technical Note 2 that was saved with #253's files is an error page. The note's text was read while planning, on the libtiff project's page of [specifications](https://libtiff.gitlab.io/libtiff/specification/technote2.html), and the reviewer found the same rules in the draft of 1995.
  - **Two minors** went to the maintainer, who asked for both to be corrected on 2026-12-29. Both are, in `097a684`:
    - A JPEG page that holds an alpha beside grey or CMYK in one JPEG was refused as "The JPEG has 2 components, and PDF holds 1, 3 or 4", which doesn't say what is wrong with the TIFF, and the remarks on `Register` didn't list it. The message is "The TIFF has 2 channels in one JPEG, which the library doesn't read." now, and the remarks list it. In planes, where each channel is a JPEG of its own, such a page is read, and `PlanesAndAlphasAreRead` has it for grey and for CMYK.
    - No test told a line end's eleven zeros from ten. `ARowMayLackItsLastCode` tries both now.
    - **Red and green:** the two new cases of the message failed before the change. The one with ten zeros passed at once, as the code was right, so a mutant shows that it can fail.
    - **The mutants:** 5, all caught.
  - **What the reviewer left to judge stands,** by these rulings:
    - **RGB by the TIFF's field, and YCbCr in its JPEG,** gives wrong colours. TF-05 has the field decide, and tifffile shows the same. Cost if wrong: a file whose writer set the wrong field has wrong colours.
    - **A strip or `JPEGTables` without its end marker is damage,** which libtiff reads. Technical Note 2 asks for the marker, and data that lacks it may be cut off. Cost if wrong: such a file is refused by name.
    - **A page without `PhotometricInterpretation` is damage,** by #253's ruling, five real files among them. Cost if wrong: as above.
    - **`FillOrder` 2 on a JPEG page is refused,** by TF-02. Cost if wrong: as above.
    - **Fax data that only libtiff recovers is damage:** Group 4 ended by a single line end, two-dimensional Group 3 without its first line end, and data that contradicts `T4Options`. Cost if wrong: as above.
    - **A strip's length past the end of the file, and `RowsPerStrip` 0, are damage,** as for every other page. Cost if wrong: as above.
    - **A stated end before the last row leaves the rest white,** without a diagnostic, as TIFF 6.0 has it. Cost if wrong: a caller isn't told that a scanner stopped early.
    - **`YCbCrCoefficients` and `ReferenceBlackWhite` aren't read, and YCbCr in planes is refused,** by ruling 6. Cost if wrong: slightly other colours, or a rare file refused by name.
    - **A last strip that is stored at its full height is compressed again,** by the ruling of Task 4. Cost if wrong: a little quality.
    - **Compressions 6 and 32771 are refused,** by TF-02. Cost if wrong: a rare file is refused by name.

- **The suite,** after the fix: 6,828 tests in Release on Windows, 6,826 passed and the same 2 skipped, so 6,854 are expected on Linux. The solution builds with no warning, and the classes that use Pillow pass with 12.1.1 too, 410 of 410. The eighteen gate files keep 0.13.0's hashes, and the twenty files with object streams theirs (RG-01).
- **The suite,** after the minors: 6,829 tests, 6,827 passed and the same 2 skipped, so 6,855 are expected on Linux. No warning, 411 of 411 with Pillow 12.1.1, and the same hashes of the gate files.
- **CI** on pull request [#262](https://github.com/Maviray/pdf/pull/262), which was merged on 2026-12-30 as `555bad8`:

  | Run | Commit | Result |
  | --- | --- | --- |
  | [52564774460](https://github.com/Maviray/pdf/actions/runs/52564774460) | `daa7a2e` | Build passed: 6,855 of 6,855, none skipped; 558 of 558 without ICU; and the allocation guard within its ceilings: invoice 1,246,744 bytes, report 142,176,544, table 328,827,056, catalogue 617,926,336. The eighteen gate files in its `generated-pdfs` artifact keep 0.13.0's hashes, and the twenty files with object streams theirs |
  | [52564774597](https://github.com/Maviray/pdf/actions/runs/52564774597) | `daa7a2e` | Fuzz passed: `font`, `jpeg`, `png`, `webp`, `gif`, `bmp` and `tiff` each an hour, from 16:33 to 17:34 UTC on 2026-12-29, with no finding. `tiff`, whose fax and JPEG pages are new, went from 8,211 features to 21,630 in 27,907,854 runs |
  | [52576201644](https://github.com/Maviray/pdf/actions/runs/52576201644) | `4eaf336`, this record | Build passed: the same counts, and the allocation guard within its ceilings: invoice 1,246,744 bytes, report 142,023,400, table 328,585,088, catalogue 617,915,304. The gate files as before |
  | [52576201648](https://github.com/Maviray/pdf/actions/runs/52576201648) | `4eaf336` | Fuzz passed: the seven targets each an hour, from 17:34 to 18:36 UTC on 2026-12-29, with no finding. `tiff` reached 20,208 features in 10,874,479 runs |
