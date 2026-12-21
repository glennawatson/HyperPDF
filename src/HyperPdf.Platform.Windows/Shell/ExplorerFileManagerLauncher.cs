// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Platform;
using ReactiveUI.Primitives.Advanced;

namespace HyperPdf.Platform.Windows.Shell;

/// <summary>Opens File Explorer at a file's folder with the file selected, as Show in Folder does in other Windows apps.</summary>
[DebuggerDisplay("ExplorerFileManagerLauncher: File Explorer")]
public sealed class ExplorerFileManagerLauncher : IFileManagerLauncher
{
    /// <inheritdoc/>
    public IObservable<bool> ShowItem(string filePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(filePath);
        return new FromAsyncSignal<bool>(_ => ShowOnOwnThread(filePath));
    }

    /// <summary>Shows the file from a new thread, as the shell call needs a single-threaded apartment, which no pool thread has.</summary>
    /// <param name="filePath">The file.</param>
    /// <returns>Whether Explorer showed it.</returns>
    private static Task<bool> ShowOnOwnThread(string filePath)
    {
        var request = new ShowRequest(Path.GetFullPath(filePath), new(TaskCreationOptions.RunContinuationsAsynchronously));
        var thread = new Thread(static shown => ((ShowRequest)shown!).Run()) { IsBackground = true, Name = "Show in Explorer" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start(request);
        return request.Shown.Task;
    }

    /// <summary>A file to show.</summary>
    /// <param name="FilePath">The full path of the file.</param>
    /// <param name="Shown">Told whether Explorer showed it.</param>
    private sealed record ShowRequest(string FilePath, TaskCompletionSource<bool> Shown)
    {
        /// <summary>Shows the file from this thread.</summary>
        internal void Run()
        {
            try
            {
                Shown.SetResult(ExplorerCalls.Show(FilePath));
            }
            catch (Exception error)
            {
                Shown.SetException(error);
            }
        }
    }
}
