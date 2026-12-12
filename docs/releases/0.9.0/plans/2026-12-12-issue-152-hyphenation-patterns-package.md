# P3.12 The hyphenation patterns package: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** a new package, `Maviray.Pdf.Hyphenation`, carries hyph-utf8's patterns for German, British and American English, Russian and Turkish, unchanged. `RegisterDefaultPatterns()` registers them, so text in those languages hyphenates with one line of setup.

**Architecture:**
- **The package** follows `Maviray.Pdf.Fonts.Default`. It depends on `Maviray.Pdf` at exactly its own version and embeds the five `.tex` files under their file names. `DefaultHyphenationPatterns.RegisterDefaultPatterns` is an extension method on `HyphenationRegistry`.
- **One set per process.** The first call reads and checks the five files with `HyphenationPatterns.FromTex`, and every call registers those same five objects. Each language's lookup table is therefore built once, when a document first needs it, and shared by every registry.
- **The core doesn't change.** No file under `src/Maviray.Pdf/` changes, so every document is written as before.

**Tech Stack:** .NET 10, C#; xUnit v3 on Microsoft.Testing.Platform; `dotnet pack` for the package checks; poppler and PDFium for the document's copy-out.

**Spec:** [P3 Hyphenation, paragraphs and spans](../specs/2026-12-08-p3-hyphenation-paragraphs-spans-design.md):
- HY-03, and NA-01's `RegisterDefaultPatterns()`;
- RG-01;
- the risk "the German file's size", whose times this item measures.

Work item [#152](https://github.com/Maviray/pdf/issues/152). Branch `feature/152-hyphenation-patterns-package`, cut from `develop` at `a2d3d25`, the merge of [#158](https://github.com/Maviray/pdf/pull/158). Worktree `scratchpad/w152`.

## Global Constraints

- **Nothing changes for any document** (RG-01). No file under `src/Maviray.Pdf/` changes. The ten gate files and the navigation sampler keep their SHA-256 values, which are 0.8.0's gate's: P3.6's list, and `31658a95…` for the sampler.
- **The pattern files are hyph-utf8's, byte for byte** (anti-goal: "the patterns package changes a pattern file"). The core carries no pattern data (anti-goal: "the core package carries pattern data").
- **The process rules hold:**
  - one type per file;
  - tests first;
  - `TreatWarningsAsErrors`;
  - XML docs on every public member;
  - `PublicApi.txt` lists the public API;
  - a test's source escapes every non-ASCII character;
  - clean-room.

  Each task ends with one commit, `#152 <summary>`, and the records are the last commit.
- **Review minors** go to the maintainer as deferred, with a question. Only critical and important findings enter the fix pass.
- **Tests run** through the scratchpad's `t35.sh`, with `WT` set to this worktree. The baseline on `a2d3d25`, in Release, passes 3,061 of 3,061.

## Rulings made while planning

These were measured with the library's own reader, `HyphenationPatterns.FromTex`, on a throwaway copy of `a2d3d25`, in Release. The files were downloaded from hyph-utf8's repository, `github.com/hyphenation/tex-hyphen`.

1. **Which release.** *The maintainer's call; this plan follows the recommendation.*
   - **The conflict:** HY-03 asks for "one tagged release". hyph-utf8's newest tag, `CTAN-2024.12.31`, holds German patterns of 2021-02-26. Its newest release, on CTAN on 2026-02-21, is commit `f813b21e7f3e7f6db811cac5899423b3607ad053`, which has no tag. That release holds the German patterns' "major update", of 2024-02-28: the file whose 270 KB the spec cites, and that P3.11's ruling 1 measured.
   - **The other four files** are the same in both.
   - **Recommended: the 2026-02-21 release.** The notices name it by its date and its commit. Task 3 amends HY-03's "one tagged release" to "one release of hyph-utf8, which the package's notices name by its date and its commit". The work item hasn't shipped, so the design is amended in place, with a dated note in its status line.
   - **With the tag instead,** only the German values change. They are given in brackets in ruling 2 and Task 1.
   - **Both sets** hyphenate every sample word in ruling 4 the same way.
2. **What the files hold:**

   | File | Bytes | Patterns | Exceptions | Longest pattern | Minimums | SHA-256 |
   | --- | --- | --- | --- | --- | --- | --- |
   | `hyph-de-1996.tex` | 274,609 [261,255] | 36,709 [35,056] | 0 | 12 | 2, 2 | `374ad1ce3263f8a2791ec070ef9b516c532dae64456f3fb656e617e8ae53a9d3` [`162ae879d2e61112bf7ab37b2bf47027e3df409f2641fb9b8cd6e6388c6d547d`] |
   | `hyph-en-gb.tex` | 58,474 | 8,527 | 8 | 8 | 2, 3 | `e95bb4ab350f620c41c231c4785d7bdb4f91949d3e631b30e08b3ead3c340a52` |
   | `hyph-en-us.tex` | 34,128 | 4,938 | 14 | 9 | 2, 3 | `f4ffcd96c5cbc886bdad23f95dcae8edc3cd3620eae62f7946eceda97c4e68f8` |
   | `hyph-ru.tex` | 68,421 | 7,021 | 184 | 7 | 2, 2 | `ce988fcc66e5e29d7474df5ab5b489d3f52a50ebccf570997f992d84221b922a` |
   | `hyph-tr.tex` | 5,744 | 597 | 0 | 5 | 2, 2 | `9243b6fc1426b07dae71c6136bd7d4a907e01a36ab6326f349ee6c310e6bb2b5` |

   - **Line endings:** each file is UTF-8, holds no CR, and ends in LF.
   - **The reader:** P3.11's reader takes all five without a change.
   - **The times,** for the risk "the German file's size":
     - checking the German file with `FromTex` took 5.5 to 6.9 ms and allocated 7.4 MB;
     - building its table took 13 to 22 ms and allocated 13.2 MB [10.7 MB];
     - every other file took under 2 ms for each step, once its code was warm.

     Task 3 measures them again on the package, and the log records them. No benchmark target covers them.
3. **One set per process.**
   - **How:** `DefaultHyphenationPatterns` holds the five `HyphenationPatterns` in one `Lazy<T>`, in thread-safe mode. The first call reads and checks them, and every call, on any registry, registers the same objects.
   - **Why:** each `HyphenationPatterns` builds its table once, and the German table allocates 13 MB. A `FromTex` on every call would build one German table per registry.
   - **The cost:** the five parsed files stay in memory for the rest of the process once any registry has them.
4. **The sample words,** as the package will give them:

   | Tag | Word | Points |
   | --- | --- | --- |
   | `de` | `Zahlungsbedingungen` | `Zah-lungs-be-din-gun-gen` |
   | `de` | `Straßenbahn` | `Stra-ßen-bahn` |
   | `en-GB` | `organisation` | `or-gan-isa-tion` |
   | `en` | `organization` | `or-ga-ni-za-tion` |
   | `ru` | `документация` | `до-ку-мен-та-ция` |
   | `tr` | `kitaplarımız` | `ki-tap-la-rı-mız` |
   | `tr` | `İstanbul` | `İs-tan-bul` |

5. **Registration order.** `RegisterDefaultPatterns` calls `Register` for `de`, `en-GB`, `en`, `ru` and `tr`, in that order. HY-02 says a later `Register` replaces an earlier one, which gives two consequences:
   - the package's patterns replace any the caller registered for those tags before the call;
   - patterns registered after the call replace the package's.

   The method's XML docs say so.
6. **Names and places:**
   - **The class:** `public static class DefaultHyphenationPatterns`, in namespace `Maviray.Pdf`, as `DefaultFonts` is. It sits in `src/Maviray.Pdf.Hyphenation/DefaultHyphenationPatterns.cs`.
   - **The files:** in `src/Maviray.Pdf.Hyphenation/Patterns/`, embedded with their file names as their resource names.
   - **The tests:** in `tests/Maviray.Pdf.Tests/HyphenationPackage/`. That keeps them apart from the core's `Text/Hyphenation/` tests, as `FontsDefault/` keeps the fonts package's tests apart.
7. **Line endings in git:** `.gitattributes` gives `src/Maviray.Pdf.Hyphenation/Patterns/*.tex` the rule `text eol=lf`, as `OFL.txt` has. The files hold no CR (ruling 2), so a checkout on any platform keeps hyph-utf8's bytes.
8. **The version pin** (the `PinMavirayPdfVersion` target) moves from the fonts package's project into a new `src/Directory.Build.targets`, which both add-on packages then share. `Maviray.Pdf` has no project reference, so the target changes nothing for it. `PackageTests` checks both pins.
9. **The notices:** `THIRD-PARTY-NOTICES.md` gains one `##` section per file, laid out as Noto Sans's is:
   - **Files:** the file and where it sits;
   - **Release:** hyph-utf8's release, by its date and its commit, and the file's own version line where it has one;
   - **Use:** compiled into `Maviray.Pdf.Hyphenation.dll`, unchanged;
   - **Copyright:** quoted from the file's header;
   - **Licence:**
     - the MIT text in full, for German and British English;
     - the American file's notice, quoted;
     - for Russian and Turkish, the LPPL's version, "or later", and the address the header gives: `https://latex-project.org/lppl/` and `https://latex-project.org/lppl/lppl-1-0.html`.

## Review Focus

1. **Patterns the caller registered before the call, or after it:** the package's replace the earlier ones, and the later ones replace the package's (Task 1).
2. **A Windows checkout with `core.autocrlf=true`:** the embedded files keep hyph-utf8's bytes. The hash test runs on Windows locally and on Linux in CI (Task 1).
3. **Regional tags:**
   - `de-AT`, `de-CH`, `en-US`, `en-AU`, `ru-RU` and `tr-TR` find the package's patterns;
   - `en-GB` finds the British patterns, not the American ones (Task 1).
4. **Many threads, each with a registry of its own, at once:** one set of patterns, and no exception (Task 1).
5. **The core's DLL and package hold no pattern data:** the DLL in Task 1, the package in Task 2.

---

### Task 1: The package and `RegisterDefaultPatterns`

**Files:**
- Create:
  - `src/Maviray.Pdf.Hyphenation/Maviray.Pdf.Hyphenation.csproj`, `DefaultHyphenationPatterns.cs` and `PublicApi.txt`;
  - the five files of ruling 2, in `src/Maviray.Pdf.Hyphenation/Patterns/`, downloaded from the commit of ruling 1;
  - `tests/Maviray.Pdf.Tests/HyphenationPackage/DefaultHyphenationPatternsTests.cs`.
- Modify:
  - `Maviray.Pdf.slnx` and `.gitattributes`;
  - `tests/Maviray.Pdf.Tests/Maviray.Pdf.Tests.csproj`;
  - `tests/Maviray.Pdf.Tests/Fluent/PublicApiTests.cs` and `HyphenationDocumentTests.cs`.

**Interfaces:**
- Consumes: P3.11's `HyphenationPatterns.FromTex(string, Stream)`, `HyphenationRegistry.Register` and its internal `Find(string)`, and `HyphenationCase.Lower` with `LiangPatterns.Points`, for the sample words.
- Produces: `public static HyphenationRegistry RegisterDefaultPatterns(this HyphenationRegistry registry)`, in `DefaultHyphenationPatterns`.

- [ ] **Step 1: the failing tests:**
  - **`DefaultHyphenationPatternsTests`:**
    - **`TheResourcesAreTheRecordedFiles`:**
      - the assembly's resource names, in order, are the five file names;
      - each resource's SHA-256 is ruling 2's (Review Focus 2).
    - **`TheFiveLanguagesAreRegistered`:** `Find(tag)!.Language` is `tag`, for `de`, `en-GB`, `en`, `ru` and `tr`.
    - **`RegionalTagsFindThePackagesPatterns`** (Review Focus 3): a theory of tag and expected `Language`:
      - `de-DE`, `de-AT` and `de-CH` give `de`;
      - `en-US` and `en-AU` give `en`;
      - `en-GB` gives `en-GB`;
      - `ru-RU` gives `ru`, and `tr-TR` gives `tr`.
    - **`EachLanguageHyphenatesASampleWord`:** ruling 4's table, with every non-ASCII character escaped. The word is lowercased by `HyphenationCase.Lower(word, tag)`, its `Points` are taken, and a `-` is put into the original word at each point.
    - **`ItReturnsTheRegistry`.**
    - **`EveryRegistryGetsTheSameObjects`:** two new registries' `Find("de")` are the same object (ruling 3).
    - **`EarlierPatternsAreReplacedAndLaterOnesWin`** (Review Focus 1):
      - `TestHyphenationPatterns.English`, registered before the call, is no longer `Find("en")`;
      - registered after the call, it is.
    - **`ManyThreadsShareOneSet`** (Review Focus 4): `Parallel.For(0, 8)`, each with a new registry, gives eight registries whose `Find("de")` is one object.
    - **`ANullRegistryThrows`:** `ArgumentNullException`.
    - **`TheCoreHoldsNoPatterns`** (Review Focus 5): `typeof(HyphenationPatterns).Assembly` has no resource ending in `.tex`. It passes at once, since it pins what the core already is.
  - **`PublicApiTests`:** an `InlineData("Maviray.Pdf.Hyphenation")`.
  - **`HyphenationDocumentTests.ThePackagesGermanPatternsHyphenateADocument`:**
    - **The document:** `Sample("de-DE", …)` with `new HyphenationRegistry().RegisterDefaultPatterns()`, holding `Zahlungsbedingungen` five times.
    - **The lines:** at least one line ends in U+00AD. Each such line's last word is one of `Zah`, `Zahlungs`, `Zahlungsbe`, `Zahlungsbedin` and `Zahlungsbedingun`.
    - **The copy-out:** `Joined(lines)` and PDFium's copy-out are each the five words, whole.
  - **Expected:** the build fails on the missing project and method.
- [ ] **Step 2: implement:**
  - **The project** is the fonts package's, without the pin (Task 2 moves it):
    - `PackageId` `Maviray.Pdf.Hyphenation`;
    - a `Description` that names the five languages and `RegisterDefaultPatterns()`;
    - `PackageTags` `pdf;hyphenation;maviray`;
    - a project reference to `Maviray.Pdf`;
    - `<EmbeddedResource Include="Patterns\hyph-*.tex" LogicalName="%(Filename)%(Extension)" />`.
  - **`.gitattributes`** by ruling 7.
  - **The method** by rulings 3 and 5. A missing resource throws `InvalidOperationException`, as `DefaultFonts` words it.
  - **The listing:** `PublicApi.txt` is written with the test's write variable, then read.
  - **The solution and the test project** gain the new project.
- [ ] **Step 3: the new tests pass, then mutants.** Restore and touch each mutant before the next. Each must turn a test red:
  - "American English registered as `en-US`";
  - "`FromTex` on every call";
  - "one byte of `hyph-tr.tex` changed".
- [ ] **Step 4: the suite passes,** in Release. The gate files and the sampler keep their hashes. `git diff --stat a2d3d25 -- src/Maviray.Pdf` is empty.
- [ ] **Step 5:** commit `#152 add the hyphenation patterns package`.

### Task 2: Packing, the notices and CI's list of packages

**Files:**
- Create: `src/Directory.Build.targets`; `tests/Maviray.Pdf.Tests/HyphenationPackage/NoticesTests.cs`.
- Modify:
  - `src/Maviray.Pdf.Fonts.Default/Maviray.Pdf.Fonts.Default.csproj`, whose pin moves out;
  - `tests/Maviray.Pdf.Tests/FontsDefault/PackageTests.cs`;
  - `THIRD-PARTY-NOTICES.md`;
  - `.github/workflows/build.yml` and `publish-nuget.yml`;
  - `docs/versions-and-packages.md`.

**Interfaces:**
- Consumes: Task 1's project and resources.

- [ ] **Step 1: the failing tests:**
  - **`PackageTests.ThePackagesPack`,** which replaces `BothPackagesPack`, packs the three projects:
    - **The hyphenation package's entries** hold `lib/net10.0/Maviray.Pdf.Hyphenation.dll`, `README.md`, `LICENSE` and `THIRD-PARTY-NOTICES.md`, and none ends in `.tex`.
    - **Its dependencies** are `[("Maviray.Pdf", "[9.9.9-pack]")]`.
    - **Its `THIRD-PARTY-NOTICES.md`** is byte for byte the repository's.
    - **The core's package** has no entry ending in `.tex` (Review Focus 5).
    - **The fonts package's checks** stay as they are.
  - **`NoticesTests`:**
    - **`EachFileHasItsSection`:** a theory of file, copyright and licence phrases. It finds the notices' `##` section that names the file in backticks. Whitespace is collapsed in all text compared.
      - **The copyright** is in the section, and in the resource's text once each line's leading `%` is removed:

        | File | Copyright |
        | --- | --- |
        | `hyph-de-1996.tex` | `Copyright (c) 2013-2024 Stephan Hennig, Werner Lemberg, Günter Milde, Sander van Geloven, Georg Pfeiffer, Gisbert W. Selke, Tobias Wendorf, Keno Wehr` |
        | `hyph-en-gb.tex` | `Copyright (C) 1992, 1996, 2005, 2016 Dominik Wujastyk, Graham Toal` |
        | `hyph-en-us.tex` | `Copyright (C) 1990, 2004, 2005 Gerard D.C. Kuiken` |
        | `hyph-ru.tex` | `Copyright (C) 1999-2003 Alexander I. Lebedev` |
        | `hyph-tr.tex` | `Copyright (C) 1987 Pierre A. MacKay, 2008, 2011 TUG` |

      - **The licence phrases** are in the section:
        - German and British English: `Permission is hereby granted, free of charge` and `THE SOFTWARE IS PROVIDED “AS IS”`;
        - American English: its whole notice, `Copying and distribution of this file, with or without modification, are permitted in any medium without royalty provided the copyright notice and this notice are preserved.`;
        - Russian: `LPPL`, `1.2 or later` and `https://latex-project.org/lppl/`;
        - Turkish: `LPPL`, `1.0 or later` and `https://latex-project.org/lppl/lppl-1-0.html`.
      - **The release** is in the section: `2026-02-21` and `f813b21e7f3e7f6db811cac5899423b3607ad053`.
  - **Expected:**
    - `ThePackagesPack` fails on the hyphenation package's dependency, `9.9.9-pack` without its brackets;
    - `EachFileHasItsSection` fails for want of the sections.
- [ ] **Step 2: implement:**
  - **The pin** moves by ruling 8.
  - **The notices** by ruling 9. The intro line stays.
  - **`build.yml`:** the XML docs check's loop gains `Maviray.Pdf.Hyphenation`.
  - **`publish-nuget.yml`:** the header comment names the three packages.
  - **`docs/versions-and-packages.md`,** with the status date 2026-12-12:
    - "the two NuGet packages" becomes the three, and both add-on packages depend on exactly `Maviray.Pdf`'s version;
    - the release row says the release attaches every package.
  - **actionlint** passes on both workflows.
- [ ] **Step 3: mutants,** each restored and touched before the next. Each must turn a test red:
  - "the pin target removed";
  - "the Turkish section without its LPPL address".
- [ ] **Step 4: the suite passes,** in Release, with every validator. The gate files and the sampler keep their hashes.
- [ ] **Step 5:** commit `#152 pack the patterns package with its notices`.

### Task 3: The times, the spec and the records

- [ ] **The times,** measured with a throwaway test in Release, which isn't committed:
  - the first `RegisterDefaultPatterns()` in a process, which reads and checks the five files;
  - the German table's first build;
  - the allocations of each;
  - a second call on a new registry.

  The log records them.
- [ ] **The spec,** if the maintainer keeps ruling 1's recommendation:
  - HY-03's "from one tagged release of hyph-utf8 that the package's notices name" becomes "from one release of hyph-utf8, which the package's notices name by its date and its commit";
  - the status line gains "; HY-03 amended 2026-12-12, in [#152](https://github.com/Maviray/pdf/issues/152)".
- [ ] **The log:** `docs/releases/0.9.0/execution-logs/2026-12-12-issue-152-hyphenation-patterns-package.md`, as P3.11's is written, with:
  - each task's red and green;
  - the mutants;
  - the times;
  - RG-01's comparison;
  - the review, every ruling, and the deferred minors.
- [ ] **The 0.9.0 index:**
  - #151's row: its minors were fixed in [#158](https://github.com/Maviray/pdf/pull/158), merged 2026-12-10 as `a2d3d25`;
  - #152's row: in review, with links to the plan and the log.
- [ ] **The #151 log's CI table:** #158's CI-record run, [48604697870](https://github.com/Maviray/pdf/actions/runs/48604697870), on `f31cced`:
  - it passed;
  - its install took 15 s, from Ubuntu's archive;
  - 3,087 of 3,087, and 443 of 443 without ICU;
  - the allocation guard within its ceilings: invoice 1,224,384 bytes, report 142,098,616, table 322,758,584, catalogue 617,932,120.
- [ ] **Commit** `#152 record the hyphenation patterns package`. The CI record follows the pull request's runs.
