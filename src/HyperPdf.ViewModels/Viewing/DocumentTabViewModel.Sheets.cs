// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Viewing;

/// <content>The pages as sheets, which the page view of the tab's layout binds to.</content>
public sealed partial class DocumentTabViewModel
{
    /// <summary>What the tab shows after the title of a document with changes that are not saved.</summary>
    private const string UnsavedMark = " •";

    /// <summary>Gets the text of the document's tab: its title, with a dot after it while it has changes that are not saved.</summary>
    public string TabHeader => HasUnsavedChanges ? Title + UnsavedMark : Title;

    /// <summary>Gets the words after the page number box, such as "of 40"; empty until the document is open.</summary>
    public string PageCountText => PageCount == 0 ? string.Empty : UiText.Format("of {0}", PageCount);

    /// <summary>Gets the pages as sheets for the page view, once the document is open; <see langword="null"/> before.</summary>
    [Reactive]
    public partial HyperPresentation.Controls.Sheets.ISheetSource? Sheets { get; private set; }

    /// <summary>Gets how the page view sets out the pages.</summary>
    public HyperPresentation.Controls.Sheets.SheetArrangement Arrangement => PageArrangements.Of(LayoutMode, ScrollMode);

    /// <summary>Gets the renderer whose threads and tile cache the page view draws from.</summary>
    public HyperPresentation.Controls.Sheets.SheetRenderer SheetRenderer => _services.RenderHub.Sheets;
}
