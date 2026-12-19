// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Platform;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.Platform.Windows.Shell;

/// <summary>Opens File Explorer at a file's folder with the file selected, as Show in Folder does in other Windows apps.</summary>
[DebuggerDisplay("ExplorerFileManagerLauncher: File Explorer")]
public sealed class ExplorerFileManagerLauncher : IFileManagerLauncher
{
    /// <inheritdoc/>
    public IObservable<bool> ShowItem(string filePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(filePath);

        // The shell call needs a single-threaded apartment, so it runs on a thread of its own, started by the subscription.
        return Signal.Create<bool>(observer =>
        {
            var thread = new Thread(() =>
            {
                observer.OnNext(ExplorerCalls.Show(Path.GetFullPath(filePath)));
                observer.OnCompleted();
            }) { IsBackground = true, Name = "Show in Explorer" };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            return Scope.Create(static () => { });
        });
    }
}
