// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Markup;

/// <summary>Gives the reader a local summary and the history of a picked comment.</summary>
public sealed partial class AnnotationsViewModel
{
    /// <summary>Gets the interaction that shows the selected note's review history.</summary>
    public Interaction<AnnotationItemViewModel, RxVoid> ShowReviewHistoryInteraction { get; } = new();

    /// <summary>Gets the format choice, which answers with the request's result: true for PDF, false for text, or null on cancellation.</summary>
    public Interaction<CommentSummaryFormatViewModel, bool?> CommentSummaryFormatInteraction { get; } = new();

    /// <summary>Saves a PDF or text summary of the comments shown by the current filters.</summary>
    /// <returns>A signal that ends when saving finishes.</returns>
    [ReactiveCommand]
    private IObservable<RxVoid> SaveCommentSummary()
    {
        _ = ShowItems();
        if (VisibleItems.Count == 0)
        {
            _owner.SetNotice(LocalizedMessage.Get(UiText, "There are no visible comments to save."));
            return Signal.Return(RxVoid.Default);
        }

        AnnotationItemViewModel[] snapshot = [.. VisibleItems];
        return CommentSummaryFormatInteraction.Handle(new()).ToSignal()
            .SwitchMap(pdf => pdf switch
            {
                true => _owner.SaveLocalReport("-comment-summary.pdf", (stream, token) => LocalReviewReports.WriteCommentsPdfAsync(stream, snapshot, token)),
                false => _owner.SaveLocalReport("-comment-summary.txt", (stream, token) => LocalReviewReports.WriteCommentsAsync(stream, snapshot, token)),
                null => Signal.Return(RxVoid.Default),
            });
    }

    /// <summary>Shows review status changes and replies for the picked comment in recording order.</summary>
    /// <returns>A signal that ends when the history closes.</returns>
    [ReactiveCommand]
    private IObservable<RxVoid> ShowReviewHistory() =>
        Selected is { } note && Editor is { } editor
            ? ShowReviewHistoryInteraction.Handle(CreateItem(editor, note, _owner.GetPageDisplay(note.PageIndex))).ToSignal()
            : Signal.Return(RxVoid.Default);
}
