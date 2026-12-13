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
    /// <param name="instance">This launch: the files or addresses it opens first, whether it is another window, and the files later launches hand to it.</param>
    public static void Run(IPlatformWindow window, IDisposable owned, SingleInstance instance)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(instance);
        var view = new MainView();
        using var ui = UiWindow.Attach(window, view.Content, new("Hyper PDF Viewer", FirstWidth, FirstHeight), owned);
        UseWindowThread(ui.Context);
        using var services = AppServices.CreateDefault(DesktopPlatforms.Detect(), new WindowRenderHead(window), SpellCheckers.Create);
        using var main = new MainViewModel(services) { IsSecondaryWindow = instance.IsNewWindow };

        // The tree is in the window before it binds, so the layout's title reaches the window.
        using var bindings = view.Bind(main, NullLogger.Instance);
        using var handed = instance.Requests.ObserveOn(RxSchedulers.MainThreadScheduler).SubscribeSafe(path => main.Open([path]), ErrorTrace.Write);

        // Another window opens only the documents it was started on; the first window brings back the last session.
        if (!instance.IsNewWindow)
        {
            main.RestoreSession();
        }

        main.Open(instance.Paths);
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
