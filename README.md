# Hyper PDF Viewer

A calm PDF viewer for Linux, Windows and macOS. Read, search, comment, fill in forms, sign, protect, edit and print in one tabbed window. Documents stay on your computer unless you choose an online service.

HyperPDF is made for people with ADHD or autism, and it works to improve access for people with low vision. Controls are clear, keep their places and can be adjusted.

![A document open, with pictures of its pages at the side](docs/images/document-window.png)

## Get started

Download a package from [GitHub releases](https://github.com/glennawatson/HyperPDF/releases).

| System | Packages |
|---|---|
| Windows (x64 and ARM64) | MSI installer, MSIX package, portable zip, and the bare `.exe`. The MSIX needs Windows 10 version 2004 or later. |
| macOS 26 or later (Apple silicon) | Disk image (`.dmg`) and app zip. |
| Linux (x64 and ARM64) | AppImage, `.deb`, `.rpm` and `.tar.gz`. |

1. Choose **Open**, or drop a PDF onto the window.
2. Use the page box, the page pictures or the bookmarks to move through it.
3. Choose **Find** to search, or **Focus** to show only the text.
4. Choose **Edit → Preferences** (Ctrl+,) to set the colours, text size and language.

The app speaks English, French, German, Mandarin Chinese, Arabic, Spanish and Portuguese.

## One mode at a time

The tool bar holds the tools you always need. Choose a mode, and a second bar opens with the tools for that job. One mode is on at a time, so choosing another swaps to it. **Done** puts the bar away.

![Annotate mode, with the comments listed at the side](docs/images/annotate.png)

| Mode | What it is for |
|---|---|
| **Annotate** | Highlight, draw, stamp, and write notes |
| **Fill & Sign** | Fill in forms, type on a page, and sign |
| **Edit** | Change the text, pictures and drawings of a page |
| **Organise** | Add, move, turn, split and remove pages |
| **Measure** | Distances, perimeters and areas |
| **Read aloud** | Hear the document, with the sentence marked |

## User guide

| Page | What it covers |
|---|---|
| [Read and find](docs/reading.md) | Opening files, moving around, zoom, layouts, the side panel, search and split view |
| [Focus Mode and Read aloud](docs/focus-and-read-aloud.md) | Text in one calm column, and natural voices that run on your computer |
| [Comments](docs/comments.md) | Highlights, notes, shapes, stamps, replies and review |
| [Forms and signing](docs/forms-and-signing.md) | Forms, typing on a page, signatures and certificates |
| [Edit and organise pages](docs/editing.md) | Page content, pages, bookmarks, page numbers, tags and document details |
| [Measure](docs/measuring.md) | Measurements, scale, rulers, grids and guides |
| [Scanned pages](docs/scanned-pages.md) | Making scans searchable, correcting the text and cleaning the paper |
| [Protect, save and print](docs/saving-and-printing.md) | Passwords, redaction, smaller copies, archives, export and print |
| [Preferences](docs/preferences.md) | Colours, text size, motion, voices, languages and sharpness |
| [Updates](docs/updates.md) | How you hear of a new version, and how each kind of install updates |
| [Keyboard shortcuts](docs/shortcuts.md) | Every shortcut |
| [Screen readers](docs/SCREEN-READERS.md) | What Narrator, NVDA, JAWS, VoiceOver and Orca are given |

## Limits

- **Scripts:** a form's scripts run only in a small, safe subset: field values, show and hide, text formatting and messages. The app says when it skips one.
- **XFA forms** are not supported.
- **3D models** show the picture the document supplies. Their contents are described in words but not drawn.
- **Find and Replace** finds words within one piece of a page's text as the file stores it. Words split across two pieces are not found.
- **AES-256 with change detection** (AES-GCM) is new. Programs that follow older PDF rules may not open those files.

The app says when a document uses something it cannot show.

## Report a problem

Report a problem with the [bug form](https://github.com/glennawatson/HyperPDF/issues/new?template=bugs.yml). Suggest a change with the [feature form](https://github.com/glennawatson/HyperPDF/issues/new?template=features.yml).

## For developers

Build the viewer from source with the .NET 11 SDK. The build restores its dependencies from NuGet.

```sh
dotnet build src/HyperPdf.slnx -c Release
```

See the [contributor guide](CONTRIBUTING.md) to run tests and submit a change. The viewer uses these libraries, which all publish NuGet packages:

- [HyperPDFLibrary](https://github.com/glennawatson/HyperPDFLibrary) reads, renders and edits PDFs.
- [HyperPresentation](https://github.com/glennawatson/HyperPresentation) draws the windows and controls.
- [HyperCodecs](https://github.com/glennawatson/HyperCodecs) decodes pictures, sound and video.

The [research notes](docs/research/README.md) explain the evidence behind the accessibility choices. They link to the original sources and state the limits of the findings.

## License

[MIT](LICENSE).
