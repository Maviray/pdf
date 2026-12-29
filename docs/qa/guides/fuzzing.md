# Fuzzing the parsers

Status: 2026-12-29

The library reads files that come from its users: TrueType and CFF fonts, JPEGs and PNGs, and with the `Maviray.Pdf.Images` package WebPs, GIFs, BMPs and TIFFs. Their parsers are fuzzed, coverage-guided, by [SharpFuzz](https://github.com/Metalnem/sharpfuzz) and libFuzzer, through the driver [libfuzzer-dotnet](https://github.com/Metalnem/libfuzzer-dotnet). This guide describes how that runs and what to do with a finding. The decision behind it is IM-09 in the [P2 Images spec](../../releases/0.4.0/specs/2026-12-03-p2-images-design.md).

## The contract

A file is accepted, or refused with `InvalidDataException` or `NotSupportedException`. Anything else is a finding: another exception, a crash, more than 10 seconds or more than 2 GB on one file.

- **An image** is accepted when the call reads it and a one-page document that draws it is written. Only the read may refuse it. A profile is never the reason an image is refused: one that can't be used is ignored, and a kept one must pass the checks of IC-02 in the [P4 spec](../../releases/0.12.0/specs/2026-12-21-p4-object-streams-colour-design.md) and of IC-06 in the [P4 image downsampling spec](../../releases/0.13.0/specs/2026-12-24-p4-image-downsampling-design.md).
  - **A JPEG** is then decoded, as downsampling decodes it (JD-01 in the same spec). The decoder gives its samples, whose rows are all read, or one reason why it doesn't decode; a JPEG that doesn't is accepted all the same, because a document takes it as it is. Both, neither, or an exception is a finding.
  - **It is also written in a document that scales it down** to half the pixels of its larger side (DS-07). A JPEG that decodes must raise no `ImageNotDownsampled` diagnostic, unless it is over the memory limit, and one that doesn't decode must raise one, with the decoder's reason. Anything else is a finding. One of 1 by 1 pixels has nothing to scale, so it raises none.
  - **A WebP, a GIF, a BMP or a TIFF** is read by the images package, which the target registers first. It is decoded when it is read, or, for a lossy WebP, checked for all that can be damaged in it, so a document that scales it down, as a JPEG's does, must raise no `ImageNotDownsampled` diagnostic. A few bytes of a BMP can hold 268 million pixels, and of a WebP 89 million, and writing them would take the fuzzer's time without reaching new code. So one of more than 16,777,216 pixels is only read, and one of more than 4,194,304 isn't written scaled down. A lossy WebP is written both ways again with `ExactPixels`, up to the same sizes.
  - **A TIFF page of JPEGs** is decoded when it is read, or goes in as it is (TF-05). A decoded one is written both ways again with `ExactPixels`, as a lossy WebP is. One that goes in as it is isn't decoded by the read, so it is checked as a JPEG is: scaled down, it must raise `ImageNotDownsampled` with the decoder's reason when it doesn't decode, and none when it does.
  - **A TIFF's pages** are counted first, as `TiffFile.PageCount` counts them, and the count may refuse the file. Then the first four are each read and written as an image of its own, the first drawn with `Image` and the others with `Tiff`: a chain can have thousands. The file is accepted when one of them is.
- **A font** is accepted when it loads, its layout tables shape a fixed text, every lookup works, and a subset of all its glyphs builds. A damaged glyph may refuse the subset. A damaged layout table is ignored, not refused, so it can't refuse the font; what its lookups give is checked instead.
  - **A file's faces** are listed first, as `FontRegistry.ReadFaces` lists them, and the listing may refuse the file. A single font it refuses must not load. A collection's refusal isn't checked, since the listing refuses a collection for any face's directory, and a face loads without reading the others. Then the first four faces load, each as a font: a collection may list one face many times. A face that loads must be what its listing says: no reason to refuse it, no damage, and the font's family, PostScript name, registered weight and style. A face that loading refuses as unsupported must be listed with that reason, save the `CFF ` table's own refusals, which the listing doesn't read. The file is accepted when one face loaded at least, and each that loaded was. A listing that breaks this is a finding.
  - **A font with CFF outlines** builds its glyphs' programs in place of the subset: each glyph's alone, then the CID-keyed program a document embeds, of every glyph in glyph order. The glyphs built alone spend one budget, the one the embedded program's call has, so a font crafted for every glyph to read the most takes no longer than that call, not a call's time for each glyph. A damaged glyph, or one whose program computes values, may refuse them. A glyph's program that builds must be at most 65,535 bytes, call and return from no subroutine, and end with its one `endchar`, read token by token. The embedded program that builds must read back as a CID-keyed CFF table of every glyph, with no global or local subroutines and no more Font DICTs than its source. A program that breaks either is a finding.

## Where it lives

| What | Where |
| --- | --- |
| The harness, which hands each input to one target | `tests/Maviray.Pdf.Fuzz`, outside the solution and never packed |
| The targets `font`, `jpeg`, `png`, `webp`, `gif`, `bmp` and `tiff`, and the contract | `tests/Maviray.Pdf.Fuzz/FuzzTargets.cs`, which the test project compiles too |
| The corpus: seeds (`seed-*`) and findings (`finding-*`) | `tests/Maviray.Pdf.Tests/Fuzz/Corpus/<target>` |
| The replay of every corpus file, in every build | `FuzzCorpusTests` |
| The CI runs | `.github/workflows/fuzz.yml` |

- **The `png` target** puts every chunk's CRC right before it reads, so the fuzzer's changes reach the data.
- **SharpFuzz's version** is in `Directory.Packages.props`. The workflow installs the `SharpFuzz.CommandLine` tool at the same version.
- **The driver** is a release asset of libfuzzer-dotnet, tag `v2025.05.02.0904`. The workflow pins its SHA-256.

## How the workflow runs

- **When:**
  - on a pull request into `develop` or `main` that changes `src/Maviray.Pdf/Fonts/**`, `src/Maviray.Pdf/Imaging/**`, `src/Maviray.Pdf.Images/**`, the harness, the corpus or the workflow, for an hour per target;
  - weekly, on Sundays at 03:00 UTC, for 30 minutes per target;
  - by hand, from Actions → Fuzz → Run workflow, for 1 to 300 minutes per target.

  GitHub runs the weekly and the manual runs only from the default branch, `main`.
- **How:** the seven targets run side by side on `ubuntu-latest`. Each job does the following:
  1. builds the harness in Release;
  2. instruments `Maviray.Pdf.dll` and `Maviray.Pdf.Images.dll`;
  3. downloads the driver and checks its hash;
  4. fuzzes a copy of its target's corpus folder with `-timeout=10` and `-rss_limit_mb=2048`.

  The driver starts the harness as a child process, which its memory limit can't see. So the harness's heap has its own limit, `DOTNET_GCHeapHardLimit=0x80000000` (2 GiB). Past it, the harness throws `OutOfMemoryException`, which is a finding.
- **A finding** fails its job, and its input is uploaded as the artifact `fuzz-findings-<target>`. The file is `crash-<hash>` for an exception or a crash, and `timeout-<hash>` for a hang. The job's log shows the exception.
- **The job isn't a required check.** A finding it reports is fixed before the pull request merges.

## Running a target locally

This works on Linux and on Windows, in Git Bash. Keep the work folder outside the repository. Instrumenting changes the two DLLs in the harness's Release output in place, so instrument again after every build.

```bash
FUZZ=~/maviray-fuzz
OUT=tests/Maviray.Pdf.Fuzz/bin/Release/net10.0
TARGET=png   # or font, jpeg, webp, gif, bmp, tiff

dotnet build tests/Maviray.Pdf.Fuzz -c Release
dotnet tool install SharpFuzz.CommandLine --version 2.3.0 --tool-path "$FUZZ/tools"   # once
"$FUZZ/tools/sharpfuzz" "$OUT/Maviray.Pdf.dll"
"$FUZZ/tools/sharpfuzz" "$OUT/Maviray.Pdf.Images.dll"

mkdir -p "$FUZZ/corpus-$TARGET" "$FUZZ/findings"
cp tests/Maviray.Pdf.Tests/Fuzz/Corpus/$TARGET/* "$FUZZ/corpus-$TARGET/"
```

Then download the driver, once, from the [release](https://github.com/Metalnem/libfuzzer-dotnet/releases/tag/v2025.05.02.0904), and check its SHA-256:

| System | Asset | SHA-256 |
| --- | --- | --- |
| Linux | `libfuzzer-dotnet-ubuntu` | `c2c2a90d94c409a4af339a0d4f244e0442c5a5d249be0f1252ba07871f285958` |
| Windows | `libfuzzer-dotnet-windows.exe` | `17af5b3f6ff4d2c57b44b9a35c13051b570eb66f0557d00015df3832709050bf` |

Run it for 10 minutes. On Linux:

```bash
DOTNET_GCHeapHardLimit=0x80000000 "$FUZZ/libfuzzer-dotnet-ubuntu" \
  --target_path="$OUT/Maviray.Pdf.Fuzz" --target_arg=$TARGET \
  -max_total_time=600 -timeout=10 -rss_limit_mb=2048 \
  -artifact_prefix="$FUZZ/findings/" "$FUZZ/corpus-$TARGET"
```

On Windows, run `libfuzzer-dotnet-windows.exe` with the same options, and give it the harness as a Windows path: `--target_path="$(cygpath -w "$OUT/Maviray.Pdf.Fuzz.exe")"`.

The two-dash options, `--target_path` and `--target_arg`, are the driver's. The one-dash options are libFuzzer's own. libFuzzer prints `cov:` and `ft:` as it finds new paths, and `Done N runs` at the end. The harness runs only under the driver: run on its own, it takes its target's name for an input file.

## Fixing a finding

1. **Get the input:** download the artifact `fuzz-findings-<target>` from the failed run.
2. **Reproduce it:** give the driver the file in place of a corpus folder. It runs the file once, prints the exception, and exits with 77:

   ```bash
   "$FUZZ/libfuzzer-dotnet-ubuntu" --target_path="$OUT/Maviray.Pdf.Fuzz" --target_arg=$TARGET crash-<hash>
   ```

3. **Minimise it:** add `-minimize_crash=1 -runs=10000 -exact_artifact_path=<minimised file>` to that command. For a timeout, add `-timeout=10` as well, so the minimised file still hangs.
4. **Add it to the corpus** as `tests/Maviray.Pdf.Tests/Fuzz/Corpus/<target>/finding-<target>-<what it shows>`. `EveryFileKeepsTheContract` now fails with the finding's exception: that is the red test.
   - The replay doesn't time a file. A timeout finding needs a timing test of its own.
   - The replay has no heap limit, so an `OutOfMemoryException` finding may pass it, refused only after it allocated too much. Such a finding needs an allocation test of its own, as #131's `RowsTheDataCantHoldAreRefusedBeforeTheyAreAllocated` is.
5. **Fix the parser.** Watch the test pass, run the whole suite, and commit, one commit per finding. A font fix doesn't change any font that loads today, so the fonts and text gate files keep their hashes (IM-10).

## The seeds

- The damage tests' files, from their builders, two of them CFF fonts, one name-keyed and one CID-keyed;
- three real JPEGs from the test images;
- two images with colour profiles beside the damage tests' two: `cmyk-adobe.jpg` with a CMYK press profile in `ICC_PROFILE` segments of 4,096 bytes, and a palette PNG with Display P3;
- five JPEGs for the decoder: a sequential one with restart markers, a progressive one with two refinements, a YCCK one and a grey progressive one, each of 24 by 16 pixels from the tests' own encoder, and a real 4:2:0 photo-like texture;
- a PNG whose zlib header asks for a preset dictionary;
- nine WebPs, four of them lossy, four GIFs, six BMPs and twelve TIFFs, the damage tests' files, each under 1 KB, one real image of each format, and a second TIFF, of fax data. The seeds of these four are under 4 KB, so the fuzzer's own files stay small, and with them the images it makes;
- the four Noto Sans test fonts;
- DejaVu Sans, for its legacy `kern` table, which no Noto Sans face has;
- Noto Serif Regular, a name-keyed CFF font, and the cut Noto Sans CJK SC, a CID-keyed one;
- two collections: one of the damage tests' fonts, a TrueType face and a CFF face, and `NotoSerif.otc`, the test collection of Noto Serif Regular and Bold. The other test collection, `DejaVuSans.ttc`, is larger than the driver's 1 MiB, so it isn't a seed.

`TheSeedsAreTheBuildersFiles` checks each seed byte for byte against its source. When a builder changes, write the seeds again with:

```bash
MAVIRAY_PDF_WRITE_FUZZ_SEEDS=true dotnet test tests/Maviray.Pdf.Tests -- --filter-method "Maviray.Pdf.Tests.Fuzz.FuzzCorpusTests.TheSeedsAreTheBuildersFiles"
```

No corpus file may be larger than 1 MiB, the most the driver takes. `EveryFileFitsTheDriver` checks that.
