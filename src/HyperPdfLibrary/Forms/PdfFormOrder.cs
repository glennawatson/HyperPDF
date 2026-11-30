// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.
using System.Buffers;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using HyperPdfLibrary.Document;
using HyperPdfLibrary.Objects;
using HyperPdfLibrary.Structure.Tagged;

namespace HyperPdfLibrary.Forms;

/// <summary>Order operations over shared form state.</summary>
public static class PdfFormOrder
{
    /// <summary>The order value of a widget the structure tree does not list, so it sorts after those it does.</summary>
    private const int UnlistedOrdinal = int.MaxValue;

    /// <summary>The longest calculation order checked for repeated names by scanning the names already listed.</summary>
    private const int LinearLimit = 16;

    /// <summary>The slots the repeat table has for each name, so it is never more than half full.</summary>
    private const uint TableSpread = 2;

    /// <summary>
    /// Appends the full names of the fields that have a calculate action, in the order the form wants them recalculated
    /// (the AcroForm's <c>/CO</c> array). A name appears once. Fields the array does not list are not appended.
    /// </summary>
    /// <param name = "form">The shared form state.</param>
    /// <param name = "output">The list receiving the names.</param>
    /// <exception cref = "ArgumentNullException"><paramref name = "output"/> is <see langword="null"/>.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void GetCalculationOrder(PdfForm form, List<string> output) =>
        GetCalculationOrder(form, output, CancellationToken.None);

    /// <summary>Appends calculated field names while observing the caller's token.</summary>
    /// <param name="form">The shared form state.</param>
    /// <param name="output">Receives the names.</param>
    /// <param name="cancellationToken">Cancels the walk.</param>
    public static void GetCalculationOrder(PdfForm form, List<string> output, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(output);
        if (!PdfFormReading.HasForm(form) || form.Document.Catalog.GetDictionary(KnownName.AcroForm)?.GetArray(KnownName.CO)is not { } order)
        {
            return;
        }

        // A long order is checked for repeats with a table of positions in the output; a short one is cheaper to scan.
        if (order.Count <= LinearLimit)
        {
            AppendScanned(order, output, cancellationToken);
            return;
        }

        var slots = TableSize(order.Count);
        var table = ArrayPool<int>.Shared.Rent(slots);
        try
        {
            table.AsSpan(0, slots).Clear();
            AppendHashed(order, output, table, slots - 1, cancellationToken);
        }
        finally
        {
            ArrayPool<int>.Shared.Return(table);
        }
    }

    /// <summary>Gets the order a page asks its annotations to be visited in.</summary>
    /// <param name = "form">The shared form state.</param>
    /// <param name = "pageIndex">The zero based page index.</param>
    /// <returns>The order; <see cref = "PdfTabOrder.Unspecified"/> when the page names none or does not exist.</returns>
    public static PdfTabOrder GetTabOrder(PdfForm form, int pageIndex)
    {
        if ((uint)pageIndex >= (uint)form.Document.PageCount)
        {
            return PdfTabOrder.Unspecified;
        }

        var name = PdfDocumentPages.GetPage(form.Document, pageIndex).Dictionary.GetName(KnownName.Tabs);
        if (name.Is(KnownName.R))
        {
            return PdfTabOrder.Row;
        }

        if (name.Is(KnownName.C))
        {
            return PdfTabOrder.Column;
        }

        return name.Is(KnownName.S) ? PdfTabOrder.Structure : PdfTabOrder.Unspecified;
    }

    /// <summary>
    /// Appends the indexes of a page's form widgets in the order the Tab key visits them, following the page's
    /// <c>/Tabs</c> entry. A page with no entry, or a structure order with no structure tree, uses <c>/Annots</c> order.
    /// </summary>
    /// <param name = "form">The shared form state.</param>
    /// <param name = "pageIndex">The zero based page index.</param>
    /// <param name = "output">The list receiving the widget indexes, as <see cref = "PdfFormWidget.Index"/> gives them.</param>
    /// <exception cref = "ArgumentNullException"><paramref name = "output"/> is <see langword="null"/>.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void GetTabSequence(PdfForm form, int pageIndex, List<int> output) =>
        GetTabSequence(form, pageIndex, output, CancellationToken.None);

    /// <summary>Appends a page's tab order while observing the caller's token.</summary>
    /// <param name="form">The shared form state.</param>
    /// <param name="pageIndex">The zero-based page.</param>
    /// <param name="output">Receives widget indexes.</param>
    /// <param name="cancellationToken">Cancels the walk.</param>
    public static void GetTabSequence(PdfForm form, int pageIndex, List<int> output, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(output);
        if (!PdfFormReading.HasForm(form) || PdfFormReading.GetAnnotations(form, pageIndex)is not { } annotations)
        {
            return;
        }

        var order = PdfFormOrder.GetTabOrder(form, pageIndex);
        var page = PdfDocumentPages.GetPage(form.Document, pageIndex);
        var ordinals = order == PdfTabOrder.Structure ? PdfFormOrder.ReadStructureOrdinals(form, cancellationToken) : null;
        if (order == PdfTabOrder.Unspecified || (order == PdfTabOrder.Structure && ordinals is null))
        {
            AppendAnnotationOrder(form, pageIndex, annotations, output, cancellationToken);
            return;
        }

        var keys = ArrayPool<TabKey>.Shared.Rent(annotations.Count);
        try
        {
            var count = ReadKeys(form, page, pageIndex, annotations, ordinals, keys, cancellationToken);
            SortKeys(keys.AsSpan(0, count), order);
            for (var i = 0; i < count; i++)
            {
                output.Add(keys[i].Index);
            }
        }
        finally
        {
            ArrayPool<TabKey>.Shared.Return(keys);
        }
    }

    /// <summary>Numbers the object kids of an element and its descendants in document order.</summary>
    /// <param name = "element">The element.</param>
    /// <param name = "ordinals">The places, added to.</param>
    /// <param name = "depth">The depth, which bounds the walk.</param>
    /// <param name="cancellationToken">Cancels this operation.</param>
    internal static void Number(PdfStructureElement element, Dictionary<int, int> ordinals, int depth, CancellationToken cancellationToken)
    {
        if (depth > PdfLimits.MaxNesting)
        {
            return;
        }

        foreach (var kid in element.Kids)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (kid.Kind == PdfStructureKidKind.Object && kid.Object.IsValid)
            {
                _ = ordinals.TryAdd(kid.Object.Number, ordinals.Count);
            }
            else if (kid.Kind == PdfStructureKidKind.Element && kid.Element is { } child)
            {
                PdfFormOrder.Number(child, ordinals, depth + 1, cancellationToken);
            }
        }
    }

    /// <summary>Numbers the annotation objects the structure tree refers to, in tree order.</summary>
    /// <param name = "form">The shared form state.</param>
    /// <param name="cancellationToken">Cancels this operation.</param>
    /// <returns>The places by object number; <see langword="null"/> when the document has no structure tree.</returns>
    internal static Dictionary<int, int>? ReadStructureOrdinals(PdfForm form, CancellationToken cancellationToken)
    {
        if (PdfDocumentTagged.GetStructureTree(form.Document)is not { } tree)
        {
            return null;
        }

        var ordinals = new Dictionary<int, int>();
        foreach (var root in tree.Roots)
        {
            PdfFormOrder.Number(root, ordinals, 0, cancellationToken);
        }

        return ordinals;
    }

    /// <summary>Gets the slots of the repeat table for a number of names: a power of two with room to spare, so probes stay short.</summary>
    /// <param name="count">The names that may be added.</param>
    /// <returns>The slots.</returns>
    private static int TableSize(int count) => (int)BitOperations.RoundUpToPowerOf2((uint)count * TableSpread);

    /// <summary>Appends the calculated names of a short order, skipping repeats by scanning the names already appended.</summary>
    /// <param name="order">The <c>/CO</c> array.</param>
    /// <param name="output">Receives the names.</param>
    /// <param name="cancellationToken">Cancels the walk.</param>
    private static void AppendScanned(PdfArray order, List<string> output, CancellationToken cancellationToken)
    {
        var start = output.Count;
        for (var i = 0; i < order.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (order.GetDictionary(i)is { } field && FieldAttributes.GetFullName(field)is { Length: > 0 } name
                && !CollectionsMarshal.AsSpan(output)[start..].Contains(name))
            {
                output.Add(name);
            }
        }
    }

    /// <summary>Appends the calculated names of a long order, skipping repeats with a table of positions in the output.</summary>
    /// <param name="order">The <c>/CO</c> array.</param>
    /// <param name="output">Receives the names.</param>
    /// <param name="table">The cleared slots; each holds one more than the position in the output of the name that took it.</param>
    /// <param name="mask">The slots in use, less one.</param>
    /// <param name="cancellationToken">Cancels the walk.</param>
    private static void AppendHashed(PdfArray order, List<string> output, int[] table, int mask, CancellationToken cancellationToken)
    {
        for (var i = 0; i < order.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (order.GetDictionary(i)is not { } field || FieldAttributes.GetFullName(field)is not { Length: > 0 } name)
            {
                continue;
            }

            var slot = StringComparer.Ordinal.GetHashCode(name) & mask;
            while (table[slot] != 0 && !string.Equals(output[table[slot] - 1], name, StringComparison.Ordinal))
            {
                slot = (slot + 1) & mask;
            }

            if (table[slot] != 0)
            {
                continue;
            }

            table[slot] = output.Count + 1;
            output.Add(name);
        }
    }

    /// <summary>Appends widgets in annotation order without allocating sort keys.</summary>
    /// <param name="form">The form.</param>
    /// <param name="pageIndex">The page.</param>
    /// <param name="annotations">The annotations.</param>
    /// <param name="output">Receives widget indexes.</param>
    /// <param name="cancellationToken">Cancels the walk.</param>
    private static void AppendAnnotationOrder(PdfForm form, int pageIndex, PdfArray annotations, List<int> output, CancellationToken cancellationToken)
    {
        for (var i = 0; i < annotations.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (PdfFormReading.Resolve(form, pageIndex, annotations, i) is { Type: not PdfFieldType.Unknown })
            {
                output.Add(i);
            }
        }
    }

    /// <summary>Reads the sort keys of a page's widgets.</summary>
    /// <param name="form">The form.</param>
    /// <param name="page">The page.</param>
    /// <param name="pageIndex">The page index.</param>
    /// <param name="annotations">The annotations.</param>
    /// <param name="ordinals">The structure order, when present.</param>
    /// <param name="keys">Receives keys.</param>
    /// <param name="cancellationToken">Cancels the walk.</param>
    /// <returns>The key count.</returns>
    private static int ReadKeys(PdfForm form, PdfPage page, int pageIndex, PdfArray annotations, Dictionary<int, int>? ordinals, Span<TabKey> keys, CancellationToken cancellationToken)
    {
        var count = 0;
        for (var i = 0; i < annotations.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (PdfFormReading.Resolve(form, pageIndex, annotations, i) is not { Type: not PdfFieldType.Unknown } widget)
            {
                continue;
            }

            keys[count] = CreateKey(page, widget, ordinals);
            count++;
        }

        return count;
    }

    /// <summary>Sorts tab keys using the requested order.</summary>
    /// <param name="keys">The keys.</param>
    /// <param name="order">The requested order.</param>
    private static void SortKeys(Span<TabKey> keys, PdfTabOrder order)
    {
        switch (order)
        {
            case PdfTabOrder.Row:
            {
                keys.Sort(CompareRows);
                break;
            }

            case PdfTabOrder.Column:
            {
                keys.Sort(CompareColumns);
                break;
            }

            default:
            {
                keys.Sort(CompareStructure);
                break;
            }
        }
    }

    /// <summary>Orders keys by row, then by column, then by <c>/Annots</c> position.</summary>
    /// <param name = "a">The first key.</param>
    /// <param name = "b">The second key.</param>
    /// <returns>The comparison.</returns>
    private static int CompareRows(TabKey a, TabKey b)
    {
        var byRow = a.Y.CompareTo(b.Y);
        if (byRow != 0)
        {
            return byRow;
        }

        var byColumn = a.X.CompareTo(b.X);
        return byColumn != 0 ? byColumn : a.Index.CompareTo(b.Index);
    }

    /// <summary>Orders keys by column, then by row, then by <c>/Annots</c> position.</summary>
    /// <param name = "a">The first key.</param>
    /// <param name = "b">The second key.</param>
    /// <returns>The comparison.</returns>
    private static int CompareColumns(TabKey a, TabKey b)
    {
        var byColumn = a.X.CompareTo(b.X);
        if (byColumn != 0)
        {
            return byColumn;
        }

        var byRow = a.Y.CompareTo(b.Y);
        return byRow != 0 ? byRow : a.Index.CompareTo(b.Index);
    }

    /// <summary>Orders keys by their place in the structure tree, then by <c>/Annots</c> position.</summary>
    /// <param name = "a">The first key.</param>
    /// <param name = "b">The second key.</param>
    /// <returns>The comparison.</returns>
    private static int CompareStructure(TabKey a, TabKey b)
    {
        var byOrdinal = a.Ordinal.CompareTo(b.Ordinal);
        return byOrdinal != 0 ? byOrdinal : a.Index.CompareTo(b.Index);
    }

    /// <summary>Makes the sort key of a widget.</summary>
    /// <param name = "page">The widget's page.</param>
    /// <param name = "widget">The widget.</param>
    /// <param name = "ordinals">The structure tree places of annotation objects by object number, or <see langword="null"/>.</param>
    /// <returns>The key.</returns>
    private static TabKey CreateKey(PdfPage page, in ResolvedWidget widget, Dictionary<int, int>? ordinals)
    {
        // Rows and columns follow what the reader sees, so the position is in viewer space, where y grows downwards.
        var rect = widget.Widget.TryGetRectangle(KnownName.Rect, out var found) ? page.ToViewerRectangle(found) : default;
        var ordinal = widget.WidgetId.IsValid && ordinals is not null && ordinals.TryGetValue(widget.WidgetId.Number, out var place) ? place : UnlistedOrdinal;
        return new(widget.Index, rect.Left, rect.Bottom, ordinal);
    }

    /// <summary>The position of a widget for tab ordering.</summary>
    /// <param name = "Index">The widget's index in the page's annotations.</param>
    /// <param name = "X">The left edge in viewer space.</param>
    /// <param name = "Y">The top edge in viewer space.</param>
    /// <param name = "Ordinal">The place of the widget in the structure tree.</param>
    private readonly record struct TabKey(int Index, float X, float Y, int Ordinal);
}
