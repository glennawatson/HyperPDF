// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using HyperPdf.Core.Reading;
using HyperPdf.ViewModels.Help;
using HyperPresentation.Controls.Sheets;
using HyperPresentation.Core.Accessibility;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Puts a page into words for a screen reader: its text in reading order, its headings, lists and tables, and its fields, links and notes.</summary>
internal static class PageReadings
{
    /// <summary>The most parts the note on a field, a link or a comment has.</summary>
    private const int NoteParts = 5;

    /// <summary>How the state of a ticked box starts.</summary>
    private const string Ticked = "checked";

    /// <summary>Gets a page in words, reading it only when it is another page or has changed.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="page">The page.</param>
    /// <param name="last">The page last read, or <see langword="null"/>.</param>
    /// <returns>The page, or <see langword="null"/> when the document is closed or has no such page.</returns>
    internal static PageWording? Current(DocumentTabViewModel tab, int page, PageWording? last)
    {
        if (tab.TryGetDocument() is not { } document || page >= document.PageCount)
        {
            return null;
        }

        var key = tab.Reading.TextKey;
        return last is not null && last.Page == page && last.TextKey == key && last.ContentVersion == tab.ContentVersion
            ? last
            : Read(tab, document, page, key);
    }

    /// <summary>Puts the text cursor, the selection and the focused field into a page read.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="wording">The page.</param>
    /// <returns>What a screen reader reads.</returns>
    internal static SheetReading Place(DocumentTabViewModel tab, PageWording wording)
    {
        var page = wording.Page;
        var caret = tab.Caret;
        var selected = SelectedOn(tab, wording);
        return new(wording.Text, wording.Parts)
        {
            Name = wording.Name,
            Description = ItemDescriptions.DescribeSelection(tab),
            Caret = tab.IsCaretMode && caret.Page == page ? OffsetOf(wording, caret.Char) : -1,

            SelectionStart = selected.Start,
            SelectionEnd = selected.End,
            FocusedPart = FocusedPart(tab, wording),
        };
    }

    /// <summary>Finds the page character a place in the text comes from.</summary>
    /// <param name="map">The page character each character of the text comes from, or <see langword="null"/> when they are the same.</param>
    /// <param name="offset">The place in the text.</param>
    /// <returns>The character's index on the page.</returns>
    internal static int CharacterAt(int[]? map, int offset)
    {
        if (map is null)
        {
            return offset;
        }

        // A character added between blocks has no place on the page, so the cursor goes to the next one that has.
        for (var i = offset; i < map.Length; i++)
        {
            if (map[i] >= 0)
            {
                return map[i];
            }
        }

        for (var i = Math.Min(offset, map.Length) - 1; i >= 0; i--)
        {
            if (map[i] >= 0)
            {
                return map[i] + 1;
            }
        }

        return 0;
    }

    /// <summary>Reads a page.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="document">The document.</param>
    /// <param name="page">The page.</param>
    /// <param name="key">The key of the document's text.</param>
    /// <returns>The page in words.</returns>
    private static PageWording Read(DocumentTabViewModel tab, IDocument document, int page, long key)
    {
        int[]? map = null;
        ReadingBlock[] blocks = [];
        string text;
        if (tab.GetReadingDocument() is { } reading && page < reading.PageCount)
        {
            var read = reading.GetPage(page);
            blocks = read.Blocks;
            text = ReadingDocument.Flatten(read, out map);
        }
        else
        {
            text = document.GetText(page, 0, document.GetCharacterCount(page));
        }

        var items = ItemsOn(document, page);
        var parts = new SheetReadingPart[blocks.Length + items.Length];
        AddBlocks(blocks, parts);
        for (var i = 0; i < items.Length; i++)
        {
            parts[blocks.Length + i] = PartOf(items[i]);
        }

        return new(key, tab.ContentVersion, page, ItemDescriptions.DescribePage(tab.GetPageDisplay(page), page, tab.PageCount), text, map, items, parts);
    }

    /// <summary>Gets the fields, links and notes of a page that can be seen.</summary>
    /// <param name="document">The document.</param>
    /// <param name="page">The page.</param>
    /// <returns>The items, in the page's own order.</returns>
    private static PageSemanticItem[] ItemsOn(IDocument document, int page) => DocumentFeature<IPageSemanticSource>.Get(document) is { } source
        ? [.. source.GetItems(page).FindAll(static item => item is { IsHidden: false, Kind: PageSemanticKind.FormField or PageSemanticKind.Annotation })]
        : [];

    /// <summary>Adds the blocks of text, counting the items of each list as it goes.</summary>
    /// <param name="blocks">The blocks.</param>
    /// <param name="parts">Receives a part for each.</param>
    private static void AddBlocks(ReadingBlock[] blocks, SheetReadingPart[] parts)
    {
        var first = 0;
        while (first < blocks.Length)
        {
            var end = first + 1;
            var isList = blocks[first].Kind == ReadingBlockKind.ListItem;
            while (isList && end < blocks.Length && blocks[end].Kind == ReadingBlockKind.ListItem)
            {
                end++;
            }

            for (var i = first; i < end; i++)
            {
                parts[i] = PartOf(blocks[i], isList ? i - first + 1 : 0, isList ? end - first : 0);
            }

            first = end;
        }
    }

    /// <summary>Makes the part for a block of text.</summary>
    /// <param name="block">The block.</param>
    /// <param name="position">Its place in its list from 1, or 0 when it is in none.</param>
    /// <param name="count">How many items the list has, or 0.</param>
    /// <returns>The part.</returns>
    private static SheetReadingPart PartOf(ReadingBlock block, int position, int count) => new(RoleOf(block.Kind), block.Text, AreaOf(block.Bounds))
    {
        Description = NoteOn(block),
        Text = block.Text,
        HeadingLevel = block.Level,
        Position = position,
        SetSize = count,
    };

    /// <summary>Makes the part for a form field, a link or a note, which can be pressed.</summary>
    /// <param name="item">The item.</param>
    /// <returns>The part.</returns>
    private static SheetReadingPart PartOf(PageSemanticItem item)
    {
        var role = RoleOf(item);
        return new(role, item.Name, AreaOf(item.Bounds))
        {
            Description = NoteOn(item, role),
            Text = role == AccessibleRole.Edit ? item.Value ?? string.Empty : null,
            States = item.State?.StartsWith(Ticked, StringComparison.Ordinal) == true ? AccessibleStates.Checked : AccessibleStates.None,
            IsUsable = true,
        };
    }

    /// <summary>Finds the role of a kind of block.</summary>
    /// <param name="kind">The kind.</param>
    /// <returns>The role.</returns>
    private static AccessibleRole RoleOf(ReadingBlockKind kind) => kind switch
    {
        ReadingBlockKind.Heading => AccessibleRole.Heading,
        ReadingBlockKind.ListItem => AccessibleRole.ListItem,
        ReadingBlockKind.TableCell => AccessibleRole.TableCell,
        ReadingBlockKind.Figure => AccessibleRole.Image,
        ReadingBlockKind.Caption => AccessibleRole.Label,
        _ => AccessibleRole.Paragraph,
    };

    /// <summary>Finds the role of a field, a link or a note from the words the document's reader gives it.</summary>
    /// <param name="item">The item.</param>
    /// <returns>The role. A note is a button, as pressing it opens what it says.</returns>
    private static AccessibleRole RoleOf(PageSemanticItem item) => item.Role switch
    {
        "link" => AccessibleRole.Link,
        "check box" => AccessibleRole.CheckBox,
        "radio button" => AccessibleRole.RadioButton,
        "combo box" => AccessibleRole.ComboBox,
        "list box" => AccessibleRole.List,
        "text field" => AccessibleRole.Edit,
        _ => AccessibleRole.Button,
    };

    /// <summary>Says what a block is when its role alone does not, and when its language changes.</summary>
    /// <param name="block">The block.</param>
    /// <returns>The note, or empty.</returns>
    private static string NoteOn(ReadingBlock block)
    {
        var note = block.Kind switch
        {
            ReadingBlockKind.TableCell when block.Row > 0 => UiText.Format("Table cell, row {0}, column {1}", block.Row, block.Column),
            ReadingBlockKind.Caption => UiText.Get("Caption"),
            ReadingBlockKind.Footnote => UiText.Get("Footnote"),
            _ => string.Empty,
        };

        // A change of language is said so a screen reader can switch voices or tell the reader.
        if (block.Language is not { Length: > 0 } language)
        {
            return note;
        }

        var spoken = UiText.Format("language {0}", language);
        return note.Length == 0 ? spoken : $"{note}, {spoken}";
    }

    /// <summary>Puts together what is said after the name of a field, a link or a note.</summary>
    /// <param name="item">The item.</param>
    /// <param name="role">The role a screen reader says by itself.</param>
    /// <returns>The parts that are there, with commas between them.</returns>
    private static string NoteOn(PageSemanticItem item, AccessibleRole role)
    {
        var parts = new List<string>(NoteParts);
        var word = role == AccessibleRole.Button ? item.Role : null;
        var value = role == AccessibleRole.Edit ? null : item.Value;
        foreach (var part in (ReadOnlySpan<string?>)[word, value, item.State, item.RichText, item.Description])
        {
            if (part is { Length: > 0 })
            {
                parts.Add(part);
            }
        }

        return string.Join(", ", parts);
    }

    /// <summary>Finds the part of a page's text that is selected. A selection that runs on from an earlier page or to a later one covers the page from its start or to its end.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="wording">The page.</param>
    /// <returns>Where it starts and ends in the text, both -1 when nothing on the page is selected.</returns>
    private static SelectedText SelectedOn(DocumentTabViewModel tab, PageWording wording)
    {
        var page = wording.Page;
        if (!tab.Selection.TryGet(out var start, out var end) || start.Page > page || end.Page < page)
        {
            return new(-1, -1);
        }

        return new(start.Page < page ? 0 : OffsetOf(wording, start.Char), end.Page > page ? wording.Text.Length : OffsetOf(wording, end.Char));
    }

    /// <summary>Finds where a character of the page is in the text.</summary>
    /// <param name="wording">The page.</param>
    /// <param name="character">The character's index on the page.</param>
    /// <returns>The place in the text. A character the text leaves out, such as a line break, is just after the last one before it.</returns>
    private static int OffsetOf(PageWording wording, int character)
    {
        if (wording.Map is not { } map)
        {
            return Math.Clamp(character, 0, wording.Text.Length);
        }

        var nearest = -1;
        var offset = 0;
        for (var i = 0; i < map.Length; i++)
        {
            if (map[i] == character)
            {
                return i;
            }

            if (map[i] > character || map[i] <= nearest)
            {
                continue;
            }

            nearest = map[i];
            offset = i + 1;
        }

        return offset;
    }

    /// <summary>Finds the part for the form field with the keyboard.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="wording">The page.</param>
    /// <returns>The part, or -1.</returns>
    private static int FocusedPart(DocumentTabViewModel tab, PageWording wording)
    {
        if (tab.FormsIfMade?.Focused is not { } focused || focused.PageIndex != wording.Page)
        {
            return -1;
        }

        var middle = focused.Bounds.Middle;
        var items = wording.Items;
        for (var i = 0; i < items.Length; i++)
        {
            if (items[i].Kind == PageSemanticKind.FormField && items[i].Bounds.Contains(middle))
            {
                return wording.Parts.Length - items.Length + i;
            }
        }

        return -1;
    }

    /// <summary>Gets a box on the page as the page view places it.</summary>
    /// <param name="box">The box.</param>
    /// <returns>The area.</returns>
    private static HyperPresentation.Core.Layout.LayoutRect AreaOf(in PageRect box) => new(box.Left, box.Top, box.Width, box.Height);

    /// <summary>A part of a page's text.</summary>
    /// <param name="Start">Where it starts.</param>
    /// <param name="End">Where it ends.</param>
    private readonly record struct SelectedText(int Start, int End);
}
