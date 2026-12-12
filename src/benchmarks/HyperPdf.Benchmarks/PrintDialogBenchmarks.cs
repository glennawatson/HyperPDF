// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using BenchmarkDotNet.Attributes;
using HyperPdf.Core.Settings;
using HyperPdf.Engine;
using HyperPdf.TestAssets;
using HyperPdf.ViewModels.Output;
using HyperPdf.Viewer;
using HyperPdf.Viewer.Chrome;
using HyperPdf.Windowing.Tests;
using HyperPresentation.Core.Input;
using HyperPresentation.Windowing.Windows;
using ReactiveUI.Primitives;

namespace HyperPdf.Benchmarks;

/// <summary>
/// Measures the print window while it is open for a printer: drawing it again with nothing new, typing a new number of copies
/// over the old one, and stepping the copies up and down with the buttons beside the box, on a window with no display.
/// </summary>
public class PrintDialogBenchmarks
{
    /// <summary>The window width in pixels.</summary>
    private const int Width = 1920;

    /// <summary>The window height in pixels.</summary>
    private const int Height = 1080;

    /// <summary>The pages in the document.</summary>
    private const int Pages = 20;

    /// <summary>The lines of text on each page.</summary>
    private const int Lines = 30;

    /// <summary>The longest one wait for the window, in milliseconds.</summary>
    private const int PumpMilliseconds = 20;

    /// <summary>The longest the warm up may take, in seconds.</summary>
    private const double WarmUpSeconds = 120;

    /// <summary>What a length is divided by to find its middle.</summary>
    private const int Half = 2;

    /// <summary>The folder for the settings and the document.</summary>
    private string _folder = string.Empty;

    /// <summary>The synchronisation context before the benchmark took the thread.</summary>
    private SynchronizationContext? _before;

    /// <summary>The window.</summary>
    private HeadlessWindow _window = null!;

    /// <summary>The application services.</summary>
    private AppServices _services = null!;

    /// <summary>The viewer session.</summary>
    private ViewerSession _session = null!;

    /// <summary>The print settings the window shows.</summary>
    private PrintPreviewViewModel _print = null!;

    /// <summary>Ends the showing of the print window.</summary>
    private IDisposable _shown = null!;

    /// <summary>Opens a document, opens its print window for a printer and waits for the first sheet.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"hyperpdf-print-benchmark-{Guid.NewGuid():N}");
        _ = Directory.CreateDirectory(_folder);
        var path = Path.Combine(_folder, "print.pdf");
        File.WriteAllBytes(path, TestPdf.CreateTextFilled(Pages, Lines));
        _before = SynchronizationContext.Current;
        _window = new(Width, Height);
        var context = ViewerSession.UseWindowThread(_window);
        _services = new(new SettingsStore(Path.Combine(_folder, "settings.json")), new HyperPdfEngine(), new FallbackPlatform(), new ViewerRenderHead(_window));
        _session = new(_window, _services, context);
        _session.Open([path]);
        PumpUntil(() => _session.Main.SelectedTab is { IsLoaded: true });
        _print = new(_session.Main.SelectedTab!, _services);

        // The window falls back to Save as PDF once the empty list of printers arrives, so the printer is chosen after that.
        PumpUntil(() => _print.Destination == PrintDestination.SaveAsPdf);
        var printer = new PrintTarget(PrintDestination.Printer, "benchmark", "Benchmark printer");
        _print.Targets.Insert(0, printer);
        _print.SelectedTarget = printer;
        _shown = _session.Chrome.ShowPrint(_print).SubscribeSafe(static _ => { }, ErrorTrace.Write);
        PumpUntil(() => _session.Chrome.OverlayItems.Exists(static item => item.Kind == ChromeItemKind.Thumbnail));
        _session.Canvas.DrawFrame();
        _ = TypeCopies();
        _ = StepCopies();
    }

    /// <summary>Closes the viewer and removes its files.</summary>
    [GlobalCleanup]
    public void Cleanup()
    {
        _shown.Dispose();
        _print.Dispose();
        _session.Dispose();
        _services.Dispose();
        _window.Dispose();
        SynchronizationContext.SetSynchronizationContext(_before);
        Directory.Delete(_folder, true);
    }

    /// <summary>Draws the open print window again, as a repaint with nothing new does.</summary>
    [Benchmark(Baseline = true)]
    public void RepaintPrintWindow() => _session.Canvas.DrawFrame();

    /// <summary>Clears the copies box with Backspace and types a 2 in its place, drawing after each key.</summary>
    /// <returns>The copies after typing.</returns>
    [Benchmark]
    public int TypeCopies()
    {
        Press(CopiesBox());
        Send(new(WindowEventKind.KeyDown, 0, 0, (uint)Key.Back, 0));
        Send(new(WindowEventKind.TextInput, 0, 0, '2', 0));
        return _print.Copies;
    }

    /// <summary>Steps the copies up with its button, then down again, drawing after each press.</summary>
    /// <returns>The copies after both presses.</returns>
    [Benchmark]
    public int StepCopies()
    {
        Press(_session.Chrome.OverlayItems.Find(static item => item.Action == OverlayAction.StepUp));
        Press(_session.Chrome.OverlayItems.Find(static item => item.Action == OverlayAction.StepDown));
        return _print.Copies;
    }

    /// <summary>Finds the copies box: the text box with buttons beside it.</summary>
    /// <returns>The box, or <see langword="null"/> when it is not shown.</returns>
    private ChromeItem? CopiesBox()
    {
        var items = _session.Chrome.OverlayItems;
        var stepper = items.Find(static item => item.Action == OverlayAction.StepUp);
        return stepper is null ? null : items.Find(item => item.Kind == ChromeItemKind.Field && item.Index == stepper.Index);
    }

    /// <summary>Presses the left button in the middle of a control, lets the window take it and draws the frame.</summary>
    /// <param name="item">The control, or <see langword="null"/> to only draw.</param>
    private void Press(ChromeItem? item)
    {
        if (item is not null)
        {
            var x = (int)(item.Bounds.X + (item.Bounds.Width / Half));
            var y = (int)(item.Bounds.Y + (item.Bounds.Height / Half));
            _window.Send(new(WindowEventKind.PointerMoved, x, y, 0, 0));
            _window.Send(new(WindowEventKind.PointerDown, x, y, (uint)PointerButtons.Left, 0));
            _window.Send(new(WindowEventKind.PointerUp, x, y, (uint)PointerButtons.Left, 0));
        }

        _ = _session.PumpOnce(0);
        _session.Canvas.DrawFrame();
    }

    /// <summary>Sends an event, lets the window take it and draws the frame.</summary>
    /// <param name="input">The event.</param>
    private void Send(in WindowEvent input)
    {
        _window.Send(input);
        _ = _session.PumpOnce(0);
        _session.Canvas.DrawFrame();
    }

    /// <summary>Pumps the window until a condition holds.</summary>
    /// <param name="done">The condition.</param>
    /// <exception cref="InvalidOperationException">The condition did not hold in time.</exception>
    private void PumpUntil(Func<bool> done)
    {
        var started = Stopwatch.GetTimestamp();
        while (!done())
        {
            if (Stopwatch.GetElapsedTime(started).TotalSeconds > WarmUpSeconds)
            {
                throw new InvalidOperationException("The print window did not get ready in time.");
            }

            _ = _session.PumpOnce(PumpMilliseconds);
        }
    }
}
