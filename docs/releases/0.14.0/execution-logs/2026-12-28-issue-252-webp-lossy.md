# #252 P4.12 WebP, lossy: execution log

Issue [#252](https://github.com/Maviray/pdf/issues/252). Plan: [2026-12-28-issue-252-webp-lossy.md](../plans/2026-12-28-issue-252-webp-lossy.md).

- **Approval:** the maintainer approved the plan on 2026-12-28: all seven tasks, with local commits, and a question before the branch is pushed.
- **The branch:** `feature/252-webp-lossy`, cut from `develop` at `c442856`, the merge of [#257](https://github.com/Maviray/pdf/pull/257). It was rebased before it was pushed, on `5a9329d`, the merge of [#259](https://github.com/Maviray/pdf/pull/259), which fixed [#258](https://github.com/Maviray/pdf/issues/258). The commits named here are those after the rebase.
- **How it was built:** in one session, with one fresh reviewer for the whole branch at the end. Review minors go to the maintainer, with a question.
- **Its sources** are RFC 9649 and the text of RFC 6386, without the latter's section 20, the reference source. No decoder's source was read. `dwebp` 1.6.0 and Pillow are run as outside checks.
- **The baseline** on `c442856`, in Release on Windows: 5,805 tests, 5,802 passed, 2 skipped, `LinksToFilesAreRead` and `ANamedPipeDoesntHoldUpTheSearch`, and 1 failed. That one is a random round trip which found an old defect in the text layout, [#258](https://github.com/Maviray/pdf/issues/258), fixed on a branch of its own. The eighteen gate files keep 0.13.0's hashes, and the twenty files with object streams theirs.
- **The mutants** ran in copies of the sources, not in the worktree. All 111 are caught, two of them by the compiler. Two of Task 1's and three of Task 2's were caught only after the tests or the code were made better, as noted there.

## 2026-12-28

- **Task 1, the container** (`56c8aaa`):
  - **Red:** 20 of 68 failed: every new row but one, which another check already refused. It was replaced by one that fails.
  - **What was built:** `WebPFrame`, a frame's size, data and alpha, and `Vp8Header`, by rulings 7, 9 and 10. `Image` still refused a lossy WebP, with the old message.
  - **Green:** 263 of 263 in five classes.
  - **The mutants:** 12. One showed a condition that did nothing, which is gone, and one a missing case, two `ALPH` chunks in a frame, which is added.
  - **Ruling: a test for the old message,** until Task 4 replaced it. Cost if wrong: none.

- **Task 2, the lossy decoder** (`90b7a64`):
  - **Red:** on a stub, 276 of 279 failed. The other three compare the decoder with itself, and two mutants fail two of them.
  - **What was built:** `Vp8Decoder` gives rows of luma and chroma, and holds three rows of macroblocks. `Vp8MacroblockReader` reads the modes and coefficients without building a picture, which is all that `Vp8Decoder.Check` needs at the call (ruling 2). `Vp8Prediction`, `Vp8Transforms` and `Vp8LoopFilter` build it. The hashes of `dwebp`'s samples for 274 written kinds, sizes and cuts are in `vp8-samples.txt`.
  - **Green:** 279 of 279.
  - **The real files:** every sample equals `dwebp`'s for the plan's 165 files that libwebp wrote and for all 485 different lossy files found on this machine, and for 10,000 random streams, 6,000 of them with extreme coefficients.
  - **Time and memory:** a 12-megapixel photo of 4.7 MB takes 0.40 s to check and 0.6 s to decode, and allocates 305 KiB.
  - **The mutants:** 34. Three passed at first, since a filter level of 63 hid two on the sharpness and a flat picture hid one on the second-order block. Those two kinds changed, and all are caught.
  - **Rulings:**
    - **Five files beyond the plan's list,** `Vp8Mode`, `Vp8Macroblock`, `Vp8MacroblockReader`, `Vp8Plane` and `TestVp8Segments`: one type per file, and `Check` needs the reading apart from the building. Cost if wrong: none.
    - **Every cut has an even length,** so `dwebp` judged all 120 of them, not half. Cost if wrong: none.
    - **RFC 6386's licence:** the plan expected its code under the BSD licence, as RFC 9649's is. It is an Independent Submission, and the IETF Trust's provisions of its date leave that stream out (8.f). They license the whole document to everyone to copy, distribute and modify (3.a, 8.c.iii), and [the third-party notices](../../../../THIRD-PARTY-NOTICES.md) say that. Cost if wrong: the wording of the notice.

- **Task 3, the JPEG encoder takes luma and chroma** (`6e0a9be`):
  - **Red:** 13 of 65 failed with a stub: every new test.
  - **What was built:** a second `JpegEncoder.Encode`, which takes rows of the three planes through `PlaneRow`. The entry for RGB writes the same bytes as before.
  - **Green:** 127 of 127 in four classes.
  - **The mutants:** 8.

- **Task 4, `Image` takes a lossy WebP** (`0f022a7`):
  - **Red:** 55 failed, every new or changed test.
  - **What was built:** `LossyWebPImage`, with `LossyRows`, `VideoColours` and `WebPAlpha`, by rulings 2 to 8; `LosslessWebPImage`, which is what `WebPImage` was, and `WebPImage` over both. The texts no longer say that a lossy WebP is refused.
  - **Green:** 138 of 138, with Pillow 13.0.0 and with 12.1.1, which CI has.
  - **The real files:** the 650 of Task 2. The RGB is within 2 of Pillow's, and 0.41 away on average at most; the alphas of the 349 that have one are the same. The JPEG is nearer to the WebP than one that Pillow writes from RGB in 325 files, and further by more than 0.1 on average in 10, 0.33 at most. Its median size is 1.77 times the WebP's.
  - **The mutants:** 37.
  - **The suite:** 6,172 in Release, 2 skipped. One failed, which named a type by its old name. It was corrected, and passes.
  - **Rulings:**
    - **The core's texts on `DownsampleImages` name a lossy WebP** beside a JPEG, which the plan's list leaves out. They would be wrong otherwise. Cost if wrong: two lines.
    - **`TheFirstFrameIsPlacedOnItsCanvas` draws slopes.** The plan's smooth picture came out flat, and would have hidden a misplaced frame. Cost if wrong: none.

- **Task 5, `ExactPixels`** (`9e264d3`):
  - **Red:** 5 of 7 failed. The other two say what the setting doesn't change.
  - **What was built:** the setting, which reaches an image through `RasterImage.WithExactPixels`. One line of public API is new.
  - **Green:** 7 of 7.
  - **The mutants:** 7, one of them caught by the compiler.
  - **The suite:** 6,179 in Release, 6,177 passed and the same 2 skipped.

- **Task 6, damage, time and the fuzz target** (`92f7b80`, `0fe54a7`):
  - **What was built:** the target `webp` writes a lossy image as a JPEG and with `ExactPixels`, as it is and scaled down. The [fuzzing guide](../../../qa/guides/fuzzing.md) says so.
  - **Damage:** four files of 128 to 138 bytes, cut to every length, the image data and the alpha in whole chunks too, and with each byte set to 0x00, 0x7F, 0x80 and 0xFF. Nothing but the two documented exceptions is thrown, and every file that reads is written in all four ways.
  - **The largest lossy image,** 16,383 by 5,461 pixels in 35.5 MB of mixed modes and coefficients, is read in 1.2 s and written in 5.7 s, as a JPEG of 65.0 MB. That allocates 386 MiB, under the test's 400.
  - **Random changes:** 1.4 million changed seeds went through the target in a throwaway program, 1.1 million of them accepted: no finding, and the slowest took 0.17 s. After the fix below, another 559,324, of which 425,810 were accepted: no finding.
  - **21,000 of the accepted files were compared with `dwebp`,** which found a defect: 20 gave other samples, by up to 255. In each, a partition starts with 0xFF.
    - **The cause:** the range that a partition is read against starts at 255, and what the data holds is always under it (section 7.3). No encoder writes 0xFF first. A decoder that reads it anyway is over the range from there on, and what it reads depends on when its integers overflow. The C code printed in the RFC doesn't give `dwebp`'s samples either.
    - **The fix** (`92f7b80`): such a partition is damage, `one of its image's partitions starts with 0xFF`, once a bit of it is read. A partition that nothing reads may start as it likes.
    - **Red and green:** 3 of 283 failed, and 283 pass. Five mutants, all caught.
    - **The comparison again,** after the fix, with 9,000 more files:

      | Files | Against `dwebp` |
      | --- | --- |
      | 29,720 | the same samples |
      | 192 | refused by `dwebp` alone: an empty partition that no row uses, or whose rows have no coefficients (ruling 10) |
      | 21 | refused here: 0xFF |
      | 67 | animations, which `dwebp` doesn't read |

      The 650 real files give the same samples as before.
    - **What Pillow alone refuses** among the first 21,000 was sorted too: files without the last byte of padding, chunks after the image, reserved bits in `VP8X`, animations whose `ANIM` has another name, and nine alphas with reserved bits or an unknown preprocessing, which RFC 9649 says to ignore (ruling 7).
  - **The seeds:** four, the damaged files. No other corpus file changed.
  - **The mutants:** 8, beside the fix's five.
  - **Rulings:**
    - **0xFF first is damage.** The other choice was to read what `dwebp` reads. Cost if wrong: a damaged file that a browser shows as noise is refused at the call.
    - **The alpha is also cut in whole chunks,** and the large picture has subblocks in one macroblock of 16, so that its first partition fits the format's 19 bits. The plan names neither. Cost if wrong: none, it is test code.
  - **Green:** 412 of 412 in five classes.
  - **The suite:** 6,201 in Release, 6,199 passed and the same 2 skipped: the baseline's 5,805 and 396 new test cases, so 6,227 are expected on Linux. The solution builds with no warning. The eighteen gate files keep 0.13.0's hashes, and the twenty files with object streams theirs (RG-01).

- **Task 7, the records:** this log, the plan, the release index, and a note in the spec under WP-03.

- **The final review,** by a fresh reviewer for the whole branch, at `5463059`: nothing critical, one important finding and two minors. Its verdict was to merge once the important one is fixed.
  - **What it ran,** on its own copy: 400 new files from `cwebp`, of every kind and from 1 by 1 to 300 by 300, whose samples and alphas are all exact; 120 animations with a first frame of odd size and place; six files cut at every length, 6,900 cuts, all refused; 943,000 changed real files, with no finding; 200 documents written at once; documents without a lossy WebP against a build of the base, the same bytes; and eight mutants, all caught.
  - **The finding, important: a transparent logo that `DownsampleImages` scales got a dark or greyish rim,** one pixel wide. The scaler gives a pixel whose new alpha is 0 the plain average of the hidden colours, often black, and the JPEG mixed it into the visible edge. `TransparentEdgesStayClean`, the test for the plan's first Review Focus, missed it: it scales to one size, at which the edge lies between two of the JPEG's blocks.
  - **Fixed** in `3420813` with `HiddenColours`, which gives each such pixel the colour of the nearest visible one.
    - **Red:** 11 of 54 tests failed, with a stub. `TransparentEdgesStayCleanAtEverySize` scales two shapes to eleven sizes, and compares them with the same picture scaled without loss. The square was up to 31 off, and the disc 22.
    - **Green:** 54 of 54, and the two shapes are 0 and 1 off.
    - **Real logos:** twelve files from `cwebp`, scaled to three sizes, were up to 62 off, with up to 45 pixels more than 32 off. They are 26 off at most now. Their JPEGs together are 63% smaller.
    - **The cost:** the scaled JPEGs of the 349 real files with an alpha take 8% more, since the hidden part is no longer flat.
    - **The mutants:** 10. Nine are caught. The tenth takes out a shortcut for visible pixels, which only saves time.
    - **Random changes:** another 406,885 changed seeds, most with an alpha, of which 269,910 were accepted: no finding.
    - **The suite,** after the fix: 6,215 in Release, 6,213 passed and the same 2 skipped, so 6,241 are expected on Linux. The solution builds with no warning, and the tests that use Pillow pass with 12.1.1 too. The eighteen gate files keep 0.13.0's hashes, and the twenty files with object streams theirs (RG-01).
  - **The two minors went to the maintainer,** with a question. Both are corrected in `a969d50`, as the maintainer decided on 2026-12-28:
    - **Scaling a lossy WebP also encodes it whole,** to compare the two lengths (DS-02). A picture of 11,000 by 8,000 takes 3.5 s and 263 MiB, where the same picture as a JPEG file takes 1.6 s and 134 MiB. Three texts on memory didn't hold for it: a comment in `ImageResources`, a note at DS-06, and the remark on `DownsampleImages`. They name the exception now. The comparison stays: without it, a scaled image could be longer than the image as it is.
      - **Measured** under .NET's hard limit on the heap, with noise at the most pixels that are read. Beside the file and the image's copy of its data, 88 megapixels take 360 to 400 MiB as they are, and 400 to 430 MiB when they are scaled too, at quality 100. With an alpha, 67 megapixels take up to 340 and 370 MiB.
    - **A comment line of 170 characters** in `DamageCheck`. It is wrapped.
  - **What the reviewer left to judge stands,** by these rulings:
    - **A file whose end is all zeros,** from a download that reserved its space first, is read with a wrong lower part. Nothing in the format shows it, and `dwebp` reads it too. Cost if wrong: such a file is drawn as a browser draws it.
    - **A picture 1 or 2 pixels wide in strong colours** is up to 114 off as Pillow reads the JPEG, which has half the chroma. The samples are exact, and `ExactPixels` keeps them. Cost if wrong: such a line looks paler.
    - **Luma outside the video range** is clamped before the colour is worked out (ruling 4). Cost if wrong: a file with such samples looks slightly different there.
    - **`ExactPixels` with `DownsampleImages`** allocates 511 MiB in two passes for 88 megapixels, by the way that every losslessly written image takes. Cost if wrong: none that this change brings.
    - **An image in a page's header is checked each time it is composed,** as the spec's risks accept. Cost if wrong: time, in long documents that don't share the image.

- **Before the push,** on `a969d50`, rebased on `5a9329d`: 6,217 tests in Release on Windows, 6,215 passed and the same 2 skipped. That is 2 more than before the rebase, #258's own, so 6,243 are expected on Linux. The solution builds with no warning. The eighteen gate files keep 0.13.0's hashes, and the twenty files with object streams theirs.
- **CI** on pull request [#260](https://github.com/Maviray/pdf/pull/260), which was merged on 2026-12-29 as `473f54f`:

  | Run | Commit | Result |
  | --- | --- | --- |
  | [52399223208](https://github.com/Maviray/pdf/actions/runs/52399223208) | `6c080eb` | Build passed: 6,243 of 6,243, none skipped; 558 of 558 without ICU; and the allocation guard within its ceilings: invoice 1,246,672 bytes, report 142,226,856, table 328,832,720, catalogue 617,937,440. The eighteen gate files in its `generated-pdfs` artifact keep 0.13.0's hashes, and the twenty files with object streams theirs |
  | [52399223253](https://github.com/Maviray/pdf/actions/runs/52399223253) | `6c080eb` | Fuzz passed: `font`, `jpeg`, `png`, `webp`, `gif` and `bmp` each an hour, from 22:28 to 23:29 UTC on 2026-12-28, with no finding. `webp`, whose corpus has lossy files now, reached 15,962 features in 3,706,455 runs |
  | [52408772353](https://github.com/Maviray/pdf/actions/runs/52408772353) | `10013d6`, this record | Build passed: the same counts, and the allocation guard within its ceilings: invoice 1,246,672 bytes, report 141,988,864, table 328,817,944, catalogue 617,932,816. The gate files as before |
  | [52408772351](https://github.com/Maviray/pdf/actions/runs/52408772351) | `10013d6` | Fuzz passed: the six targets each an hour, from 23:30 UTC on 2026-12-28 to 00:31 UTC on 2026-12-29, with no finding. `webp` reached 16,041 features in 3,682,342 runs |
