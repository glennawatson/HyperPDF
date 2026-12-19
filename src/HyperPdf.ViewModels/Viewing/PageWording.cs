// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Reading;
using HyperPresentation.Controls.Sheets;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>What a screen reader reads of a page, whatever the text cursor and the selection are doing.</summary>
/// <param name="TextKey">The text it was read from, which is another once the document's text changes.</param>
/// <param name="ContentVersion">The version of the page's content it was read from, which changes as fields are filled in.</param>
/// <param name="Page">The page.</param>
/// <param name="Name">What the page is called, such as "Page 2 of 10".</param>
/// <param name="Text">The page's text, in reading order when the document can describe its layout.</param>
/// <param name="Map">The page character each character of the text comes from, or <see langword="null"/> when they are the same.</param>
/// <param name="Items">The form fields, links and notes, which are the last of the parts.</param>
/// <param name="Parts">The blocks of text, then the items.</param>
[DebuggerDisplay("PageWording: page {Page}, {Parts.Length} parts")]
internal sealed record PageWording(long TextKey, int ContentVersion, int Page, string Name, string Text, int[]? Map, PageSemanticItem[] Items, SheetReadingPart[] Parts)
{
    /// <summary>Gets the item behind a part.</summary>
    /// <param name="part">The part.</param>
    /// <returns>The field, link or note, or <see langword="null"/> for a block of text.</returns>
    internal PageSemanticItem? ItemAt(int part)
    {
        var at = part - (Parts.Length - Items.Length);
        return (uint)at < (uint)Items.Length ? Items[at] : null;
    }
}
