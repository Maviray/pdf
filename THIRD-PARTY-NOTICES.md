# Third-party notices

Maviray.Pdf includes the third-party files listed here. Each is under its own licence, not the Maviray.Pdf licence (see §6 of [LICENSE](LICENSE)).

## Noto Sans

- **Files:** `NotoSans-Regular.ttf`, `NotoSans-Bold.ttf`, `NotoSans-Italic.ttf` and `NotoSans-BoldItalic.ttf`, in [`src/Maviray.Pdf.Fonts.Default/Fonts/`](src/Maviray.Pdf.Fonts.Default/Fonts/).
- **Version:** 2.015, the static hinted TrueType fonts from the [NotoSans-v2.015 release](https://github.com/notofonts/latin-greek-cyrillic/releases/tag/NotoSans-v2.015) of the Noto project.
- **Use:** compiled into `Maviray.Pdf.Fonts.Default.dll` as embedded resources. The `Maviray.Pdf.Fonts.Default` package carries `OFL.txt` beside it.
- **Copyright:** Copyright 2022 The Noto Project Authors (https://github.com/notofonts/latin-greek-cyrillic).
- **Licence:** SIL Open Font License, Version 1.1. The full text is in [`OFL.txt`](src/Maviray.Pdf.Fonts.Default/Fonts/OFL.txt), next to the fonts.

## Unicode Character Database

- **Files:** `UnicodeData.txt`, `CompositionExclusions.txt`, `DerivedCoreProperties.txt`, `LineBreak.txt`, `EastAsianWidth.txt`, `emoji-data.txt`, `NormalizationTest.txt` and `LineBreakTest.txt`, gzip-compressed in [`tests/Maviray.Pdf.Tests/Text/Unicode/Data/16.0.0/`](tests/Maviray.Pdf.Tests/Text/Unicode/Data/16.0.0/), with the licence beside them as `license.txt`.
- **Version:** 16.0.0, from [https://www.unicode.org/Public/16.0.0/ucd/](https://www.unicode.org/Public/16.0.0/ucd/).
- **Use:** The Unicode tables compiled into `Maviray.Pdf.dll` are generated from these files. The generated sources are in [`src/Maviray.Pdf/Text/Unicode/`](src/Maviray.Pdf/Text/Unicode/).
- **Licence:** Unicode License v3:

```text
UNICODE LICENSE V3

COPYRIGHT AND PERMISSION NOTICE

Copyright © 1991-2026 Unicode, Inc.

NOTICE TO USER: Carefully read the following legal agreement. BY
DOWNLOADING, INSTALLING, COPYING OR OTHERWISE USING DATA FILES, AND/OR
SOFTWARE, YOU UNEQUIVOCALLY ACCEPT, AND AGREE TO BE BOUND BY, ALL OF THE
TERMS AND CONDITIONS OF THIS AGREEMENT. IF YOU DO NOT AGREE, DO NOT
DOWNLOAD, INSTALL, COPY, DISTRIBUTE OR USE THE DATA FILES OR SOFTWARE.

Permission is hereby granted, free of charge, to any person obtaining a
copy of data files and any associated documentation (the "Data Files") or
software and any associated documentation (the "Software") to deal in the
Data Files or Software without restriction, including without limitation
the rights to use, copy, modify, merge, publish, distribute, and/or sell
copies of the Data Files or Software, and to permit persons to whom the
Data Files or Software are furnished to do so, provided that either (a)
this copyright and permission notice appear with all copies of the Data
Files or Software, or (b) this copyright and permission notice appear in
associated Documentation.

THE DATA FILES AND SOFTWARE ARE PROVIDED "AS IS", WITHOUT WARRANTY OF ANY
KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF
MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT OF
THIRD PARTY RIGHTS.

IN NO EVENT SHALL THE COPYRIGHT HOLDER OR HOLDERS INCLUDED IN THIS NOTICE
BE LIABLE FOR ANY CLAIM, OR ANY SPECIAL INDIRECT OR CONSEQUENTIAL DAMAGES,
OR ANY DAMAGES WHATSOEVER RESULTING FROM LOSS OF USE, DATA OR PROFITS,
WHETHER IN AN ACTION OF CONTRACT, NEGLIGENCE OR OTHER TORTIOUS ACTION,
ARISING OUT OF OR IN CONNECTION WITH THE USE OR PERFORMANCE OF THE DATA
FILES OR SOFTWARE.

Except as contained in this notice, the name of a copyright holder shall
not be used in advertising or otherwise to promote the sale, use or other
dealings in these Data Files or Software without prior written
authorization of the copyright holder.
```

## German hyphenation patterns

- **Files:** `hyph-de-1996.tex`, in [`src/Maviray.Pdf.Hyphenation/Patterns/`](src/Maviray.Pdf.Hyphenation/Patterns/).
- **Release:** hyph-utf8's release of 2026-02-21, commit [`f813b21e7f3e7f6db811cac5899423b3607ad053`](https://github.com/hyphenation/tex-hyphen/tree/f813b21e7f3e7f6db811cac5899423b3607ad053) of [hyph-utf8](https://github.com/hyphenation/tex-hyphen). The file's own version is 2024-02-28.
- **Use:** compiled into `Maviray.Pdf.Hyphenation.dll` as an embedded resource, unchanged.
- **Copyright:** Copyright (c) 2013-2024 Stephan Hennig, Werner Lemberg, Günter Milde, Sander van Geloven, Georg Pfeiffer, Gisbert W. Selke, Tobias Wendorf, Keno Wehr.
- **Licence:** MIT, as the file's header gives it:

```text
Permission is hereby granted, free of charge, to any person
obtaining a copy of this software and associated documentation
files (the “Software”), to deal in the Software without
restriction, including without limitation the rights to use,
copy, modify, merge, publish, distribute, sublicense, and/or
sell copies of the Software, and to permit persons to whom the
Software is furnished to do so, subject to the following
conditions:

The above copyright notice and this permission notice shall be
included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED “AS IS”, WITHOUT WARRANTY OF ANY KIND,
EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES
OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
NONINFRINGEMENT.  IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT
HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY,
WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING
FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR
OTHER DEALINGS IN THE SOFTWARE.
```

## British English hyphenation patterns

- **Files:** `hyph-en-gb.tex`, in [`src/Maviray.Pdf.Hyphenation/Patterns/`](src/Maviray.Pdf.Hyphenation/Patterns/).
- **Release:** hyph-utf8's release of 2026-02-21, commit [`f813b21e7f3e7f6db811cac5899423b3607ad053`](https://github.com/hyphenation/tex-hyphen/tree/f813b21e7f3e7f6db811cac5899423b3607ad053) of [hyph-utf8](https://github.com/hyphenation/tex-hyphen). The file gives no version of its own.
- **Use:** compiled into `Maviray.Pdf.Hyphenation.dll` as an embedded resource, unchanged.
- **Copyright:** Copyright (C) 1992, 1996, 2005, 2016 Dominik Wujastyk, Graham Toal.
- **Licence:** MIT, as the file's header gives it:

```text
Permission is hereby granted, free of charge, to any person
obtaining a copy of this software and associated documentation
files (the “Software”), to deal in the Software without
restriction, including without limitation the rights to use,
copy, modify, merge, publish, distribute, sublicense, and/or
sell copies of the Software, and to permit persons to whom the
Software is furnished to do so, subject to the following
conditions:

The above copyright notice and this permission notice shall be
included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED “AS IS”, WITHOUT WARRANTY OF ANY KIND,
EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES
OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
NONINFRINGEMENT.  IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT
HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY,
WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING
FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR
OTHER DEALINGS IN THE SOFTWARE.
```

## American English hyphenation patterns

- **Files:** `hyph-en-us.tex`, in [`src/Maviray.Pdf.Hyphenation/Patterns/`](src/Maviray.Pdf.Hyphenation/Patterns/).
- **Release:** hyph-utf8's release of 2026-02-21, commit [`f813b21e7f3e7f6db811cac5899423b3607ad053`](https://github.com/hyphenation/tex-hyphen/tree/f813b21e7f3e7f6db811cac5899423b3607ad053) of [hyph-utf8](https://github.com/hyphenation/tex-hyphen). The file's own version is 2005-05-30.
- **Use:** compiled into `Maviray.Pdf.Hyphenation.dll` as an embedded resource, unchanged.
- **Copyright:** Copyright (C) 1990, 2004, 2005 Gerard D.C. Kuiken.
- **Licence:** the file's own notice:

```text
Copying and distribution of this file, with or without modification,
are permitted in any medium without royalty provided the copyright
notice and this notice are preserved.
```

## Russian hyphenation patterns

- **Files:** `hyph-ru.tex`, in [`src/Maviray.Pdf.Hyphenation/Patterns/`](src/Maviray.Pdf.Hyphenation/Patterns/).
- **Release:** hyph-utf8's release of 2026-02-21, commit [`f813b21e7f3e7f6db811cac5899423b3607ad053`](https://github.com/hyphenation/tex-hyphen/tree/f813b21e7f3e7f6db811cac5899423b3607ad053) of [hyph-utf8](https://github.com/hyphenation/tex-hyphen). The file's own version is 2003/03/10.
- **Use:** compiled into `Maviray.Pdf.Hyphenation.dll` as an embedded resource, unchanged.
- **Copyright:** Copyright (C) 1999-2003 Alexander I. Lebedev.
- **Licence:** the LaTeX Project Public License (LPPL), version 1.2 or later, at <https://latex-project.org/lppl/>.

## Turkish hyphenation patterns

- **Files:** `hyph-tr.tex`, in [`src/Maviray.Pdf.Hyphenation/Patterns/`](src/Maviray.Pdf.Hyphenation/Patterns/).
- **Release:** hyph-utf8's release of 2026-02-21, commit [`f813b21e7f3e7f6db811cac5899423b3607ad053`](https://github.com/hyphenation/tex-hyphen/tree/f813b21e7f3e7f6db811cac5899423b3607ad053) of [hyph-utf8](https://github.com/hyphenation/tex-hyphen). The file gives no version of its own. It is generated by hyph-utf8's script, and asks to be changed only through that script; it ships unchanged.
- **Use:** compiled into `Maviray.Pdf.Hyphenation.dll` as an embedded resource, unchanged.
- **Copyright:** Copyright (C) 1987 Pierre A. MacKay, 2008, 2011 TUG.
- **Licence:** the LaTeX Project Public License (LPPL), version 1.0 or later, at <https://latex-project.org/lppl/lppl-1-0.html>.

## RFC 9649, WebP Image Format

- **Files:** `Vp8lCode.cs`, in [`src/Maviray.Pdf.Images/`](src/Maviray.Pdf.Images/), and `TestBitWriter.cs`, in [`tests/Maviray.Pdf.Tests/Imaging/`](tests/Maviray.Pdf.Tests/Imaging/). Each has one array from the RFC: the order in which a prefix code gives the lengths of its own code (section 3.7.2.1.2). The rest of the reader is written from the RFC's text.
- **Version:** [RFC 9649](https://www.rfc-editor.org/rfc/rfc9649), November 2024.
- **Use:** compiled into `Maviray.Pdf.Images.dll`.
- **Copyright:** Copyright (c) 2024 IETF Trust and the persons identified as authors of the code. All rights reserved.
- **Licence:** Revised BSD License, as section 4.c of the [IETF Trust's Legal Provisions](https://trustee.ietf.org/documents/trust-legal-provisions/tlp-5/) gives it for code taken from an RFC:

```text
Copyright (c) 2024 IETF Trust and the persons identified as authors of
the code. All rights reserved.

Redistribution and use in source and binary forms, with or without
modification, are permitted provided that the following conditions are
met:

- Redistributions of source code must retain the above copyright notice,
  this list of conditions and the following disclaimer.

- Redistributions in binary form must reproduce the above copyright
  notice, this list of conditions and the following disclaimer in the
  documentation and/or other materials provided with the distribution.

- Neither the name of Internet Society, IETF or IETF Trust, nor the names
  of specific contributors, may be used to endorse or promote products
  derived from this software without specific prior written permission.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS
"AS IS" AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED
TO, THE IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR
PURPOSE ARE DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT OWNER OR
CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL,
EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT LIMITED TO,
PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE, DATA, OR
PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON ANY THEORY OF
LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT (INCLUDING
NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE OF THIS
SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
```

## RFC 6386, VP8 Data Format and Decoding Guide

- **Files:** `Vp8Tables.cs`, in [`src/Maviray.Pdf.Images/`](src/Maviray.Pdf.Images/), has the RFC's tables: the probabilities of the modes and the coefficients (sections 11 and 13) and the quantizers (section 14.1). `TestVp8BoolWriter.cs`, in [`tests/Maviray.Pdf.Tests/Imaging/`](tests/Maviray.Pdf.Tests/Imaging/), follows its boolean encoder (section 7.3). The rest of the reader is written from the RFC's text. Nothing is taken from the reference decoder that the RFC attaches as its section 20.
- **Version:** [RFC 6386](https://www.rfc-editor.org/rfc/rfc6386), November 2011.
- **Use:** compiled into `Maviray.Pdf.Images.dll`.
- **Copyright:** Copyright (c) 2011 IETF Trust and the persons identified as the document authors. All rights reserved.
- **Licence:** the RFC is an Independent Submission, so version 4.0 of the [IETF Trust's Legal Provisions](https://trustee.ietf.org/documents/trust-legal-provisions/), in effect on its date, doesn't give its code the BSD licence (section 8.f). It gives the whole document, by sections 3.a and 8.c.iii, a non-exclusive, royalty-free, worldwide licence to copy, publish, display and distribute it, in whole or in part, and to modify it.
