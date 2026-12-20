// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Forms;
using HyperPdf.Core.Text;
using HyperPdf.ViewModels.FormFilling;
using HyperPdf.ViewModels.Services;
using HyperPdfLibrary.Document;
using ReactiveUI;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Saves the document's text, form answers and details to files, and reads form answers back.</summary>
internal static class DocumentExportMixins
{
    /// <summary>Gets the end of an exported text file's name.</summary>
    /// <param name="format">The kind of file.</param>
    /// <returns>The extension.</returns>
    internal static string ExtensionOf(DocumentTextFormat format) => format switch
    {
        DocumentTextFormat.Html => ".html",
        DocumentTextFormat.Markdown => ".md",
        _ => ".txt",
    };

    /// <summary>Writes bytes to a file, so the window keeps working while a large file is written.</summary>
    /// <param name="path">The file.</param>
    /// <param name="bytes">The bytes.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The path written.</returns>
    private static async Task<string> WriteBytesAsync(string path, byte[] bytes, CancellationToken cancellationToken)
    {
        await File.WriteAllBytesAsync(path, bytes, cancellationToken).ConfigureAwait(false);
        return path;
    }

    /// <summary>Writes the document's text to a file as UTF-8.</summary>
    /// <param name="exporter">The document's text exporter.</param>
    /// <param name="path">The file.</param>
    /// <param name="format">The kind of file.</param>
    /// <param name="cancellationToken">Stops the work between pages.</param>
    /// <returns>The path written.</returns>
    private static async Task<string> WriteTextAsync(IDocumentTextExporter exporter, string path, DocumentTextFormat format, CancellationToken cancellationToken)
    {
        var output = new StreamWriter(path, false, new UTF8Encoding(false));
        await using (output.ConfigureAwait(false))
        {
            await exporter.WriteAsync(output, format, cancellationToken).ConfigureAwait(false);
        }

        return path;
    }

    /// <summary>Saves the document's text, form answers and details to files, and reads form answers back.</summary>
    /// <param name="tab">The tab of the open document.</param>
    extension(DocumentTabViewModel tab)
    {
        /// <summary>Combines the chosen form responses into a local CSV file.</summary>
        /// <returns>A signal that completes when the choice or export ends.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal IObservable<RxVoid> ChooseFormResponses() => tab.FormResponsesInteraction.Handle(RxVoid.Default).ToSignal()
            .SwitchMap(paths => paths.Length == 0
                ? Signal.Return(RxVoid.Default)
                : tab.SaveLocalExport("-responses.csv", "Saved the combined form responses to {0}.", (stream, token) => FormResponsesCsv.WriteAsync(stream, paths, token)));

        /// <summary>Shows the document's title, author, subject and keywords to change, then writes them as one step that can be undone.</summary>
        /// <returns>A signal that ends once the details are written or the window is closed.</returns>
        internal IObservable<RxVoid> AskDocumentInfo()
        {
            if (tab.TryGetDocument()?.Library is not { } library)
            {
                tab.SetNotice(LocalizedMessage.Get(UiText, "This document's details cannot be changed."));
                return Signal.Return(RxVoid.Default);
            }

            var details = new DocumentInfoViewModel(tab.Source.Metadata ?? new DocumentMetadata());
            var refused = UiText.Get("The document's details could not be changed.");
            var done = UiText.Get("Changed the document's details. Save to keep them.");
            return tab.DocumentInfoInteraction.Handle(details).ToSignal()
                .SwitchMap(accepted => !accepted
                    ? Signal.Return(RxVoid.Default)
                    : Signal.Start(() => LibraryEdit.Run(library, document => PdfDocumentMetadataEditing.SetMetadata(document, details.ToEdit())), TaskPoolSequencer.Default)
                        .ObserveOn(RxSchedulers.MainThreadScheduler)
                        .Select(result => tab.Exported(result.Succeeded, result.Problem ?? refused, done)));
        }

        /// <summary>Asks where to save the form's answers, then writes them as FDF or XFDF.</summary>
        /// <param name="format">The kind of file.</param>
        /// <returns>A signal that ends once the file is written or the choice is given up.</returns>
        internal IObservable<RxVoid> ChooseFormDataFile(FormDataFormat format)
        {
            if (DocumentFeature<IFormDataExporter>.Get(tab.TryGetDocument()) is not { } exporter)
            {
                tab.SetNotice(LocalizedMessage.Get(UiText, "This document's form answers cannot be saved."));
                return Signal.Return(RxVoid.Default);
            }

            var name = string.Concat(tab.ExportName, format == FormDataFormat.Xfdf ? ".xfdf" : ".fdf");
            return tab.ExportInteraction.Handle(name).ToSignal()
                .SwitchMap(path => string.IsNullOrEmpty(path)
                    ? Signal.Return(RxVoid.Default)
                    : Signal.FromAsync(token => WriteBytesAsync(path, exporter.Export(format), token), tab.LifetimeToken)
                        .ObserveOn(RxSchedulers.MainThreadScheduler)
                        .Select(written => tab.Exported(true, string.Empty, UiText.Format("Saved the form's answers to {0}.", Path.GetFileName(written)))))
                .Catch<RxVoid, IOException>(error => tab.ExportFailed(error.Message))
                .Catch<RxVoid, UnauthorizedAccessException>(error => tab.ExportFailed(error.Message));
        }

        /// <summary>Asks which FDF or XFDF file to read, then fills the form with its answers as one step that can be undone.</summary>
        /// <returns>A signal that ends once the answers are in or the choice is given up.</returns>
        internal IObservable<RxVoid> ChooseFormAnswers()
        {
            if (DocumentFeature<IFormDataImporter>.Get(tab.TryGetDocument()) is not { } importer)
            {
                tab.SetNotice(LocalizedMessage.Get(UiText, "This document's form answers cannot be loaded."));
                return Signal.Return(RxVoid.Default);
            }

            return tab.ImportInteraction.Handle(RxVoid.Default).ToSignal()
                .SwitchMap(path => string.IsNullOrEmpty(path)
                    ? Signal.Return(RxVoid.Default)
                    : FormDataFiles.Read(path).ObserveOn(RxSchedulers.MainThreadScheduler).Select(data => tab.Imported(path, data, importer)));
        }

        /// <summary>Asks where to save the document's text, then writes every page's text as plain text, Markdown or HTML.</summary>
        /// <param name="format">The kind of file.</param>
        /// <returns>A signal that ends once the file is written or the choice is given up.</returns>
        internal IObservable<RxVoid> ChooseTextFile(DocumentTextFormat format)
        {
            if (DocumentFeature<IDocumentTextExporter>.Get(tab.TryGetDocument()) is not { } exporter)
            {
                tab.SetNotice(LocalizedMessage.Get(UiText, "This document's text cannot be saved."));
                return Signal.Return(RxVoid.Default);
            }

            return tab.ExportInteraction.Handle(string.Concat(tab.ExportName, ExtensionOf(format))).ToSignal()
                .SwitchMap(path => string.IsNullOrEmpty(path)
                    ? Signal.Return(RxVoid.Default)
                    : Signal.FromAsync(token => WriteTextAsync(exporter, path, format, token), tab.LifetimeToken)
                        .ObserveOn(RxSchedulers.MainThreadScheduler)
                        .Select(written => tab.Exported(true, string.Empty, UiText.Format("Saved the text to {0}.", Path.GetFileName(written)))))
                .Catch<RxVoid, IOException>(error => tab.ExportFailed(error.Message))
                .Catch<RxVoid, UnauthorizedAccessException>(error => tab.ExportFailed(error.Message));
        }

        /// <summary>Says why a file could not be written.</summary>
        /// <param name="reason">Why.</param>
        /// <returns>A signal that ends at once.</returns>
        internal IObservable<RxVoid> ExportFailed(string reason)
        {
            tab.SetNotice(LocalizedMessage.Format(UiText, "Could not save the file: {0}", reason));
            return Signal.Return(RxVoid.Default);
        }

        /// <summary>Says what an export or a change of details did.</summary>
        /// <param name="succeeded">Whether it worked.</param>
        /// <param name="problem">What went wrong, when it did not.</param>
        /// <param name="done">What to say when it worked.</param>
        /// <returns>The completion value.</returns>
        private RxVoid Exported(bool succeeded, string problem, string done)
        {
            if (succeeded)
            {
                tab.Pages.Refresh();
            }

            tab.SetNotice(LocalizedMessage.Literal(succeeded ? done : problem));
            return RxVoid.Default;
        }

        /// <summary>Fills the form with a file's answers and says what changed.</summary>
        /// <param name="path">The file.</param>
        /// <param name="data">Its bytes, or <see langword="null"/> when it could not be read.</param>
        /// <param name="importer">The document's form data importer.</param>
        /// <returns>The completion value.</returns>
        private RxVoid Imported(string path, byte[]? data, IFormDataImporter importer)
        {
            var result = data is null ? FormDataImportResult.Failed : importer.Import(data);
            if (result.Succeeded)
            {
                tab.Pages.Refresh();
            }

            tab.SetNotice(LocalizedMessage.Literal(FormDataFiles.Describe(Path.GetFileName(path), result)));
            return RxVoid.Default;
        }
    }
}
