// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Desktop.Views;
using HyperPdf.ViewModels;
using HyperPdf.ViewModels.Services;
using HyperPresentation.Controls.Hosting;
using HyperPresentation.Windowing.Windows;
using Microsoft.Extensions.Logging.Abstractions;
using ReactiveUI.Builder;

namespace HyperPdf.Desktop;

/// <summary>Runs the viewer in a platform window: the main layout bound to the main view model, on the window's thread.</summary>
public static class DesktopApp
{
    /// <summary>The window's size the first time it opens.</summary>
    private const int FirstWidth = 1200;

    /// <summary>The window's height the first time it opens.</summary>
    private const int FirstHeight = 800;

    /// <summary>Shows the viewer in a window and reads its events until it closes.</summary>
    /// <param name="window">The platform window.</param>
    /// <param name="owned">What the window disposes with itself, such as its screen reader bridge.</param>
    /// <param name="paths">The files or addresses to open first.</param>
    /// <param name="requests">Files another launch hands to this one.</param>
    public static void Run(IPlatformWindow window, IDisposable owned, IEnumerable<string> paths, IObservable<string> requests)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(requests);
        var view = new MainView();
        using var ui = UiWindow.Attach(window, view.Content, new("Hyper PDF Viewer", FirstWidth, FirstHeight), owned);
        UseWindowThread(ui.Context);
        using var services = AppServices.CreateDefault(DesktopPlatforms.Detect(), new WindowRenderHead(window), SpellCheckers.Create);
        using var main = new MainViewModel(services);

        // The tree is in the window before it binds, so the layout's title reaches the window.
        using var bindings = view.Bind(main, NullLogger.Instance);
        using var handed = requests.ObserveOn(RxSchedulers.MainThreadScheduler).SubscribeSafe(path => main.Open([path]), ErrorTrace.Write);
        main.RestoreSession();
        main.Open(paths);
        ui.Run();
        main.SaveSession();
    }

    /// <summary>Makes the window's thread ReactiveUI's main thread, so view model work posted from other threads runs between frames.</summary>
    /// <param name="context">The window's synchronization context.</param>
    private static void UseWindowThread(SynchronizationContext context)
    {
        // Without an exception handler ReactiveUI logs through a Splat log manager nobody set up, which throws while it reports.
        var scheduler = new SynchronizationContextSequencer(context);
        _ = RxAppBuilder.CreateReactiveUIBuilder()
            .WithMainThreadScheduler(scheduler)
            .WithExceptionHandler(ErrorLogObserver.Instance)
            .WithCoreServices()
            .BuildApp();
        RxSchedulers.MainThreadScheduler = scheduler;
    }
}
