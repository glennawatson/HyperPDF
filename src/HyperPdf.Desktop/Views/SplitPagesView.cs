// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.ViewModels.Viewing;
using ReactiveUI.Primitives.Disposables;

namespace HyperPdf.Desktop.Views;

/// <summary>Opens the pop-ups over the pages of a document's second view.</summary>
[DebuggerDisplay("SplitPagesView: {PageCount.Text}")]
public sealed partial class SplitPagesView
{
    /// <summary>Watches the view for the pop-ups over its pages.</summary>
    /// <param name="viewModel">The second view's view model.</param>
    /// <param name="bindings">The view's bindings.</param>
    private partial void OnBound(DocumentTabViewModel viewModel, MultipleDisposable bindings) => bindings.Add(PageTabPopups.Follow(viewModel, Pages));
}
