// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using HyperPdf.ViewModels;
using HyperPdf.ViewModels.Services;

namespace HyperPdf.Desktop;

/// <summary>
/// Hands things to the desktop: a web or mail address to the app that opens it, a file to the app it belongs to, and documents to
/// a new viewer window. The desktop's own launcher does the work on every system, through the shell start of a process.
/// </summary>
public static class ShellLauncher
{
    /// <summary>Opens a web or mail address in the app the desktop uses for it. Other kinds of address are not opened, as a document could name any program.</summary>
    /// <param name="address">The address.</param>
    /// <returns><see langword="true"/> when the desktop took the address.</returns>
    public static bool OpenLink(Uri address)
    {
        ArgumentNullException.ThrowIfNull(address);
        return address.IsAbsoluteUri && address.Scheme is "http" or "https" or "mailto" && Launch(address.AbsoluteUri);
    }

    /// <summary>Opens a file in the app the desktop uses for it.</summary>
    /// <param name="path">The file.</param>
    /// <returns><see langword="true"/> when the file exists and the desktop took it.</returns>
    public static bool OpenFile(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        return File.Exists(path) && Launch(Path.GetFullPath(path));
    }

    /// <summary>
    /// Starts another viewer window on some documents. Each window is its own process, with a render backend of its own, so one window
    /// cannot take another down with it. The new window does not hand its documents to the viewer already running.
    /// </summary>
    /// <param name="request">The documents the new window opens.</param>
    /// <returns><see langword="true"/> when the new window was started.</returns>
    [ExcludeFromCodeCoverage(Justification = "Starts another copy of the program, which a test run must not do.")]
    public static bool OpenWindow(NewWindowRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (Environment.ProcessPath is not { Length: > 0 } viewer)
        {
            return false;
        }

        var start = new ProcessStartInfo(viewer) { UseShellExecute = false };
        start.ArgumentList.Add(SingleInstance.NewWindowOption);
        foreach (var path in request.Paths)
        {
            start.ArgumentList.Add(path);
        }

        return Start(start);
    }

    /// <summary>
    /// Starts the new version an update put in place, once this one has let go of being the running viewer. An app bundle starts
    /// through macOS's own launcher, as a new copy, since this one may not have ended yet.
    /// </summary>
    /// <param name="program">The AppImage file or app bundle the update replaced.</param>
    /// <returns><see langword="true"/> when the new version was started.</returns>
    [ExcludeFromCodeCoverage(Justification = "Starts another copy of the program, which a test run must not do.")]
    public static bool Relaunch(string program)
    {
        ArgumentException.ThrowIfNullOrEmpty(program);
        if (Directory.Exists(program))
        {
            var bundle = new ProcessStartInfo("/usr/bin/open") { UseShellExecute = false };
            bundle.ArgumentList.Add("-n");
            bundle.ArgumentList.Add(program);
            return Start(bundle);
        }

        return File.Exists(program) && Start(new(program) { UseShellExecute = false });
    }

    /// <summary>Hands a target to the desktop's launcher.</summary>
    /// <param name="target">The address or file path.</param>
    /// <returns><see langword="true"/> when the desktop took it.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [ExcludeFromCodeCoverage(Justification = "Hands the target to the desktop's own launcher.")]
    private static bool Launch(string target) => Start(new(target) { UseShellExecute = true });

    /// <summary>Starts a process and lets it go.</summary>
    /// <param name="start">The program and its arguments.</param>
    /// <returns><see langword="true"/> when the process started.</returns>
    [ExcludeFromCodeCoverage(Justification = "Starts a process of the desktop's choice.")]
    private static bool Start(ProcessStartInfo start)
    {
        try
        {
            using var process = Process.Start(start);
            return true;
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException or PlatformNotSupportedException)
        {
            // The desktop has no app for the target, or no launcher at all. The viewer carries on without it.
            ErrorTrace.Write(error);
            return false;
        }
    }
}
