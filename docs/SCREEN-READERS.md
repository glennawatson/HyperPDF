# Screen readers

[User guide](../README.md#user-guide)

HyperPDF gives names, descriptions and keyboard access to screen readers: Narrator, NVDA and JAWS on Windows, VoiceOver on macOS, and Orca on Linux.

The names, landmarks and page text are checked by automated tests. We have not yet checked every screen reader by hand. Please [report](https://github.com/glennawatson/HyperPDF/issues/new?template=bugs.yml) anything that reads badly.

## Move around

- Tab moves along each tool row, then down the window. Shift+Tab moves back.
- The side panel is a navigation landmark, and the pages are the main landmark.
- Every button has a name and says what it does, including those that show only an icon.
- List items say what they hold and their place in the list.
- Status messages and Read aloud progress are spoken without moving focus.
- The **Comments** list is the easiest way to pick a comment. Delete removes it.

## Read pages

- The page area says which page it is, and gives the page's text.
- **Caret Mode** (F7) puts a text cursor on the page, so the arrow keys move through the words. **Keep the keyboard cursor on the page** in Preferences opens every document this way.
- **Focus Mode** (Ctrl+4) shows the text as headings, paragraphs and lists, so you can move by heading.
- **Read aloud** reads the text in the app's own voice, and works from the [keyboard](shortcuts.md#read-aloud).

A document reads best when it has tags. See [Make a document easier to read aloud](editing.md#make-a-document-easier-to-read-aloud).

## What each system is given

| System | How |
|---|---|
| Windows | UI Automation |
| macOS | NSAccessibility |
| Linux | AT-SPI, on both Wayland and X11 |

On Wayland, KDE's screen zoom follows the pointer and the text cursor, but not the keyboard focus on buttons and lists. This is the same for every app there.

`src/tools/CheckScreenReader.cs` checks what the app gives a screen reader on Linux.
