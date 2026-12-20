// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Forms;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Advanced;

namespace HyperPdf.ViewModels;

/// <summary>Runs what documents ask for as they close.</summary>
internal static class ClosingDocuments
{
    /// <summary>Runs the document actions that happen before a document closes, for each tab about to close.</summary>
    /// <param name="closing">The tabs.</param>
    /// <returns>A cold signal that ends once every tab's actions have run, one after another.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IObservable<RxVoid> RunWillClose(List<DocumentTabViewModel> closing) =>
        new MaxConcurrentEnumerableBlendSignal<FormActionResult>(WillCloseEvents(closing), 1).Count().Select(static _ => RxVoid.Default);

    /// <summary>Makes the will-close actions of each tab, one at a time as the caller moves along.</summary>
    /// <param name="closing">The tabs.</param>
    /// <returns>A cold signal per tab.</returns>
    private static IEnumerable<IObservable<FormActionResult>> WillCloseEvents(List<DocumentTabViewModel> closing)
    {
        foreach (var tab in closing)
        {
            yield return tab.Forms.RunDocumentEvent(FormDocumentEvent.WillClose);
        }
    }
}
