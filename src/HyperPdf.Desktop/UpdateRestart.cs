// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.ViewModels;

namespace HyperPdf.Desktop;

/// <summary>Closes the window so the new version an update put in place can start instead, once the reader agrees to lose what is not saved.</summary>
internal static class UpdateRestart
{
    /// <summary>Answers the requests to restart on the new version.</summary>
    /// <param name="main">The window's view model.</param>
    /// <param name="session">The session, which records the program to start once the window has closed.</param>
    /// <param name="close">Closes the window without asking again.</param>
    /// <returns>The handler, which ends when disposed.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IDisposable Follow(MainViewModel main, DesktopSession session, Action close) =>
        main.Updates.RestartInteraction.RegisterHandler(context =>
            (main.HasUnsavedTabs ? main.ConfirmDiscard() : Signal.Return(true))
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Do(go =>
                {
                    context.SetOutput(RxVoid.Default);
                    if (!go)
                    {
                        return;
                    }

                    session.RelaunchProgram = context.Input;
                    close();
                }));
}
