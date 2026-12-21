// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

// Each head compiles this file. The platform projects the head references decide which system it starts on.

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using HyperPdf.Core.Settings;
using HyperPdf.Platform;

namespace HyperPdf.Desktop.Start;

/// <summary>Starts Hyper PDF Viewer.</summary>
internal static class Program
{
    /// <summary>Opens the window, shows the documents named on the command line and runs until the window closes.</summary>
    /// <param name="args">The files or addresses to open.</param>
    [STAThread]
    [ExcludeFromCodeCoverage(Justification = "Runs the window until the reader closes it.")]
    private static void Main(string[] args)
    {
        // The new version an update put in place starts only once this one has stopped being the running viewer, or it would hand
        // its launch to this one and end.
        if (Run(args) is { } relaunch)
        {
            _ = ShellLauncher.Relaunch(relaunch);
        }
    }

    /// <summary>Runs the viewer until its window closes.</summary>
    /// <param name="args">The files or addresses to open.</param>
    /// <returns>The new version to start once this one has ended, or <see langword="null"/>.</returns>
    [ExcludeFromCodeCoverage(Justification = "Runs the window until the reader closes it.")]
    private static string? Run(string[] args)
    {
        // A second launch hands its files to the viewer that is already running and ends.
        using var instance = SingleInstance.Start(args, PlatformDesktop.TakeForegroundRight);
        if (instance is null)
        {
            return null;
        }

        // Before the settings are read, as they may be in a folder of the app's old name.
        _ = LegacyDataFolders.MoveAll();
        var session = new DesktopSession();
        using var window = new HyperPdfApp(session).OpenWithChosenRenderer();

        // The session ends before the window does, while the tree it is bound to is still there.
        using (session)
        {
            DesktopApp.Start(
                session,
                window,
                instance,
                PlatformDesktop.Create(),
                static () => PlatformDesktop.CreateSpellChecker(CultureInfo.CurrentUICulture, DesktopApp.DictionaryDirectory));

            // The computer sleeping or the session ending can stop the app without the window closing.
            using var ending = DesktopApp.SaveWhenTheSystemStops(window.Suspending, window.SessionEnding, () => session.Save(window.Platform));
            window.Run();
            session.Save(window.Platform);
            return session.RelaunchProgram;
        }
    }
}
