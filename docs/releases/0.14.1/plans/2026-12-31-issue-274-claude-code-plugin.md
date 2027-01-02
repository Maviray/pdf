# Issue 274: a Claude Code plugin that teaches the library: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking. The pages are written under superpowers:writing-skills.

**Goal:** `plugins/maviray-pdf/`, whose skill makes Claude write correct Maviray.Pdf code, with tests that fail when a page no longer matches the library.

**Architecture:**
- **The pages** are Markdown files in `plugins/maviray-pdf/skills/maviray-pdf/`. One of them, `references/api.md`, is generated from the `PublicApi.txt` listings.
- **The tests** are in `tests/Maviray.Pdf.Tests/Skill/`. They read the pages from the repository and check four things: the C# blocks are samples that run, the quoted messages are the library's, the names in the prose exist, and the API page equals the listings.
- **The trial** runs outside the repository, with packages packed locally.

**Tech Stack:** .NET 10, C#; xUnit v3 on Microsoft.Testing.Platform; qpdf and poppler through the existing validators; the Claude Code plugin format (`claude` 2.1.358).

**Spec:** [Claude Code plugin](../specs/2026-12-31-claude-code-plugin-design.md), decisions SK-01 to SK-12.

Work item [#274](https://github.com/Maviray/pdf/issues/274). Branch `feature/274-claude-plugin`, cut from `develop` at `a6762a3`. Worktree `scratchpad/w274`.

## Global Constraints

- **No file under `src/` changes.** Every gate file keeps its hash. If the library surprises the author, the skill describes what it does, and the maintainer hears of it.
- **Every statement comes from the code, its tests or a run,** never from memory, and never from memory of another library.
- **`SKILL.md`** is at most 12,288 bytes. Its `description` starts with "Use when", says when to use the skill and not how, and is under 1,024 characters.
- **Other PDF libraries:** only their public APIs and documentation are used (the clean-room rule in `CONTRIBUTING.md`).
- **The process rules hold:** one type per file; tests first; each check proved by a mutant that turns it red; no warnings; added lines ASCII, in the pages too.
- **Each task ends with one commit,** `#274 <summary>`.
- **The baseline** is the suite of [#273](https://github.com/Maviray/pdf/pull/273): 6,941 tests on Windows, 6,939 passed and 2 skipped, and 6,967 on Linux.

## Review Focus

1. **A project with an older package.** Expected: `installing.md` says which release brought what. Task 2, step 5 checks the table against the tagged listings.
2. **A web application.** Expected: fonts and image formats are registered once at startup, and each request saves its own document. `SKILL.md` says that saving is safe from many threads. Trial task 2 pins it.
3. **A mistake that doesn't throw.** Expected: the mistakes table names it as silent, with the way to notice it. Task 4 pins all five.
4. **A request that never names the library,** such as "add a PDF export" in a project that references it. Expected: the description triggers on it. Task 2 pins its words, and SK-12 checks it for real.
5. **An e-invoice whose XML disagrees with its pages.** Expected: the page says that the library reads only the profile, and that agreement is the caller's task. Task 3's review of the page checks it.

## Rulings made while planning

1. **The branch doesn't wait for #273,** since they share no file. It is rebased on `develop` before its first push, when #273 is merged. Cost if wrong: a small conflict.
2. **The API page's rules.** A prototype gave 16,228 bytes and 357 lines of members:
   - a section for each package, and in it one for each type, with the listing's first line as its heading;
   - namespaces are left out, and so are `static` and `this IContainer container` before an extension method;
   - a method and its overload with a `Unit` share a line, with the `Unit` in brackets: `IContainer Padding(double all[, Unit unit])`;
   - an enum's values are one line of names;
   - `Equals`, `GetHashCode`, `ToString` and the operators are left out.

   The page starts with these rules in two sentences, and says that the XML documentation beside each package's assembly has the details.
3. **Quoted messages are found while the tests run,** not copied. A probe of 30 mistakes on `a6762a3` gave the table in Task 4.
4. **The trial's agents run on `sonnet`,** as the mapper's did. A weaker reader shows what a page leaves unclear. Cost if wrong: a stronger model would have passed without a fix.
5. **`claude plugin validate` runs by hand,** not in the test suite, since CI doesn't have `claude`. Cost if wrong: a broken manifest is found at the marketplace step, before anyone gets it.

---

### Task 1: The manifest and the API page

**Files:**
- Create: `plugins/maviray-pdf/.claude-plugin/plugin.json`, with SK-01's values
- Create: `plugins/maviray-pdf/skills/maviray-pdf/references/api.md`, written by the test
- Create: `tests/Maviray.Pdf.Tests/Skill/ApiPage.cs`, `ApiPageTests.cs`

**Interfaces:**
- Produces: `internal static class ApiPage`, with `string From(IReadOnlyList<(string Package, IReadOnlyList<string> Lines)> listings)`.

- [ ] **Step 1: the failing tests.** `ApiPageTests`:
  - `AMethodAndItsUnitOverloadShareALine`, `AnExtensionMethodLosesItsContainer`, `AnEnumIsOneLine`, `EqualityMembersAreLeftOut`, `NamespacesAreLeftOut`: each gives `From` a listing of a few lines and compares the whole text;
  - `TheApiPageMatchesTheListings`: the committed page equals `From` of the five listings. With `MAVIRAY_PDF_WRITE_PUBLIC_API=true` it writes the page first.

  Expected: red, since neither the class nor the page exists.
- [ ] **Step 2: `ApiPage.From`,** by ruling 2. Expected: the five small tests pass.
- [ ] **Step 3: write the page** with the variable set, read it from top to bottom, and run the tests without it. Expected: green, and between 15 and 20 KB.
- [ ] **Step 4: a mutant.** Add a member to a listing's copy in a scratch worktree. Expected: `TheApiPageMatchesTheListings` fails and names the first line that differs.
- [ ] **Step 5:** commit `#274 add the plugin's manifest and its API page`.

### Task 2: The main page, installing, and the checks on every page

**Files:**
- Create: `plugins/maviray-pdf/skills/maviray-pdf/SKILL.md`, `references/installing.md`
- Create, in `tests/Maviray.Pdf.Tests/Skill/`: `SkillPages.cs`, `SkillPagesTests.cs`, `SkillSamplesTests.cs`, `SkillNamesTests.cs`, `SetUpSamplesTests.cs`

**Interfaces:**
- Consumes: Task 1's page and `RepositoryFiles.PathOf`, `Qpdf.Check`, `Poppler.ExtractText`, `GeneratedFiles.Save`.
- Produces:
  - `internal static class SkillPages`, with `IReadOnlyList<string> Paths`, `string Text(string path)`, `IReadOnlyList<(int Line, IReadOnlyList<string> Code)> Blocks(string path)` for the C# blocks, and `IReadOnlyDictionary<string, IReadOnlyList<string>> Samples()`;
  - the markers `// skill begin: <name>` and `// skill end: <name>`, which any `*SamplesTests.cs` in the folder may use.

- [ ] **Step 1: the failing tests.**
  - `SkillPagesTests`: the name and the description by the constraints; the description holds `PDF`, `invoice`, `e-invoice`, `report` and `Maviray.Pdf`; `SKILL.md` is within its size; every relative link leads to a file; `SKILL.md` links every reference page.
  - `SkillSamplesTests`: `EveryBlockIsASample` and `EverySampleIsShown`, line by line, without the common indentation.
  - `SkillNamesTests`: `EveryNameInThePagesExists`. A name is code in backticks that starts with a capital or a dot, or is followed by `(`. It is found in the listings, or in a list of exceptions in the test, each with its reason.
  - `SetUpSamplesTests`: `registration` and `invoice`. The invoice has 40 lines, so that it takes two pages. qpdf passes, and poppler reads the header, the total and "Page 2 of 2".

  Expected: red, since there are no pages.
- [ ] **Step 2: `SKILL.md`,** by SK-02, but for the two tables of Task 4.
- [ ] **Step 3: `installing.md`:** the feed, the token and `packageSourceMapping` from `docs/versions-and-packages.md`; the five packages and when each is needed; CI; and the licence's four free uses, quoted from the README, with the advice to tell the user about them when adding the package.
- [ ] **Step 4: green,** and `claude plugin validate plugins/maviray-pdf` passes. Its warnings go in the log.
- [ ] **Step 5: the versions table.** A throwaway script finds the first tag, from `v0.1.0` to `v0.14.0`, whose `PublicApi.txt` has each member. Expected: each row of the table agrees with it.
- [ ] **Step 6: mutants,** in scratch copies: a changed character in a sample; a marked sample that no page shows; a wrong method name in the prose; a dead link. Expected: each turns its own test red.
- [ ] **Step 7:** commit `#274 add the skill's main page and how to install`.

### Task 3: The reference pages

**Files:**
- Create, in `references/`: `layout.md`, `text.md`, `images-and-drawing.md`, `navigation.md`, `e-invoices-and-pdf-a.md`
- Create, in `tests/Maviray.Pdf.Tests/Skill/`: `LayoutSamplesTests.cs`, `TextSamplesTests.cs`, `ImageAndDrawingSamplesTests.cs`, `NavigationSamplesTests.cs`, `EInvoiceAndPdfASamplesTests.cs`

**Interfaces:**
- Consumes: Task 2's markers and checks, `RegisteredImageFormats.Register`, `TestImages`, `InvoiceXmlSample`, `VeraPdf`.

- [ ] **Step 1: the samples, as failing tests.** Each saves its document, passes qpdf, and pins the fact in the last column:

  | Page | Samples | What their tests pin |
  | --- | --- | --- |
  | `layout.md` | `page-sets`, `rows-and-columns`, `table`, `keep-together`, `component`, `page-conditions`, `running-subtotal`, `watermark`, `columns` | the page sizes and count; the header repeated on page 2; a kept block on one page; the subtotal of page 1 and the amount carried to page 2 |
  | `text.md` | `spans`, `own-fonts`, `installed-fonts`, `fallback`, `justified-and-hyphenated`, `paragraphs`, `inline` | the fonts that poppler lists; a word broken by its patterns; the symbol taken from the fallback |
  | `images-and-drawing.md` | `image`, `image-formats`, `tiff-pages`, `downsample`, `canvas` | the images that poppler lists, with their sizes; one page for each page of the TIFF |
  | `navigation.md` | `links`, `contents`, `page-numbers` | the outline, the contents' page numbers, and Roman numbers before Arabic ones |
  | `e-invoices-and-pdf-a.md` | `e-invoice`, `attachment`, `pdf-a`, `metadata`, `diagnostics` | veraPDF passes 2b and 3b; the attachments' names; one diagnostic for a missing glyph |

  `installed-fonts` scans a folder of test fonts, since a machine's own fonts differ. Expected: `EverySampleIsShown` is red.
- [ ] **Step 2: the pages.** Each starts with what it covers. Rules and defaults come first, then the samples, then limits. The author reads the code or the test behind each statement, and notes both in the log's table of sources.
- [ ] **Step 3: green,** with Task 2's checks on the new pages.
- [ ] **Step 4:** commit `#274 add the skill's reference pages`.

### Task 4: Common mistakes, and coming from another library

**Files:**
- Modify: `SKILL.md`
- Create: `tests/Maviray.Pdf.Tests/Skill/SkillMistakesTests.cs`

- [ ] **Step 1: the failing test.** `EachMessageIsTheLibrarys`: each case makes the mistake, checks the exception's type, and finds the quoted words both in its message and in `SKILL.md`. `EachSilentMistakeIsSilent` pins what happens instead.

  | Mistake | What happens |
  | --- | --- |
  | No font registered | `LayoutException`: "isn't registered, and no family is registered" |
  | A family that isn't registered | `LayoutException`: "The registered families are" |
  | Two children in one container, also after `Padding` on a line of its own | `InvalidOperationException`: "a container takes one child" |
  | `Content()`, `Header()` or `Footer()` called twice | `InvalidOperationException`: "each slot takes one call" |
  | Cells before the columns | `InvalidOperationException`: "call Columns before Cell" |
  | A fixed height that no page can hold | `LayoutException`: "it can never fit" |
  | Fixed row items wider than the page | `LayoutException`: "its fixed and auto items and spacing need" |
  | A link to a section that isn't drawn | `LayoutException`: "is drawn in the document" |
  | A WebP, GIF, BMP or TIFF without the package | `NotSupportedException`: "call ImageFormats.Register() once" |
  | A symbol the font lacks, under PDF/A | `LayoutException`: "PDF/A doesn't allow .notdef" |
  | A CMYK colour under PDF/A | `LayoutException`: "doesn't allow the CMYK colour" |
  | A symbol the font lacks, without PDF/A | **Silent:** the font's sign for a missing glyph is drawn. `OnDiagnostic` reports `MissingGlyph` |
  | A style function that drops its result: `style => { style.FontSize(12); return style; }` | **Silent:** the style doesn't change |
  | `Hyphenate()` without registered patterns or a language | **Silent:** words stay whole |
  | `Background` before or after `Padding` | **Silent:** the first call is the outer one |
  | Data read inside the callback | **Silent:** it is read again on every save |

- [ ] **Step 2: the mistakes table,** each row with its fix. Expected: green.
- [ ] **Step 3: the table of another library's names,** at most 20 rows, from its documentation: page set-up, rows and table columns, page numbers, sections and links, borders and lines, keeping together, output and components, and what has no counterpart. `SkillNamesTests` checks this library's column. Expected: green, and `SKILL.md` is within its size.
- [ ] **Step 4:** commit the common mistakes and the table of names.

### Task 5: The trial

**Files:** all in `scratchpad/plug/bed`; the skill's pages where a run shows a gap.

- [ ] **Step 1: the test bed.** `dotnet pack -c Release -p:Version=0.14.1-local.1` into `feed/`; a `nuget.config` with its own packages folder, and `Maviray.*` mapped to that feed; a console and a web template, each with a logo, a data file, a symbol font and the e-invoice's XML; and one copy for each run. Expected: both templates build.
- [ ] **Step 2: the prompts,** SK-08's six tasks, each one paragraph in a user's words that names the data file and what the document must show. Every prompt says: work only in this folder, don't open other repositories on this disk, build it, run it, and report what was unclear. The runs with the skill add that `SKILL.md` is to be read first, with the pages it points to.
- [ ] **Step 3: twelve runs,** six without the skill and six with it, each in a fresh agent on `sonnet`, up to six at a time. Each is built, run and read by the author, and its pages are rendered and looked at. Expected with the skill: six passes. A run that opens this repository is void and runs again.
- [ ] **Step 4: close the gaps.** A run that fails, or reports something unclear, leads to a fix in the pages. Its task then runs twice more. Expected: both pass. What is still open after two rounds goes to the maintainer.
- [ ] **Step 5:** commit `#274 close the gaps that the trial found`, if a page changed.

### Task 6: The rules and the records

**Files:**
- Modify: `CONTRIBUTING.md` (a point under *Pull requests*, by SK-10, and how to rewrite the API page), `docs/README.md` (the `plugins/` folder's tests in one line, and the current release)
- Create: `docs/releases/0.14.1/README.md`, with rows for #264 and #274, and `docs/releases/0.14.1/execution-logs/<date>-issue-274-claude-code-plugin.md`

- [ ] **Step 1: the full suite,** by `suite.sh` for this worktree, and the gate files. Expected: the baseline and the new tests, with the hashes unchanged.
- [ ] **Step 2: the records.** The log has each task's red and green runs, the mutants, the sources behind the statements, the trial's twelve results with and without the skill, and every ruling.
- [ ] **Step 3:** commit `#274 keep the skill in step with the API, and record the work`.

### The final review

One fresh reviewer, on the most capable model, reads the whole branch. It checks the statements in the pages against `src/` by reading and by probes, since the mapper's review found its errors there. Critical and important findings, and every wrong statement, enter one fix pass. Other minors go to the maintainer, with a question. The push and the pull request need the maintainer's yes.

## At the release (not part of this branch)

- **On `release/v0.14.1`:** `next-version` 0.14.1, the README's "Claude Code skills" section and its layout row, and the release build's suite (SK-11).
- **After it:** the back-merge, and the marketplace's pull request with its check in a scratch project (SK-12).
