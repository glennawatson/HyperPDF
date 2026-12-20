// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;
using HyperPdfLibrary;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Shows how the inks of a page will print.</summary>
internal static class InkProofMixins
{
    /// <summary>Shows how the inks of a page will print.</summary>
    /// <param name="tab">The tab of the open document.</param>
    extension(DocumentTabViewModel tab)
    {
        /// <summary>Opens the page ink preview.</summary>
        /// <returns>A signal ending when the preview is dismissed.</returns>
        internal IObservable<RxVoid> ShowInkProof()
        {
            var page = tab.CurrentPageIndex;
            return tab.TryGetDocument() is { } document && (uint)page < (uint)document.PageCount && DocumentFeature<IPageInkPreview>.Get(document) is { } preview
                ? Signal.FromAsync(token => preview.ReadInksAsync(page, token), tab.LifetimeToken).SubscribeOn(TaskPoolSequencer.Default)
                    .ObserveOn(RxSchedulers.MainThreadScheduler)
                    .SwitchMap(inks => tab.InkProofInteraction.Handle(new(preview.Open(page, inks), inks)).ToSignal())
                    .Select(static _ => RxVoid.Default)
                    .Catch<RxVoid, IOException>(error => tab.ExportFailed(error.Message))
                    .Catch<RxVoid, PdfException>(error => tab.ExportFailed(error.Message))
                : Signal.Return(RxVoid.Default);
        }
    }
}
