# Contributing to Maviray.Pdf

Thank you for helping. Issues and pull requests are both welcome.

## Before you start

- **The licence is not open source.** Maviray.Pdf is source-available under the [Maviray.Pdf Licence](LICENSE). By opening a pull request you accept section 10 of the licence. You give Maviray the right to use your contribution in the library, including under commercial licences, and you confirm that you have the right to contribute it.
- **Discuss larger changes first.** Open an issue so we can agree on the approach before you write code. The [design document](docs/design/Maviray.Pdf-Design-Document.md) sets the scope and the architecture.

## Reporting issues

Report a bug with the smallest document that shows it:

- the C# code that builds the document;
- the generated PDF, if you can share it;
- the viewer and version in which it renders wrongly.

Use synthetic content only, never real customer documents.

## Branches and releases

- `develop` is the integration branch. `main` holds released versions only.
- Releases follow semantic versioning and are tagged `vX.Y.Z`. [Versions and packages](docs/versions-and-packages.md) explains how versions are calculated and how packages are published.

## Pull requests

- **Branch from `develop` and target `develop`.**
- **Every pull request is built and tested.** The *Build* check runs automatically, and it must pass before the pull request can merge. If this is your first contribution, the run waits until the maintainer approves it.
- **The maintainer approves every merge.** Merging into `develop` or `main` needs the maintainer's approval.
- **Sign your commits.** `develop` and `main` accept only signed commits, which GitHub marks as *Verified*.
- **Write the failing test first,** then the code that makes it pass. A change in behaviour needs a test that pins it.
- **Keep it focused.** Make one change per pull request, and put unrelated fixes in their own.
- **One type per file.** Each class, record, struct, enum and interface lives in its own file, named after the type. Don't use partial classes.
- **Keep the Claude Code skill in step.** A change to the public API, or to behaviour that the skill describes, updates the skill in the same pull request, and the review checks it: see [the Claude Code skill](#the-claude-code-skill).
- **Add no runtime dependencies.** The core package references no NuGet packages and no native libraries. Packages used only by tests are fine.

## Running the tests

Run `dotnet build` and `dotnet test` from the repository root.

The tests check every PDF they generate with tools we didn't write: `qpdf --check` for the file structure, and poppler's `pdftoppm` and `pdftotext` for rendering and text. They check the font parser against fontTools, and every image against Pillow's reading of it. They render pages with PDFium too, through pypdfium2, and read what Chrome's viewer would copy. These need `python3` or `python` on `PATH`. Install them to run these checks locally:

- Linux: `sudo apt-get install qpdf poppler-utils python3-fonttools python3-pil`, and `pip install pypdfium2==5.15.2`
- macOS: `brew install qpdf poppler`, and `pip install fonttools pillow pypdfium2==5.15.2`
- Windows: install qpdf and poppler, put their `bin` folders on `PATH`, and run `pip install fonttools pillow pypdfium2==5.15.2`.

The gate documents' renders are compared with approved ones in CI only, because they depend on the renderers' versions. The [rendering checks guide](docs/qa/guides/rendering-checks.md) says how, and how to approve a render.

They check PDF/A files with [veraPDF](https://verapdf.org), a Java program:

- Download [`greenfield-apps-1.28.2.jar`](https://repo1.maven.org/maven2/org/verapdf/apps/greenfield-apps/1.28.2/greenfield-apps-1.28.2.jar) from Maven Central. Its SHA-256 is `687d4d8bcfec48c9f7e931cf78ed061f1eeccfba55d4cdc000ba9b4d8aa46ce6`.
- Set `MAVIRAY_PDF_VERAPDF` to its path, and have Java 21 in `JAVA_HOME` or on `PATH`.
- veraPDF is under the GPL 3 or the MPL 2. The tests run it as a program, and it is part of no package.

They check e-invoices with [Mustang](https://www.mustangproject.org), another Java program:

- Download [`Mustang-CLI-2.26.0.jar`](https://repo1.maven.org/maven2/org/mustangproject/Mustang-CLI/2.26.0/Mustang-CLI-2.26.0.jar) from Maven Central. Its SHA-256 is `42d7868cb68264874a7b8cab4c3587b03b23ccc7cd72373da917f66758bb9736`.
- Set `MAVIRAY_PDF_MUSTANG` to its path. It runs on the same Java.
- Mustang is under the Apache License 2.0, and part of no package either.

A check whose tool isn't installed is skipped, with a message naming the tool. CI installs all six and sets `MAVIRAY_PDF_REQUIRE_VALIDATORS=true`, which turns a missing tool into a failure. Set it yourself to make sure nothing was skipped.

The generated PDFs and their renders are saved under the test output folder, in `generated/`, and CI uploads them as the `generated-pdfs` artifact of each pull request. The benchmark tests' documents are left out of it.

The parsers of fonts, JPEGs and PNGs are also fuzzed, in CI and by hand. The [fuzzing guide](docs/qa/guides/fuzzing.md) says how, and what to do with a finding.

The benchmarks compare the library with PDFsharp/MigraDoc, and CI checks that the library's scenarios allocate no more than their ceilings. The [benchmarks guide](docs/qa/guides/benchmarks.md) says how to run them, and how to set a ceiling when the build's step *Check the benchmark scenarios' allocations* fails.

## Unicode data

The text engine's Unicode tables are generated from the Unicode Character Database, version 16.0.0:

- **The data files** are in `tests/Maviray.Pdf.Tests/Text/Unicode/Data/16.0.0/`, gzip-compressed because the conformance files alone run to several megabytes, with the Unicode licence beside them. A test pins the checksum of each file.
- **The tables** in `src/Maviray.Pdf/Text/Unicode/` are generated by `tests/Maviray.Pdf.Tests/Text/Unicode/UnicodeTableGenerator.cs`. Don't edit them by hand: a test regenerates them and fails if a committed file differs. To rewrite them after changing the generator, run:

  ```bash
  MAVIRAY_PDF_WRITE_UNICODE_TABLES=true dotnet test --project tests/Maviray.Pdf.Tests --filter-class "Maviray.Pdf.Tests.Text.Unicode.UnicodeTablesTests"
  ```

  The generator lives in the test project, which builds the library first, so the library must compile at every step. To change the shape of a table, go in steps that each compile: make the generator write the new table beside the old one and regenerate, move the lookups in `src/Maviray.Pdf/Text/` to the new table, then remove the old one from the generator and regenerate again. If the tables stop compiling on the way, restore the committed ones with `git checkout -- src/Maviray.Pdf/Text/Unicode/`. Deleting them doesn't help, because the lookups need them.
- **Without ICU.** The text engine must give the same result on every platform, so it uses neither ICU nor culture data. CI runs the text tests a second time in invariant-globalization mode. To do the same locally:

  ```bash
  DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=true dotnet test --project tests/Maviray.Pdf.Tests --filter-namespace "Maviray.Pdf.Tests.Text" --filter-namespace "Maviray.Pdf.Tests.Text.*"
  ```

- **Allocations** are measured only in an optimized build, so run `dotnet test -c Release` to include that test.

## The sRGB profile

A PDF/A file carries an ICC profile, `src/Maviray.Pdf/Writer/sRGB.icc`, which the library holds as a resource. It is our own: `tests/Maviray.Pdf.Tests/Writer/SrgbProfileCalculator.cs` calculates it, and a test fails if the committed file differs. To rewrite it after changing the calculation, run the test with the variable set, then build and test again without it:

```bash
MAVIRAY_PDF_WRITE_ICC_PROFILE=true dotnet test --project tests/Maviray.Pdf.Tests --filter-class "Maviray.Pdf.Tests.Writer.SrgbProfileTests"
```

## The Claude Code skill

`plugins/maviray-pdf` is a plugin for Claude Code, with one skill for developers who use the library. It describes the latest release, because Claude Code reads it from `main`. The tests in `tests/Maviray.Pdf.Tests/Skill/` hold it to the library:

- **The API page,** `references/api.md`, is written from the public API. Don't edit it by hand. After a change to the API, rewrite it together with the API's listings:

  ```bash
  MAVIRAY_PDF_WRITE_PUBLIC_API=true dotnet test --project tests/Maviray.Pdf.Tests --filter-class "Maviray.Pdf.Tests.Fluent.PublicApiTests" --filter-class "Maviray.Pdf.Tests.Skill.ApiPageTests"
  ```

- **Every C# sample** is code of a test, between `// skill begin: <name>` and `// skill end: <name>`. Change it there, and copy it into the page. A test compares the two.
- **Every name** in code style must exist in the public API. Names of .NET, NuGet and other PDF libraries are listed in `SkillNamesTests`.
- **Every message** in the table of common mistakes is one that a test gets from the library.
- **What the pages say about behaviour** can't be tested in full. Check a new statement against the code or by a run, and update the pages that describe what you changed. A new feature is marked with its release where the pages describe it, such as "(from 0.15.0)", and gets a row in the table of versions in `references/installing.md`.

`SKILL.md` has at most 12,288 bytes, because Claude Code reads all of it whenever the skill is used. Details belong on the other pages.

## Test data and fonts

- Test data is synthetic. Never commit real customer documents.
- Fonts committed as test data must carry an open licence, such as the SIL Open Font License, with the licence file next to them.

## Clean-room rule

The public API deliberately has a shape that users of other PDF libraries know, so they can migrate easily. Some of those libraries are source-available, not open source, so our implementation must be clean-room:

- Don't read, copy or port the source code of a PDF library that isn't open source. Its public API and documentation are the only permitted references.
- Design decisions are recorded independently in this repository, starting with the design document.
