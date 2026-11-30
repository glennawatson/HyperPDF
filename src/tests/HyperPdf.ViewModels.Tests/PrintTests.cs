// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Annotations;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using HyperPdf.Core.Printing;
using HyperPdf.ViewModels;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Tests for printing through the desktop's print service.</summary>
public sealed class PrintTests
{
    /// <summary>The copies asked for.</summary>
    private const int Copies = 3;

    /// <summary>The size of the printed annotation text.</summary>
    private const float AnnotationTextSize = 12F;

    /// <summary>The pages in the range test document.</summary>
    private const int RangePages = 6;

    /// <summary>The index of two pages per sheet in the choices.</summary>
    private const int TwoPerSheet = 1;

    /// <summary>The booklet's place in the layout list.</summary>
    private const int BookletLayout = 1;

    /// <summary>The 2 × 2 poster's place in the layout list.</summary>
    private const int PosterLayout = 2;

    /// <summary>The sheets each page of a 2 × 2 poster takes.</summary>
    private const int PosterSheetsPerPage = 4;

    /// <summary>The printed sides of each booklet sheet.</summary>
    private const int BookletSides = 2;

    /// <summary>Four pages at two per sheet.</summary>
    private const int ExpectedSheets = 2;

    /// <summary>The longest a condition is waited for; a slow shared runner can take far longer than a desktop to build a preview.</summary>
    private static readonly TimeSpan WaitBudget = TimeSpan.FromSeconds(30);

    /// <summary>The pause between checks.</summary>
    private static readonly TimeSpan WaitStep = TimeSpan.FromMilliseconds(25);

    /// <summary>Where the note is added.</summary>
    private static readonly PagePoint NoteAt = new(100, 100);

    /// <summary>Verifies the printed copy carries the annotations, is handed over with the file name, and is removed afterwards.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task PrintsCopyWithAnnotations()
    {
        var printer = new RecordingPrinter();
        using var test = new TestServices(new PrintingPlatform(printer));
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("print.pdf", 1)]);
        var tab = main.SelectedTab!;
        _ = HyperPdf.Core.Documents.DocumentFeature<IAnnotationEditor>.Cast(tab.TryGetDocument()!)!.AddText(
            0,
            NoteAt,
            "Printed note",
            AnnotationTextSize,
            AnnotationColors.Sand,
            AnnotationKind.TextBox);
        using var handler = tab.Printing.PrintPreviewInteraction.RegisterHandler(ConfirmWhenReadyAsync);

        _ = await tab.Printing.PrintCommand.Execute().ToTask();

        // The notice says the print was sent, so it is the sign that everything the printer was given has arrived.
        _ = await TestWait.UntilAsync(() => tab.Notice is { Length: > 0 }, () => $"The notice was '{tab.Notice}'.");
        await Assert.That(printer.Title).IsEqualTo("print.pdf");

        // The preview first builds for the system dialog, which keeps notes as annotations, then again for the printer, which draws them into
        // the page. A slow runner can hand over either build, and both carry the note.
        await Assert.That(printer.AnnotationCount > 0 || printer.PageText.Contains("Printed note", StringComparison.Ordinal)).IsTrue()
            .Because($"annotations: {printer.AnnotationCount}; page text: '{printer.PageText}'");
        await Assert.That(File.Exists(printer.Path)).IsFalse();
        await Assert.That(printer.UsedDialog).IsFalse();
        await Assert.That(printer.Options.Printer).IsEqualTo(RecordingPrinter.PrinterQueue);
        await Assert.That(tab.Notice).IsEqualTo($"Sent to {RecordingPrinter.PrinterName}.");
    }

    /// <summary>Verifies a desktop without printing says so plainly.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task SaysWhenPrintingIsUnavailable()
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("noprint.pdf", 1)]);
        var tab = main.SelectedTab!;
        using var handler = tab.Printing.PrintPreviewInteraction.RegisterHandler(static async context =>
        {
            // The preview lists the printers on another thread and, finding none, falls back to saving a PDF. Choosing the system
            // dialog while that is still under way can lose to it, and the print then asks where to save instead. So the choice
            // waits until the fallback shows the list has been read.
            var preview = context.Input;
            await Assert.That(await WaitAsync(() => preview.Destination == PrintDestination.SaveAsPdf))
                .IsTrue().Because($"destination {preview.Destination}.");
            _ = await preview.SystemDialogCommand.Execute().ToTask();
            await Assert.That(preview.Destination).IsEqualTo(PrintDestination.SystemDialog);
            context.SetOutput(true);
        });

        _ = await tab.Printing.PrintCommand.Execute().ToTask();

        // The notice is set once the command's own work has finished, which on a slow machine is after the command returns.
        _ = await TestWait.UntilAsync(() => tab.Notice is { Length: > 0 }, () => $"The notice was '{tab.Notice}'.");
        await Assert.That(tab.Notice).IsEqualTo("Printing is not available on this desktop. Choose Save as PDF instead.");
    }

    /// <summary>Verifies a custom range and pages per sheet change what prints, shown before printing.</summary>
    /// <param name="binding">The edge used to turn two-sided sheets.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(DuplexBinding.LongEdge)]
    [Arguments(DuplexBinding.ShortEdge)]
    public async Task PreviewsChosenPages(DuplexBinding binding)
    {
        var printer = new RecordingPrinter();
        using var test = new TestServices(new PrintingPlatform(printer));
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("range.pdf", RangePages)]);
        var tab = main.SelectedTab!;
        var sheets = 0;
        using var handler = tab.Printing.PrintPreviewInteraction.RegisterHandler(async context =>
        {
            var preview = context.Input;
            preview.PageChoice = PrintPageChoice.Custom;
            preview.CustomPages = "1-3, 5";
            preview.PagesPerSheetIndex = TwoPerSheet;
            preview.Copies = Copies;
            preview.TwoSided = true;
            preview.Binding = binding;
            preview.Colour = false;
            await Assert.That(await WaitAsync(() =>
                preview.IsReady && preview.Destination == PrintDestination.Printer
                && preview.Summary == "2 sheets" && preview.Sheets.Count == ExpectedSheets)).IsTrue();
            sheets = preview.Sheets.Count;
            context.SetOutput(true);
        });

        _ = await tab.Printing.PrintCommand.Execute().ToTask();

        await Assert.That(sheets).IsEqualTo(ExpectedSheets);
        await Assert.That(printer.PageCount).IsEqualTo(ExpectedSheets);
        await Assert.That(printer.Options.Copies).IsEqualTo(Copies);
        await Assert.That(printer.Options.TwoSided).IsTrue();
        await Assert.That(printer.Options.Binding).IsEqualTo(binding);
        await Assert.That(printer.Options.Colour).IsFalse();
    }

    /// <summary>A booklet and a poster are previewed with the sheets they need, and the booklet is what prints.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task PreviewsBookletsAndPosters()
    {
        var printer = new RecordingPrinter();
        using var test = new TestServices(new PrintingPlatform(printer));
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("booklet.pdf", RangePages)]);
        var tab = main.SelectedTab!;
        var posterSheets = 0;
        var bookletSheets = 0;
        Exception? handlerFailure = null;
        using var handler = tab.Printing.PrintPreviewInteraction.RegisterHandler(async context =>
        {
            // The command swallows an exception thrown here, so keep it to report below instead of a bare count mismatch.
            try
            {
                var preview = context.Input;
                preview.LayoutIndex = PosterLayout;
                var posterReady = await WaitAsync(() => preview.IsValid && !preview.IsBuilding && preview.Sheets.Count == RangePages * PosterSheetsPerPage);
                await Assert.That(posterReady).IsTrue().Because($"valid {preview.IsValid}, building {preview.IsBuilding}, sheets {preview.Sheets.Count} of {RangePages * PosterSheetsPerPage}.");
                posterSheets = preview.Sheets.Count;
                preview.LayoutIndex = BookletLayout;
                var bookletReady = await WaitAsync(() => IsBookletReady(preview));
                var wanted = Booklet.SheetCount(RangePages) * BookletSides;
                var bookletState = $"valid {preview.IsValid}, building {preview.IsBuilding}, destination {preview.Destination}, sheets {preview.Sheets.Count} of {wanted}.";
                await Assert.That(bookletReady).IsTrue().Because(bookletState);
                bookletSheets = preview.Sheets.Count;
                context.SetOutput(true);
            }
            catch (Exception ex)
            {
                handlerFailure = ex;
                context.SetOutput(false);
            }
        });

        _ = await tab.Printing.PrintCommand.Execute().ToTask();
        await Assert.That(handlerFailure?.ToString()).IsNull();

        await Assert.That(posterSheets).IsEqualTo(RangePages * PosterSheetsPerPage);
        await Assert.That(bookletSheets).IsEqualTo(Booklet.SheetCount(RangePages) * BookletSides);
        await Assert.That(printer.PageCount).IsEqualTo(bookletSheets);
    }

    /// <summary>Determines whether the preview has finished building a booklet with all of its sheets.</summary>
    /// <param name="preview">The preview.</param>
    /// <returns><see langword="true"/> when it is ready; an empty list of sheets while it rebuilds does not count.</returns>
    private static bool IsBookletReady(PrintPreviewViewModel preview) =>
        preview.IsReady
        && preview.Destination == PrintDestination.Printer
        && preview.Sheets.Count == Booklet.SheetCount(RangePages) * BookletSides;

    /// <summary>Confirms the preview once its sheets are ready and the printers are listed, so the job goes to the printer.</summary>
    /// <param name="context">The interaction context.</param>
    /// <returns>A task.</returns>
    private static async Task ConfirmWhenReadyAsync(IInteractionContext<PrintPreviewViewModel, bool> context)
    {
        var preview = context.Input;
        await Assert.That(await WaitAsync(() => preview.IsReady && preview.Destination == PrintDestination.Printer))
            .IsTrue().Because($"ready {preview.IsReady}, destination {preview.Destination}, built for {preview.BuiltFor}.");
        context.SetOutput(true);
    }

    /// <summary>Waits for a condition.</summary>
    /// <param name="condition">The condition.</param>
    /// <returns><see langword="true"/> when it held in time.</returns>
    private static async Task<bool> WaitAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(WaitBudget);
        using var timer = new PeriodicTimer(WaitStep);
        try
        {
            while (!condition())
            {
                _ = await timer.WaitForNextTickAsync(timeout.Token);
            }

            return true;
        }
        catch (OperationCanceledException)
        {
            return condition();
        }
    }
}
