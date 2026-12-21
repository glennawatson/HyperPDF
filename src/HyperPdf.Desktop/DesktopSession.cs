// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Desktop.Views;
using HyperPdf.ViewModels;
using HyperPdf.ViewModels.Services;
using HyperPresentation.App.State;
using HyperPresentation.Controls.Elements;
using HyperPresentation.Controls.KeyBindings;
using HyperPresentation.Windowing.Windows;

namespace HyperPdf.Desktop;

/// <summary>One window of the viewer: its main layout and, once started, its services, view model and what keeps them bound.</summary>
[DebuggerDisplay("DesktopSession")]
public sealed class DesktopSession : IDisposable
{
    /// <summary>Gets the tree the window shows.</summary>
    public IElement Content => View.Content;

    /// <summary>Gets the key table the window reads.</summary>
    public KeyBindingRegistry Keys { get; } = DesktopShortcuts.Create();

    /// <summary>Gets the window's view model, once the session has started.</summary>
    public MainViewModel? Main { get; internal set; }

    /// <summary>Gets the AppImage file or app bundle to start once the window has closed, or <see langword="null"/> when the viewer just ends.</summary>
    public string? RelaunchProgram { get; internal set; }

    /// <summary>Gets the main layout.</summary>
    internal MainView View { get; } = new();

    /// <summary>Gets or sets the application services, which the session owns.</summary>
    internal AppServices? Services { get; set; }

    /// <summary>Gets the bindings and watches, which end with the session.</summary>
    internal MultipleDisposable Subscriptions { get; } = [];

    /// <summary>Remembers the window's size, the open documents and where they are read, for the next start.</summary>
    /// <param name="window">The window.</param>
    public void Save(IPlatformWindow window)
    {
        if (Main is not { } main || Services is not { } services)
        {
            return;
        }

        var settings = services.Settings;
        var placement = WindowPlacement.Of(window, new((int)settings.WindowWidth, (int)settings.WindowHeight, settings.WindowMaximized));
        main.RememberWindow(placement.Width, placement.Height, placement.Maximized);
        main.SaveSession();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        Subscriptions.Dispose();
        Main?.Dispose();
        Services?.Dispose();
    }
}
