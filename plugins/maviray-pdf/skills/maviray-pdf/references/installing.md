# Installing the packages

Read this to add the packages to a project, to set up its CI, or to check what an older version can do.

## The packages

| Package | Add it when |
| --- | --- |
| `Maviray.Pdf` | Always |
| `Maviray.Pdf.Fonts.Default` | The document uses Noto Sans, which `RegisterNotoSans()` registers. Without it, register your own font files |
| `Maviray.Pdf.Hyphenation` | Words are to be hyphenated in German, British or American English, Russian or Turkish |
| `Maviray.Pdf.Fonts.System` | A document uses fonts that are installed on the machine |
| `Maviray.Pdf.Images` | Images are WebP, GIF, BMP or TIFF files. JPEG and PNG need no package |

- They target `net10.0`. A project on an earlier .NET can't use them.
- All five have one version, and each add-on needs exactly its version of `Maviray.Pdf`. Upgrade them together.
- Before 1.0, any release may change the API.

## The feed

The packages are in the Maviray organisation's feed on GitHub Packages, not on nuget.org:

```text
https://nuget.pkg.github.com/Maviray/index.json
```

**GitHub asks for a login, although the packages are public:** a personal access token (classic) with the `read:packages`
scope. A fine-grained token doesn't work.

### 1. The project's `nuget.config`

Name the feed and map the packages to it. The file goes into the repository, so it holds no login.

```xml
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
    <add key="maviray" value="https://nuget.pkg.github.com/Maviray/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="nuget.org">
      <package pattern="*" />
    </packageSource>
    <packageSource key="maviray">
      <package pattern="Maviray.*" />
    </packageSource>
  </packageSourceMapping>
</configuration>
```

### 2. Each developer's login, once

Run this outside the repository, so that it goes into your own NuGet configuration. Inside, it fails, because the
repository's file has the name already. NuGet finds the login by the source's name, so keep the name `maviray`.

```bash
dotnet nuget add source https://nuget.pkg.github.com/Maviray/index.json --name maviray --username <github-user> --password <token>
```

On Linux and macOS, add `--store-password-in-clear-text`, since they can't encrypt the stored token. If your
configuration has a source `maviray` already, or the token is a new one, run `dotnet nuget update source maviray` with the
same `--username` and `--password`.

### 3. The login in CI

Keep a classic token with `read:packages` as a secret, and give the login to the restore in a variable:

```yaml
- run: dotnet restore
  env:
    NuGetPackageSourceCredentials_maviray: Username=${{ secrets.MAVIRAY_FEED_USER }};Password=${{ secrets.MAVIRAY_FEED_TOKEN }}
- run: dotnet build --no-restore
```

The variable's name ends with the source's name. NuGet reads it and stores it nowhere. The command of step 2 would store the
token in the configuration of the runner's own account, where it stays after the job on a machine of yours. A later step that
restores again needs the variable too.

GitHub gives no secrets to a workflow that a pull request from a fork starts, so its restore fails. A pull request from
Dependabot gets only the secrets that are stored for Dependabot, so store both there too if you use it.

**In a Docker build,** give the same variable to the restore as a secret. A build argument or an environment variable of
the image would stay in it. In the Dockerfile, after the line that copies the project files, `nuget.config` among them:

```dockerfile
RUN --mount=type=secret,id=maviray,env=NuGetPackageSourceCredentials_maviray dotnet restore
```

The Dockerfile's first line has to be `# syntax=docker/dockerfile:1`, since `env` needs version 1.10 of the syntax or later.
Give `dotnet publish` the option `--no-restore`, or it restores again, without the login. List `bin` and `obj` in
`.dockerignore`, so that a restore of your own machine isn't copied over that of the image. The CI step passes the variable on:

```yaml
- run: docker build --secret id=maviray,env=NuGetPackageSourceCredentials_maviray .
  env:
    NuGetPackageSourceCredentials_maviray: Username=${{ secrets.MAVIRAY_FEED_USER }};Password=${{ secrets.MAVIRAY_FEED_TOKEN }}
```

On your own machine, set the variable in the shell before the build, with your user name and token in the same form.

### 4. The packages

```bash
dotnet add package Maviray.Pdf
dotnet add package Maviray.Pdf.Fonts.Default
```

With central package management, the versions are in `Directory.Packages.props`, and the project's references have none.

### When the restore fails

| Error | Cause |
| --- | --- |
| `NU1301` with 401 (Unauthorized) | The login is missing or wrong, or is stored under another source name |
| `NU1101` | The feed isn't among the project's sources |
| `NU1100`, "PackageSourceMapping is enabled" | No source is mapped to `Maviray.*` |

## Which release brought what

Every release has what the earlier ones had. 0.7.0 wasn't published.

| Release | New |
| --- | --- |
| 0.1.0 | Pages, `Column`, `Row`, `Text`, borders and backgrounds, page numbers, fonts from `.ttf` files |
| 0.2.0 | `Conformance` for PDF/A, `EInvoice`, `Attachment` |
| 0.3.0 | `Table`, `KeepTogether`, `RequireSpace` |
| 0.4.0 | `Image`, for JPEG and PNG |
| 0.5.0 | `Component`, `ShowWhen`, `Tally`, `Layers` |
| 0.6.0 | `Canvas`, `Justify`, `Orphans`, `Widows`, fallback families in `FontFamily` |
| 0.8.0 | `Section`, `Link`, `Hyperlink`, `Heading`, `TableOfContents`, `PageNumberOf`, `PageNumbers`, `Kerning`, `Ligatures` |
| 0.9.0 | `Maviray.Pdf.Hyphenation`, `Hyphenate`, `Inline`, `ParagraphSpacing`, `FirstLineIndent`, `MaxLines`, `Superscript`, `Subscript`, `BackgroundColor`, `TextLineStyle` |
| 0.10.0 | `Rotate`, `TurnLeft`, `TurnRight`, `FlipHorizontal`, `FlipVertical`, `Translate`, `Scale`, `ShrinkToFit`, `AspectRatio`, `CornerRadius`, `Shadow`, `Wrap`, `Foreground`, `AutoHeight`, and text in columns, with `Columns` of a container |
| 0.11.0 | `Maviray.Pdf.Fonts.System`, fonts from `.otf` and `.ttc` files, `ReadFaces` |
| 0.12.0 | `FromCmyk`, `ObjectStreams`, colour profiles taken from images |
| 0.13.0 | `DownsampleImages` |
| 0.14.0 | `Maviray.Pdf.Images`, with `Tiff`, `PageCount` of a `TiffFile`, and `ExactPixels` |
| 0.14.1 | Nothing new. It fixes dark lines around transparent PNG files |
| 0.14.2 | Nothing new. It fixes layouts that lost content without an error, or failed at a page end |
| 0.15.0 | `List` |

The releases, with their notes: https://github.com/Maviray/pdf/releases

## The licence

**Tell the user about it when you add the package,** since it isn't an open-source licence. Use is free in these cases:

- Organisations with annual gross revenue below EUR 1,000,000.
- Individuals, for personal, non-commercial use.
- Registered charities and non-profits.
- A 30-day evaluation that doesn't go into production.

Everyone else needs a commercial licence, from devops@maviray.com. The revenue is that of the organisation together with
all its affiliates.

- An organisation that already uses the library free of charge when its revenue reaches the limit may go on for 90 days
  after the end of that financial year. After that, it needs a commercial licence.
- Maviray may ask, at most once a year, for a confirmation in writing that the free use applies.
- An application that includes the library must say so in its documentation or third-party notices.
- The licence doesn't allow passing the library on by itself or as the main value of another library, or offering it as a
  hosted service whose main purpose is to make PDF files.
- The PDF files it makes are the user's own, without restrictions.

This is a summary. The full text counts: https://github.com/Maviray/pdf/blob/main/LICENSE
