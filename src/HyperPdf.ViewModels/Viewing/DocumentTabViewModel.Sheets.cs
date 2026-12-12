// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Viewing;

/// <content>The pages as sheets, which the page view of the tab's layout binds to.</content>
public sealed partial class DocumentTabViewModel
{
    /// <summary>Gets the pages as sheets for the page view, once the document is open; <see langword="null"/> before.</summary>
    [Reactive]
    public partial HyperPresentation.Controls.Sheets.ISheetSource? Sheets { get; private set; }

    /// <summary>Gets the renderer whose threads and tile cache the page view draws from.</summary>
    public HyperPresentation.Controls.Sheets.SheetRenderer SheetRenderer => _services.RenderHub.Sheets;
}
