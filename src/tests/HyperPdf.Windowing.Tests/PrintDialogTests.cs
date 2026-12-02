// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Settings;
using HyperPdf.Engine;
using HyperPdf.Presentation.Input;
using HyperPdf.TestAssets;
using HyperPdf.ViewModels.Output;
using HyperPdf.ViewModels.Services;
using HyperPdf.Viewer;
using HyperPdf.Viewer.Chrome;
using HyperPdf.Windowing.Windows;
using ReactiveUI.Primitives;

namespace HyperPdf.Windowing.Tests;

/// <summary>The print window: the sheet on the left and the settings on the right, and a copies box that can be cleared, typed over and stepped.</summary>
[NotInParallel]
public sealed class PrintDialogTests
{
    /// <summary>The window width in pixels.</summary>
    private const int Width = 1280;

    /// <summary>The window height in pixels.</summary>
    private const int Height = 800;

    /// <summary>The pages of the test document.</summary>
    private const int Pages = 3;

    /// <summary>The lines of text on each page.</summary>
    private const int Lines = 10;

    /// <summary>The longest one wait for the window, in milliseconds.</summary>
    private const int PumpMilliseconds = 20;

    /// <summary>The longest the test waits for one step, in seconds.</summary>
    private const double TimeoutSeconds = 30;

    /// <summary>What a length is divided by to find its middle.</summary>
    private const int Half = 2;

    /// <summary>The copies typed after the box is cleared.</summary>
    private const int TypedCopies = 5;

    /// <summary>The name of the copies setting.</summary>
    private const string CopiesLabel = "Copies";

    /// <summary>The words of the main button while Save as PDF is chosen.</summary>
    private const string SaveWords = "Save…";

    /// <summary>
    /// The copies box can be emptied and a new number typed in its place; letters are not taken; the buttons and the arrow keys
    /// step the number; the sheet lies to the left of the settings; and Ctrl+Shift+P hands the print to the system's own window.
    /// </summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task CopiesCanBeClearedTypedAndStepped()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"hyperpdf-print-dialog-{Guid.NewGuid():N}");
        _ = Directory.CreateDirectory(folder);
        var before = SynchronizationContext.Current;
        CopiesOutcome outcome;
        try
        {
            outcome = RunCopies(folder);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(before);
            Directory.Delete(folder, true);
        }

        await Assert.That(outcome.Cleared).IsEqualTo(string.Empty);
        await Assert.That(outcome.CopiesWhileEmpty).IsEqualTo(1);
        await Assert.That(outcome.Typed).IsEqualTo("5");
        await Assert.That(outcome.CopiesTyped).IsEqualTo(TypedCopies);
        await Assert.That(outcome.LetterIgnored).IsEqualTo("5");
        await Assert.That(outcome.CopiesStepped).IsEqualTo(TypedCopies + 1);
        await Assert.That(outcome.CopiesArrowed).IsEqualTo(TypedCopies);
        await Assert.That(outcome.SheetLeftOfSettings).IsTrue();
        await Assert.That(outcome.FitsTheWindow).IsTrue();
        await Assert.That(outcome.PrintButton).IsEqualTo("Print");
        await Assert.That(outcome.SaveButton).IsEqualTo(SaveWords);
        await Assert.That(outcome.CopiesHiddenForPdf).IsTrue();
        await Assert.That(outcome.Answer).IsTrue();
        await Assert.That(outcome.Destination).IsEqualTo(PrintDestination.SystemDialog);
    }

    /// <summary>Opens the print window for a printer and works its copies box.</summary>
    /// <param name="folder">A folder for the settings and the document.</param>
    /// <returns>What the window did.</returns>
    private static CopiesOutcome RunCopies(string folder)
    {
        var path = Path.Combine(folder, "print.pdf");
        File.WriteAllBytes(path, TestPdf.CreateTextFilled(Pages, Lines));
        using var window = new HeadlessWindow(Width, Height);
        var context = ViewerSession.UseWindowThread(window);
        using var services = new AppServices(new SettingsStore(Path.Combine(folder, "settings.json")), new HyperPdfEngine(), new FallbackPlatform(), new ViewerRenderHead(window));
        using var session = new ViewerSession(window, services, context);
        var chrome = session.Chrome;
        session.Open([path]);
        _ = PumpUntil(session, () => session.Main.SelectedTab is { IsLoaded: true });
        using var print = new PrintPreviewViewModel(session.Main.SelectedTab!, services);

        // The copies only matter for a printer, so the window shows them only when one is chosen. The test has no printers, and
        // once the empty list arrives the window falls back to Save as PDF, so the printer is chosen after that.
        _ = PumpUntil(session, () => print.Destination == PrintDestination.SaveAsPdf);
        var printer = new PrintTarget(PrintDestination.Printer, "test", "Test printer");
        print.Targets.Insert(0, printer);
        print.SelectedTarget = printer;
        bool? answer = null;
        using var shown = chrome.ShowPrint(print).SubscribeSafe(chosen => answer = chosen, ErrorTrace.Write);
        _ = PumpUntil(session, () => chrome.OverlayItems.Exists(static item => item.Kind == ChromeItemKind.Thumbnail));

        Click(window, CopiesBox(chrome));
        window.Send(new(WindowEventKind.KeyDown, 0, 0, (uint)ViewerKey.Back, 0));
        _ = PumpUntil(session, () => CopiesBox(chrome)?.Text.Length == 0);
        var cleared = CopiesBox(chrome)?.Text;
        var copiesWhileEmpty = print.Copies;

        window.Send(new(WindowEventKind.TextInput, 0, 0, '5', 0));
        _ = PumpUntil(session, () => CopiesBox(chrome)?.Text == "5");
        var typed = CopiesBox(chrome)?.Text;
        var copiesTyped = print.Copies;

        window.Send(new(WindowEventKind.TextInput, 0, 0, 'x', 0));
        _ = session.PumpOnce(PumpMilliseconds);
        var letterIgnored = CopiesBox(chrome)?.Text;

        Click(window, chrome.OverlayItems.Find(static item => item.Action == OverlayAction.StepUp));
        _ = PumpUntil(session, () => print.Copies == TypedCopies + 1);
        var stepped = print.Copies;

        window.Send(new(WindowEventKind.KeyDown, 0, 0, (uint)ViewerKey.Down, 0));
        _ = PumpUntil(session, () => print.Copies == TypedCopies);
        var arrowed = print.Copies;

        var sheet = chrome.OverlayItems.Find(static item => item.Kind == ChromeItemKind.Thumbnail);
        var box = CopiesBox(chrome);
        var leftOf = sheet is not null && box is not null && sheet.Bounds.Right <= box.Bounds.X;
        var fits = chrome.OverlayItems.TrueForAll(static item => item.Bounds.X >= 0 && item.Bounds.Right <= Width && item.Bounds.Bottom <= Height);
        var printButton = chrome.OverlayItems.Find(static item => item.Action == OverlayAction.Accept)?.Text;

        // Save as PDF goes on to a save window, so its button says so.
        print.SelectedTarget = print.Targets.First(static target => target.Kind == PrintDestination.SaveAsPdf);
        _ = PumpUntil(session, () => chrome.OverlayItems.Find(static item => item.Action == OverlayAction.Accept)?.Text == SaveWords);
        var saveButton = chrome.OverlayItems.Find(static item => item.Action == OverlayAction.Accept)?.Text;
        var copiesHiddenForPdf = CopiesBox(chrome) is null;

        window.Send(new(WindowEventKind.KeyDown, 0, 0, (uint)ViewerKey.P, (uint)(ViewerModifiers.Control | ViewerModifiers.Shift)));
        _ = PumpUntil(session, () => answer is not null);
        return new(cleared, copiesWhileEmpty, typed, copiesTyped, letterIgnored, stepped, arrowed, leftOf, fits, answer == true, print.Destination)
        {
            PrintButton = printButton,
            SaveButton = saveButton,
            CopiesHiddenForPdf = copiesHiddenForPdf,
        };
    }

    /// <summary>Finds the copies box: the text box on the line named Copies.</summary>
    /// <param name="chrome">The chrome.</param>
    /// <returns>The box, or <see langword="null"/> when it is not shown.</returns>
    private static ChromeItem? CopiesBox(ViewerChrome chrome)
    {
        var label = chrome.OverlayItems.Find(static item => item.Kind == ChromeItemKind.Label && item.Text == CopiesLabel);
        return label is null ? null : chrome.OverlayItems.Find(item => item.Kind == ChromeItemKind.Field && item.Index == label.Index);
    }

    /// <summary>Moves the pointer to the middle of a control and presses the left button there.</summary>
    /// <param name="window">The window.</param>
    /// <param name="item">The control, or <see langword="null"/> to do nothing.</param>
    private static void Click(HeadlessWindow window, ChromeItem? item)
    {
        if (item is null)
        {
            return;
        }

        var x = (int)(item.Bounds.X + (item.Bounds.Width / Half));
        var y = (int)(item.Bounds.Y + (item.Bounds.Height / Half));
        window.Send(new(WindowEventKind.PointerMoved, x, y, 0, 0));
        window.Send(new(WindowEventKind.PointerDown, x, y, (uint)ViewerButtons.Left, 0));
        window.Send(new(WindowEventKind.PointerUp, x, y, (uint)ViewerButtons.Left, 0));
    }

    /// <summary>Pumps the session until a condition holds or the timeout elapses.</summary>
    /// <param name="session">The session.</param>
    /// <param name="done">The condition.</param>
    /// <returns><see langword="true"/> when met before the timeout.</returns>
    private static bool PumpUntil(ViewerSession session, Func<bool> done)
    {
        var started = Stopwatch.GetTimestamp();
        while (!done())
        {
            if (Stopwatch.GetElapsedTime(started).TotalSeconds > TimeoutSeconds)
            {
                return false;
            }

            _ = session.PumpOnce(PumpMilliseconds);
        }

        return true;
    }

    /// <summary>What the print window did with its copies box.</summary>
    /// <param name="Cleared">The box's text after Backspace.</param>
    /// <param name="CopiesWhileEmpty">The copies held while the box was empty.</param>
    /// <param name="Typed">The box's text after a digit was typed.</param>
    /// <param name="CopiesTyped">The copies after the digit was typed.</param>
    /// <param name="LetterIgnored">The box's text after a letter was typed.</param>
    /// <param name="CopiesStepped">The copies after the step up button was pressed.</param>
    /// <param name="CopiesArrowed">The copies after the Down key was pressed.</param>
    /// <param name="SheetLeftOfSettings">Whether the picture of the sheet lies to the left of the copies box.</param>
    /// <param name="FitsTheWindow">Whether every control of the window lies inside it.</param>
    /// <param name="Answer">Whether the window closed agreeing to print.</param>
    /// <param name="Destination">Where the print went.</param>
    private sealed record CopiesOutcome(
        string? Cleared,
        int CopiesWhileEmpty,
        string? Typed,
        int CopiesTyped,
        string? LetterIgnored,
        int CopiesStepped,
        int CopiesArrowed,
        bool SheetLeftOfSettings,
        bool FitsTheWindow,
        bool Answer,
        PrintDestination Destination)
    {
        /// <summary>Gets the words of the main button while a printer is chosen.</summary>
        public string? PrintButton { get; init; }

        /// <summary>Gets the words of the main button while Save as PDF is chosen.</summary>
        public string? SaveButton { get; init; }

        /// <summary>Gets a value indicating whether the copies box was gone while Save as PDF was chosen.</summary>
        public bool CopiesHiddenForPdf { get; init; }
    }
}
