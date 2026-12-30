# Rendering checks

Status: 2026-12-30

Every page of every gate document is rendered in CI by poppler and by PDFium, and compared with a render approved before. A change in how a page looks then fails the pull request that makes it, unless that pull request approves the new render. This guide describes how the check runs, how to read a failure, and how to approve a render or a new setup. The decisions behind it are VR-01 to VR-05 in the [P2 text, canvas and rendering spec](../../releases/0.6.0/specs/2026-12-05-p2-text-canvas-rendering-design.md).

## What is compared

| Document | Gate test | Renderers |
| --- | --- | --- |
| `hello-world` | `HelloWorldTests.HelloWorldPassesEveryValidator` | PDFium only: poppler would draw its Helvetica, which isn't embedded, with whatever font the runner has |
| `fonts-gate` | `FontsGateTests.FontsGatePassesEveryValidator` | poppler and PDFium |
| `text-gate` | `TextGateTests.TextGatePassesEveryCheck` | poppler and PDFium |
| `invoice` | `InvoiceGateTests.InvoiceGatePassesEveryCheck` | poppler and PDFium |
| `e-invoice` | `EInvoiceGateTests.EInvoiceGatePassesEveryCheck` | poppler and PDFium |
| `image-sampler` | `ImageSamplerTests.ItPassesQpdfAndListsEachImageAsItsJpeg` | poppler and PDFium |
| `composition-sampler` | `CompositionSamplerTests.TheCompositionSamplerPassesItsChecks` | poppler and PDFium |
| `typography-sampler` | `TypographySamplerTests.TheTypographySamplerPassesItsChecks` | poppler and PDFium |
| `canvas-sampler` | `CanvasSamplerTests.TheCanvasSamplerPassesItsChecks` | poppler and PDFium |
| `shaping-sampler` | `ShapingSamplerTests.TheShapingSamplerPassesItsChecks` | poppler and PDFium |
| `navigation-sampler` | `NavigationSamplerTests.TheNavigationSamplerPassesItsChecks` | poppler and PDFium |
| `paragraph-sampler` | `ParagraphSamplerTests.TheParagraphSamplerPassesItsChecks` | poppler and PDFium |
| `layout-sampler` | `LayoutSamplerTests.TheLayoutSamplerPassesItsChecks` | poppler and PDFium |
| `font-sampler` | `FontSamplerTests.TheFontSamplerPassesItsChecks` | poppler and PDFium |
| `colour-sampler` | `ColourSamplerTests.TheColourSamplerPassesItsChecks` | poppler and PDFium |
| `downsampling-sampler` | `DownsamplingSamplerTests.TheDownsamplingSamplerPassesItsChecks` | poppler and PDFium |
| `image-formats-sampler` | `ImageFormatsSamplerTests.TheImageFormatsSamplerPassesItsChecks` | poppler and PDFium |

- **The resolution:** every page is rendered at 144 dpi, two pixels to the point.
  - At 72 dpi both renderers snap a thin fill's edges to whole pixels, and poppler snaps a line's baseline, so a change of half a point could draw no change at all.
  - At 144 dpi each change VR-04 lists is caught (`RenderComparisonTests`). A change smaller than half a point may still pass: a rule 0.1 pt wider draws the same pixels.
- **A pixel differs** when one of its channels differs by more than 8 levels out of 255.
- **Two renders match** when they have the same size and no pixel differs. Renders of one file by one renderer's binary are identical, so the threshold only absorbs noise no reader would see.
- **The page count** must be the number of approved renders, or the check fails.

## Where it lives

| What | Where |
| --- | --- |
| The approved renders | `tests/Maviray.Pdf.Tests/Renders/<renderer>/<document>-<page>.png`, pages counted from 1 |
| Their manifest, the setup they were made with | `tests/Maviray.Pdf.Tests/Renders/setup.json` |
| The check, called at the end of each gate test | `tests/Maviray.Pdf.Tests/Validation/Renders.cs` |
| The comparer | `tests/Maviray.Pdf.Tests/Validation/RenderComparison.cs` |
| PDFium, through pypdfium2 | `tests/Maviray.Pdf.Tests/Validation/pdfium_render.py` and `Pdfium.cs` |
| The pinned packages | `.github/actions/install-pdf-validators/action.yml`, which both workflows use |

## When renders are compared

Only when the run's setup is the manifest's. The manifest records five values:
- `platform`: .NET's runtime identifier, such as `linux-x64`;
- `ubuntuSnapshot`: the date of Ubuntu's snapshot archive whose versions CI's Ubuntu packages are pinned to, which the install action passes to the tests in `MAVIRAY_PDF_UBUNTU_SNAPSHOT`. The packages come from Ubuntu's archive, and from the snapshot archive only when a pinned version has left Ubuntu's archive (VR-05);
- `poppler`: the version `pdftoppm -v` prints;
- `pdfium` and `pypdfium2`: the versions pypdfium2 reports.

Under any other setup, nothing is rendered or compared, and the message names each value that differs, as `name: approved → current`:
- **In CI,** where GitHub sets `CI` to `true`, the test fails.
- **Elsewhere,** such as on a developer's Windows machine, the test passes with a warning. `dotnet test` doesn't print the warnings of passing tests. xUnit's own runner does, when the test executable is run directly, such as `tests/Maviray.Pdf.Tests/bin/Release/net10.0/Maviray.Pdf.Tests.exe -class Maviray.Pdf.Tests.Invoice.InvoiceGateTests`.

So renders are compared in CI's build and publish workflows, and nowhere else.

## Reading a failure

The failure lists each page that doesn't match, by document, page and renderer:

```
invoice, page 10, poppler: 1928 pixels differ, in the box at (113, 856), 964 × 2 pixels
```

The box is in pixels at 144 dpi, from the page's top left. A line can instead say:
- `no approved render`;
- `the render is W × H pixels, and the approved one W × H`;
- `the approved render <path> can't be read: <Pillow's error>`;
- `<document> has N pages, and <renderer> has approved renders of M`.

Each page that fails leaves two files in the `generated-pdfs` artifact of the run, under `Maviray.Pdf.Tests/bin/Release/net10.0/generated/Renders/<renderer>/`:
- `<document>-<page>.png`, the new render;
- `<document>-<page>-diff.ppm`, the pixels that differ in red over the new render in grey. It is written only when the approved render has the same size.

If the change isn't meant, fix the code. If it is, approve the new render.

## Approving a render

A render is approved in the pull request that changes the look, with the reason in that pull request's execution log.
1. **Download** the artifact of the failed run: `gh run download <run id> -n generated-pdfs -D <folder>`.
2. **Copy** each new render over the approved one, from `<folder>/Maviray.Pdf.Tests/bin/Release/net10.0/generated/Renders/<renderer>/<document>-<page>.png` to `tests/Maviray.Pdf.Tests/Renders/<renderer>/`. Copy only the `.png` files that failed. The `-diff.ppm` files stay out.
3. **For new PDFium renders of the colour sampler,** read `<folder>/Maviray.Pdf.Tests/bin/Release/net10.0/generated/ColourSamplerTests/*.pdfium.txt` first. Each line names an image and the largest difference between PDFium's pixels and Pillow's reading of the image file. PDFium's pixels fail nothing (RG-02), so write the figures in the execution log, and find out why any is above 3, poppler's tolerance, before approving.
4. **When the page count fell,** delete the approved renders of the pages that are gone.
5. **Push.** The next run compares every page with the new renders and passes.

## A new setup

A new Ubuntu snapshot date, a new pypdfium2 or a new runner comes in a pull request of its own, which changes nothing else (VR-03). So a renderer's change is never mistaken for the library's.
1. **Change the pin** in `install-pdf-validators`: the `SNAPSHOT` date, with the versions in `packages.txt` that the snapshot archive holds at that date, as the file's header says how to list; or `PYPDFIUM2`, with its wheel's `PYPDFIUM2_SHA256` from PyPI.
2. **Push.** Every gate test fails with the values that differ, and compares nothing.
3. **Write those values** into `setup.json`, and push. Each page whose render changed now fails and leaves its render.
4. **Approve** those renders as above, and push.

The first approval, in [P2.22](../../releases/0.6.0/execution-logs/2026-12-06-issue-110-rendering-checks.md), went this way from an empty manifest, so every page was approved.

## Limits

- **The runner's image** brings libraries that poppler draws with, such as FreeType and cairo. They aren't pinned, and change when GitHub updates the image. The install step prints their versions, so a render that changes with no change in the setup can be traced. If that happens often, the fallback in the spec's Risks is a container image pinned by its digest.
- **PDFium** brings its own FreeType inside pypdfium2's binary, so the image doesn't change it.
- **Hello world** is compared in PDFium only (VR-01).
