// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Annotations;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Forms;
using HyperPdf.ViewModels.FormFilling;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Reads and writes local editable comment files.</summary>
public sealed partial class DocumentTabViewModel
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

    /// <summary>Writes an FDF file that can be imported into another copy of this PDF.</summary>
    /// <returns>A signal that completes when the choice or export ends.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> ExportCommentData() => ExportCommentDataCore(FormDataFormat.Fdf, "-comments.fdf");

    /// <summary>Writes an XFDF file that can be imported into another copy of this PDF.</summary>
    /// <returns>A signal that completes when the choice or export ends.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> ExportCommentDataAsXfdf() => ExportCommentDataCore(FormDataFormat.Xfdf, "-comments.xfdf");

    /// <summary>Exports editable comments in the chosen interchange format.</summary>
    /// <param name="format">The interchange format.</param>
    /// <param name="suffix">The suggested file suffix.</param>
    /// <returns>A signal that completes when the choice or export ends.</returns>
    private IObservable<RxVoid> ExportCommentDataCore(FormDataFormat format, string suffix) =>
        DocumentFeature<ICommentDataExchange>.Get(TryGetDocument()) is { } exchange
            ? SaveLocalExport(suffix, "Saved editable comments to {0}.", async (stream, token) =>
            {
                await stream.WriteAsync(exchange.Export(format, token), token).ConfigureAwait(false);
                return true;
            })
            : ExportFailed(UiText.Get("This document cannot export editable comments."));

    /// <summary>Adds comments and replies from a local FDF or XFDF file.</summary>
    /// <returns>A signal that completes when the choice or import ends.</returns>
    [ReactiveCommand]
    private IObservable<RxVoid> ImportCommentData()
    {
        if (DocumentFeature<ICommentDataExchange>.Get(TryGetDocument()) is not { } exchange)
        {
            SetNotice(LocalizedMessage.Get(UiText, "This document cannot import editable comments."));
            return Signal.Return(RxVoid.Default);
        }

        return ImportInteraction.Handle(RxVoid.Default).ToSignal()
            .SwitchMap(path => string.IsNullOrEmpty(path)
                ? Signal.Return(RxVoid.Default)
                : Signal.FromAsync(token => ReadCommentDataAsync(exchange, path, token), LifetimeToken)
                    .SubscribeOn(TaskPoolSequencer.Default)
                    .ObserveOn(RxSchedulers.MainThreadScheduler)
                    .Select(ShowImportedComments));
    }

    /// <summary>Refreshes the comments and reports the outcome of importing.</summary>
    /// <param name="result">What changed.</param>
    /// <returns>The completion value.</returns>
    private RxVoid ShowImportedComments(CommentDataImportResult result)
    {
        if (result.Applied > 0)
        {
            Pages.Refresh();
            AnnotationsInUse?.RefreshItems();
        }

        SetNotice(result.Problem is { } problem
            ? LocalizedMessage.Literal(problem)
            : LocalizedMessage.Format(UiText, "Imported {0} comments and replies. Skipped {1}.", result.Applied, result.Skipped));
        return RxVoid.Default;
    }
}
