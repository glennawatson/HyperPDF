// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using HyperPdf.Core.Platform;
using HyperPdf.Core.Spelling;
using HyperPdf.ViewModels;
using HyperPdf.ViewModels.Services;
using HyperPresentation.Controls.Hosting;
using HyperPresentation.Windowing.Windows;
using Microsoft.Extensions.Logging.Abstractions;
using ReactiveUI.Builder;

namespace HyperPdf.Desktop;

/// <summary>Runs the viewer in a window: the main layout bound to the main view model, on the window's thread.</summary>
public static class DesktopApp
{
    /// <summary>Gets the folder where the reader can add word lists of their own, one word a line, named like en-GB.txt.</summary>
    public static string DictionaryDirectory { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "hyperpdf", "dictionaries");

    /// <summary>Binds a new main view model to the window that shows the main layout, and opens this launch's documents.</summary>
    /// <param name="session">The session, whose content the window shows.</param>
    /// <param name="ui">The window.</param>
    /// <param name="instance">This launch: the files or addresses it opens first, whether it is another window, and the files later launches hand to it.</param>
    /// <param name="platform">The desktop integration of the head's system.</param>
    /// <param name="spellChecker">Makes the spell checker of the head's system.</param>
    [ExcludeFromCodeCoverage(Justification = "Needs a real window, which a test run has none of.")]
    public static void Start(DesktopSession session, UiWindow ui, SingleInstance instance, IDesktopPlatform platform, Func<ISpellChecker> spellChecker)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(ui);
        ArgumentNullException.ThrowIfNull(instance);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(spellChecker);

        // ReactiveUI's own answer to a failure nobody observed is to throw on the main thread, which ends the app and loses unsaved edits.
        var failures = new Signal<Exception>();
        UseWindowThread(ui.Context, failures);
        var services = AppServices.CreateDefault(platform, new WindowRenderHead(ui.Platform), spellChecker);
        var main = new MainViewModel(services) { IsSecondaryWindow = instance.IsNewWindow };
        session.Services = services;
        session.Main = main;
        var start = ui.Options;
        var subscriptions = session.Subscriptions;
        subscriptions.Add(services.Theme
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .SubscribeSafe(theme => ui.Restyle(WindowThemes.Restyled(start, theme, ui.Host.Title)), ErrorTrace.Write));

        // The tree is in the window before it binds, so the layout's title reaches the window.
        subscriptions.Add(session.View.Bind(main, NullLogger.Instance));
        subscriptions.Add(WindowClosing.AskFirst(ui.CloseRequested, main, ui.Close));
        subscriptions.Add(UpdateRestart.Follow(main, session, ui.Close));
        subscriptions.Add(WindowKeys.Follow(session.Keys, ui.Host, session.View.Page, main));
        subscriptions.Add(OpenRequests(instance.Requests, main, ui.Platform));
        subscriptions.Add(ShowFailures(failures, main));
        if (services.ThemeSource is { } desktop)
        {
            subscriptions.Add(desktop.Palette.ObserveOn(RxSchedulers.MainThreadScheduler).SubscribeSafe(services.SetDesktopPalette, ErrorTrace.Write));
        }

        subscriptions.Add(OpenDrops(ui.Platform.Drops, main));

        // Another window opens only the documents it was started on; the first window brings back the last session.
        if (!instance.IsNewWindow)
        {
            main.RestoreSession();
        }

        main.Open(instance.Paths);
        subscriptions.Add(main.AskForLanguageCommand.Execute().SubscribeSafe(static _ => { }, ErrorTrace.Write));
        main.Updates.StartLooking();
    }

    /// <summary>Opens the files of later launches in the window, and brings it to the front.</summary>
    /// <param name="requests">What later launches ask for, from whichever thread reads them.</param>
    /// <param name="main">The window's view model.</param>
    /// <param name="window">The window.</param>
    /// <returns>The watch, which ends when disposed.</returns>
    public static IDisposable OpenRequests(IObservable<LaunchRequest> requests, MainViewModel main, IPlatformWindow window)
    {
        ArgumentNullException.ThrowIfNull(requests);
        ArgumentNullException.ThrowIfNull(main);
        ArgumentNullException.ThrowIfNull(window);
        return requests.ObserveOn(RxSchedulers.MainThreadScheduler).SubscribeSafe(
            request =>
            {
                main.Open(request.Paths);
                window.Raise(request.ActivationToken);
            },
            ErrorTrace.Write);
    }

    /// <summary>Opens the files a reader drops on the window.</summary>
    /// <param name="drops">The drops the window reports, from whichever thread it reads them on.</param>
    /// <param name="main">The window's view model.</param>
    /// <returns>The watch, which ends when disposed.</returns>
    public static IDisposable OpenDrops(IObservable<DroppedFiles> drops, MainViewModel main)
    {
        ArgumentNullException.ThrowIfNull(drops);
        ArgumentNullException.ThrowIfNull(main);
        return drops.ObserveOn(RxSchedulers.MainThreadScheduler).SubscribeSafe(drop => main.Open(drop.Paths), ErrorTrace.Write);
    }

    /// <summary>Tells the reader in plain words when an action failed.</summary>
    /// <param name="failures">The failures nothing else handled, from whichever thread they happened on.</param>
    /// <param name="main">The window's view model.</param>
    /// <returns>The watch, which ends when disposed.</returns>
    public static IDisposable ShowFailures(IObservable<Exception> failures, MainViewModel main)
    {
        ArgumentNullException.ThrowIfNull(failures);
        ArgumentNullException.ThrowIfNull(main);
        return failures.ObserveOn(RxSchedulers.MainThreadScheduler).SubscribeSafe(error => main.ReportFailure(CommandFailures.Describe(error)), ErrorTrace.Write);
    }

    /// <summary>Saves when the computer is about to sleep or the session is ending, which can stop the app without the window closing.</summary>
    /// <param name="suspending">Tells, on the window's thread, that the computer is about to sleep.</param>
    /// <param name="sessionEnding">Tells, on the window's thread, that the session is ending.</param>
    /// <param name="save">Saves what is remembered between runs.</param>
    /// <returns>The watch, which ends when disposed.</returns>
    public static IDisposable SaveWhenTheSystemStops(IObservable<SystemNotice> suspending, IObservable<SystemNotice> sessionEnding, Action save)
    {
        ArgumentNullException.ThrowIfNull(suspending);
        ArgumentNullException.ThrowIfNull(sessionEnding);
        ArgumentNullException.ThrowIfNull(save);
        return new MultipleDisposable(
            suspending.SubscribeSafe(_ => save(), ErrorTrace.Write),
            sessionEnding.SubscribeSafe(_ => save(), ErrorTrace.Write));
    }

    /// <summary>Makes the window's thread ReactiveUI's main thread, so view model work posted from other threads runs between frames.</summary>
    /// <param name="context">The window's synchronization context.</param>
    /// <param name="failures">Receives the failures of commands that nothing else observed.</param>
    [ExcludeFromCodeCoverage(Justification = "Needs a real window's synchronization context.")]
    private static void UseWindowThread(SynchronizationContext context, Signal<Exception> failures)
    {
        // Traced for as long as the process runs, as a failure can come while the window opens or after it has closed.
        _ = failures.SubscribeSafe(ErrorTrace.Write, ErrorTrace.Write);

        // Without an exception handler ReactiveUI logs through a Splat log manager nobody set up, which throws while it reports.
        var scheduler = new SynchronizationContextSequencer(context);
        _ = RxAppBuilder.CreateReactiveUIBuilder()
            .WithMainThreadScheduler(scheduler)
            .WithExceptionHandler(failures)
            .WithCoreServices()
            .BuildApp();
        RxSchedulers.MainThreadScheduler = scheduler;
    }
}
