// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Platform;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.Platform.Linux.DBus;

/// <summary>Shows files in the desktop file manager (Dolphin, Nautilus, ...) through <c>org.freedesktop.FileManager1</c>.</summary>
[DebuggerDisplay("DBusFileManagerLauncher: FileManager1")]
public sealed class DBusFileManagerLauncher : IFileManagerLauncher
{
    /// <inheritdoc/>
    public IObservable<bool> ShowItem(string filePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(filePath);

        // The connection is closed when the request ends or the caller unsubscribes.
        return SessionBus.TryConnect()
            .SwitchMap(connection => connection is null
                ? Signal.Return(false)
                : Signal.Using(() => connection, open => FileManagerCalls.Show(open, filePath)));
    }
}
