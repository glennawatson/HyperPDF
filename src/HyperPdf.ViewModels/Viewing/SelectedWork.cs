// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>The work of a selected tab: one token for its open, search and rendering work, cancelled when it ends.</summary>
/// <param name="tab">The tab.</param>
[DebuggerDisplay("SelectedWork: {Token.IsCancellationRequested}")]
internal sealed class SelectedWork(DocumentTabViewModel tab) : IDisposable
{
    /// <summary>Cancels the work when the tab stops being selected.</summary>
    private readonly CancellationTokenSource _work = CancellationTokenSource.CreateLinkedTokenSource(tab.SheetRenderer.Scheduler.ShutdownToken);

    /// <summary>Gets the token the work runs under.</summary>
    internal CancellationToken Token => _work.Token;

    /// <summary>Gets the opening of the document, which lasts as long as the tab is selected.</summary>
    internal IObservable<RxVoid> Loading => tab.EnsureLoaded().Catch<RxVoid, Exception>(LoadFailed).Concat(Signal.Never<RxVoid>());

    /// <inheritdoc/>
    public void Dispose()
    {
        tab.EndSelectedWork();
        _work.Cancel();
        _work.Dispose();
    }

    /// <summary>Shows an error from loading the selected tab; a load that was cancelled because the tab was deselected is not one.</summary>
    /// <param name="error">The failure.</param>
    /// <returns>A signal that ends at once.</returns>
    private static IObservable<RxVoid> LoadFailed(Exception error)
    {
        if (error is not OperationCanceledException)
        {
            ErrorTrace.Write(error);
        }

        return Signal.Return(RxVoid.Default);
    }
}
