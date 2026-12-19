// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

// Each head compiles this file; the build writes the other half of the class from app.ui.json.

using HyperPdf.Core.Settings;
using HyperPresentation.App;
using HyperPresentation.Controls.Elements;
using HyperPresentation.Controls.Hosting;
using HyperPresentation.Platform;

namespace HyperPdf.Desktop;

/// <summary>The viewer's app class: how its main window opens.</summary>
internal sealed partial class HyperPdfApp
{
    /// <summary>The session the window shows, which the caller owns.</summary>
    private readonly DesktopSession _session;

    /// <summary>Initializes a new instance of the <see cref="HyperPdfApp"/> class.</summary>
    /// <param name="session">The session the window shows.</param>
    internal HyperPdfApp(DesktopSession session) => _session = session;

    /// <summary>Opens the main window with the renderer chosen in the viewer's settings, as large as it was left.</summary>
    /// <returns>The window, which the caller owns.</returns>
    /// <remarks>
    /// The generated Open takes its renderer from the ChoosingRenderer hook, which the analyzers do not let this file implement,
    /// so the window is attached here.
    /// </remarks>
    internal UiWindow OpenWithChosenRenderer()
    {
        var settings = new SettingsStore().Load();
        var options = new UiWindowOptions(Name, (int)settings.WindowWidth, (int)settings.WindowHeight) { Media = PlatformHost.CreateMedia(), KeyBindings = _session.Keys };
        var preference = RenderBackendSettings.ToPreference(settings.RenderBackend);

        // PlatformHost is the one of the platform project this head references.
        var window = UiApp.Attach(PlatformHost.OpenWindow(Id, preference, options.Logger), CreateContent(), options);
        if (settings.WindowMaximized)
        {
            window.Platform.SetMaximized(true);
        }

        return window;
    }

    /// <summary>Gets the window's content.</summary>
    /// <returns>The main layout's tree.</returns>
    private partial IElement CreateContent() => _session.Content;
}
