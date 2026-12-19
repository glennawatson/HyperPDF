// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;
using Tmds.DBus.Protocol;

namespace HyperPdf.Platform.Linux.DBus;

/// <summary>
/// Prints through the XDG desktop portal (<c>org.freedesktop.portal.Print</c>), which shows the desktop's own print
/// dialog (KDE's on Plasma) and prints the PDF it is handed. Works inside and outside sandboxes.
/// </summary>
[DebuggerDisplay("PortalPrintService: Print portal")]
public sealed class PortalPrintService
{
    /// <summary>Gets a value indicating whether a session bus, and so the portal, can be reached.</summary>
    public bool IsAvailable => !string.IsNullOrEmpty(DBusAddress.Session);

    /// <summary>Hands a PDF to the portal, which shows the desktop's print dialog.</summary>
    /// <param name="filePath">The PDF.</param>
    /// <param name="title">The job title.</param>
    /// <returns>A cold signal giving <see langword="true"/> once when the portal accepted the file; unsubscribing stops waiting for the portal.</returns>
    public IObservable<bool> Print(string filePath, string title)
    {
        ArgumentException.ThrowIfNullOrEmpty(filePath);
        ArgumentNullException.ThrowIfNull(title);

        // The connection and the file handle are released when the request ends or the caller unsubscribes.
        return SessionBus.TryConnect()
            .SwitchMap(connection => connection is null
                ? Signal.Return(false)
                : Signal.Using(() => connection, open => Signal.Using(() => File.OpenHandle(filePath), file => PortalPrintCalls.Send(open, file, title))));
    }
}
