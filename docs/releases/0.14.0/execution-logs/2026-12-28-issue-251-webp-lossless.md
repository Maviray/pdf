# #251 P4.11 WebP, lossless: execution log

Issue [#251](https://github.com/Maviray/pdf/issues/251). Plan: [2026-12-28-issue-251-webp-lossless.md](../plans/2026-12-28-issue-251-webp-lossless.md).

- **Approval:** the maintainer approved the plan on 2026-12-28: all five tasks, with local commits, and a question before the branch is pushed.
- **The branch:** `feature/251-webp-lossless`, cut from `develop` at `789dd48`, the merge of [#256](https://github.com/Maviray/pdf/pull/256).
- **How it was built:** in one session, with one fresh reviewer for the whole branch at the end. Review minors go to the maintainer, with a question.
- **Its source** is RFC 9649 alone. No other decoder's source was read. Pillow is run as an outside check, and its answers on what the RFC leaves open are in the plan.
- **The baseline** on `789dd48`, in Release on Windows: 5,557 tests, 5,555 passed and 2 skipped, `LinksToFilesAreRead` and `ANamedPipeDoesntHoldUpTheSearch`. The eighteen gate files keep 0.13.0's hashes, and the twenty files with object streams theirs.
- **The mutants** ran in copies of the sources, not in the worktree. Every mutant of the build was caught, one of Task 2's only after its test was made stronger, and one of Task 4's by Task 1's tests. Three of the final review's weren't, and were its important finding, which is fixed.

## 2026-12-28

- **Task 1, the container** (`2f832c5`):
  - **Red:** with stubs, 44 of 75 failed: every new test. The others are `ExifReaderTests`' old ones.
  - **What was built:** `WebPFile`, which walks a file's chunks and gives the image's place on its canvas, its data, the profile and the Exif data, by rulings 1 to 3, 6 and 7; `Vp8lHeader`; and `ExifReader.ReadTiff`, for Exif data without a JPEG's prefix.
  - **Green:** 75 of 75.
  - **The mutants:** 12. Among them a frame's offsets not doubled, the walk stopped at the image, the size stated for a frame not checked, a profile after the image used, and `RIFF`'s size not bounding the file.
  - **Rulings:**
    - **The 96 pixels per inch of a file without Exif** are tested with `WebPImage`, in Task 3, since a `WebPFile` holds what the file says. Cost if wrong: none.
    - **A file without any chunk** "has no image". Ruling 7 has a message for a wrong first chunk too, but there is no chunk to name. Cost if wrong: one message.
    - **Only the first frame's length is checked,** since a later frame's contents aren't read (ruling 6). Cost if wrong: an animation with a broken later frame is drawn.

- **Task 2, the lossless decoder** (`8b44d9d`):
  - **Red:** on a stub, 148 of 148 failed.
  - **What was built:** `Vp8lDecoder` gives the image a row at a time: `Vp8lBitReader`, `Vp8lCode` and `Vp8lCodeGroup` read the prefix codes, `Vp8lPixels` the pixels with their colour cache and copies, and a class for each of the four transforms undoes it. [The third-party notices](../../../../THIRD-PARTY-NOTICES.md) name RFC 9649, for the order of the code length codes.
  - **Green:** 148 of 148, with Pillow 13.0.0 and with 12.1.1, which CI has. Every comparison is exact, for the colours under an alpha of 0 too.
  - **The real files:** the built decoder gives Pillow's pixels for 336 of 336 files that libwebp wrote at every effort, for all 116 different lossless files found on this machine, and for the plan's 242 kinds and 960 narrow pictures.
  - **Time and memory** at 16,384 by 5,461 pixels, the most the limit allows: 0.08 to 0.92 s, and 4 to 39 MiB. A picture with 65,536 groups of the deepest codes, 6.1 MB, takes 0.37 s and 240 MiB.
  - **The mutants:** 22. Among them the pixel to the upper right of a row's last one taken as 0, the near distances' left and right exchanged, the transforms undone in the order they are read, a limit that counts lengths, and codes longer than 8 bits found a bit late. One makes the decoder copy for ever, and hangs the tests. One passed at first, copies left out of the colour cache: the case's colours came in a cycle, in which the cache is never wrong. Its rows now repeat five colours in no order, and it is caught.
  - **Rulings:**
    - **The prefix codes may take 256 MiB of memory,** and a file whose codes take more is refused with `NotSupportedException`: `The WebP's prefix codes take more than the 268,435,456 bytes the library decodes.` Ruling 9 packs them, which isn't a ceiling: a file of 15.7 MB, made for it, took 586 MiB. A note at the ruling says so. Cost if wrong: a real file with that much code would be refused, and none is known.
    - **One picture for each of three widths** holds all 120 near distances, in place of a file for each. Cost if wrong: none, a failure names the pixel.
    - **The index past a palette of 17 colours** that is tested is 255, the largest, not 200. Cost if wrong: none.
    - **The test writer's colour cache** also applies to the small images that hold a transform or the groups, as the RFC allows. Cost if wrong: none.
    - **The predictor chooses its mode for each pixel,** not in a loop for each mode as the plan's prototype did. Cost if wrong: the slowest file takes 0.9 s, not 0.8.

- **Task 3, `Image` takes a lossless WebP** (`fb664e2`):
  - **Red:** the pins of the four new images failed without them. With the images and a stub, 23 of 80 failed: every new or changed test.
  - **What was built:** `WebPImage`, registered by `ImageFormats.Register`, by rulings 4 and 5. The docs of `Image` and `Register`, and the package's description and tags, name lossless WebP, and say that a lossy one is refused.
  - **Green:** 89 of 89, and with Pillow 12.1.1 too. `make_images.py` leaves the 38 images before it as they were.
  - **The mutants:** 13. Among them the file's alpha bit obeyed, a frame's canvas left opaque, the mask left out of the limit, no limit once transparency is found, red and blue exchanged, the frame drawn at the top left, and 72 pixels per inch without Exif.
  - **The suite:** 5,772 in Release, 5,770 passed and the same 2 skipped. The gate files keep their hashes.
  - **Rulings:**
    - **Four tests more than the plan's,** for the resolution and the turn, the reason for an ignored profile, the digest, and null. Cost if wrong: none.
    - **`ImageTests`' message names WebP too,** which the plan's list of files leaves out. Cost if wrong: none.

- **Task 4, damage, time and the fuzz target** (`7132c4e`):
  - **Red:** 3 of the fuzz tests failed, for the unknown target. The damage and timing tests passed at once, as they check Tasks 1 to 3 from outside, so mutants show that they can fail.
  - **What was built:** the target `webp`, which the workflow runs beside the other five, and the [fuzzing guide](../../../qa/guides/fuzzing.md)'s part. `actionlint` finds nothing.
  - **Green:** 131 of 131, with the other formats' damage tests.
  - **Damage:** five files of 130 to 268 bytes, cut to every length and with each byte set to 0x00, 0x7F, 0x80 and 0xFF, one at a time; and the image data of three of them cut to every length, in whole chunks. Nothing but the two documented exceptions is thrown, and every file that reads is written, as it is and scaled down.
  - **Random changes:** 3.9 million changed seeds went through the target in a throwaway program, 2.3 million of them accepted: no finding, and the slowest took 0.09 s. The first 12,000 accepted were compared with Pillow:

    | Files | Against Pillow |
    | --- | --- |
    | 11,644 | the same pixels |
    | 314 | the same colours; their alphas are kept here without the file's alpha flag (ruling 4) |
    | 42 | refused by Pillow: 18 for a broken later frame, 15 for reserved bits in `VP8X`, 8 without the last byte of padding, and one whose `ANIM` has another name (rulings 1, 2 and 6) |

  - **Time:** the target takes up to 1.5 s on the slowest small files, of up to 16,777,216 pixels written, and 2.2 s with both libraries instrumented, against the fuzzer's 10.
  - **The seeds:** six, of 130 to 334 bytes. No other corpus file changed.
  - **The mutants:** 6. A chunk's length not checked, a run of code lengths not checked, a symbol not checked, code tables of 9 bits, and huge images written each fail these tests. An image that leaves the canvas passes them, as a changed byte breaks its data first; `WebPFileTests` catches it.
  - **Rulings:**
    - **The image data is also cut in whole chunks,** which the plan doesn't ask for: `RIFF`'s size gives away a file that is cut, so the decoder would never see its data end early. Cost if wrong: none, it is test code.
    - **The timed file of cache codes has predictor 0 too.** An empty colour cache holds transparent black, and at the limit that much transparency is refused. Predictor 0 makes it opaque. Cost if wrong: none.
  - **The suite:** 5,796 in Release, 5,794 passed and the same 2 skipped: the baseline's 5,557 and 239 new test cases, so 5,822 are expected on Linux. The solution builds with no warning. The eighteen gate files keep 0.13.0's hashes, and the twenty files with object streams theirs (RG-01).

- **Task 5, the records:** this log, the plan, #256's last CI runs in [#250's log](2026-12-27-issue-250-images-package.md), the release index, and a note in the spec under WP-02.

- **The final review,** by a fresh reviewer for the whole branch, at `29b98dc`: nothing critical, one important finding and two minors. Its verdict was to merge once the important one is fixed.
  - **What it ran,** on its own copy: 32,216 files from its own generator, written from the RFC, and 382 from five encoders and a browser, all exact; 22 odd containers, of which Pillow and Chrome refuse every one that is refused here; 46 million changed files, with no finding, the slowest 0.22 s; five documents through qpdf and pdfimages; and seven mutants, of which the tests caught four.
  - **The finding, important: no test read a picture of over 1,048,576 pixels in rows that don't divide that number evenly,** as most photos are. The decoder keeps that many pixels, so there a row and a copy lie across the end of what is kept. The code was right, but the reviewer's three mutants of it passed.
  - **Fixed** in `0c73d0f`, in the tests only. `APictureLargerThanWhatIsKeptIsRight` has a row, a copy's source and a copy's target across that end. `TheCacheHoldsAColourThatIsNotKept` takes a colour from the cache whose pixel isn't kept any more. The three mutants, and two more of the same code, now fail, each by these two tests alone.
  - **The suite,** after the fix: 5,798 in Release, 5,796 passed and the same 2 skipped, so 5,824 are expected on Linux. The solution builds with no warning. The eighteen gate files keep 0.13.0's hashes, and the twenty files with object streams theirs (RG-01).
  - **The two minors, fixed** in `2c11ae4` at the maintainer's request, before the pull request was opened:
    - **A file that lost its last padding byte was refused where `RIFF`'s size still counted that byte.** Ruling 1 and the plan's Review Focus say that such a file is read, and only one whose size leaves the byte out was. Pillow and Chrome refuse both. It is read now, and so is an animation that lost the same byte at the end of its last frame. A file that lost a byte of anything else is refused as before, except in a later frame, whose contents aren't read (ruling 6).
      - **Red:** 6 of 48 tests in `WebPFileTests` failed. A case added afterwards, a chunk's header without its last byte, passed at once, and one of the mutants fails it.
      - **Green:** 49 of 49. Eight mutants, all caught. The classes that compare with Pillow pass with 12.1.1 too.
      - **Random changes,** with the last byte or two often cut off: 3.7 million changed files, 1.6 million of them accepted, with no finding. 120,000 that are read without their last byte were compared with the same file with that byte put back, as 0x00 and as 0xFF, and give the same pixels.
    - **Comments:** one in `Vp8lDecoderTests` named section 4.4 of the RFC for 3.5.4, two named WP-02 for WP-01, and one line in `ExifReader` was too long.
    - **The suite,** after these fixes: 5,805 in Release, 5,803 passed and the same 2 skipped, so 5,831 are expected on Linux. The solution builds with no warning. The eighteen gate files keep 0.13.0's hashes, and the twenty files with object streams theirs (RG-01).
  - **What the reviewer left to judge stands,** by these rulings:
    - **An opaque picture of 67 to 89 megapixels whose alpha bit is set** is refused, since the limit is worked out from the header (IF-02, ruling 5). Cost if wrong: so large a picture must be saved without the bit.
    - **The codes and the samples have 256 MiB each.** Cost if wrong: a file made for it takes up to twice the limit.
    - **A broken later frame or metadata chunk refuses the file** (IF-02, ruling 6). Pillow and Chrome do the same. Cost if wrong: an animation cut off by a stopped download must be repaired.
    - **A WebP is turned by its Exif orientation** (WP-01), as a JPEG is. The reviewer didn't check whether browsers do so. Cost if wrong: a file looks different there.
    - **The README** doesn't list the package yet, since it changes on release branches only. 0.14.0's must add it.

- **CI** on pull request [#257](https://github.com/Maviray/pdf/pull/257), which was merged on 2026-12-28 as `c442856`:

  | Run | Commit | Result |
  | --- | --- | --- |
  | [52265428475](https://github.com/Maviray/pdf/actions/runs/52265428475) | `ec192a5` | Build passed: 5,831 of 5,831, none skipped; 556 of 556 without ICU; and the allocation guard within its ceilings: invoice 1,246,664 bytes, report 142,096,248, table 328,569,600, catalogue 617,944,808. The eighteen gate files in its `generated-pdfs` artifact keep 0.13.0's hashes, and the twenty files with object streams theirs |
  | [52265428474](https://github.com/Maviray/pdf/actions/runs/52265428474) | `ec192a5` | Fuzz passed: `font`, `jpeg`, `png`, `gif`, `bmp` and `webp` each an hour, from 09:24 to 10:24 UTC on 2026-12-28, with no finding. The new target, `webp`, reached 7,686 features in 2,007,170 runs |
