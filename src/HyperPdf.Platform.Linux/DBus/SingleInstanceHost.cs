// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Platform;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Advanced;
using ReactiveUI.Primitives.Signals;
using Tmds.DBus.Protocol;

namespace HyperPdf.Platform.Linux.DBus;

/// <summary>
/// Keeps one viewer process per session. The first process owns the application's D-Bus name and serves
/// <c>org.freedesktop.Application</c>; later launches (for example from Dolphin) forward their files to it and exit,
/// so every document opens as a tab in the existing window.
/// </summary>
[DebuggerDisplay("SingleInstanceHost: {AppIdentity.ApplicationId}")]
public sealed class SingleInstanceHost : ISingleInstance
{
    /// <summary>The connection that owns the name.</summary>
    private readonly DBusConnection _connection;

    /// <summary>1 once disposed.</summary>
    private int _disposed;

    /// <summary>Initializes a new instance of the <see cref="SingleInstanceHost"/> class.</summary>
    /// <param name="connection">The connection that owns the name.</param>
    internal SingleInstanceHost(DBusConnection connection)
    {
        _connection = connection;
        OpenRequests = new(KeptOpenRequests);
    }

    /// <summary>Gets the requests from other processes to open documents or activate the window, emitted on a D-Bus thread.</summary>
    public AsObservableSignal<OpenRequest> OpenRequests { get; }

    /// <summary>Gets requests received from other processes.</summary>
    internal Signal<OpenRequest> KeptOpenRequests { get; } = new();

    /// <summary>Asks a running instance to open documents.</summary>
    /// <param name="uris">Paths or URIs to open; empty to just raise the window.</param>
    /// <param name="activationToken">The activation token from the environment, if any.</param>
    /// <returns>A cold signal giving once <see langword="true"/> when a running instance accepted the request; unsubscribing stops waiting.</returns>
    public static IObservable<bool> TryForward(string[] uris, string? activationToken)
    {
        // The connection is closed when the request ends or the caller unsubscribes.
        return SessionBus.TryConnect()
            .SwitchMap(connection => connection is null
                ? Signal.Return(false)
                : Signal.Using(() => connection, open => InstanceBus.Forward(open, uris, activationToken)));
    }

    /// <summary>Claims the application's D-Bus name.</summary>
    /// <returns>A cold signal giving once the host, or <see langword="null"/> when there is no session bus or another instance owns the name.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static IObservable<SingleInstanceHost?> TryStart() =>
        SessionBus.TryConnect()
            .SwitchMap(static connection => connection is null
                ? Signal.Return<SingleInstanceHost?>(null)
                : InstanceBus.Claim(connection));

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _connection.Dispose();
        KeptOpenRequests.OnCompleted();
        KeptOpenRequests.Dispose();
    }
}
