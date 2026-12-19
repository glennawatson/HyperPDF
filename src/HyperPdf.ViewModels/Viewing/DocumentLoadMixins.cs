// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Annotations;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Forms;
using HyperPdf.Core.Geometry;
using HyperPdf.Core.Rendering;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Opens, reads again and saves the document of a tab.</summary>
internal static class DocumentLoadMixins
{
    /// <summary>The width of sidebar thumbnails in device independent pixels.</summary>
    private const double ThumbnailWidth = 120;

    /// <summary>Reads the separation details with async I/O, so the page structure read that follows finds them loaded.</summary>
    /// <param name="document">The acquired document.</param>
    /// <returns>A cold signal giving the document once its separations are read.</returns>
    internal static IObservable<IDocument> ReadSeparations(IDocument document) =>
        DocumentFeature<ISeparationSource>.Get(document) is { } separations
            ? separations.ReadSeparations().Select(_ => document)
            : Signal.Return(document);

    /// <summary>Opens, reads again and saves the document of a tab.</summary>
    /// <param name="tab">The tab of the open document.</param>
    extension(DocumentTabViewModel tab)
    {
        /// <summary>Saves a document copy with cancellable output I/O, then replaces the destination atomically.</summary>
        /// <param name="path">The destination file.</param>
        /// <returns>A cold signal giving whether the file was saved; unsubscribing cancels the snapshot and output write.</returns>
        internal IObservable<bool> SaveTo(string path) =>
            tab.NeedsPassword || tab.ErrorMessage is not null
                ? Signal.Return(false)

                : tab.Source.Load(RxSchedulers.MainThreadScheduler)
                    .SwitchMap(document => DocumentFeature<IAnnotationEditor>.Get(document) is { } editor ? tab.Write(document, editor, path) : Signal.Return(false))
                    .Catch<bool, DocumentOpenException>(static _ => Signal.Return(false))
                    .Catch<bool, OperationCanceledException>(static _ => Signal.Return(false));

        /// <summary>
        /// Lets go of what the document keeps only to draw its pages faster, once the tab has gone unshown since before a moment.
        /// The window calls it now and then for every tab, so hundreds of open tabs do not each keep the pictures recorded of their
        /// pages. A tab shown since, or one that already let go, does nothing; a page shown later is recorded again.
        /// </summary>
        /// <param name="before">The tick count a tab must have been left before.</param>
        internal void ReleaseIdleMemory(long before)
        {
            if (tab.IsSelected || tab.LeftAt == 0 || tab.LeftAt > before)
            {
                return;
            }

            tab.LeftAt = 0;
            tab.ReleaseIdleMemory();
            tab.ReleaseKeptSignals();
        }

        /// <summary>Lets go of what the document keeps only to draw its pages faster.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void ReleaseIdleMemory() => DocumentFeature<IIdleRenderMemory>.Get(tab.TryGetDocument())?.Release();

        /// <summary>Saves between the document's own will-save and did-save actions, which may change fields before the file is written.</summary>
        /// <param name="document">The open document.</param>
        /// <param name="editor">The document writer.</param>
        /// <param name="path">The destination file.</param>
        /// <returns>A cold signal giving whether the file was saved.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal IObservable<bool> Write(IDocument document, IAnnotationEditor editor, string path) =>
            tab.Forms.RunDocumentEvent(FormDocumentEvent.WillSave)
                .SwitchMap(_ => Pdf20SavePlan.Plan(document, tab.Source.HasUnsavedChanges, tab.Copies.Pdf20SaveInteraction))
                .SwitchMap(upgrade => DocumentSave.Write(editor, tab.Source, path, upgrade))
                .Select(outcome => tab.ApplySaveOutcome(outcome))
                .SwitchMap(saved => saved ? tab.Forms.RunDocumentEvent(FormDocumentEvent.DidSave).Select(static _ => true) : Signal.Return(false));

        /// <summary>Reflects the publication result in the tab and its file watcher.</summary>
        /// <param name="outcome">The write and replacement result.</param>
        /// <returns>Whether the destination was saved.</returns>
        internal bool ApplySaveOutcome(in DocumentSaveOutcome outcome)
        {
            if (outcome.Saved)
            {
                tab.FileWatch.MarkSaved();
            }

            if (outcome.Error is { } error)
            {
                tab.SetNotice(LocalizedMessage.Format(UiText, "Could not save: {0}", error));
            }
            else if (SaveText.Notice(outcome) is { } notice)
            {
                tab.SetNotice(LocalizedMessage.Literal(notice));
                tab.SaveNotice = outcome;
            }

            tab.HasUnsavedChanges = tab.Source.HasUnsavedChanges;
            return outcome.Saved;
        }

        /// <summary>Opens a cold document, reporting ordinary open errors in the tab.</summary>
        /// <returns>A cold signal that completes once the document is open or could not be.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal IObservable<RxVoid> Load() =>
            tab.Source.Load(RxSchedulers.MainThreadScheduler)
                .SwitchMap(ReadSeparations)
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Select(tab.ShowLoaded)
                .Catch<RxVoid, DocumentOpenException>(tab.OpenFailed);

        /// <summary>Goes back to the page that was shown before a reload, once the document is open again.</summary>
        /// <param name="page">The page.</param>
        /// <returns>The completion value.</returns>
        internal RxVoid ShowReloaded(int page)
        {
            if (tab.IsLoaded)
            {
                tab.GoToPage(page);
                tab.SearchInUse?.Refresh();
            }

            return RxVoid.Default;
        }

        /// <summary>Refreshes layout, thumbnails and navigation after page management changed the page order or geometry.</summary>
        internal void RereadPageStructure()
        {
            TabTiles.DropBoth(tab.RenderHub, tab.Source.Id);
            tab.Source.RefreshStructure();
            tab.KeptReading?.Reset();
            tab.History.Clear();
            tab.ReadPageStructure(tab.Source.Acquire());
            tab.CurrentPageIndex = Math.Clamp(tab.CurrentPageIndex, 0, Math.Max(0, tab.PageCount - 1));
            tab.SelectedThumbnail = tab.PageCount > 0 ? tab.Thumbnails[tab.CurrentPageIndex] : null;
            tab.HasUnsavedChanges = tab.Source.HasUnsavedChanges;
            tab.AnnotationsInUse?.InvalidateItems();
            tab.ShowSidebarPane();
            tab.SignaturesInUse?.Refresh();
            tab.Attachments.Refresh();
            tab.LayersInUse?.Refresh();
            tab.PartsInUse?.Refresh();
            tab.MediaInUse?.Refresh();
            tab.TagsInUse?.Refresh();
            tab.SearchInUse?.Refresh();
            tab.LastPageChange = tab.LastPageChange.Next(PageChange.AllPages);
            tab.LayoutVersion++;
        }

        /// <summary>Asks where to save a copy, suggesting a PDF name for a picture opened as a document, and saves it there.</summary>
        /// <returns>A cold signal giving whether the file was saved.</returns>
        internal IObservable<bool> AskAndSave()
        {
            var suggested = PictureFiles.IsPictureFile(tab.FileName) ? PictureFiles.SuggestedPdfName(tab.FileName) : tab.FileName;
            return tab.SaveAsInteraction.Handle(suggested).ToSignal()
                .SwitchMap(path => string.IsNullOrEmpty(path) ? Signal.Return(false) : tab.SaveTo(path));
        }

        /// <summary>Checks an open document again for repairs, because some damage shows only once a page is read or drawn.</summary>
        internal void CheckRepairsOfOpenDocument()
        {
            if (!tab.Notices.RepairNoticeShown && tab.IsLoaded && tab.Source.IsOpen)
            {
                tab.Notices.CheckRepairs(tab.Source.Acquire());
            }
        }

        /// <summary>Publishes a document that opened.</summary>
        /// <param name="document">The ready document.</param>
        /// <returns>The completion value.</returns>
        private RxVoid ShowLoaded(IDocument document)
        {
            tab.CompleteLoad(document);
            tab.Sheets = new DocumentSheets(document, tab.TileId);
            return RxVoid.Default;
        }

        /// <summary>Shows why the document did not open.</summary>
        /// <param name="error">The open failure.</param>
        /// <returns>A signal that ends at once.</returns>
        private IObservable<RxVoid> OpenFailed(DocumentOpenException error)
        {
            tab.NeedsPassword = error.Error == DocumentOpenError.Password;
            tab.NeedsCertificate = error.Error == DocumentOpenError.Certificate;
            tab.SetCertificateError(tab.NeedsCertificate ? LocalizedMessage.Literal(error.Message) : LocalizedMessage.Literal(null));
            tab.SetErrorMessage(tab.NeedsPassword || tab.NeedsCertificate ? LocalizedMessage.Literal(null) : LocalizedMessage.Literal(error.Message));
            return Signal.Return(RxVoid.Default);
        }

        /// <summary>Publishes a successful open and loads its initial navigation state.</summary>
        /// <param name="document">The ready document.</param>
        private void CompleteLoad(IDocument document)
        {
            tab.NeedsPassword = false;
            tab.NeedsCertificate = false;
            tab.SetCertificateError(LocalizedMessage.Literal(null));
            tab.SetErrorMessage(LocalizedMessage.Literal(null));
            if (!tab.IsLoaded)
            {
                tab.ReadFirstOpen(document);
                return;
            }

            tab.TakeUpReopenedDocument(document);
        }

        /// <summary>
        /// Takes up a document the pool closed while the tab was in the background and opened again. Tiles prepared from the
        /// closed document can never draw, so they are dropped, and views draw the page again.
        /// </summary>
        /// <param name="document">The reopened document.</param>
        private void TakeUpReopenedDocument(IDocument document)
        {
            tab.CopiesInUse?.Refresh(document);
            tab.SearchInUse?.ResumeAfterTabSwitch();
            tab.LastPageChange = tab.LastPageChange.Next(PageChange.AllPages);
        }

        /// <summary>Reads document structure after the first successful open.</summary>
        /// <param name="document">The newly opened document.</param>
        private void ReadFirstOpen(IDocument document)
        {
            // Requirements are checked before any action can run (ISO 32000-2 §12.11.1).
            tab.Notices.CheckRequirements(document);
            tab.ReadPageStructure(document);
            tab.SignaturesInUse?.Refresh();
            tab.Attachments.Refresh();
            tab.LayersInUse?.Refresh();
            tab.PartsInUse?.Refresh();
            tab.MediaInUse?.Refresh();
            tab.CopiesInUse?.Refresh(document);
            tab.PagesInUse?.Refresh();
            if (!tab.IsSecondaryView)
            {
                tab.KeptServices.RecentDocuments.Add(tab.FilePath);
                tab.Subscriptions.Add(tab.Notices.CheckContent(document, tab.Attachments.Items.Count).SubscribeSafe(static _ => { }, ErrorTrace.Write));
                tab.Notices.CheckRepairs(document);
                tab.Notices.CheckIntegrity(tab.Source.Metadata);
                tab.FileWatch.Start(tab.FilePath);
            }

            if (tab.Source.Metadata?.WrappedFileName is { Length: > 0 } wrappedName)
            {
                tab.SetNotice(LocalizedMessage.Format(UiText, "This file contains an encrypted document named {0}. Open it from Attachments.", wrappedName));
            }

            TabOpenHints.Apply(tab, tab.KeptServices.Settings);
            tab.IsLoaded = true;
            tab.LayoutVersion++;
        }

        /// <summary>Reads page geometry and navigation without reopening the document or replacing its edits.</summary>
        /// <param name="document">The open document.</param>
        private void ReadPageStructure(IDocument document)
        {
            var sizes = tab.Source.PageSizes;
            var title = tab.Source.Metadata?.Title;
            tab.Title = string.IsNullOrWhiteSpace(title) ? tab.FileName : title;
            tab.WindowName = TabOpenHints.TitleOf(tab.Source.Metadata, tab.FileName, tab.KeptServices.Settings);
            tab.Outline = OutlineItemViewModel.Create(tab.Source.Outline, tab.KeptServices.Settings.IgnoreOutlineColours);

            // A separation page's thumbnail names its colourant, so it is not mistaken for a page of its own.
            tab.Separations.Load(DocumentFeature<ISeparationSource>.Get(document)?.GetSeparations() ?? DocumentSeparations.Empty, tab.CurrentPageIndex);
            var thumbnails = new ThumbnailItemViewModel[sizes.Length];
            for (var i = 0; i < sizes.Length; i++)
            {
                var size = sizes[i];
                var label = document.GetPageLabel(i) ?? (i + 1).ToString(CultureInfo.CurrentCulture);
                var height = size.Width > 0 ? ThumbnailWidth * size.Height / size.Width : ThumbnailWidth;
                thumbnails[i] = new(i, label, ThumbnailWidth, height) { Colorant = tab.Separations.ColorantOf(i) };
            }

            tab.Thumbnails = thumbnails;
            tab.PageCount = sizes.Length;
            tab.SignatureCount = DocumentFeature<HyperPdf.Core.Signatures.ISignatureSource>.Get(document)?.SignatureCount ?? 0;
            tab.PageEntry = tab.GetPageDisplay(tab.CurrentPageIndex);
        }
    }
}
