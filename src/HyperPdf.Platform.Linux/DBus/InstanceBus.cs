// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Diagnostics;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;
using Tmds.DBus.Protocol;

namespace HyperPdf.Platform.Linux.DBus;

/// <summary>Claims the app's name on the session bus and forwards files to its owner.</summary>
internal static class InstanceBus
{
    /// <summary>How long a forwarding launch waits for the primary instance.</summary>
    private static readonly TimeSpan ForwardTimeout = TimeSpan.FromSeconds(3);

    /// <summary>Gets the activation token handed to this process by the launcher, if any.</summary>
    /// <returns>The token.</returns>
    internal static string? GetLaunchActivationToken()
    {
        var token = Environment.GetEnvironmentVariable("XDG_ACTIVATION_TOKEN");
        return !string.IsNullOrEmpty(token) ? token : Environment.GetEnvironmentVariable("DESKTOP_STARTUP_ID");
    }

    /// <summary>Sends the open or activate call to a running instance.</summary>
    /// <param name="connection">The open session bus.</param>
    /// <param name="uris">Paths or URIs to open; empty to just raise the window.</param>
    /// <param name="activationToken">The activation token from the environment, if any.</param>
    /// <returns>A cold signal giving once whether the running instance accepted the request.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IObservable<bool> Forward(DBusConnection connection, string[] uris, string? activationToken) =>
        Signal.Defer(() =>
            {
                MessageBuffer message;
                using (var writer = connection.GetMessageWriter())
                {
                    var forwards = uris.Length > 0;
                    var method = forwards ? ApplicationInterface.OpenMethod : ApplicationInterface.ActivateMethod;
                    writer.WriteMethodCallHeader(AppIdentity.ApplicationId, AppIdentity.ObjectPath, ApplicationInterface.Name, method, forwards ? "asa{sv}" : "a{sv}", MessageFlags.NoAutoStart);
                    if (forwards)
                    {
                        writer.WriteArray(uris);
                    }

                    writer.WriteDictionary(ApplicationInterface.CreatePlatformData(activationToken));
                    message = writer.CreateMessage();
                }

                // The D-Bus library's own async call, awaited once here; unsubscribing stops waiting for the answer.
                return Signal.FromAsync(async token =>
                {
                    await connection.CallMethodAsync(message).WaitAsync(token).ConfigureAwait(false);
                    return true;
                });
            })
            .Timeout(ForwardTimeout)
            .Catch<bool, DBusErrorReplyException>(static _ => Signal.Return(false))
            .Catch<bool, TimeoutException>(static _ => Signal.Return(false))
            .Catch<bool, DBusConnectionException>(static _ => Signal.Return(false));

    /// <summary>Asks the bus for the application's name on a connection.</summary>
    /// <param name="connection">The open session bus; owned by the host once the name is claimed, closed otherwise.</param>
    /// <returns>A cold signal giving once the host, or <see langword="null"/> when another instance owns the name.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IObservable<SingleInstanceHost?> Claim(DBusConnection connection) =>
        Signal.Defer(() =>
        {
            var host = new SingleInstanceHost(connection);
            connection.AddMethodHandler(new ApplicationMethodHandler(host.KeptOpenRequests.OnNext));

            // The D-Bus library's own async call, awaited once here.
            return Signal.FromAsync(() => connection.TryRequestNameAsync(AppIdentity.ApplicationId, RequestNameOptions.None))
                .Catch<bool, DBusErrorReplyException>(static ex =>
                {
                    AppLog.Warning(ex, $"Could not claim {AppIdentity.ApplicationId}.");
                    return Signal.Return(false);
                })
                .Select(claimed =>
                {
                    if (claimed)
                    {
                        return host;
                    }

                    host.Dispose();
                    return null;
                });
        });
}
