// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.Versioning;
using HyperPdf.Core.Settings;
using HyperPdf.ViewModels.Services;
using HyperPdf.Viewer;
using HyperPdf.Viewer.Services;
using HyperPresentation.Platform.Windows;

namespace HyperPdf.Head.Windows;

/// <summary>Starts Hyper PDF Viewer on Windows.</summary>
[SupportedOSPlatform("windows")]
internal static class Program
{
    /// <summary>Opens the window, shows the documents named on the command line and runs until the window closes.</summary>
    /// <param name="args">The files or addresses to open.</param>
    [STAThread]
    private static void Main(string[] args)
    {
        // A second launch with files hands them to the viewer that is already running and ends.
        using var instance = SingleInstance.Start(args);
        if (instance is null)
        {
            return;
        }

        using var opened = WindowsPlatform.Open(RenderBackendSettings.ToPreference(new SettingsStore().Load().RenderBackend));
        var context = ViewerSession.UseWindowThread(opened.Window);
        using var services = AppServices.CreateDefault(DesktopPlatforms.Detect(), new ViewerRenderHead(opened.Window), SpellCheckers.Create);
        using var session = new ViewerSession(opened.Window, services, context);
        session.Follow(instance.Requests);
        session.Open(args);
        session.AskForLanguage();
        session.Run();
    }
}
