// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Diagnostics;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;
using Tmds.DBus.Protocol;

namespace HyperPdf.Platform.Linux.DBus;

/// <summary>Asks the desktop's file manager to show a file.</summary>
internal static class FileManagerCalls
{
    /// <summary>The file manager service and interface name.</summary>
    private const string FileManagerName = "org.freedesktop.FileManager1";

    /// <summary>The file manager object path.</summary>
    private const string FileManagerPath = "/org/freedesktop/FileManager1";

    /// <summary>Asks the file manager to show the file.</summary>
    /// <param name="connection">The open session bus.</param>
    /// <param name="filePath">The file.</param>
    /// <returns>A cold signal giving once <see langword="true"/> when the file manager accepted the request.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IObservable<bool> Show(DBusConnection connection, string filePath) =>
        Signal.Defer(() =>
            {
                MessageBuffer message;
                using (var writer = connection.GetMessageWriter())
                {
                    writer.WriteMethodCallHeader(FileManagerName, FileManagerPath, FileManagerName, "ShowItems", "ass");
                    writer.WriteArray(new[] { new Uri(Path.GetFullPath(filePath)).AbsoluteUri });
                    writer.WriteString(string.Empty);
                    message = writer.CreateMessage();
                }

                // The D-Bus library's own async call, awaited once here; unsubscribing stops waiting for the answer.
                return Signal.FromAsync(async token =>
                {
                    await connection.CallMethodAsync(message).WaitAsync(token).ConfigureAwait(false);
                    return true;
                });
            })
            .Catch<bool, DBusErrorReplyException>(static ex =>
            {
                AppLog.Warning(ex, "ShowItems failed.");
                return Signal.Return(false);
            });
}
