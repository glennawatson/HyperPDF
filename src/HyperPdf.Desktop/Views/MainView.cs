// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.ViewModels;
using ReactiveUI.Primitives.Disposables;

namespace HyperPdf.Desktop.Views;

/// <summary>Shows tab previews once the main layout is bound.</summary>
[DebuggerDisplay("MainView: {Content.Name}")]
public sealed partial class MainView
{
    /// <summary>Follows the pointer over the tabs.</summary>
    /// <param name="viewModel">The window's view model.</param>
    /// <param name="bindings">The view's bindings.</param>
    private partial void OnBound(MainViewModel viewModel, MultipleDisposable bindings) => bindings.Add(TabPreviews.Follow(Tabs, viewModel));
}
