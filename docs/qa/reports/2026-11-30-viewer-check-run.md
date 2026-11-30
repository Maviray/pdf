# Viewer check run, 2026-11-30

Checklist: [viewer-check.md](../checklists/viewer-check.md). Files from the `generated-pdfs` artifact of CI run
[46406219758](https://github.com/Maviray/pdf/actions/runs/46406219758), commit `73998a5`. The same files came from CI run
[46396974905](https://github.com/Maviray/pdf/actions/runs/46396974905) for commit `0d30986`, byte for byte. Checked by Yan Doldonov on Windows 11 Pro 10.0.26300.

## Hello-world file

`HelloWorldTests/HelloWorldPassesEveryValidator.pdf`, SHA-256 `fed7055dc1aa071bb5bc855e22b39bbf1c7cf0eebed0fa00e74aeaac383f0384`.

| Viewer | Version | Opens cleanly | Looks right | Text copies exactly | No repair (Acrobat) | Verdict |
| --- | --- | --- | --- | --- | --- | --- |
| Adobe Acrobat Reader | 26.003.22110 | yes | yes | exact | yes | pass |
| Google Chrome | 158.0.8127.88 | yes | yes | exact | n/a | pass |
| Mozilla Firefox | 161.0 | yes | yes | exact | n/a | pass |
| macOS Preview | | | | | n/a | not checked, no Mac available |

## Fonts file

`FontsGateTests/FontsGatePassesEveryValidator.pdf`, SHA-256 `3b51750742ccb34d8e346be065df645968ae3ce81c801eb05552433981d34f88`.

| Viewer | Version | Opens cleanly | Looks right | Text copies exactly | No repair (Acrobat) | Verdict |
| --- | --- | --- | --- | --- | --- | --- |
| Adobe Acrobat Reader | 26.003.22110 | yes | yes | exact | yes | pass |
| Google Chrome | 158.0.8127.88 | yes | yes | exact | n/a | pass |
| Mozilla Firefox | 161.0 | yes | yes | exact | n/a | pass |
| macOS Preview | | | | | n/a | not checked, no Mac available |

## Text file

`TextGateTests/TextGatePassesEveryCheck.pdf`, SHA-256 `e7e12eb9ba33820ae84a60177fc5c998907738ce4b7c32a33c56ecf105f1eaf5`.

| Viewer | Version | Opens cleanly | Looks right | Text copies exactly | No repair (Acrobat) | Verdict |
| --- | --- | --- | --- | --- | --- | --- |
| Adobe Acrobat Reader | 26.003.22110 | yes | yes | allowed differences, see notes | yes | pass |
| Google Chrome | 158.0.8127.88 | yes | yes | allowed differences, see notes | n/a | pass |
| Mozilla Firefox | 161.0 | yes | yes | allowed differences, see notes | n/a | pass |
| macOS Preview | | | | | n/a | not checked, no Mac available |

## Invoice file

`InvoiceGateTests/InvoiceGatePassesEveryCheck.pdf`, SHA-256 `5fea5a743fb3eda8eed8233debb80127868637c121f00f520f38cf2fe754ebd1`.

| Viewer | Version | Opens cleanly | Looks right | Text copies exactly | No repair (Acrobat) | Verdict |
| --- | --- | --- | --- | --- | --- | --- |
| Adobe Acrobat Reader | 26.003.22110 | yes | yes | exact: 18 of 18 strings | yes | pass |
| Google Chrome | 158.0.8127.88 | yes | yes | exact: 18 of 18 strings | n/a | pass |
| Mozilla Firefox | 161.0 | yes | yes | exact: 18 of 18 strings | n/a | pass |
| macOS Preview | | | | | n/a | not checked, no Mac available |

**Gate:** pass, for each of the four files. The text file passes under the amendment to the checklist made in the same pull request as this report; see the notes.

## Notes

- **How it was run.** A helper script, not part of the repository, opened each file in each viewer, checked the file's SHA-256 against the CI artifact, and compared the copied text with the checklist's expected text, character by character. The answers about messages, appearance and Acrobat's save prompt are the checker's own. Chrome's fonts, text and invoice files and Firefox's hello-world file were checked in a first session earlier that day, and everything else in a second one. Acrobat updated itself from 26.2 to 26.3 during the first session, so all its files were checked again on 26.3.
- **Text file, the spaces and the soft hyphen.** Acrobat and Firefox paste the no-break spaces U+00A0 and U+202F as plain spaces. Chrome keeps U+202F and pastes U+00A0 as a space. All three drop the soft hyphen at the end of line 11. Acrobat moves the rest of the word up to that line, Chrome joins the two lines, and Firefox keeps the line break. The checklist allows all of this.
- **Text file, the line-end hyphen.** At the three places where `E-Mail-Adresse` wraps after `E-`, Acrobat and Chrome copy `EMail-Adresse`: they drop the hyphen at the end of the line and join the word, Acrobat within the line, Chrome by joining the lines. Firefox keeps it. The checklist as it stood before this pull request would have failed the text file for it. It is amended in the same pull request as this report, with the checker's agreement, because the cause is the viewers and not the file:
  - a control PDF made with ReportLab 5.1.2, an unrelated library, with the same lines, loses the hyphen in the same way in Acrobat 26.3 and Chrome 158, and not in Firefox;
  - PDFium 5.15.2 (pypdfium2), Chrome's engine, replaces the hyphen with its own marker in both files;
  - poppler's pdftotext reads the hyphen correctly in our file;
  - `ActualText` on the line doesn't change it in PDFium. A word joiner after the hyphen does, but it would put U+2060 into everyone's copied text, so the library doesn't do it.
- **Invoice file.** The Acrobat and Firefox copies hold the header, the column headings and `Seite n von 10` of each of the ten pages, all 385 items once each and in order, and the four totals.
