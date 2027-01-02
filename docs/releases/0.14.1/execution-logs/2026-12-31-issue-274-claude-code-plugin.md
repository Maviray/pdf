# #274 The Claude Code plugin: execution log

Issue [#274](https://github.com/Maviray/pdf/issues/274). Spec: [Claude Code plugin](../specs/2026-12-31-claude-code-plugin-design.md). Plan: [2026-12-31-issue-274-claude-code-plugin.md](../plans/2026-12-31-issue-274-claude-code-plugin.md).

- **Approval:** the maintainer approved the spec and the plan on 2026-12-31, with local commits, the public milestone v0.14.1, and #264 in it. The push and the pull request need a yes of their own.
- **The branch:** `feature/274-claude-plugin`, cut from `develop` at `a6762a3`, the merge of [#267](https://github.com/Maviray/pdf/pull/267).
- **How it was built:** the six trial tasks ran without the skill before any page was written. Each page's samples are code of the tests, and page mutants show that the tests of the pages can fail. One fresh reviewer read the whole branch at the end.
- **No file under `src/` changes.**

## 2026-12-31

- **The trial without the skill:** six fresh agents, one for each task of SK-08, on a scratch project with the five packages in a local feed. All six passed, and learned the API from the XML documentation in the package folder, one member at a time. So there was no failure to fix. The skill is a reference, which has to hold what the runs had to find out, and must not make a run worse.

- **Task 1, the manifest and the API page** (`5f409eb`):
  - **What was built:** `references/api.md`, 572 lines, written by `ApiPage` from the public API of the five packages. A method and its overload with a `Unit` share a line, namespaces are left out, and an enum is one line.
  - **Red, then green:** 7 of 7.
  - **The mutants:** a line taken from the page, and a method added to `Document`, both caught.
  - **Ruling: the page is made from the assemblies, not from the `PublicApi.txt` files,** so writing both in one run can't read a half-written file. Cost if wrong: none, since a test compares the two.
  - **Ruling: a base class stays in a type's heading, and interfaces and an enum's number type don't.** They say nothing to a caller here. Cost if wrong: a reader looks in the XML documentation.

- **Task 2, `SKILL.md` and how to install** (`509d155`):
  - **Red:** 10 of 15, without the page. **Green:** 16 of 16.
  - **The mutants:** 12 in the pages, all caught.
  - **`claude plugin validate`** passes. Its two warnings, no version and no icon, stay, as in the other libraries' plugins.
  - **Where the statements come from:** a scratch web application, in which `Save(Response.Body)` is refused and 200 requests at once pass; a feed with a made-up login, for where NuGet finds the login and which error a missing one gives; GitHub's documentation, for the kind of token; and the tags of this repository, for the versions table, whose 60 names were looked up in the listings of each release.
  - **Ruling: the test of the names also refuses a member of another type,** such as `Color.Red`, and tests pin ASCII, the languages of the code blocks and the licence's four free uses. Cost if wrong: a stricter test than the plan asked for.

- **Task 3, the reference pages** (`021e4d4`):
  - **What was built:** five pages, and 31 samples in five test classes, whose documents are checked with qpdf, poppler, PDFium and veraPDF.
  - **Green:** 52 of 52 in the ten classes. The samples' pages were looked at.
  - **The mutants:** 16 in the pages, all caught.
  - **Where the statements come from:** the XML documentation of each member, the code where that says nothing, and two scratch programs that try the edges.
  - **Ruling: a sample registers hyphenation patterns in a registry of its own.** In the default one, they would change the gate documents. Cost if wrong: none.

- **Task 4, the common mistakes and other libraries' names** (`22fc1ce`):
  - **What was built:** a table of 11 messages and 5 silent mistakes, and one of 19 rows for code that comes from another library.
  - **Red:** 13 of 16. **Green:** 31 of 31 in the four classes of the pages.
  - **The mutants:** 11 in the pages, all caught.
  - **The clean-room rule:** the names of another library come from its public documentation. No source code was read.
  - **Ruling: a name of another library is allowed only in the left column of its table.** Otherwise the skill could give `ShowEntire` as a name of this library, unnoticed. Cost if wrong: none.

- **Task 5, the trial with the skill** (`9f31392`):
  - **Twelve runs,** each in a fresh agent on `sonnet`: the six tasks once, and then twice more those three whose runs had named a gap. All twelve passed. The author built and ran each program again, except for the set-up task, which has none, and looked at every document. Trials 1 to 5 each read `SKILL.md` and the pages for their task, and none guessed a name.

    | Task | Without the skill | With the skill |
    | --- | --- | --- |
    | 1. Invoice | Passed. The totals were split at first, which the agent fixed | Passed, on the first build: 3 pages, 48,963.87 |
    | 2. Web endpoint | Passed: 2,000 requests, 64 at once | Passed, on the first build: 1,000 requests, 64 at once, and a 404 for an unknown number |
    | 3. Report | Passed: 15 pages, 39,016.72 | Passed three times: 16, 17 and 16 pages, 39,016.72 |
    | 4. Letter | Passed | Passed three times, each on the first build |
    | 5. E-invoice | Passed: veraPDF and Mustang accept it | Passed, on the second build: veraPDF and Mustang accept it |
    | 6. Installing | Passed, with what the agent found online | Passed three times |

  - **What the runs missed, and the pages say now:** an image can't be cropped; hyphenation, installed fonts and further image formats are packages of their own; what to do when the feed is set up already; that Dependabot has secrets of its own; what the licence doesn't allow; that each fault is reported once; and that a condition in a table's header is asked for each page.
  - **Not a gap:** the set-up runs found that 0.14.1 isn't released. It will be when this skill is on `main`.
  - **Ruling: the sentences added after the second round weren't tried again,** as they add facts that no run got wrong. Cost if wrong: a sentence that isn't clear yet.

- **Task 6, the rules and the records:**
  - `CONTRIBUTING.md` has a point under *Pull requests* and a section on the skill: how to rewrite the API page, where the samples live, and what the tests can't check.
  - **The suite:** 6,943 tests in Release on Windows, 6,941 passed and the 2 of the baseline skipped, `LinksToFilesAreRead` and `ANamedPipeDoesntHoldUpTheSearch`. The gate files keep their hashes, 20 of 20 and 22 of 22, as nothing under `src/` changes. The command that `CONTRIBUTING.md` gives for the API page was run, and changed nothing.

- **The review:** one fresh reviewer read the whole branch, now `aec0cae` to `f7ac08d`, and checked the pages against the source, partly with programs of its own. It found nothing critical, two important errors in the pages, and 18 minor points. Eight of those were wrong or incomplete statements, which the plan puts into the fix pass with the important ones. The other ten are left to the maintainer.
  - **Important: a table's first row on a page splits when it doesn't fit** (`layout.md`). The page said that only a row taller than a page is split. It now says which row splits, how to keep that one whole, and that rows joined by a `rowSpan` never split.
  - **Important: `dotnet nuget update source` stores the login in the account's own NuGet configuration, in clear text** (`installing.md`), and not in the project's file, as the page said. Task 2's trial of this command had only looked at the restore, not at the file. The page now gives the login to `dotnet restore` in the variable `NuGetPackageSourceCredentials_maviray`, which stores it nowhere. A restore from a feed with a made-up login passed that way, and changed neither file. This also mends the third minor point: the old command's `$FEED_USER` is empty in PowerShell, the shell of a Windows runner.
  - **The other statements:** two saves differ because of the date and the ID of a file, and `Deterministic()` makes them equal; GitHub refuses a fine-grained token, not every other token; `PageCount()` is the number of the run's last page; an attachment with a date of its own needs none of the document; `Path` takes `Rectangle` and `Ellipse` too; a missing section can be the fault of `PageNumberOf`; and 0.10.0 brought `Translate`, `FlipHorizontal` and `FlipVertical` too.
  - **Red, then green:** the new `SkillStatementsTests` holds six of these statements. Each test finds the sentence on its page and shows it with the library. With the changed tests of the silent mistakes, 8 failed before the pages were corrected, and 45 of 45 pass in the six classes of the pages.
  - **The set-up task again,** with the corrected page: passed. The workflow uses the variable.
  - **Ruling: the statements on tokens, on the 0.10.0 row and on `PageNumberOf` have no test of their own.** The first can't be tested without GitHub, and the names of the other two are checked like all names. Cost if wrong: such a sentence can become wrong unnoticed.
  - **The suite after the fixes:** 6,950 tests in Release on Windows, 6,948 passed and the same 2 skipped. The gate files keep their hashes, 20 of 20 and 22 of 22.

- **Eight of the review's minor points,** which the maintainer asked for:
  - **New on the pages:** a `Height` sends what doesn't fit to the next page; the library has no barcodes or QR codes; what stands in the place of another library's `Element` and `SemiBold`; an `IPageComponent` in the flow of the content never splits; the feed's login in a Docker build; how to ship font files with an application; and the licence's 90 days for a free user whose revenue reaches the limit, and its yearly confirmation.
  - **New tests:** `SkillStatementsTests` and `SkillMistakesTests` hold these statements. `SkillTablesTests` compares the lists of e-invoice profiles, `DiagnosticKind`, `ImageFit` and `NumberFormat` with the library's own.
  - **Red, then green:** 9 of 48 failed before the pages were changed, and 57 of 57 pass in seven classes of this folder. The four tests of the lists passed from the start, as the lists were right. So twelve faults were put into the pages, one at a time, and all were caught.
  - **Where the statements come from:** the pages on tables and text styles in that library's documentation, whose table of weights has `SemiBold`; Docker's documentation, for the secret and its `env` option; two scratch projects, for the font files, also published and started from another folder; and `LICENSE`.
  - **One more trial,** of a web shop in Docker with a font, a QR code and semi-bold totals, by a fresh agent: passed. It decoded the QR code from its PDF. It named two gaps, both closed: the 90 days are only for somebody who already uses the library free of charge, and `dotnet publish` in a Docker build restores again unless told not to.
  - **Not run:** the Docker build itself, as Docker doesn't run on the machine that this was built on.
  - **The suite before the last two corrections:** 6,962 tests in Release on Windows, 6,960 passed and the same 2 skipped. The gate files keep their hashes, 20 of 20 and 22 of 22.
  - **Ruling: three minor points stay as they are.** The names test accepts a method on the wrong receiver in prose, the versions table has no test, and this log names its sources in sentences, not in a table. Cost if wrong: a wrong receiver or a row for a new release can slip through, and a review has to look for it.

- **The rebase on `aec0cae`,** the merge of [#273](https://github.com/Maviray/pdf/pull/273): without conflicts. The commits that this log names are the rebased ones.
  - **The suite:** 7,028 tests in Release on Windows, 7,026 passed and the same 2 skipped. The gate files have the hashes that hold since #273, 20 of 20 and 22 of 22. The solution builds with no warning.
