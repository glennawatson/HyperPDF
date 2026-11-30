// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;
using HyperPdf.Core.Ocr;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Preferences;

/// <summary>Lets the reader check and correct the text of one scanned page before it is added.</summary>
public sealed partial class TextRecognitionViewModel
{
    /// <summary>Gets the dialog for correcting recognised words.</summary>
    public Interaction<OcrReviewViewModel, bool> CorrectWordsInteraction { get; } = new();

    /// <summary>Recognises the current scanned page and offers corrections before writing its text.</summary>
    /// <returns>A signal ending when the review or write finishes.</returns>
    [ReactiveCommand(CanExecute = nameof(_isIdle))]
    private IObservable<RxVoid> ReviewPageText()
    {
        var page = _owner.CurrentPageIndex;
        if (_owner.TryGetDocument() is not { } document || (uint)page >= (uint)document.PageCount
            || DocumentFeature<ITextLayerWriter>.Get(document) is not { } writer || !CheckReady())
        {
            return Signal.Return(RxVoid.Default);
        }

        var recognition = new CancellationDisposable();
        RecognitionRun = recognition;
        IsRunning = true;
        IsBusy = true;
        ProgressText = UiText.Format("Reading page {0} for text review…", page + 1);
        var run = new OcrReviewRun(page, writer.GetPageToken(page), _owner.Source.Id, _owner.ContentVersion, recognition.Token);
        return document.PreparePage(page)
            .SwitchMap(_ => Signal.Start(() => ReadForReview(document, run), TaskPoolSequencer.Default))
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .SwitchMap(draft => OfferCorrections(document, writer, run, draft))
            .ThrowWhenCancelled(recognition.Token)
            .Catch<RxVoid, Exception>(RunFailed)
            .Finally(() => EndRun(recognition));
    }

    /// <summary>Reads a scanned page without adding searchable text.</summary>
    /// <param name="document">The scanned document.</param>
    /// <param name="run">The page and token for this review.</param>
    /// <returns>The recognised words and their status.</returns>
    private OcrDraft ReadForReview(IDocument document, in OcrReviewRun run)
    {
        run.Token.ThrowIfCancellationRequested();
        using var engine = _services.CreateOcrEngine();
        var words = new List<OcrWord>();
        var status = OcrRunner.RecognizeWords(document, engine, run.Page, words, run.Token);
        return new(status, words);
    }

    /// <summary>Shows the unsaved OCR results or explains why the page did not produce words.</summary>
    /// <param name="document">The scanned document.</param>
    /// <param name="writer">The document's text-layer writer.</param>
    /// <param name="run">The state inspected by this review.</param>
    /// <param name="draft">The recognised words and status.</param>
    /// <returns>A signal ending with the review or write.</returns>
    private IObservable<RxVoid> OfferCorrections(IDocument document, ITextLayerWriter writer, OcrReviewRun run, OcrDraft draft)
    {
        if (draft.Status == OcrPageStatus.Recognized)
        {
            return Signal.Using(
                () => new OcrReviewViewModel(document, run.Page, draft.Words),
                review => CorrectWordsInteraction.Handle(review).ToSignal().Select(accepted => accepted ? CommitReviewedWords(writer, run, review) : RxVoid.Default));
        }

        _owner.SetNotice(draft.Status switch
        {
            OcrPageStatus.AlreadyHasText => LocalizedMessage.Get(UiText, "This page already contains searchable text. Text Review works on scanned pages before adding their text."),
            OcrPageStatus.Unavailable => OcrSetup.EngineUnavailableMessage,
            _ => LocalizedMessage.Get(UiText, "No text could be read on this scanned page."),
        });
        return Signal.Return(RxVoid.Default);
    }

    /// <summary>Writes the corrected values to the page they came from.</summary>
    /// <param name="writer">The document's text-layer writer.</param>
    /// <param name="run">The state inspected by this review.</param>
    /// <param name="review">The corrected words.</param>
    /// <returns>The completion value.</returns>
    private RxVoid CommitReviewedWords(ITextLayerWriter writer, in OcrReviewRun run, OcrReviewViewModel review)
    {
        run.Token.ThrowIfCancellationRequested();
        if (_owner.Source.Id != run.SourceId || _owner.ContentVersion != run.ContentVersion)
        {
            _owner.SetNotice(LocalizedMessage.Get(UiText, "The page changed. Start Text Review again to check its current scan."));
            return RxVoid.Default;
        }

        var written = OcrRunner.WriteWords(writer, run.Page, run.PageToken, review.CorrectedWords());
        if (written.Status == OcrPageStatus.Recognized)
        {
            LastPageChange = LastPageChange.Next(run.Page);
            _owner.Search.Refresh();
            _owner.InvalidateReading();
        }

        _owner.SetNotice(written.Status == OcrPageStatus.Recognized
            ? LocalizedMessage.Get(UiText, "Added the reviewed text. Save the PDF to keep it.")
            : LocalizedMessage.Get(UiText, "There was no reviewed text to add."));
        return RxVoid.Default;
    }

    /// <summary>The state and lifetime of one text review.</summary>
    /// <param name="Page">The reviewed page index.</param>
    /// <param name="PageToken">The identity of the reviewed page.</param>
    /// <param name="SourceId">The identifier of the loaded PDF.</param>
    /// <param name="ContentVersion">The version rendered for recognition.</param>
    /// <param name="Token">Stops the review.</param>
    private readonly record struct OcrReviewRun(int Page, long PageToken, int SourceId, int ContentVersion, CancellationToken Token);

    /// <summary>The recognition that will be checked before saving.</summary>
    /// <param name="Status">The result of recognition.</param>
    /// <param name="Words">The recognised words.</param>
    private readonly record struct OcrDraft(OcrPageStatus Status, List<OcrWord> Words);
}
