// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using System.Runtime.CompilerServices;
using HyperCodecs.Images.Jpeg;
using HyperPdf.Core.Documents;
using HyperPdfLibrary;
using HyperPdfLibrary.Creation;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Cleans a scanned page and saves the result as its own document.</summary>
internal static class ScanCleanupMixins
{
    /// <summary>The JPEG quality that preserves scan detail in the saved copy.</summary>
    private const int CleanScanQuality = 90;

    /// <summary>Writes a cleaned raster page at the original size.</summary>
    /// <param name="document">The source document.</param>
    /// <param name="save">The reviewed page and export choices.</param>
    /// <param name="stream">The new PDF stream.</param>
    /// <param name="token">Cancels rendering and writing.</param>
    /// <returns>Whether the page could be saved.</returns>
    private static async Task<bool> WriteCleanScanAsync(IDocument document, ScanSave save, Stream stream, CancellationToken token)
    {
        var source = ScanImageCleanup.CaptureForExport(document, save.Page, save.KeepTextSharp, token);
        if (source.Pixels.IsEmpty)
        {
            return false;
        }

        var cleaned = ScanImageCleanup.Apply(source, save.Degrees, save.CleanPaper, token);
        var size = document.GetPageSize(save.Page);
        var creator = new PdfDocumentCreator(new());
        var raster = new PdfRasterImage(PdfRasterFormat.Bgra32, cleaned.Width, cleaned.Height, cleaned.Pixels);
        var image = save.KeepTextSharp
            ? AddSharpScan(creator, cleaned, raster, token)
            : AddJpegScan(creator, cleaned, token);
        using (var output = creator.BeginPage(size.Width, size.Height))
        {
            output.DrawImage(image, 0, 0, size.Width, size.Height);
            _ = output.Finish();
        }

        _ = await creator.SaveAsync(stream, token).ConfigureAwait(false);
        return true;
    }

    /// <summary>Encodes the cleaned page as a JPEG for the smaller copy.</summary>
    /// <param name="creator">The PDF receiving the image.</param>
    /// <param name="source">The cleaned BGRA image.</param>
    /// <param name="token">Cancels JPEG encoding.</param>
    /// <returns>The saved image.</returns>
    private static PdfCreatedImage AddJpegScan(PdfDocumentCreator creator, in PageImageSource source, CancellationToken token)
    {
        var encoded = new ArrayBufferWriter<byte>();
        JpegEncoder.EncodeBlueGreenRedAlpha32(source.Pixels.Span, new(source.Width, source.Height), CleanScanQuality, JpegChromaSubsampling.Yuv420, encoded, token);
        return creator.AddJpeg(encoded.WrittenSpan, PdfImageOptions.Default);
    }

    /// <summary>Stores opaque greys as one-channel pixels and keeps colour and transparency when present.</summary>
    /// <param name="creator">The PDF receiving the image.</param>
    /// <param name="source">The cleaned BGRA image.</param>
    /// <param name="raster">The image to write when it needs colour or alpha.</param>
    /// <param name="token">Cancels the scan and image write.</param>
    /// <returns>The saved image.</returns>
    private static PdfCreatedImage AddSharpScan(PdfDocumentCreator creator, in PageImageSource source, PdfRasterImage raster, CancellationToken token)
    {
        var count = source.Width * source.Height;
        var grey = ArrayPool<byte>.Shared.Rent(count);
        try
        {
            if (ScanImageCleanup.TryCopyOpaqueGrey(source, grey.AsSpan(0, count), token))
            {
                return creator.AddRaster(new(PdfRasterFormat.Gray8, source.Width, source.Height, grey.AsMemory(0, count)), PdfImageOptions.Default, token);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(grey);
        }

        return creator.AddRaster(raster, PdfImageOptions.Default, token);
    }

    /// <summary>Cleans a scanned page and saves the result as its own document.</summary>
    /// <param name="tab">The tab of the open document.</param>
    extension(DocumentTabViewModel tab)
    {
        /// <summary>Prepares the current page for scan cleanup.</summary>
        /// <returns>A signal ending with the review or save.</returns>
        internal IObservable<RxVoid> ReviewScannedPage()
        {
            var page = tab.CurrentPageIndex;
            if (tab.TryGetDocument() is not { } document || (uint)page >= (uint)document.PageCount)
            {
                return Signal.Return(RxVoid.Default);
            }

            var sourceId = tab.Source.Id;
            var content = tab.ContentVersion;
            return document.PreparePage(page)
                .SwitchMap(_ => Signal.FromAsync(token => Task.FromResult(ScanImageCleanup.Capture(document, page, ScanImageCleanup.PreviewSize, token)), tab.LifetimeToken)
                    .SubscribeOn(TaskPoolSequencer.Default))
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .SwitchMap(original => tab.ReviewScan(document, page, original, sourceId, content))
                .Catch<RxVoid, IOException>(error => tab.ExportFailed(error.Message))
                .Catch<RxVoid, UnauthorizedAccessException>(error => tab.ExportFailed(error.Message))
                .Catch<RxVoid, PdfException>(error => tab.ExportFailed(error.Message));
        }

        /// <summary>Lets the reader see the cleanup before choosing a destination.</summary>
        /// <param name="document">The source PDF.</param>
        /// <param name="page">The page being cleaned.</param>
        /// <param name="original">The preview image.</param>
        /// <param name="sourceId">The open PDF's identifier.</param>
        /// <param name="content">The version of its page content.</param>
        /// <returns>A signal ending with the review or save.</returns>
        private IObservable<RxVoid> ReviewScan(IDocument document, int page, PageImageSource original, int sourceId, int content) => original.Pixels.IsEmpty
            ? tab.ExportFailed(UiText.Get("Could not render the scanned page."))
            : Signal.Using(
                () => new ScanCleanupViewModel(original),
                model => tab.ScanCleanupInteraction.Handle(model).ToSignal().SwitchMap(accepted => accepted && model.TryGetAngle(out var degrees)
                    ? tab.SaveCleanScan(document, new(page, degrees, model.CleanPaper, model.KeepTextSharp, sourceId, content))
                    : Signal.Return(RxVoid.Default)));

        /// <summary>Asks for a separate PDF file and saves the cleaned image.</summary>
        /// <param name="document">The source PDF.</param>
        /// <param name="save">The page and confirmed cleanup options.</param>
        /// <returns>A signal ending with the save or cancellation.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private IObservable<RxVoid> SaveCleanScan(IDocument document, ScanSave save) =>
            tab.ExportInteraction.Handle($"{tab.ExportName}-cleaned.pdf").ToSignal().SwitchMap(path => tab.SaveCleanScanTo(document, save, path));

        /// <summary>Checks the destination and saves the page that was reviewed.</summary>
        /// <param name="document">The source PDF.</param>
        /// <param name="save">The approved page and settings.</param>
        /// <param name="path">The chosen output file.</param>
        /// <returns>A signal ending after the save.</returns>
        private IObservable<RxVoid> SaveCleanScanTo(IDocument document, ScanSave save, string? path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return Signal.Return(RxVoid.Default);
            }

            if (!string.Equals(Path.GetExtension(path), ".pdf", StringComparison.OrdinalIgnoreCase)
                || string.Equals(Path.GetFullPath(path), Path.GetFullPath(tab.FilePath), StringComparison.OrdinalIgnoreCase))
            {
                return tab.ExportFailed(UiText.Get("Choose a separate .pdf file for the cleaned page."));
            }

            return tab.Source.Id != save.SourceId || tab.ContentVersion != save.ContentVersion
                ? tab.ExportFailed(UiText.Get("The page changed. Open scan cleanup again for its current version."))
                : CopyFile.WriteSignal(
                    path,
                    $".{Guid.NewGuid():N}.tmp",
                    stream => Signal.FromAsync(token => WriteCleanScanAsync(document, save, stream, token), tab.LifetimeToken),
                    static saved => saved)
                    .Select(saved => tab.ShowCleanScanOutcome(saved, path));
        }

        /// <summary>Reports the completed save or a failed render.</summary>
        /// <param name="saved">Whether the cleaned page was saved.</param>
        /// <param name="path">The destination.</param>
        /// <returns>The completion value.</returns>
        private RxVoid ShowCleanScanOutcome(bool saved, string path)
        {
            tab.SetNotice(saved
                ? LocalizedMessage.Format(UiText, "Saved the cleaned scan to {0}.", Path.GetFileName(path))
                : LocalizedMessage.Get(UiText, "Could not render the scanned page."));
            return RxVoid.Default;
        }
    }
}
