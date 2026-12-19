// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.ViewModels;
using HyperPdf.ViewModels.Services;
using HyperPresentation.Controls.Hosting;

namespace HyperPdf.Desktop;

/// <summary>Holds a window open while the reader is asked whether to lose what they have not saved.</summary>
internal static class WindowClosing
{
    /// <summary>Asks before the window closes over unsaved documents.</summary>
    /// <param name="requests">The reader's requests to close the window.</param>
    /// <param name="main">The window's view model.</param>
    /// <param name="close">Closes the window without asking.</param>
    /// <returns>The watch, which ends when disposed.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IDisposable AskFirst(IObservable<QuitRequest> requests, MainViewModel main, Action close) =>
        requests
            .Where(request => NeedsAnswer(request, main))
            .SwitchMap(_ => main.ConfirmDiscard())
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .SubscribeSafe(
                go =>
                {
                    if (go)
                    {
                        close();
                    }
                },
                ErrorTrace.Write);

    /// <summary>Holds the window open when documents are not saved.</summary>
    /// <param name="request">The request to close.</param>
    /// <param name="main">The window's view model.</param>
    /// <returns><see langword="true"/> to ask the reader. A request made while the question is open leaves the one question there.</returns>
    private static bool NeedsAnswer(QuitRequest request, MainViewModel main)
    {
        request.Cancel = main.HasUnsavedTabs;
        return request.Cancel && !main.IsConfirmingDiscard;
    }
}
