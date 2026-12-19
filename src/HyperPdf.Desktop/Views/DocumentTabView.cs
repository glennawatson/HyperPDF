// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.ViewModels.Services;
using HyperPdf.ViewModels.Viewing;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;

namespace HyperPdf.Desktop.Views;

/// <summary>Makes the signature state once the tab shown holds a signed document, and opens the pop-ups over the pages.</summary>
[DebuggerDisplay("DocumentTabView: {Content.Header}")]
public sealed partial class DocumentTabView
{
    /// <summary>Makes a signed document's signature state.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="count">The number of signatures.</param>
    private static void MakeSignatures(DocumentTabViewModel tab, int count)
    {
        if (count == 0)
        {
            return;
        }

        _ = tab.Signatures;
    }

    /// <summary>Watches the tab for what needs more than a binding: its signatures and the pop-ups over its pages.</summary>
    /// <param name="viewModel">The tab.</param>
    /// <param name="bindings">The view's bindings.</param>
    private partial void OnBound(DocumentTabViewModel viewModel, MultipleDisposable bindings)
    {
        bindings.Add(viewModel.WhenChanged(static tab => tab.SignatureCount).SubscribeSafe(count => MakeSignatures(viewModel, count), ErrorTrace.Write));
        bindings.Add(PageTabPopups.Follow(viewModel, Pages));
    }
}
