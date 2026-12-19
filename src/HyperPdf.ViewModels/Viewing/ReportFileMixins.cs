// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdfLibrary;
using ReactiveUI.Primitives.Extensions;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Saves a report of the document to a file the reader chooses.</summary>
internal static class ReportFileMixins
{
    /// <summary>Saves a report of the document to a file the reader chooses.</summary>
    /// <param name="tab">The tab of the open document.</param>
    extension(DocumentTabViewModel tab)
    {
        /// <summary>Asks where to save a local report, then replaces the destination only after the complete report is written.</summary>
        /// <param name="suffix">The report type and file extension.</param>
        /// <param name="write">Writes the report to a temporary stream.</param>
        /// <returns>A signal that ends when saving ends.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal IObservable<RxVoid> SaveLocalReport(string suffix, Func<Stream, CancellationToken, Task<bool>> write) =>
            tab.SaveLocalExport(suffix, "Saved the report to {0}.", write);

        /// <summary>Saves a local export and reports the name of the completed file.</summary>
        /// <param name="suffix">The export's suggested suffix.</param>
        /// <param name="savedMessage">The message naming the saved file.</param>
        /// <param name="write">Writes the export to a temporary stream.</param>
        /// <returns>A signal that ends when saving ends.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal IObservable<RxVoid> SaveLocalExport(string suffix, string savedMessage, Func<Stream, CancellationToken, Task<bool>> write) =>
            tab.ExportInteraction.Handle(string.Concat(tab.ExportName, suffix)).ToSignal()
                .SwitchMap(path => tab.SaveReportTo(path, Path.GetExtension(suffix), savedMessage, write))
                .Catch<RxVoid, PdfException>(error => tab.ExportFailed(error.Message))
                .Catch<RxVoid, IOException>(error => tab.ExportFailed(error.Message))
                .Catch<RxVoid, UnauthorizedAccessException>(error => tab.ExportFailed(error.Message));

        /// <summary>Writes the report to the path the reader chose.</summary>
        /// <param name="path">The destination, or null if cancelled.</param>
        /// <param name="extension">The extension the writer produces.</param>
        /// <param name="savedMessage">The message naming the saved file.</param>
        /// <param name="write">Writes the report to a temporary stream.</param>
        /// <returns>A signal ending after the report is written.</returns>
        private IObservable<RxVoid> SaveReportTo(string? path, string extension, string savedMessage, Func<Stream, CancellationToken, Task<bool>> write)
        {
            if (string.IsNullOrEmpty(path))
            {
                return Signal.Return(RxVoid.Default);
            }

            return string.Equals(Path.GetExtension(path), extension, StringComparison.OrdinalIgnoreCase)
                ? CopyFile.WriteSignal(path, $".{Guid.NewGuid():N}.tmp", stream => Signal.FromAsync(token => write(stream, token), tab.LifetimeToken), static saved => saved)
                    .Do(saved => tab.ShowSavedExport(saved, savedMessage, path))
                    .AsSignal()
                : tab.ExportFailed(UiText.Format("Use the {0} file extension.", extension));
        }

        /// <summary>Names the completed export.</summary>
        /// <param name="saved">Whether the writer completed.</param>
        /// <param name="message">The message naming the saved file.</param>
        /// <param name="path">The completed file.</param>
        private void ShowSavedExport(bool saved, string message, string path)
        {
            if (saved)
            {
                tab.SetNotice(LocalizedMessage.Format(UiText, message, Path.GetFileName(path)));
            }
        }
    }
}
