# Claude Code plugin: design

**Status:** approved, 2026-12-31. Release 0.14.1. Work item: [#274](https://github.com/Maviray/pdf/issues/274).

## Intent

A developer who uses Maviray.Pdf with Claude Code should get correct code the first time. They ask for an invoice, a letter or a report, and Claude writes it against the real API. Without help, Claude guesses. The library is too new for it to know, and the nearest thing it knows is another library, whose API has a similar shape and other names.

Every Maviray library teaches Claude its API in the same way: a plugin in the library's own repository, which the public marketplace [Maviray/claude-plugins](https://github.com/Maviray/claude-plugins) lists. This spec adds one here.

**The maintainer's calls, 2026-12-31:**
- The plugin lives in this repository, as in the other libraries.
- It has one skill, written from the specs and the public API. The specs themselves aren't copied into it.
- It ships as 0.14.1, a small release right after the fix for transparent PNGs ([#264](https://github.com/Maviray/pdf/issues/264)).

What isn't in that list is the author's call.

## What exists

- **The other plugins** (`maviray-material`, `maviray-grid`, `maviray-mapper`) each have a manifest and `skills/<skill>/SKILL.md`, with longer material in `references/`. The marketplace fetches them from their library's `main` branch.
- **The mapper's trial** ([its log](https://github.com/Maviray/mapper/blob/main/docs/releases/0.4.1/execution-logs/2026-12-03-issue-38-claude-code-plugin.md)) ran 13 tasks without the skill, and none failed: the agents found the README in the NuGet cache. Its reviewer then found about ten wrong statements in the finished skill, although every sample compiled. So here, tests also check the names and the error messages that the prose quotes.
- **The public API** is 460 lines in five `PublicApi.txt` listings, which a test compares with the assemblies.
- **The README's three samples** are compiled and run by `ReadmeExampleTests`, which checks that the README shows them word for word.

## Goals, non-goals, anti-goals

**Goals**
1. With the skill, Claude writes code that compiles and gives the document asked for, for the common tasks: invoices, letters and reports; tables; text and fonts; images; e-invoices and PDF/A; and installing the packages.
2. The skill is right for the release on `main`, and tests keep it right.

**Non-goals**
- A guide for contributors to this library.
- Teaching the formats behind it, such as how to create the XML of an e-invoice.
- Any change to the library. 0.14.1's packages differ from 0.14.0's only by #264.

**Anti-goals.** The work fails, even with every test green, if:
- the skill states something the library doesn't do;
- Claude has to load pages it doesn't need for a simple document.

## Approaches

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **One skill: a short main page, and reference pages by topic** | Every task starts with the same document and font set-up, and Claude reads further only where the task needs it | **Chosen** by the maintainer |
| Several skills, such as documents, e-invoices and images | Each would repeat the set-up, and an invoice would load three | Rejected |
| The specs, copied into the plugin | They record internal decisions release by release, later ones replace earlier ones, and they are far too long to load | Rejected |

## Decisions

**SK-01, the plugin.**
- **Folder:** `plugins/maviray-pdf/`, with `.claude-plugin/plugin.json` and `skills/maviray-pdf/`.
- **The manifest:**
  - `name` `maviray-pdf`, `displayName` "Maviray PDF";
  - `description` "Teaches Claude to create PDF documents with Maviray.Pdf: layout, tables, text and fonts, images, drawing, links and contents pages, PDF/A and Factur-X e-invoices, and the errors to expect.";
  - `author` Maviray with its GitHub URL, and `homepage` and `repository` this repository's URL;
  - `keywords` `pdf`, `invoice`, `e-invoice`, `factur-x`, `zugferd`, `pdf-a`, `dotnet`, `maviray`.
- **No `license` field:** the library's licence has no standard name to put there. `maviray-grid` leaves it out too. The marketplace's README names the licence.

**SK-02, the pages.** `SKILL.md` holds what every task needs, in at most 12 KB:
- what the library is, and where a project shows its installed version;
- the set-up: the packages, the font registration, `Document.Create`, and `Save` or `ToBytes`, with how a web application returns the file;
- one complete invoice: header, table, totals, page numbers;
- the rules that explain most surprises: a container takes one child, the order of a chain is the order from the outside in, a style function returns the new style, and the callback runs again on every save;
- a table from task to page, a table of common mistakes (SK-05), and a table for code moved from another library (SK-07).

The reference pages, in `references/`, each linked from `SKILL.md` with when to read it:

| Page | Covers |
| --- | --- |
| `layout.md` | Pages and page sets, columns, rows, spacing and borders, tables, page breaks and keeping together, components, page conditions, running totals, layers, transformations |
| `text.md` | Styles and spans, registering fonts, installed fonts, fallback families, paragraphs, hyphenation, inline elements |
| `images-and-drawing.md` | Images and how they fit, the add-on formats, TIFF pages, scaling down, the canvas, colours |
| `navigation.md` | Links, sections, headings and bookmarks, the contents page, page numbering |
| `e-invoices-and-pdf-a.md` | Factur-X and ZUGFeRD, attachments, PDF/A and what it refuses, metadata, the document's settings and diagnostics |
| `api.md` | Every public type and member (SK-03) |
| `installing.md` | The GitHub Packages feed and its token, on a developer's machine and in CI, the five packages, which release brought what, and the library's licence terms |

**SK-03, the API page is generated.** `api.md` is made from the five `PublicApi.txt` listings: each type with its members, without namespaces, with a method and its `Unit` overload on one line. That is about 16 KB. A test compares the page with the listings, and the variable that rewrites the listings rewrites the page too. So a change to the API can't pass the tests without a change to the page.

**SK-04, the samples run.** Each C# block in the plugin is a marked part of a test, and a test compares them line by line, both ways. The tests save each sample's document, check it with qpdf, and look for its text. What can't run there is written as a line of prose and tried in SK-08's trial instead: the return statement of a web application, and shell and configuration text.

**SK-05, the mistakes are real.** The table of common mistakes has a row for each mistake that a new user is likely to make. Where the library throws, the row quotes its message, and a test runs the mistake and finds the quoted words in the exception. Where it doesn't throw, the test pins what happens instead.

**SK-06, the names exist.** A test reads each method and type that the pages name in code style, and finds it in the listings. Names from .NET and the left column of SK-07's table are listed as exceptions, by name.

**SK-07, coming from another library.** A table gives this library's name for each common name of another library, such as `Flex` for `RelativeItem`, and names what has no counterpart. The design document says that the API is similar so that users can migrate easily. The table uses only that library's public API and documentation, which the clean-room rule allows.

**SK-08, the trial.** Fresh agents, on the model `sonnet`, do six tasks in a scratch project that has the packages from a local feed and no library source beside it:
1. an invoice of several pages, with a logo, a table, totals and page numbers, as a console program;
2. the same data returned as a PDF by an ASP.NET Core endpoint;
3. a report with headings, a contents page, links, and a subtotal carried from page to page;
4. a letter in German, justified and hyphenated, with a symbol that the main font lacks;
5. a Factur-X e-invoice from a given XML, with an attachment;
6. adding the packages to a project, for developers and CI, without running the restore.

Each runs once without the skill and once with it. **It passes** when the program compiles, uses only this library's API, and gives the document asked for, which is rendered and looked at. **With the skill, every task must pass.** A task that fails leads to a fix of the skill, and then runs twice more. The runs without the skill are recorded, and needn't fail: the maintainer wants the plugin for the same reason as the other libraries' (mapper, CP-10).

**SK-09, versions.**
- The skill describes the release it ships with. `installing.md` lists which release brought each main feature since 0.1.0, so that a project on an older version can tell.
- From 0.15.0 on, a new feature is marked "(from 0.15.0)" where the pages describe it.

**SK-10, it stays in step.** `CONTRIBUTING.md` asks that a change to the public API or to documented behaviour updates the skill in the same pull request, and that the review of a work item checks it. The work items P5.2 to P5.6 are the first under this rule.

**SK-11, release 0.14.1.**
- **It carries** #264 and this plugin. Neither changes the public API, so it is a patch release.
- **It is cut from `develop`** when both are merged, and before P5.2 merges, so that nothing unfinished is in it.
- **`release/v0.14.1` sets `next-version` to 0.14.1,** since `develop`'s 0.15.0 would make the merge into `main` release 0.15.0. The back-merge returns it to 0.15.0.
- **On the release branch, the README** gets a section "Claude Code skills", with how to install the plugin for a team or for yourself, and a row for `plugins/` in its repository layout.
- **#264's documents stay in the 0.15.0 folder,** where its decision IM-13 is, and 0.14.1's index links to them.

**SK-12, the marketplace.** After the release, a pull request into `develop` of Maviray/claude-plugins adds:
- the entry in `marketplace.json`, a `git-subdir` source with this repository's URL, `plugins/maviray-pdf` and `main`;
- the library in the marketplace's description, and in its README's tables, install examples, *Contributing* and *License*.

`claude plugin validate .` passes before it opens. Once the entry is on that repository's `main`, the plugin is installed in a scratch project, where a request for an invoice PDF must make Claude load the skill. Each pull request is the maintainer's to merge.

## Left to the builder

- The wording and order within the pages, and which samples they show.
- How the test classes are split, and the shape of the scratch project.
