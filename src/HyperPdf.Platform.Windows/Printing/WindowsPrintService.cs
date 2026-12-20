// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Platform;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Advanced;
using ReactiveUI.Primitives.Concurrency;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.Platform.Windows.Printing;

/// <summary>
/// Prints on Windows through the print spooler: pages are drawn by the document engine in bands at the printer's own
/// resolution and sent to the printer's device context. Jobs go straight to a chosen printer with the copies, colour,
/// two-sided and paper settings applied to its DEVMODE, or through the Windows print dialog.
/// </summary>
[DebuggerDisplay("WindowsPrintService: Windows printing")]
public sealed class WindowsPrintService : IPrintService
{
    /// <summary>Colour printing (DMCOLOR_COLOR).</summary>
    internal const short Colour = 2;

    /// <summary>Local and network printers.</summary>
    private const uint LocalAndConnections = 0x2 | 0x4;

    /// <summary>The PRINTER_INFO_4 level.</summary>
    private const uint InfoLevel = 4;

    /// <summary>The size of PRINTER_INFO_4 on 64 bit Windows.</summary>
    private const int InfoSize = 24;

    /// <summary>GetDeviceCaps HORZRES.</summary>
    private const int HorizontalResolution = 8;

    /// <summary>GetDeviceCaps VERTRES.</summary>
    private const int VerticalResolution = 10;

    /// <summary>GetDeviceCaps LOGPIXELSX.</summary>
    private const int PixelsPerInchX = 88;

    /// <summary>GetDeviceCaps LOGPIXELSY.</summary>
    private const int PixelsPerInchY = 90;

    /// <summary>The engine that draws the pages.</summary>
    private readonly IDocumentEngine _engine;

    /// <summary>Initializes a new instance of the <see cref="WindowsPrintService"/> class.</summary>
    /// <param name="engine">The engine that draws the pages.</param>
    public WindowsPrintService(IDocumentEngine engine)
    {
        ArgumentNullException.ThrowIfNull(engine);
        _engine = engine;
    }

    /// <inheritdoc/>
    public bool IsAvailable => true;

    /// <inheritdoc/>
    public unsafe List<PrinterInfo> GetPrinters()
    {
        _ = NativeMethods.EnumPrinters(LocalAndConnections, null, InfoLevel, null, 0, out var needed, out _);
        if (needed == 0)
        {
            return [];
        }

        var buffer = new byte[needed];
        fixed (byte* start = buffer)
        {
            if (NativeMethods.EnumPrinters(LocalAndConnections, null, InfoLevel, start, needed, out _, out var count) == 0)
            {
                return [];
            }

            var defaultName = WindowsPrinting.GetDefaultPrinterName();
            var printers = new List<PrinterInfo>((int)count);
            for (var i = 0; i < count; i++)
            {
                if (Marshal.PtrToStringUni(*(nint*)(start + (i * InfoSize))) is { Length: > 0 } name)
                {
                    printers.Add(new(name, name, string.Equals(name, defaultName, StringComparison.OrdinalIgnoreCase)));
                }
            }

            printers.Sort(WindowsPrinting.ComparePrinters);
            return printers;
        }
    }

    /// <inheritdoc/>
    public IObservable<PrintOutcome> Submit(string filePath, string title, PrintJobOptions options)
    {
        ArgumentException.ThrowIfNullOrEmpty(filePath);
        ArgumentNullException.ThrowIfNull(title);

        return Signal.Defer(() => SubmitJob(filePath, title, options))
            .SubscribeOn(TaskPoolSequencer.Default);
    }

    /// <inheritdoc/>
    /// <remarks>Shows the Windows print dialog on the subscribing (UI) thread, then prints on a background thread.</remarks>
    public IObservable<bool> Print(string filePath, string title)
    {
        ArgumentException.ThrowIfNullOrEmpty(filePath);
        ArgumentNullException.ThrowIfNull(title);
        return Signal.Defer(() =>
        {
            var deviceContext = WindowsPrinting.ShowDialog();
            return deviceContext == 0
                ? Signal.Return(false)
                : PrintDocument(deviceContext, filePath, title, false)
                    .SubscribeOn(TaskPoolSequencer.Default)
                    .Select(static outcome => outcome.Sent)
                    .Finally(() => WindowsPrinting.DeleteDeviceContext(deviceContext));
        });
    }

    /// <summary>Sends a document straight to a printer.</summary>
    /// <param name="filePath">The PDF.</param>
    /// <param name="title">The job title.</param>
    /// <param name="options">The printer and choices.</param>
    /// <returns>A cold signal giving what happened; unsubscribing stops between pages, cancelling the job.</returns>
    private IObservable<PrintOutcome> SubmitJob(string filePath, string title, PrintJobOptions options)
    {
        if (WindowsPrinting.BuildSettings(options) is not { } settings)
        {
            return Signal.Return(new PrintOutcome(false, $"The printer {options.Printer} could not be opened."));
        }

        var deviceContext = WindowsPrinting.CreateDeviceContext(options.Printer, settings);

        return deviceContext == 0
            ? Signal.Return(new PrintOutcome(false, $"The printer {options.Printer} is not available."))
            : PrintDocument(deviceContext, filePath, title, !options.Colour).Finally(() => WindowsPrinting.DeleteDeviceContext(deviceContext));
    }

    /// <summary>Prints every page of a document to a printer's device context.</summary>
    /// <param name="deviceContext">The device context.</param>
    /// <param name="filePath">The PDF.</param>
    /// <param name="title">The job title.</param>
    /// <param name="grayscale">Whether to draw in grey.</param>
    /// <returns>A cold signal giving what happened; unsubscribing stops between pages and cancels the job.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<PrintOutcome> PrintDocument(nint deviceContext, string filePath, string title, bool grayscale) =>
        Signal.Defer(() =>
        {
            var document = _engine.Open(filePath, null);
            var sizes = document.GetPageSizes();

            if (WindowsPrinting.StartDocument(deviceContext, title) <= 0)
            {
                document.Dispose();
                return Signal.Return(new PrintOutcome(false, "The printer did not accept the job."));
            }

            var device = new PrinterDevice(
                NativeMethods.GetDeviceCaps(deviceContext, PixelsPerInchX),
                NativeMethods.GetDeviceCaps(deviceContext, PixelsPerInchY),
                NativeMethods.GetDeviceCaps(deviceContext, HorizontalResolution),
                NativeMethods.GetDeviceCaps(deviceContext, VerticalResolution));
            var flags = RenderFlags.Printing | RenderFlags.Annotations | (grayscale ? RenderFlags.Grayscale : RenderFlags.None);
            var ended = false;

            // Each page is prepared and then drawn once the page before it is on the printer.
            return new MaxConcurrentEnumerableBlendSignal<bool>(WindowsPrinting.Pages(deviceContext, document, sizes, device, flags), 1)
                .TakeWhile(static drawn => drawn)
                .Count()
                .Select(drawn =>
                {
                    ended = true;
                    if (drawn < sizes.Length)
                    {
                        _ = NativeMethods.AbortDoc(deviceContext);
                        return new PrintOutcome(false, "Printing stopped.");
                    }

                    return NativeMethods.EndDoc(deviceContext) > 0 ? new(true, string.Empty) : new PrintOutcome(false, "The printer did not finish the job.");
                })
                .Finally(() =>
                {
                    // Unsubscribing, or a failure, leaves the job open, so it is cancelled here.
                    if (!ended)
                    {
                        _ = NativeMethods.AbortDoc(deviceContext);
                    }

                    document.Dispose();
                });
        });
}
