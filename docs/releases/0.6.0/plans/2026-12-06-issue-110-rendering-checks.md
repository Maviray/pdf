# P2.22 Rendering checks: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** every page of every existing gate document is rendered by poppler and PDFium in CI, and compared with renders approved under the setup CI pins.

**Architecture:**
- **Test-side only.** The library doesn't change.
- **A PDFium renderer** sits beside the existing poppler one: a Python script on pypdfium2, called as the fontTools and Pillow checks are.
- **A comparer** finds the pixels that differ beyond a threshold.
- **`Renders.Check(path, document, renderers)`,** called at the end of each gate test, compares each page with the approved PNGs, but only when the run's setup is the one the renders were approved under:
  - the renderers' versions, the platform, and Ubuntu's snapshot date.

  On a mismatch it leaves the new render and an image of the differences in the generated files CI uploads.
- **CI** runs on `ubuntu-24.04`, takes its Ubuntu packages from Ubuntu's snapshot archive at a pinned date, and installs a pinned pypdfium2.
- **The first approval** comes from the renders CI uploads.

**Tech Stack:** .NET 10, C#, xUnit v3; poppler's `pdftoppm`; PDFium through pypdfium2; Pillow; GitHub Actions on Ubuntu 24.04 with `snapshot.ubuntu.com`.

**Spec:** [P2 Text, canvas and rendering checks](../specs/2026-12-05-p2-text-canvas-rendering-design.md), decisions VR-01 to VR-04, and GT-01. Work item [#110](https://github.com/Maviray/pdf/issues/110). Branch `feature/110-rendering-checks`, cut from `develop` at `f8af9d3`. Task 1's opacity case needs P2.21's canvas, so `develop` is merged in, once #115 merges, before Task 1 starts.

## Global Constraints

- No runtime dependencies, and **no change to the library or its public API.** Renderers are test tools that never become package dependencies (spec, Constraints).
- **GT-01:** the seven gate files keep their 0.5.0 SHA-256 values. Nothing here changes a document.
- **VR-02:**
  - both the build and publish workflows run on `ubuntu-24.04`;
  - both take every Ubuntu package from `snapshot.ubuntu.com` at one pinned date;
  - pypdfium2 is pinned to an exact version;
  - a missing renderer fails CI (`MAVIRAY_PDF_REQUIRE_VALIDATORS`).
- **VR-03:** a run whose setup differs from the manifest's compares nothing and says what differs, and in CI that fails. A new setup comes in a pull request of its own.
- **Each task ends with one commit,** subject `#110 <summary>`. The records are the last commit.
- **Worktree names** have at most 4 characters.

## Rulings made while planning

1. **PDFium:** `tests/Maviray.Pdf.Tests/Validation/pdfium_render.py`, run with `python -I` as `pillow_check.py` is.
   - **`version`** prints `pypdfium2 <v>` and `pdfium <v>` on two lines.
   - **`render <pdf> <page> <out.ppm>`** renders that page at scale 1, so one point is one pixel, with pypdfium2's default flags, and writes it as binary RGB PPM.

   `Pdfium.RenderPage(string path, int page) → PpmImage` finds a Python that imports `pypdfium2`, as `Pillow` finds one that imports `PIL`. A missing one goes through `ExternalTool.Unavailable`, which fails under `MAVIRAY_PDF_REQUIRE_VALIDATORS` and skips otherwise.
2. **The comparer:** `RenderComparison.Compare(PpmImage approved, PpmImage actual) → RenderDifference(bool SameSize, int Pixels, (int X, int Y, int Width, int Height)? Box)`.
   - A pixel differs when any channel differs by more than 8 levels.
   - Two renders match when they have the same size and no pixel differs.

   Renders from the same binary of the same file are identical, so 8 levels only absorbs noise that never shows. Task 1's tests show the threshold catches each change VR-04 lists.
3. **The setup:** `RenderSetup.Current` holds:
   - the platform, `RuntimeInformation.RuntimeIdentifier`;
   - the snapshot date, from `MAVIRAY_PDF_UBUNTU_SNAPSHOT`, or empty;
   - poppler's version, from `pdftoppm -v`;
   - PDFium's and pypdfium2's versions, from the script.

   `RenderSetup.Approved` reads `tests/Maviray.Pdf.Tests/Renders/setup.json`, which holds the same five values. `RenderSetup.Differences(approved, current)` lists each value that differs, as `name: approved → current`.
4. **`Renders.Check(string path, string document, params Renderer[] renderers)`**, with `enum Renderer { Poppler, Pdfium }`, renders every page of the file with each renderer. It looks for `tests/Maviray.Pdf.Tests/Renders/<renderer>/<document>-<page>.png`, lowercase, pages from 1.
   - **When the setup differs:** it compares nothing.
     - In CI it fails with the differences.
     - Elsewhere it adds a warning naming them (`TestContext.Current.AddWarning`), so a developer's run on another platform stays green and says why.
   - **When the setup matches:** it decodes each approved PNG with Pillow and compares.
     - Each page that doesn't match, or has no approved render, leaves `generated/Renders/<renderer>/<document>-<page>.png` (the new render, as PNG, through Pillow) and `…-diff.ppm` (differing pixels red on grey).
     - The test then fails, naming each document, page and renderer, with the number of pixels and the box, or "no approved render".
     - A page count that differs from the approved files fails too.
   - `pillow_check.py` gains `png <in> <out.png>`.
5. **Where it is called:** at the end of each gate test, after its own checks:
   - hello world with `Pdfium` only (VR-01);
   - the fonts gate, the text gate, the invoice, the e-invoice, the image sampler and the composition sampler with both.

   The document names are `hello-world`, `fonts-gate`, `text-gate`, `invoice`, `e-invoice`, `image-sampler` and `composition-sampler`.
6. **CI (VR-02),** in `build.yml` and `publish-nuget.yml` alike:
   - **The runner:** `runs-on: ubuntu-24.04`.
   - **The snapshot:** a step replaces the runner's Ubuntu sources with `https://snapshot.ubuntu.com/ubuntu/<date>` for `noble`, `noble-updates` and `noble-security` (`main universe`), then runs `apt-get update` and the existing install. The date is a workflow `env` value, `UBUNTU_SNAPSHOT`, first `20261201T000000Z`, and is passed to the tests as `MAVIRAY_PDF_UBUNTU_SNAPSHOT`.
   - **pypdfium2:** `python3 -m pip install --user --break-system-packages pypdfium2==5.15.2`, then the script's `version`, so the log shows it.
   - **The spike:** the exact source lines are settled by the first CI run of Task 3. If the snapshot can't serve the packages, the fallback named in the spec's Risks, a container image pinned by digest, is a ruling for the log and the maintainer.
7. **The first approval:**
   1. push the branch with the empty approved folder and `setup.json`;
   2. CI fails, listing every page as having no approved render;
   3. download the `generated-pdfs` artifact, copy `generated/Renders/**/*.png` into `tests/Maviray.Pdf.Tests/Renders/`, and fill `setup.json` from the run's log;
   4. push again, and CI passes.

   `docs/qa/guides/rendering-checks.md` describes it, and how a new setup comes in a pull request of its own (VR-03).

## Review Focus

1. **A gate document whose page count changes:** the check fails and names the document. It doesn't compare page 3 with another document's page 3, and doesn't pass on the pages that remain (Task 2).
2. **A developer's run on Windows:** every gate test still passes and warns that renders weren't compared. None is skipped and none fails, unless `MAVIRAY_PDF_REQUIRE_VALIDATORS` is set (Task 2).
3. **An approved PNG that is corrupt or a different size:** a clear failure naming it, not a crash in the comparer (Task 2).
4. **The publish workflow:** it has the same setup as the build, so a release isn't blocked by a render check that only the build could pass (Task 3).
5. **Parallel gate tests writing renders:** each document's files go to their own names, so two tests never overwrite each other's renders (Task 2).

---

### Task 1: The PDFium renderer and the comparer

**Files:**
- Create:
  - `tests/Maviray.Pdf.Tests/Validation/pdfium_render.py`, `Pdfium.cs`, `RenderComparison.cs` and `RenderDifference.cs`;
  - `tests/Maviray.Pdf.Tests/Validation/RenderComparisonTests.cs`.
- Modify: `tests/Maviray.Pdf.Tests/Maviray.Pdf.Tests.csproj`, so the script is copied as `pillow_check.py` is.

**Interfaces, produced:** rulings 1 and 2.

- [ ] **Step 0: bring in develop.** Merge `develop`, with #115's canvas, into the branch.
- [ ] **Step 1: the failing tests,** in `RenderComparisonTests`.
  - **On images built in the test:**
    - `IdenticalImagesMatch`;
    - `ADifferenceOfEightLevelsMatches` and `OneOfNineDoesnt`, the second with its pixel count and box;
    - `ImagesOfDifferentSizesDont`.
  - **On real renders,** with each renderer, of one-page documents made here (VR-04):
    - a 10 pt line of text, then the same line 0.5 pt lower;
    - one glyph replaced by another;
    - the text in `#555555`;
    - a 1 pt rule made 1.5 pt;
    - a fill at opacity 0.5 made 0.6, on a canvas.

    Each pair doesn't match, and the same file rendered twice does.
  - **Expected:** a build failure on the new types.
- [ ] **Step 2: implement rulings 1 and 2.**
- [ ] **Step 3: the tests pass locally,** with poppler, and with pypdfium2 installed for the Python on `PATH`.
- [ ] **Step 4: mutants,** each failing a test:
  - a threshold of 64;
  - sizes not compared;
  - the box not grown to the last differing pixel.
- [ ] **Step 5:** commit `#110 render with PDFium and compare renders`.

### Task 2: Approved renders

**Files:**
- Create:
  - `tests/Maviray.Pdf.Tests/Validation/Renderer.cs`, `RenderSetup.cs` and `Renders.cs`;
  - `tests/Maviray.Pdf.Tests/Validation/RendersTests.cs`;
  - `tests/Maviray.Pdf.Tests/Renders/setup.json`, holding the five values empty.
- Modify: `tests/Maviray.Pdf.Tests/Validation/pillow_check.py`, adding `png`.

**Interfaces:**
- Consumes: Task 1's renderer and comparer.
- Produces: `Renders.Check(...)` and `RenderSetup`, as rulings 3 and 4 say.

- [ ] **Step 1: the failing tests,** in `RendersTests`. `Renders` takes its folders and setups through an internal overload, so the tests use a temporary folder and a setup of their own.
  - `ADifferentSetupComparesNothingAndWarns`, or fails when validators are required;
  - `AMatchingRenderPasses`;
  - `AChangedPageLeavesItsRenderAndADiffAndFails`, naming the document, page, renderer, pixels and box;
  - `AMissingApprovedRenderFailsAndLeavesTheNewOne`;
  - `AChangedPageCountFails`;
  - `ACorruptApprovedRenderFailsNamingIt`;
  - `TheDifferencesNameEachValue`.
  - **Expected:** a build failure on the new types.
- [ ] **Step 2: implement rulings 3 and 4.**
- [ ] **Step 3: the tests pass,** and so does the whole suite.
- [ ] **Step 4: mutants,** each failing a test:
  - the setup's snapshot not compared;
  - the page count not compared;
  - a missing approved render passed;
  - the new render not written.
- [ ] **Step 5:** commit `#110 compare renders with approved ones`.

### Task 3: The gate documents, CI, and the first approval

**Files:**
- Create:
  - `tests/Maviray.Pdf.Tests/Renders/poppler/*.png` and `tests/Maviray.Pdf.Tests/Renders/pdfium/*.png`, from CI;
  - `docs/qa/guides/rendering-checks.md`.
- Modify:
  - the seven gate tests, adding ruling 5's call;
  - `tests/Maviray.Pdf.Tests/Renders/setup.json`;
  - `.github/workflows/build.yml` and `.github/workflows/publish-nuget.yml`;
  - `.gitattributes`, if the renders need a line beyond `*.png binary`.

- [ ] **Step 1: the calls.** Add ruling 5's calls.
  - **Locally:** the whole suite passes, with one warning on each gate test saying the setup differs.
- [ ] **Step 2: CI (ruling 6).**
  - Push the branch, and open the pull request as a draft, so CI runs.
  - **Expected:** the install steps print poppler 24.02.0 and the pypdfium2 version, and the gate tests fail with "no approved render" for every page. Settle the source lines until that holds.
- [ ] **Step 3: approve (ruling 7).**
  - Copy the artifact's renders in, fill `setup.json`, and push.
  - **Expected:** CI passes, the render checks compare every page, and no warning is left.
  - Record the number of files and their total size against the spec's estimate.
- [ ] **Step 4: show that it guards.**
  - Push a temporary commit that changes one gate document by a pixel's worth: the invoice's rule 0.1 pt wider.
  - **Expected:** CI fails on that document's pages, naming them, and leaves its diff images.
  - Revert the change, and push.
- [ ] **Step 5:** write the guide. Commit `#110 check the gate documents' renders in CI`.

### Task 4: Records

**Files:**
- Create: `docs/releases/0.6.0/execution-logs/<date>-issue-110-rendering-checks.md`
- Modify: `docs/releases/0.6.0/README.md`

- [ ] **Bring in develop** again if it moved since Task 1.
- [ ] **The index:**
  - #109 merged, with its pull request;
  - #110 in review, with its plan and log.
- [ ] **The log** records:
  - the commits, every ruling with its cost, and the mutants;
  - the CI runs of Task 3, with their setup;
  - the renders' count and size;
  - the gate hashes;
  - the review.
- [ ] **Commit** `#110 record P2.22`, with the plan. Mark the pull request ready, record its CI run in a commit, and push that commit before the merge.
