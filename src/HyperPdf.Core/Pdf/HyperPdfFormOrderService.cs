// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Forms;
using HyperPdfLibrary.Editing;
using HyperPdfLibrary.Forms;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.Engine;

/// <summary>Provides IFormOrder through the owning document.</summary>
internal sealed class HyperPdfFormOrderService : IFormOrder
{
    /// <summary>The document owning this feature's resources.</summary>
    private readonly HyperPdfDocument _owner;

    /// <summary>Initializes a new instance of the <see cref="HyperPdfFormOrderService"/> class.</summary>
    /// <param name="owner">The owning document.</param>
    internal HyperPdfFormOrderService(HyperPdfDocument owner) => _owner = owner;

    /// <inheritdoc/>
    public IDocument Document => _owner;

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void GetCalculationOrder(List<string> output) => HyperPdfDocumentFormOrder.GetCalculationOrder(
            _owner,
            output);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void GetTabOrder(int pageIndex, List<int> output) => HyperPdfDocumentFormOrder.GetTabOrder(
            _owner,
            pageIndex,
            output);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<DocumentEditResult> SetTabOrder(int pageIndex, int[] widgetIndexes) => Signal.FromAsync(token => HyperPdfDocumentEdits.RunCheckedAsync(
        _owner,
        new TabOrderEdit(pageIndex, widgetIndexes, token),
        HyperPdfEditPrefetch.PagesAsync,
        (document, edit) =>
        {
            var problem = PdfFormTabOrderEditing.Set(document, edit.Page, edit.Widgets, edit.Token);
            if (problem is null && _owner.AnnotationState is { } annotations)
            {
                HyperPdfAnnotationReading.InvalidatePages(annotations);
            }

            return problem;
        },
        PdfCacheScopes.None,
        token).AsTask());

    /// <summary>The tab order the user chose.</summary>
    /// <param name="Page">The selected page.</param>
    /// <param name="Widgets">The widget indexes.</param>
    /// <param name="Token">Cancels the edit.</param>
    private readonly record struct TabOrderEdit(int Page, int[] Widgets, CancellationToken Token);
}
