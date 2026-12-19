// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using HyperPdf.Core;
using HyperPdf.Core.Diagnostics;
using HyperPdf.Core.Reactive;
using HyperPdf.ViewModels.Services;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.Desktop;

/// <summary>
/// Keeps one viewer running for each user. A second launch hands its files to the first and ends, so the files open as tabs of the window
/// that is already there, which comes to the front. A pipe the operating system names for the user carries them, on every system.
/// </summary>
[DebuggerDisplay("SingleInstance: {_name}")]
public sealed class SingleInstance : IDisposable
{
    /// <summary>The start of the pipe's name; the user's name follows, so each user has a pipe of their own.</summary>
    private const string PipePrefix = "HyperPdfViewer-";

    /// <summary>The longest user name that goes into the pipe's name as it is.</summary>
    private const int LongestUserName = 20;

    /// <summary>The bytes of a hash that name the pipe of a user with a long name.</summary>
    private const int HashBytes = 8;

    /// <summary>The longest a second launch waits for the first to answer, in milliseconds.</summary>
    private const int ConnectMilliseconds = 250;

    /// <summary>The pipe's name.</summary>
    private readonly string _name;

    /// <summary>Carries what each second launch handed over.</summary>
    private readonly Signal<LaunchRequest> _requests = new();

    /// <summary>The wait for second launches, which runs until the viewer ends, or <see langword="null"/> for a new window, which leaves them to the first.</summary>
    private readonly IDisposable? _listening;

    /// <summary>Initializes a new instance of the <see cref="SingleInstance"/> class.</summary>
    /// <param name="name">The pipe's name.</param>
    /// <param name="paths">The files or addresses this launch opens.</param>
    /// <param name="isNewWindow">Whether this launch is another window of a viewer already running.</param>
    private SingleInstance(string name, string[] paths, bool isNewWindow)
    {
        _name = name;
        Paths = paths;
        IsNewWindow = isNewWindow;
        _listening = isNewWindow ? null : Listen().SubscribeSafe(static _ => { }, ErrorTrace.Write);
    }

    /// <summary>Gets the option that starts another window of the viewer already running, which keeps its files instead of handing them over.</summary>
    public static string NewWindowOption => "--new-window";

    /// <summary>Gets what each second launch handed over: its files, or none when it only asks for the window.</summary>
    public IObservable<LaunchRequest> Requests => _requests;

    /// <summary>Gets the files or addresses this launch opens, without the new window option.</summary>
    public string[] Paths { get; }

    /// <summary>Gets a value indicating whether this launch is another window, which leaves the saved session to the first window.</summary>
    public bool IsNewWindow { get; }

    /// <summary>Hands the files to the viewer that is already running, or becomes the viewer that runs.</summary>
    /// <param name="paths">The files or addresses named on the command line.</param>
    /// <param name="takeForegroundRight">Gets the token that lets the running window come to the front.</param>
    /// <returns>The running viewer's pipe when this launch is the first, or <see langword="null"/> when the files went to the first and this launch should end.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static SingleInstance? Start(ReadOnlySpan<string> paths, Func<string> takeForegroundRight) => Start(paths, takeForegroundRight, NameFor(Environment.UserName));

    /// <inheritdoc/>
    public void Dispose()
    {
        _listening?.Dispose();
        _requests.Dispose();
    }

    /// <summary>Gets the pipe name of a user. macOS limits a socket path to 104 characters and puts the pipe in a long temporary folder, so a long user name becomes a hash of itself.</summary>
    /// <param name="user">The user's name.</param>
    /// <returns>The pipe's name.</returns>
    internal static string NameFor(string user) => user.Length <= LongestUserName
        ? PipePrefix + user
        : PipePrefix + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(user)), 0, HashBytes);

    /// <summary>Hands the files to the viewer listening on a pipe, or becomes the viewer that listens on it.</summary>
    /// <param name="paths">The files or addresses named on the command line.</param>
    /// <param name="takeForegroundRight">Gets the token that lets the running window come to the front.</param>
    /// <param name="name">The pipe's name.</param>
    /// <returns>The viewer's pipe when this launch is the first, or <see langword="null"/> when the files went to the first.</returns>
    internal static SingleInstance? Start(ReadOnlySpan<string> paths, Func<string> takeForegroundRight, string name)
    {
        ArgumentNullException.ThrowIfNull(takeForegroundRight);
        if (!paths.IsEmpty && paths[0] == NewWindowOption)
        {
            return new(name, paths[1..].ToArray(), true);
        }

        return Forward(name, paths, takeForegroundRight) ? null : new(name, paths.ToArray(), false);
    }

    /// <summary>Writes the token and the files to the running viewer, one on each line.</summary>
    /// <param name="name">The pipe's name.</param>
    /// <param name="paths">The files or addresses.</param>
    /// <param name="takeForegroundRight">Gets the token that lets the running window come to the front.</param>
    /// <returns><see langword="true"/> when a viewer was running and took them.</returns>
    private static bool Forward(string name, ReadOnlySpan<string> paths, Func<string> takeForegroundRight)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", name, PipeDirection.Out, PipeOptions.CurrentUserOnly);

            // With no files most launches are the first, so it looks once and does not hold the window up.
            client.Connect(paths.IsEmpty ? 0 : ConnectMilliseconds);
            using var writer = new StreamWriter(client, Encoding.UTF8);
            writer.WriteLine(takeForegroundRight());
            for (var i = 0; i < paths.Length; i++)
            {
                // A relative name means a place in this launch's folder, which the running viewer does not share.
                writer.WriteLine(Uri.TryCreate(paths[i], UriKind.Absolute, out var address) && address.Scheme != Uri.UriSchemeFile ? paths[i] : Path.GetFullPath(paths[i]));
            }

            writer.Flush();
            return true;
        }
        catch (Exception error) when (error is TimeoutException or IOException or UnauthorizedAccessException)
        {
            // Nothing is running, or what runs cannot be reached: this launch becomes the viewer.
            return false;
        }
    }

    /// <summary>Waits for a launch to connect and reads what it writes.</summary>
    /// <param name="server">The pipe.</param>
    /// <param name="ended">Ends the wait, which closes the pipe so the blocked call ends.</param>
    /// <returns>The token and the files.</returns>
    private static LaunchRequest ReadRequest(NamedPipeServerStream server, CancellationToken ended)
    {
        using var stop = ended.UnsafeRegister(static state => ((NamedPipeServerStream)Required.Value(state)).Dispose(), server);
        server.WaitForConnection();
        using var reader = new StreamReader(server, Encoding.UTF8);
        var token = reader.ReadLine() ?? string.Empty;
        var files = new List<string>();
        while (reader.ReadLine() is { Length: > 0 } line)
        {
            files.Add(line);
        }

        return new(token, files);
    }

    /// <summary>Takes the files of each second launch; the repeat ends when the subscription is disposed with the viewer.</summary>
    /// <returns>A signal that serves one second launch after another.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> Listen() =>
        AcceptOne()
            .Repeat()
            .Catch<RxVoid, Exception>(static error =>
            {
                if (error is not (IOException or ObjectDisposedException))
                {
                    return Signal.Throw<RxVoid>(error);
                }

                AppLog.Error(error, "The wait for a second launch ended.");
                return Signal.Empty<RxVoid>();
            });

    /// <summary>Waits for one second launch and passes on what it handed over.</summary>
    /// <returns>A cold signal that ends once the launch has been served.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> AcceptOne() =>
        // Waiting for a launch blocks, so it gets a thread of its own, which unsubscribing ends.
        Signal.Using(
            () => new NamedPipeServerStream(_name, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly),
            server => DedicatedThread.Run("HyperPdf single instance", ended => ReadRequest(server, ended))
                .Do(_requests.OnNext)
                .Select(static _ => RxVoid.Default));
}
