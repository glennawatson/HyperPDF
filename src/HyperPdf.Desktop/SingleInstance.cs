// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Diagnostics;
using HyperPdf.ViewModels.Services;
using ReactiveUI.Primitives.Advanced;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.Desktop;

/// <summary>
/// Keeps one viewer running for each user. A second launch hands its files to the first and ends, so the files open as tabs of the window
/// that is already there, which comes to the front. A pipe the operating system names for the user carries them, on every system.
/// </summary>
[DebuggerDisplay("SingleInstance: {_name}")]
public sealed class SingleInstance : IDisposable
{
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
    public static SingleInstance? Start(ReadOnlySpan<string> paths, Func<string> takeForegroundRight) => Start(paths, takeForegroundRight, InstanceRequests.NameFor(Environment.UserName));

    /// <inheritdoc/>
    public void Dispose()
    {
        _listening?.Dispose();
        _requests.Dispose();
    }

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

        return InstanceRequests.Forward(name, paths, takeForegroundRight) ? null : new(name, paths.ToArray(), false);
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
            server => new FromAsyncSignal<LaunchRequest>(ended => Task.Factory.StartNew(
                    static wait => ((LaunchWait)wait!).Read(),
                    new LaunchWait(server, ended),
                    CancellationToken.None,
                    TaskCreationOptions.LongRunning,
                    TaskScheduler.Default))
                .Do(_requests.OnNext)
                .Select(static _ => RxVoid.Default));

    /// <summary>The wait for one second launch.</summary>
    /// <param name="Server">The pipe it connects to.</param>
    /// <param name="Ended">Cancelled when the viewer ends.</param>
    private sealed record LaunchWait(NamedPipeServerStream Server, CancellationToken Ended)
    {
        /// <summary>Waits for the launch.</summary>
        /// <returns>What it handed over.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal LaunchRequest Read() => InstanceRequests.ReadRequest(Server, Ended);
    }
}
