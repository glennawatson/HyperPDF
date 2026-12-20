// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;
using HyperPdfLibrary;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Saves the pictures held in the document to a folder.</summary>
internal static class EmbeddedImageMixins
{
    /// <summary>Writes a complete picture into an unused path in the output folder.</summary>
    /// <param name="path">The picture's destination.</param>
    /// <param name="bytes">The complete image file.</param>
    /// <param name="cancellationToken">Stops the write.</param>
    /// <returns>A task completing when the picture is saved.</returns>
    private static async Task WriteEmbeddedImageAsync(string path, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken)
    {
        using var copy = new TemporaryCopy($"{path}.{Guid.NewGuid():N}.tmp");
        await copy.Stream.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
        copy.MoveToAvailableName(path, cancellationToken);
    }

    /// <summary>Saves matching images and retains the count if an export fails.</summary>
    /// <param name="exporter">The document's image extractor.</param>
    /// <param name="folder">The chosen output folder.</param>
    /// <param name="prefix">The source file name.</param>
    /// <param name="minimum">The minimum matching size.</param>
    /// <param name="token">Cancels the export.</param>
    /// <returns>The saved count and whether the export stopped on an error.</returns>
    private static async Task<ImageExportResult> WriteImagesAsync(IEmbeddedImageExporter exporter, string folder, string prefix, int minimum, CancellationToken token)
    {
        var saved = 0;
        try
        {
            _ = await exporter.ExportAsync(
                minimum,
                async (name, bytes, cancel) =>
                {
                    await WriteEmbeddedImageAsync(Path.Combine(folder, $"{prefix}-{name}"), bytes, cancel).ConfigureAwait(false);
                    saved++;
                },
                token).ConfigureAwait(false);
            return new(saved, false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or PdfException)
        {
            token.ThrowIfCancellationRequested();
            ErrorTrace.Write(exception);
            return new(saved, true);
        }
    }

    /// <summary>Saves the pictures held in the document to a folder.</summary>
    /// <param name="tab">The tab of the open document.</param>
    extension(DocumentTabViewModel tab)
    {
        /// <summary>Asks what to export and saves the embedded picture files.</summary>
        /// <returns>A signal ending with the export or cancellation.</returns>
        internal IObservable<RxVoid> ChooseEmbeddedImages()
        {
            if (DocumentFeature<IEmbeddedImageExporter>.Get(tab.TryGetDocument()) is not { } exporter)
            {
                return tab.ExportFailed(UiText.Get("This document cannot export embedded images."));
            }

            var prompt = new TextPrompt(UiText.Get("Export Embedded Images"), UiText.Get("Minimum width and height in pixels (0 includes all sizes)"), "0", UiText.Get("Choose Folder"), false);
            return tab.EmbeddedImageMinimumInteraction.Handle(prompt).ToSignal()
                .SwitchMap(text => tab.ChooseImageFolder(exporter, text));
        }

        /// <summary>Asks where to save the pictures after validating the size filter.</summary>
        /// <param name="exporter">The document's image extractor.</param>
        /// <param name="text">The minimum size entered.</param>
        /// <returns>A signal ending with the export or cancellation.</returns>
        private IObservable<RxVoid> ChooseImageFolder(IEmbeddedImageExporter exporter, string? text)
        {
            if (text is null)
            {
                return Signal.Return(RxVoid.Default);
            }

            if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.CurrentCulture, out var minimum) || minimum < 0)
            {
                return tab.ExportFailed(UiText.Get("Enter a whole number of pixels, from zero upwards."));
            }

            return tab.EmbeddedImageFolderInteraction.Handle(RxVoid.Default).ToSignal()
                .SwitchMap(folder => string.IsNullOrWhiteSpace(folder) ? Signal.Return(RxVoid.Default) : tab.SaveEmbeddedImages(exporter, folder, minimum));
        }

        /// <summary>Extracts the matching images and reports the number saved.</summary>
        /// <param name="exporter">The document's image extractor.</param>
        /// <param name="folder">The chosen output folder.</param>
        /// <param name="minimum">The minimum width and height in pixels.</param>
        /// <returns>A signal ending when the work completes.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private IObservable<RxVoid> SaveEmbeddedImages(IEmbeddedImageExporter exporter, string folder, int minimum)
        {
            var prefix = tab.ExportName;
            return Signal.FromAsync(token => WriteImagesAsync(exporter, folder, prefix, minimum, token), tab.LifetimeToken)
                .SubscribeOn(TaskPoolSequencer.Default)
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Select(result => tab.ReportEmbeddedImages(result, folder));
        }

        /// <summary>Reports the files written by the export.</summary>
        /// <param name="result">The result of exporting the images.</param>
        /// <param name="folder">The output folder.</param>
        /// <returns>The completion value.</returns>
        private RxVoid ReportEmbeddedImages(ImageExportResult result, string folder)
        {
            if (result.Failed)
            {
                tab.SetNotice(LocalizedMessage.Format(UiText, "The export stopped after saving {0} images. Check that the PDF is readable and the folder is writable.", result.Saved));
                return RxVoid.Default;
            }

            tab.SetNotice(result.Saved == 0
                ? LocalizedMessage.Get(UiText, "No embedded images matched the size you chose.")
                : LocalizedMessage.Format(UiText, "Saved {0} embedded images in {1}.", result.Saved, folder));
            return RxVoid.Default;
        }
    }
}
