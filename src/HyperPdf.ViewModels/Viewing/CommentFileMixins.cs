// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Annotations;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Forms;
using HyperPdf.ViewModels.FormFilling;
using ReactiveUI;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Saves comments to FDF and XFDF files, and reads them back.</summary>
internal static class CommentFileMixins
{
    /// <summary>Reads the chosen file and applies its comments.</summary>
    /// <param name="exchange">The document's comment reader.</param>
    /// <param name="path">The chosen file.</param>
    /// <param name="cancellationToken">Cancels the read and import.</param>
    /// <returns>What changed.</returns>
    private static async Task<CommentDataImportResult> ReadCommentDataAsync(ICommentDataExchange exchange, string path, CancellationToken cancellationToken)
    {
        var data = await FormDataFiles.ReadAsync(path, cancellationToken).ConfigureAwait(false);
        return data is null
            ? new(0, 0, UiText.Get("Could not open the comment data file. Choose an FDF or XFDF file under 16 MiB."))
            : exchange.Import(data, cancellationToken);
    }

    /// <summary>Saves comments to FDF and XFDF files, and reads them back.</summary>
    /// <param name="tab">The tab of the open document.</param>
    extension(DocumentTabViewModel tab)
    {
        /// <summary>Exports editable comments in the chosen interchange format.</summary>
        /// <param name="format">The interchange format.</param>
        /// <param name="suffix">The suggested file suffix.</param>
        /// <returns>A signal that completes when the choice or export ends.</returns>
        internal IObservable<RxVoid> ExportCommentDataCore(FormDataFormat format, string suffix) =>
            DocumentFeature<ICommentDataExchange>.Get(tab.TryGetDocument()) is { } exchange
                ? tab.SaveLocalExport(suffix, "Saved editable comments to {0}.", async (stream, token) =>
                {
                    await stream.WriteAsync(exchange.Export(format, token), token).ConfigureAwait(false);
                    return true;
                })
                : tab.ExportFailed(UiText.Get("This document cannot export editable comments."));

        /// <summary>Adds comments and replies from a local FDF or XFDF file.</summary>
        /// <returns>A signal that completes when the choice or import ends.</returns>
        internal IObservable<RxVoid> ChooseCommentData()
        {
            if (DocumentFeature<ICommentDataExchange>.Get(tab.TryGetDocument()) is not { } exchange)
            {
                tab.SetNotice(LocalizedMessage.Get(UiText, "This document cannot import editable comments."));
                return Signal.Return(RxVoid.Default);
            }

            return tab.ImportInteraction.Handle(RxVoid.Default).ToSignal()
                .SwitchMap(path => string.IsNullOrEmpty(path)
                    ? Signal.Return(RxVoid.Default)
                    : Signal.FromAsync(token => ReadCommentDataAsync(exchange, path, token), tab.LifetimeToken)
                        .SubscribeOn(TaskPoolSequencer.Default)
                        .ObserveOn(RxSchedulers.MainThreadScheduler)
                        .Select(tab.ShowImportedComments));
        }

        /// <summary>Refreshes the comments and reports the outcome of importing.</summary>
        /// <param name="result">What changed.</param>
        /// <returns>The completion value.</returns>
        private RxVoid ShowImportedComments(CommentDataImportResult result)
        {
            if (result.Applied > 0)
            {
                tab.Pages.Refresh();
                tab.AnnotationsInUse?.RefreshItems();
            }

            tab.SetNotice(result.Problem is { } problem
                ? LocalizedMessage.Literal(problem)
                : LocalizedMessage.Format(UiText, "Imported {0} comments and replies. Skipped {1}.", result.Applied, result.Skipped));
            return RxVoid.Default;
        }
    }
}
