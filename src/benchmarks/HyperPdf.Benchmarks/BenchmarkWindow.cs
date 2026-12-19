// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Diagnostics;
using HyperPdf.Core.Settings;
using HyperPdf.Core.Theming;
using HyperPdf.Desktop;
using HyperPdf.Desktop.Views;
using HyperPdf.Engine;
using HyperPdf.TestAssets;
using HyperPdf.ViewModels;
using HyperPdf.ViewModels.Tests;
using HyperPdf.ViewModels.Viewing;
using HyperPresentation.Controls.Elements;
using HyperPresentation.Controls.Icons;
using HyperPresentation.Controls.Shapes;
using HyperPresentation.Controls.Theming;
using HyperPresentation.Rendering.Cpu;
using HyperPresentation.Text;
using Microsoft.Extensions.Logging.Abstractions;
using ReactiveUI;
using ReactiveUI.Primitives.Concurrency;

namespace HyperPdf.Benchmarks;

/// <summary>The viewer's window with documents open, drawn by the software backend into memory, so a benchmark measures real frames without a display.</summary>
[DebuggerDisplay("BenchmarkWindow: {Main.Tabs.Count} documents")]
internal sealed class BenchmarkWindow : IDisposable
{
    /// <summary>The window's width in pixels.</summary>
    private const int Width = 1280;

    /// <summary>The window's height in pixels.</summary>
    private const int Height = 800;

    /// <summary>The longest wait for a document to open and for its pages to be drawn.</summary>
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(60);

    /// <summary>The time between checks while waiting.</summary>
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(10);

    /// <summary>The folder of the sample documents and settings.</summary>
    private readonly string _folder = Directory.CreateTempSubdirectory("hyperpdf-window").FullName;

    /// <summary>The work posted to the window's thread, which the next frame runs.</summary>
    private readonly FrameWork _work = new();

    /// <summary>The scheduler other benchmarks use, put back at the end.</summary>
    private readonly ISequencer _schedulerBefore = RxSchedulers.MainThreadScheduler;

    /// <summary>The software backend.</summary>
    private readonly CpuRenderBackend _backend = new(static (_, _, _) => { });

    /// <summary>The shapes drawn before.</summary>
    private readonly ShapeCache _shapes;

    /// <summary>Draws text.</summary>
    private readonly FontTextPainter _text;

    /// <summary>The icons drawn before.</summary>
    private readonly IconSet _icons;

    /// <summary>The application services.</summary>
    private readonly AppServices _services;

    /// <summary>What binds the view to the view model.</summary>
    private readonly IDisposable _bindings;

    /// <summary>Initializes a new instance of the <see cref="BenchmarkWindow"/> class.</summary>
    internal BenchmarkWindow()
    {
        RxSchedulers.MainThreadScheduler = new SynchronizationContextSequencer(_work);
        _shapes = new(_backend.Surfaces);
        _text = new(_backend.Surfaces);
        _icons = new(BakeTargets.ForBackend(_backend.Kind), _shapes);
        _services = new(new SettingsStore(Path.Combine(_folder, "settings.json")), new HyperPdfEngine(), new FallbackPlatform(), new FakeRenderHead { Surfaces = _backend.Surfaces })
        {
            CreateSpellChecker = static () => FakeSpellChecker.Instance,
        };
        Main = new(_services);
        _bindings = View.Bind(Main, NullLogger.Instance);
        var palette = WindowThemes.ToPalette(ColorSchemes.Dark);
        Host = ElementHost.Attach(View.Content, new(palette, ControlMetrics.Default, _shapes, _text) { Icons = _icons });
        Host.Resize(new(0, 0, Width, Height));
    }

    /// <summary>Gets the window's view model.</summary>
    internal MainViewModel Main { get; }

    /// <summary>Gets the window's view.</summary>
    internal MainView View { get; } = new();

    /// <summary>Gets the window's elements.</summary>
    internal ElementHost Host { get; }

    /// <inheritdoc/>
    public void Dispose()
    {
        _bindings.Dispose();
        Host.Dispose();
        Main.Dispose();
        _services.Dispose();
        _icons.Dispose();
        _text.Dispose();
        _shapes.Dispose();
        _backend.Dispose();
        RxSchedulers.MainThreadScheduler = _schedulerBefore;
        Directory.Delete(_folder, true);
    }

    /// <summary>Opens documents and draws each until its pages are on screen.</summary>
    /// <param name="documents">How many to open.</param>
    /// <param name="pages">The pages of each.</param>
    /// <returns>A task that completes when the last is shown.</returns>
    internal async Task OpenAsync(int documents, int pages)
    {
        for (var i = 0; i < documents; i++)
        {
            var path = Path.Combine(_folder, $"document-{i}.pdf");
            await File.WriteAllBytesAsync(path, TestPdf.Create(pages));
            Main.Open([path]);
            await SettleAsync(Main.SelectedTab!);
        }
    }

    /// <summary>Runs the work waiting for the window's thread, then lays out and draws one frame, as the app does.</summary>
    internal void Frame()
    {
        _work.Run();
        _ = ElementLayout.Update(Host);
        using var pass = _backend.BeginFrame();
        ElementPainter.Paint(pass, Host);
    }

    /// <summary>Draws frames until a document has loaded and nothing on screen is still being rendered.</summary>
    /// <param name="tab">The document's tab.</param>
    /// <returns>A task that completes when the window is still.</returns>
    private async Task SettleAsync(DocumentTabViewModel tab)
    {
        using var limit = new CancellationTokenSource(Limit);
        using var timer = new PeriodicTimer(PollInterval);
        var renderer = _services.RenderHub.Sheets;
        bool arrived;
        do
        {
            Frame();
            arrived = !tab.IsLoaded || tab.LayoutVersion == 0;
            if (arrived)
            {
                _ = await timer.WaitForNextTickAsync(limit.Token);
            }

            while (renderer.Scheduler.HasVisibleWork)
            {
                _ = await timer.WaitForNextTickAsync(limit.Token);
                arrived |= renderer.Collect();
            }
        }
        while (arrived);
    }

    /// <summary>One piece of work for the window's thread.</summary>
    /// <param name="Callback">What to run.</param>
    /// <param name="State">What it is given.</param>
    private readonly record struct PostedWork(SendOrPostCallback Callback, object? State);

    /// <summary>The work posted to the window's thread, kept until a frame runs it.</summary>
    [DebuggerDisplay("FrameWork: {_waiting.Count} waiting")]
    private sealed class FrameWork : SynchronizationContext
    {
        /// <summary>The work waiting.</summary>
        private readonly ConcurrentQueue<PostedWork> _waiting = new();

        /// <inheritdoc/>
        public override void Post(SendOrPostCallback d, object? state) => _waiting.Enqueue(new(d, state));

        /// <inheritdoc/>
        public override SynchronizationContext CreateCopy() => this;

        /// <summary>Runs the work waiting.</summary>
        internal void Run()
        {
            while (_waiting.TryDequeue(out var work))
            {
                work.Callback(work.State);
            }
        }
    }
}
