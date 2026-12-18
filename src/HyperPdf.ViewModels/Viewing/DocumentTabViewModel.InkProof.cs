// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;
using HyperPdfLibrary;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Opens a local print preview for the page being read.</summary>
public sealed partial class DocumentTabViewModel
{
    /// <summary>Gets the dialog that shows the page's ink plates and coverage.</summary>
    public Interaction<InkProofViewModel, bool> InkProofInteraction { get; } = new();

    /// <summary>Opens the page ink preview.</summary>
    /// <returns>A signal ending when the preview is dismissed.</returns>
    [ReactiveCommand]
    private IObservable<RxVoid> PreviewPageInks()
    {
        var page = CurrentPageIndex;
        return TryGetDocument() is { } document && (uint)page < (uint)document.PageCount && DocumentFeature<IPageInkPreview>.Get(document) is { } preview
            ? Signal.FromAsync(token => preview.ReadInksAsync(page, token), LifetimeToken).SubscribeOn(TaskPoolSequencer.Default)
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .SwitchMap(inks => InkProofInteraction.Handle(new(preview.Open(page, inks), inks)).ToSignal())
                .Select(static _ => RxVoid.Default)
                .Catch<RxVoid, IOException>(error => ExportFailed(error.Message))
                .Catch<RxVoid, PdfException>(error => ExportFailed(error.Message))
            : Signal.Return(RxVoid.Default);
    }
}
