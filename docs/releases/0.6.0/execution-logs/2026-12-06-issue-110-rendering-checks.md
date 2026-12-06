# P2.22 Rendering checks: execution log

Issue [#110](https://github.com/Maviray/pdf/issues/110). Plan: [2026-12-06-issue-110-rendering-checks.md](../plans/2026-12-06-issue-110-rendering-checks.md). Guide: [Rendering checks](../../../qa/guides/rendering-checks.md).

The maintainer approved the plan on 2026-12-06. The branch `feature/110-rendering-checks` is cut from `develop` at `f8af9d3`. P2.21's branch was merged in first, for the canvas Task 1 needs, and `develop` once #115 had merged as `9672374`. The plan was built in one session, with one fresh reviewer for the whole branch at the end.

## 2026-12-06

- **Task 1, the PDFium renderer and the comparer** (`67df80d`):
  - **Red:** a build failure on the new types.
  - **Green:** 18 tests. Four run on images made in the test: identical images, 8 levels, 9 levels with the box, and different sizes. The other fourteen run on real renders, by poppler and by PDFium: the same file twice, and each change VR-04 lists.
  - **Mutants:** 3 of 3 failed a test:
    - a threshold of 64;
    - sizes compared only when both differ;
    - the box not grown to the last pixel.

    The size mutant was first written in a form the compiler refuses (CS0162), and rewritten.
  - **Rulings:**
    - **Renders are made at 144 dpi, not VR-01's 72.** At 72 dpi, with VR-04's tests first written that way:
      - both renderers drew a 1 pt rule made 1.5 pt with the same pixels, at the library's own rule position;
      - poppler drew a line moved 0.5 pt lower with the same pixels.

      Both renderers snap a thin fill's edges to whole pixels, and poppler a line's baseline, so no threshold could catch either. In a sweep of eight rule positions at 72 dpi, poppler missed four and PDFium six. At 144 dpi, both caught every one of sixteen positions, for the rule and for a line of text. VR-01's 72 dpi rested only on "as the tests render pages now". VR-01 is amended.
    - **`Pdfium.RenderPage` takes a resolution,** as `Poppler.RenderPage` does.
    - **A missing glyph is tested too.** VR-04 names it beside a replaced one.
    - **The project file needs no change:** it already copies `Validation\*.py`.
- **Task 2, approved renders** (`da57d15`):
  - **Red:** a build failure on the new types.
  - **Green:** 10 tests in `RendersTests`, and `PpmImageTests.WritesItselfBack`.
  - **The whole suite** passed 2,552, with the 3 tests that skip in Debug.
  - **Mutants:** 4 of 4 failed a test:
    - the snapshot not compared;
    - the page count not compared;
    - a missing approved render passed;
    - the new render not written.
  - **Rulings:**
    - **A setup that differs fails when `CI` is `true`,** which GitHub sets, not when `MAVIRAY_PDF_REQUIRE_VALIDATORS` is. A developer's run that requires every validator, as this repository's own local runs do, would otherwise always fail on Windows. A CI system that doesn't set `CI` would warn instead.
    - **The warning is passed in** to the internal overload, so `RendersTests` collect it instead of warning in their own output.
    - **Tests beyond the plan:**
      - `TheCurrentSetupIsFound`, because nothing else tested how `pdftoppm -v` and the script's versions are read;
      - `TheManifestHoldsEachValue`;
      - `AnApprovedRenderOfAnotherSizeFails`, for Review Focus 3;
      - `WritesItselfBack`.
    - **Files beyond the plan's list:**
      - `Pdfium.Versions`;
      - `Pillow.TryRead` and `Pillow.WritePng`;
      - `PpmImage.ToBytes`;
      - the project file, which copies `Renders\**` to the output, as it does the scripts. A deleted approved render lingers in a local `bin` until it is cleaned. CI builds fresh.
    - **The page count comes from `pdfinfo`.** It is compared only when the renderer has approved renders. With none, each page says "no approved render", as in a first approval.
- **Task 3, the gate documents and CI** (`c35f868` to `2381404`):
  - **The seven gate tests** end with `Renders.Check`. Locally the whole suite passes, and each gate test warns that the setup isn't the approved one. `dotnet test` doesn't print the warnings of passing tests; xUnit's own runner does, under the test.
  - **A local trial** gave the build output a manifest for this machine:
    - the first run failed each gate test with "no approved render" on all 63 pages;
    - with those renders approved, the second run passed.
  - **CI runs:**

    | Run | Commit | Result |
    | --- | --- | --- |
    | [47614877913](https://github.com/Maviray/pdf/actions/runs/47614877913) | `c35f868`, `ubuntu-24.04` | 8 failed: the 7 gate tests on the setup, and `QpdfCheckStructureAcceptsAFileWhoseJpegIsntReal`, because qpdf 11.9.0 accepts a made-up JPEG |
    | [47615304947](https://github.com/Maviray/pdf/actions/runs/47615304947) | `fffc6c3`, `ubuntu-26.04` | 7 failed, each on the setup, which the message gave |
    | [47615584802](https://github.com/Maviray/pdf/actions/runs/47615584802) | `f131329`, `setup.json` filled | Attempt 1 failed on Maven Central's 429 for veraPDF. Attempt 2: 7 failed with "no approved render" on 63 pages, 2,548 passed |
    | [47616109020](https://github.com/Maviray/pdf/actions/runs/47616109020) | `0ad8da7`, renders approved | Passed 2,555 of 2,555, and the text tests without ICU 330 of 330 |
    | [47616441149](https://github.com/Maviray/pdf/actions/runs/47616441149) | `a77ac67`, the totals rule grey | 2 failed, the invoice and the e-invoice, each on page 10: poppler 1,928 pixels in the box at (113, 856), 964 × 2; PDFium 1,930, 965 × 2. Each left its render and diff |
    | [47616789091](https://github.com/Maviray/pdf/actions/runs/47616789091) | `4ff98d2`, reverted | Passed |
  - **The approved setup:**
    - `linux-x64`;
    - Ubuntu's snapshot `20261201T000000Z`, suites `resolute`, `resolute-updates` and `resolute-security`;
    - poppler 26.01.0 (`libpoppler156` 26.01.0-2ubuntu0.3);
    - PDFium 159.0.8149.0, through pypdfium2 5.15.2.

    Also from the snapshot: qpdf 12.3.2, fontTools 4.61.1 and Pillow 12.1.1, as P2.21's CI had on `ubuntu-latest`. From the runner's image: FreeType 2.14.2+dfsg-1ubuntu0.2, cairo 1.18.4-3, lcms2 2.17-1ubuntu0.2, libjpeg-turbo 2.1.5-4ubuntu4, OpenJPEG 2.5.4-1ubuntu0.1 and libpng 1.6.57-1ubuntu0.1.
  - **The renders:** 63 PNGs, 32 by poppler and 31 by PDFium, of 17.3 MB.
    - Git stores 43 blobs, of 10 MB, because the e-invoice's pages are byte for byte the invoice's.
    - At 72 dpi they would be about a third of that.
    - Four were looked at before approving: the invoice's first page in poppler, and in PDFium hello world, the composition sampler's first page and the image sampler's second.
  - **Rulings:**
    - **CI runs on `ubuntu-26.04`, not VR-02's `ubuntu-24.04`.** `ubuntu-latest` was already 26.04 (P2.21's run [47583561274](https://github.com/Maviray/pdf/actions/runs/47583561274)). On 24.04 every validator was two years older, and qpdf's JPEG check failed. VR-02 asks for a pinned runner, not an older one, and is amended. The snapshot's suites come from the runner's `/etc/os-release`.
    - **The install is one composite action,** `install-pdf-validators`, which both workflows use. The snapshot date is pinned in it once, and passed on as `MAVIRAY_PDF_UBUNTU_SNAPSHOT`, rather than as a `UBUNTU_SNAPSHOT` value in each workflow. So the build and the publish can't drift apart (Review Focus 4).
    - **pypdfium2 goes into the system Python with `sudo`,** pinned by its Linux wheel's SHA-256 as well as its version, not with `--user`: `python3 -I`, which the tests use, ignores the user site. pip is the image's own, which is the snapshot's version.
    - **Libraries already on the runner's image** stay as the image has them, and the step prints them. Forcing the snapshot's versions would downgrade much of the image. An image update could change poppler's renders with no change in the recorded setup; the printed versions would show it, and the spec's container fallback remains.
    - **The first approval took three runs, not two.** With `setup.json` empty, every value differs, so the first run compares nothing and leaves no renders.
    - **The guard demonstration turned the invoice's totals rule from black to `#555555`,** one of VR-04's changes, instead of making it 0.1 pt wider.
      - A wider rule moves the totals, so the invoice's own layout checks fail first, and the render check is never reached: "Page 10's totals start 14.25 pt below its last item".
      - Both renderers snap 0.1 pt away even at 144 dpi.

      The guide says that a change under half a point may pass.
    - **The renders stay at 144 dpi,** despite their size. The maintainer sees the figure in the pull request before merging.
    - **Task 3 took several commits,** for the CI round trips.
- **GT-01:** the seven gate files keep their 0.5.0 SHA-256 values: `78781de5…`, `90b7fac5…`, `58c1f7f4…`, `25c3d2ce…`, `930f0d7e…`, `a9d5ee43…` and `061ee31c…`.
- **Whole-branch review** by a fresh reviewer: ready with fixes, with no critical finding, two important and nine minor.
  - **It confirmed:**
    - the five Review Focus items;
    - the GT-01 hashes;
    - the guard in CI.
  - **Its probes:**
    - a Windows run with `CI` set to `true` fails with the setup's differences;
    - PDFium on Windows draws the fonts gate exactly as the approved Linux render does.
- **Fixed** (`13dd0c8`): `TheCurrentSetupIsFound` failed, instead of skipping, where pypdfium2 or poppler is missing.
  - **Red:** with `PATH` holding only poppler, dotnet and System32, and validators not required, it failed on an empty version.
  - **Green:** it now skips, with the install hint, and fails when validators are required.
  - **The Debug suite** passed 2,552, with the 3 tests that skip in Debug.
- **Rulings on the rest of the review:**
  - **The runner image's libraries aren't in the recorded setup,** and the code stands. That covers FreeType, lcms2, libjpeg-turbo, OpenJPEG, libpng, and the image's `amd64v3` variant.
    - Their versions in the setup would force a re-approval on every image security update, even when no pixel changes.
    - The Ubuntu release is covered already, since poppler's version changes with it.
    - VR-02 and the spec's Risks are amended. The maintainer accepts or rejects this in the pull request.
  - **What the reviewer set aside, and why each stands:**
    - Git LFS for the renders' 10 MB;
    - the container fallback;
    - a perceptual measure instead of the threshold;
    - comparisons on developers' Linux machines;
    - warnings `dotnet test` doesn't show;
    - the approved renders' content: 4 of 63 looked at;
    - Windows' path limit: no new worst case;
    - the mutants, which the reviewer didn't run again;
    - a developer's shell with `CI` set: it fails with a clear message;
    - CI systems that don't set `CI`: the repository uses GitHub's only.
- **Deferred minors:**
  - the publish workflow uploads no renders when its tests fail;
  - each gate render's PPM, about 6 MB raw, stays next to its PDF and is uploaded on every run. The artifact grew from 28.7 MB to 44.7 MB;
  - a `setup.json` with a missing key throws `NullReferenceException`, and a misspelled key is ignored;
  - the install action's comment says pip comes from the snapshot. The image's pip is kept, and is the snapshot's version;
  - the guide says the image can't change PDFium. But PDFium draws hello world's unembedded Helvetica with a system font when one matches: Arial on Windows, where 3,463 pixels differ. So VR-01's "its own built-in font" holds only while the image has no such font;
  - the guide's "A new setup" doesn't name `runs-on` in both workflows, nor the version in `Pdfium.cs`'s install hint;
  - `Pdfium` checks for pypdfium2 but not Pillow, which `render` needs too;
  - `RenderComparison.Compare` has no summary, `Renders` builds a PPM header that `PpmImage.ToBytes` already writes, and `RendersTests` qualifies `Regex` and `CultureInfo` in place.
- **The records** (this commit): this log, the plan, the release index, and the amendments to VR-01, VR-02, VR-03 and the spec's Risks.
- **Pull request** [#116](https://github.com/Maviray/pdf/pull/116) into `develop`.
  - **CI** run [47618161573](https://github.com/Maviray/pdf/actions/runs/47618161573), on `b6a06c9`, compared every page. It passed 2,555 of 2,555, and the text tests without ICU 330 of 330.
  - **Its seven gate files** have the 0.5.0 SHA-256 values on Linux too, and it left no render.
