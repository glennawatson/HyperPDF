// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Reading;
using HyperPresentation.Controls.Sheets;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Tells a screen reader what is on a tab's pages, and does what it asks of them.</summary>
/// <param name="tab">The tab.</param>
internal sealed class PageReader(DocumentTabViewModel tab) : ISheetReader
{
    /// <summary>The last page read, so moving the text cursor does not read the page again.</summary>
    private PageWording? _wording;

    /// <inheritdoc/>
    public SheetReading? Read(int sheet)
    {
        _wording = PageReadings.Current(tab, sheet, _wording);
        return _wording is { } wording ? PageReadings.Place(tab, wording) : null;
    }

    /// <inheritdoc/>
    public bool Press(int sheet, int part) =>
        ItemOn(sheet, part) is { } item && tab.TryGetDocument() is { } document && PageClicks.Press(tab, document, sheet, item.Bounds.Middle);

    /// <inheritdoc/>
    public bool Focus(int sheet, int part) =>
        ItemOn(sheet, part) is { Kind: PageSemanticKind.FormField } item && tab.Forms.FocusAt(sheet, item.Bounds.Middle);

    /// <inheritdoc/>
    public bool MoveCaret(int sheet, int offset)
    {
        if (_wording is not { } wording || wording.Page != sheet)
        {
            return false;
        }

        PageCaret.MoveTo(tab, new(sheet, PageReadings.CharacterAt(wording.Map, offset)));
        return true;
    }

    /// <summary>Gets the field, link or note behind a part of the page last read.</summary>
    /// <param name="sheet">The page.</param>
    /// <param name="part">The part.</param>
    /// <returns>The item, or <see langword="null"/>.</returns>
    private PageSemanticItem? ItemOn(int sheet, int part) => _wording is { } wording && wording.Page == sheet ? wording.ItemAt(part) : null;
}
