// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using HyperPdf.Desktop.Views;
using HyperPdf.ViewModels;
using HyperPdf.ViewModels.Services;
using HyperPresentation.Controls.Elements;
using HyperPresentation.Controls.KeyBindings;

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

    /// <summary>Gets the main layout.</summary>
    internal MainView View { get; } = new();

    /// <summary>Gets or sets the application services, which the session owns.</summary>
    internal AppServices? Services { get; set; }

    /// <summary>Gets the bindings and watches, which end with the session.</summary>
    internal MultipleDisposable Subscriptions { get; } = [];

    /// <summary>Remembers the open documents and where they are read, for the next start.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Save() => Main?.SaveSession();

    /// <inheritdoc/>
    public void Dispose()
    {
        Subscriptions.Dispose();
        Main?.Dispose();
        Services?.Dispose();
    }
}
