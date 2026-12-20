// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;
using HyperPdfLibrary.Document;
using HyperPdfLibrary.PageObjects;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.Engine;

/// <summary>Adds watermarks, headers, footers, page and Bates numbers, a background colour and a crop to the pages of an open document, each as one undo step.</summary>
internal sealed class HyperPdfPageDecoratorService : IPageDecorator
{
    /// <summary>The document.</summary>
    private readonly HyperPdfDocument _owner;

    /// <summary>Initializes a new instance of the <see cref="HyperPdfPageDecoratorService"/> class.</summary>
    /// <param name="owner">The document.</param>
    internal HyperPdfPageDecoratorService(HyperPdfDocument owner) => _owner = owner;

    /// <inheritdoc/>
    public IDocument Document => _owner;

    /// <inheritdoc/>
    public IObservable<RxVoid> StampText(ReadOnlyMemory<int> pages, PageTextStamp stamp)
    {
        ArgumentNullException.ThrowIfNull(stamp);
        return Signal.FromAsync(async token =>
        {
            await StampTextAsync(pages, stamp, token).ConfigureAwait(false);
            return RxVoid.Default;
        });
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<RxVoid> FillBackground(ReadOnlyMemory<int> pages, uint argb) => Signal.FromAsync(async token =>
        {
            await FillBackgroundAsync(pages, argb, token).ConfigureAwait(false);
            return RxVoid.Default;
        });

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<RxVoid> Crop(ReadOnlyMemory<int> pages, PageMargins margins) => Signal.FromAsync(async token =>
        {
            await CropAsync(pages, margins, token).ConfigureAwait(false);
            return RxVoid.Default;
        });

    /// <summary>Stamps text on pages, awaiting the library.</summary>
    /// <param name="pages">The zero based pages.</param>
    /// <param name="stamp">The words and how they are drawn.</param>
    /// <param name="cancellationToken">Cancels before the edit.</param>
    /// <returns>A task completing after the pages have changed.</returns>
    internal async ValueTask StampTextAsync(ReadOnlyMemory<int> pages, PageTextStamp stamp, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stamp);
        var selected = await LoadAsync(pages, cancellationToken).ConfigureAwait(false);
        var style = PageDecorations.StyleOf(stamp);
        var options = PageDecorations.OptionsOf(stamp);
        var today = TimeProvider.System.GetLocalNow();
        Edit("Add text to pages", () =>
        {
            for (var order = 0; order < selected.Length; order++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var index = selected[order];
                var label = PdfDocumentLabels.GetPageLabel(_owner.Document, index) ?? (index + 1).ToString(CultureInfo.InvariantCulture);
                var words = HyperPdfStampText.For(stamp, label, _owner.Document.PageCount, order, today);
                if (words.Length > 0)
                {
                    PdfDocumentWatermarks.AddText(_owner.Document, [index], words, style, options, cancellationToken);
                }
            }
        });
    }

    /// <summary>Fills the background of pages, awaiting the library.</summary>
    /// <param name="pages">The zero based pages.</param>
    /// <param name="argb">The colour as an opaque ARGB value.</param>
    /// <param name="cancellationToken">Cancels before the edit.</param>
    /// <returns>A task completing after the pages have changed.</returns>
    internal async ValueTask FillBackgroundAsync(ReadOnlyMemory<int> pages, uint argb, CancellationToken cancellationToken)
    {
        var selected = await LoadAsync(pages, cancellationToken).ConfigureAwait(false);
        var contents = new PdfPageContent[selected.Length];
        for (var i = 0; i < contents.Length; i++)
        {
            contents[i] = await PdfPageContentReader.ReadAsync(_owner.Document, selected[i], cancellationToken).ConfigureAwait(false);
        }

        Edit("Fill the page background", () =>
        {
            foreach (var content in contents)
            {
                cancellationToken.ThrowIfCancellationRequested();
                PdfPageContentEditing.Prepend(content, PageDecorations.Fill(content, argb));
                PdfPageContentApplication.Apply(content);
            }
        });
    }

    /// <summary>Crops pages, awaiting the library.</summary>
    /// <param name="pages">The zero based pages.</param>
    /// <param name="margins">What to take off each side.</param>
    /// <param name="cancellationToken">Cancels before the edit.</param>
    /// <returns>A task completing after the pages have changed.</returns>
    internal async ValueTask CropAsync(ReadOnlyMemory<int> pages, PageMargins margins, CancellationToken cancellationToken)
    {
        var selected = await LoadAsync(pages, cancellationToken).ConfigureAwait(false);
        Edit("Crop pages", () => PdfDocumentPageOperations.CropPages(_owner.Document, selected, margins.Left, margins.Top, margins.Right, margins.Bottom));
    }

    /// <summary>Loads the pages an edit works on, and checks them.</summary>
    /// <param name="pages">The zero based pages.</param>
    /// <param name="cancellationToken">Cancels loading.</param>
    /// <returns>The pages, copied.</returns>
    /// <exception cref="ArgumentException">No page is chosen.</exception>
    private async ValueTask<int[]> LoadAsync(ReadOnlyMemory<int> pages, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfZero(pages.Length, nameof(pages));
        var selected = pages.ToArray();
        foreach (var index in selected)
        {
            _ = await PdfDocumentPages.GetPageAsync(_owner.Document, index, cancellationToken).ConfigureAwait(false);
        }

        return selected;
    }

    /// <summary>Runs an edit under the document's edit lock as one undo step.</summary>
    /// <param name="label">What the undo step is called.</param>
    /// <param name="edit">The work.</param>
    /// <exception cref="ObjectDisposedException">The document is closed.</exception>
    private void Edit(string label, Action edit)
    {
        lock (_owner.EditGate)
        {
            ObjectDisposedException.ThrowIf(_owner.IsDisposed, _owner);
            using var transaction = HyperPdfEditTransactions.Begin(_owner.Document, label);
            edit();
            transaction.Commit();
            HyperPdfNavigation.PagesEdited(_owner);
        }
    }
}
