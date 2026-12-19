# Hyper PDF Viewer

A calm PDF viewer for Linux, Windows and macOS. Read, search, annotate, fill forms, sign, protect, edit pages and print in one tabbed window. Documents stay on your computer unless you choose an online service.

HyperPDF is made for people with ADHD or autism, and it works to improve access for people with low vision. Controls are clear, stay where you left them and can be adjusted. See [Comfort and access](#comfort-and-access).

![The menu bar, the tool bar, document tabs and page thumbnails](docs/images/document-window.png)

## Get started

Download a package from [GitHub releases](https://github.com/glennawatson/HyperPDF/releases).

| System | Packages |
|---|---|
| Windows (x64 and ARM64) | MSI installer, MSIX package, portable zip, and the bare `.exe`. The MSIX needs Windows 10 version 2004 or later. |
| macOS 26 or later (Apple silicon) | Disk image (`.dmg`) and app zip. |
| Linux (x64 and ARM64) | AppImage, `.deb`, `.rpm` and `.tar.gz`. |

1. Choose **Open**, or drop a PDF onto the window.
2. Use the page box, thumbnails or bookmarks to move through it.
3. Choose **Find** to search or **Focus** for adjustable reading text.
4. Choose **Edit → Preferences** (Ctrl+,) for appearance and startup settings. **Put every setting back to its default** starts them again, and you can bring your own back straight after.

The interface supports English, French, German, Mandarin Chinese, Arabic, Spanish and Portuguese. Choose **Interface language** in Preferences to update existing windows immediately. Arabic uses right-to-left controls while PDF pages keep their document layout.
If a PDF needs a recipient certificate, choose your `.p12` or `.pfx` file and enter its password. RSA and elliptic-curve certificates both work. If the file has no private key, or the PDF uses an encryption method the viewer cannot read, the viewer says so. The viewer keeps that choice only while the tab is open. A wrapper PDF names its enclosed document and offers it in **Attachments**; open that file there and enter its document password if asked.

## Menus

The tool bar changes with what you are doing. Choose **Annotate**, **Fill & Sign**, **Edit** or **Organise**, and a second bar opens with the tools for that task only. Choose **Done** to put it away.

![The Annotate bar open under the tool bar](docs/images/annotate.png)

The menu bar at the top holds everything else: **File**, **Edit**, **View**, **Go**, **Document**, **Tools**, **Window** and **Help**. Click a name, or hold Alt to see its letter underlined and press it, such as Alt+F for File. F10 opens File. In an open menu, Left and Right move to the menu beside it. A menu opens only when you ask; it never opens because the pointer passes over it. An entry that cannot be used yet is faded, and keeps its place.

![The Document menu open from the menu bar](docs/images/menu-bar.png)

Right-click for the tools that fit what is under the pointer:

| Right-click on | Offers |
|---|---|
| A page | Read aloud from here, add a note, type text, add a bookmark, the pointer tools, back and forward, rotate, find and print |
| Selected text | Copy, read aloud, highlight, underline, strike out, and link the text to an address or a page |
| A link | Open it or copy its address |
| A comment, on the page or in the list | Go to it, edit, reply, status, colour and delete |
| A page thumbnail | Every page tool, as in Organise |
| A bookmark, attached file, film, layer or tag | What can be done to that item |
| A tab | Close it, close the others, save and reload |

![The right-click menu of a page](docs/images/page-menu.png)

## Features

| Task | Options |
|---|---|
| Manage documents | Reorder tabs, find tabs, hover previews, restore the session and reopen closed tabs. Open files, password-protected PDFs and web URLs. Open Recent lists recent files; each reopens at the page you left. |
| Navigate | Thumbnails, bookmarks, page labels, links and back/forward history. Links to other PDFs open them in a tab. Links to other files ask first; programs never start. |
| View | Continuous, page-by-page, two-page and cover layouts. Rotate, fit page, fit width or set zoom. Ctrl+wheel or a pinch zooms around the pointer. Zoom to a dragged area, move pages with the Hand tool and auto-scroll at an adjustable speed. Split View shows two places at once; New Window opens another window. |
| Find text | Match case or whole words. **Search options** in Find can match any word or all words together, include bookmarks and notes, stop a search and keep its results, or save the results as CSV. Search one PDF or every PDF in a folder. **Edit → Find and Replace in the Pages** changes words in the pages' own text. |
| Read | Select and copy text, or all of a page's text. Copy an image of part of a page with Snapshot. Use caret browsing, Read Mode or presentation. |
| Inspect | Document properties, including whether a PDF is linearized, layers and attachments. **Document → Change the Document Details** sets the title, author, subject and keywords. Attach files to the document, take them out, or open and save them. A message names content the app cannot show, such as XFA forms or 3D. In a preseparated print file, each colour separation page names its colourant and printed page, and you can switch to another separation of the same page. |
| Tags | The Tags panel lists the tags that tell a screen reader how a document reads, in plain words. **Check Accessibility** lists what a screen reader would struggle with and jumps to it. Change a tag's type, description, replacement text, language or title, move it earlier or later in the reading order, or remove an empty one. Each change can be undone. Saving keeps the file valid for the PDF/UA level it claims, or says why it cannot. |
| Annotate | Highlights, underlines, strike-outs, squiggles, notes, text, callouts, ink, shapes, arrows, polygons, clouds and stamps, including your own words or a picture. Move, resize, recolour and restyle comments after placing them. Link selected text to a web address or a page. Undo and redo every change. While you type text on a page, a small row above it has Bold, Italic, Underline, Smaller, Larger and Done, so you do not have to look away from the text. |
| Review | Browse comments, filter by text, type, colour, author or review status, and sort by colour or other fields. Reply, set review status, or select a comment and open **Tools → Comments → Comment Review History**. Save the visible comments as a local text summary. Set the author name in Preferences. |
| Fill forms | Text fields, check boxes, radio buttons, lists and one-letter-per-box fields. Tab and Shift+Tab move between fields; Space ticks. On printed forms, lines, boxes and letter boxes are outlined and text snaps to them. Save filled forms. Add text fields, check boxes, drop-down lists, list boxes, radio buttons, buttons and boxes to sign from **Tools → Forms**. Load answers from an FDF or XFDF file, or save them as either. Common calculations and formats are supported, and so are simple form scripts that read other fields, set values, show or hide fields and give messages. Spelling is checked with the desktop's dictionaries. |
| Sign | Type or draw a visible signature. Sign with a protected `.p12` or `.pfx` certificate (RSA or elliptic curve), or with an external signer when your key stays on a hardware token or with a signing service. The private key never reaches the app. Check signatures and timestamps. |
| Keep signatures valid | **Add Validation Data or Timestamp** stores the certificates and revocation answers a signature needs, so it can still be checked after the certificates expire. It can also add a trusted document timestamp. |
| Protect | **Protect with Password** sets a reading password and an owner password, and lets you allow or stop printing, copying, editing, forms and screen readers. Choose AES-256, AES-128 or AES-256 with change detection (AES-GCM). **Remove Protection** saves a copy with no password and no limits. |
| Manage pages | See [Organise pages](#organise-pages). |
| Edit the page | Turn on **Edit** (Ctrl+E), then click text, a picture or a drawing. A box shows what is picked. Double-click text to retype it where it sits, use the arrow keys to move the picked item, or press Delete to remove it. Changes show on the page straight away and undo with Ctrl+Z. Retyped text is written in Helvetica, so it may not match the original font. **Save PDF 2.0 copy** is one click away in the Edit bar. |
| Redact | Mark text or areas, then **Apply Redactions** to remove what is under them for good. Choose what happens to pictures and drawings, and whether to remove hidden text, links, comments and metadata. |
| Save a copy | Optimised (smaller file), flattened (forms and markup become part of the page), PDF/A, and PDF 2.0. Each copy window says what changed, or why a copy could not be made. Your open file is not changed. |
| Export | **File → Export** saves the text as plain text, Markdown or HTML. Pages can also be saved as pictures or drawings. |
| Recognise text | Add searchable text to scanned pages. Recognition runs inside the app and English comes with it; other languages download in one click when needed. |
| Measure | Distance, perimeter and area. Use the drawing's scale or enter your own. Keep measurements on the page. |
| Use the desktop | Recent documents, Show in Folder and opening files in the running window. Reload changed files automatically or when asked. |

## Organise pages

Choose **Organise** on the toolbar. The pages appear in the side panel with a tick box beside each, and a bar of page tools opens. Tick the pages you want, or use **Select** for every page, the odd pages or the even pages. The buttons on the bar keep their places; one that cannot be used yet is faded, not removed.

![Organise mode with a page ticked and the bar of page tools](docs/images/organise-pages.png)

- **Add** a blank page, pages from PDFs, pictures as pages, files joined on at the end, or a file's pages shuffled in between yours (for scans of fronts and backs).
- **Turn**, **duplicate**, **move earlier or later**, **reverse** the order, **swap** two pages, or **replace** pages with pages from files.
- **Extract** pages to a new file, **save each** page as its own file, or save the parts between bookmarks as files.
- **Delete** pages. **Undo** and **Redo** undo and redo each change.

Right-click a page in the side panel for the same tools. **Document → Add to Pages** adds watermarks, headers, footers, page numbers and Bates numbers.

## Focus and Read Aloud

Focus Mode lets you change the font, text size, spacing, width and page colour. It keeps your place when you return to the PDF. Reading order uses PDF tags where available. Other pages use their layout.

![Focus Mode: the text of each page in one column, with its own reading controls](docs/images/focus-mode.png)

Read Aloud offers local English voices, including Australian, British, American and Indian English. The first use asks before downloading voice files. Pause, move between sentences, change speed or voice, and resume from your saved place. Sentence and word highlighting are optional.

An optional online voice uses your own key. It sends the requested text to that service.

## Fill and sign

Choose **Fill & Sign** to type or draw a signature. Click a field to fill it, or click anywhere else to type there. Save the document when finished.

On a printed form, the Text tool outlines the lines and boxes it finds. Click one to type fitted to it; a row of letter boxes takes one letter per box. Hold Alt to place text freely.

Typing happens on the page, with no dialog. The format row sets the font, size, bold, italic, underline, alignment, colour and spacing, and changes show at once. Double-click text, or press F2 or Enter, to edit it again. Drag to move it, or drag a handle to rewrap it. **Text Properties…** sets everything in one window.

Text is saved as a standard typewriter comment, so other readers can show and edit it. Installed fonts are embedded as a subset of the letters used. A font whose licence forbids embedding is hidden unless **Offer fonts that cannot be saved in PDFs** is on in Preferences; that text is saved in the closest built-in font.

A visible signature is a mark on the page. A certificate signature lets readers check who signed and whether the file changed. Choose **Sign with Certificate** for that. Set a timestamp server in Preferences if needed.

## Print and export

![Print preview with paper, page range and duplex controls](docs/images/print-preview.png)

1. Choose **Print**, then select a printer or **Save as PDF**.
2. Choose pages, copies, colour and paper: A4, Letter, A3, A5, Legal or Tabloid. Direct printing fits pages to the paper, or prints them at actual size, shrinks only oversized pages, or uses a custom scale.
3. For two-sided printing, choose **Long edge** or **Short edge** under **Turn pages**.
4. Choose several pages per sheet, **Booklet** or **Poster** when needed.
5. Choose whether to include annotations. Filled form fields always print.

Use **Open in system printer view** for the printer's own settings. That dialog controls its own job. Linux direct printing includes a workaround for a duplex filter bug.

## Comfort and access

Preferences offers Calm, High contrast, Dark and Light themes. PDF pages can follow the interface or desktop, or use a White or Dark override. For low vision, pages can also use yellow, green or white ink on black, or your own paper and ink colours as six hex digits. Preferences shows the contrast of your pair and says when it is below 7 to 1. Page colours affect the screen only.

**Keep the keyboard cursor on pages** opens every document in caret browsing, so the arrow keys move through the words from the start.

Adjust interface text size, motion and cursor blinking. Focus Mode adds reading text controls. Main actions have text labels. Messages stay until dismissed. Closing several tabs asks first.

**Text and image sharpness** in Preferences changes how pages are drawn. Choose Smooth, Sharp or Crisp edges. Smooth uses soft edges. Sharp gives text hard edges. Crisp gives text, lines and pictures hard edges and fits lines to whole pixels. The advanced group has the individual choices: text edges, the thinnest line, line fitting, and smoothing of lines and pictures. Pages draw again when you change one.

No single theme suits everyone. Choose the appearance that works for you.

## Shortcuts

| Action | Shortcut |
|---|---|
| Open a menu / the File menu | Alt and the menu's letter / F10 |
| Open / save / save as | Ctrl+O / Ctrl+S / Ctrl+Shift+S |
| Print / print with the system dialog | Ctrl+P / Ctrl+Shift+P |
| Switch / close tab | Ctrl+Tab / Ctrl+W |
| New window | Ctrl+N |
| Find / search in a folder | Ctrl+F / Ctrl+Shift+F |
| Undo / redo | Ctrl+Z / Ctrl+Y |
| Zoom in / out / reset | Ctrl+Plus / Ctrl+Minus / Ctrl+0 |
| Back / forward | Alt+Left / Alt+Right |
| Show or hide the sidebar | F9 |
| Read Aloud | Ctrl+Shift+Y |
| Read this page only / read to the end | Ctrl+Shift+V / Ctrl+Shift+B |
| Pause or resume reading / stop reading | Ctrl+Shift+C / Ctrl+Shift+E |
| Previous / next sentence while reading | Ctrl+Shift+Comma / Ctrl+Shift+Period |
| Measure | Ctrl+Shift+M |
| Document properties | Alt+Enter |
| Reopen closed tabs / find a tab | Ctrl+Shift+T / Ctrl+Shift+A |
| Next / previous search match | F3 / Shift+F3 |
| Fit page / Focus Mode | Ctrl+1 / Ctrl+4 |
| Read Mode / Preferences | Ctrl+H / Ctrl+, |
| Caret browsing / presentation | F7 / Shift+F5 |
| Go to a page number | Ctrl+L |
| First / last page | Home / End (Ctrl+Home / Ctrl+End anywhere) |
| Select all text on the page | Ctrl+A |
| Move the pages with any tool | Hold Space or the middle button and drag |
| Auto-scroll; then slower / faster | Ctrl+Shift+H; Down / Up |
| Finish typing / cancel typing | Ctrl+Enter or Tab / Escape |
| Bold / italic / underline while typing | Ctrl+B / Ctrl+I / Ctrl+U |
| Edit picked text | F2 or Enter |
| Leave the current mode | Escape |

## Limits

Form JavaScript runs only in a small safe subset (field values, show and hide, text formatting and messages); a script that needs more is skipped and the app says so. XFA forms are not supported. Sound and video never play by themselves. The Media panel plays the chosen item when you press Play, with pause, stop, skip, a position bar you can drag, and captions; with reduced motion on, video shows one picture a second. The picture follows the sound, so the two stay together. The decoders for H.264, H.265, AAC, MP3, Opus, Vorbis, FLAC and PCM sound, and the MP4, Matroska and Ogg readers, are written in C# and ship inside the app, so nothing needs installing. For a file in another format the panel lets you save the media or open it with your own player after you agree. 3D models show the picture the document supplies, and their contents are described in words but not drawn. The app says when a document uses content it cannot show.

Find and replace finds words within one piece of a page's text as the file stores it, so words split across two pieces are not found.

When you save a copy, the viewer tells you if something could not be made to fit, for example a PDF/A level it could not apply. Programs that follow older PDF rules may not open AES-256 with change detection (AES-GCM) files yet.

Spell checking uses the Windows and macOS spell checkers. On Linux it uses the installed word lists in `/usr/share/dict`, such as the `wbritish` or `wamerican` package, or a list of your own in `~/.local/share/hyperpdf/dictionaries`.

Linux uses X11 when available, then native Wayland. Native Wayland does not expose the required screen-reader tree. Use X11 for Linux screen-reader access. See [screen readers](docs/SCREEN-READERS.md) for navigation and other platform limits.

## Report a problem

Report a problem with the [bug form](https://github.com/glennawatson/HyperPDF/issues/new?template=bugs.yml). Suggest a change with the [feature form](https://github.com/glennawatson/HyperPDF/issues/new?template=features.yml).

## For developers

See the [contributor guide](CONTRIBUTING.md) to run tests and submit a change to the viewer.

The viewer uses [HyperPDFLibrary](https://github.com/glennawatson/HyperPDFLibrary) to read, render and edit PDFs, and [HyperCodecs](https://github.com/glennawatson/HyperCodecs) to decode audio and video. Both projects publish NuGet packages.

Build the viewer from source with the .NET 11 SDK. The build restores its dependencies from NuGet.

```sh
dotnet build src/HyperPdf.slnx -c Release
```

## Research

The [research notes](docs/research/README.md) explain the evidence behind the viewer's accessibility choices. They link to the original sources and state the limits of the findings.

## License

[MIT](LICENSE).
