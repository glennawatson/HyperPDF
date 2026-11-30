// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Splits the document into parts of a given page count or maximum file size.</summary>
public sealed partial class PageManagementViewModel
{
    /// <summary>The number of bytes in a mebibyte.</summary>
    private const long BytesPerMebibyte = 1_048_576;

    /// <summary>The growth factor used when finding a range that fits the size limit.</summary>
    private const int SearchGrowth = 2;

    /// <summary>Gets the question that asks for a page count or file size.</summary>
    public Interaction<TextPrompt, string?> SplitRuleInteraction { get; } = new();

    /// <summary>Writes the PDF parts in order without overwriting files already in the output folder.</summary>
    /// <param name="manager">The page exporter.</param>
    /// <param name="folder">The output folder.</param>
    /// <param name="name">The base file name.</param>
    /// <param name="pageCount">The number of pages to split.</param>
    /// <param name="limit">The page count or file size limit.</param>
    /// <param name="bySize">Whether the limit is a size in mebibytes.</param>
    /// <param name="cancellationToken">Stops the export.</param>
    /// <returns>The completed file count and the first oversized page, if any.</returns>
    internal static async Task<PageSplitResult> WriteSplitAsync(IPageManager manager, string folder, string name, int pageCount, int limit, bool bySize, CancellationToken cancellationToken)
    {
        var written = 0;
        var start = 0;
        while (start < pageCount)
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var copy = new TemporaryCopy(Path.Combine(folder, $".{Guid.NewGuid():N}.tmp"));
            var count = bySize
                ? await FitPartAsync(manager, copy.Stream, start, pageCount - start, limit * BytesPerMebibyte, cancellationToken).ConfigureAwait(false)
                : await WritePartAsync(manager, copy.Stream, start, Math.Min(limit, pageCount - start), cancellationToken).ConfigureAwait(false);
            if (count == 0)
            {
                return new(written, start + 1);
            }

            cancellationToken.ThrowIfCancellationRequested();
            copy.MoveToNew(Path.Combine(folder, string.Create(CultureInfo.InvariantCulture, $"{name}-part-{written + 1}.pdf")));
            start += count;
            written++;
        }

        return new(written, 0);
    }

    /// <summary>Finds and writes a contiguous set of pages whose finished PDF meets the size limit.</summary>
    /// <param name="manager">The page exporter.</param>
    /// <param name="stream">The reusable temporary file.</param>
    /// <param name="start">The first page index.</param>
    /// <param name="remaining">The remaining number of pages.</param>
    /// <param name="maximumBytes">The largest allowed file.</param>
    /// <param name="cancellationToken">Stops the export.</param>
    /// <returns>The number of pages, or zero if the first page alone exceeds the limit.</returns>
    private static async Task<int> FitPartAsync(IPageManager manager, Stream stream, int start, int remaining, long maximumBytes, CancellationToken cancellationToken)
    {
        var fitting = 0;
        var ceiling = remaining;
        var count = 1;
        while (true)
        {
            _ = await WritePartAsync(manager, stream, start, count, cancellationToken).ConfigureAwait(false);
            if (stream.Length <= maximumBytes)
            {
                fitting = count;
                if (count == ceiling)
                {
                    return count;
                }
            }
            else
            {
                ceiling = count - 1;
            }

            if (fitting == ceiling)
            {
                break;
            }

            // Grow quickly until a part is too large, then narrow the known range.
            count = ceiling == remaining
                ? (int)Math.Min((long)count * SearchGrowth, ceiling)
                : ceiling - ((ceiling - fitting - 1) / SearchGrowth);
        }

        if (fitting > 0)
        {
            _ = await WritePartAsync(manager, stream, start, fitting, cancellationToken).ConfigureAwait(false);
            return stream.Length <= maximumBytes ? fitting : 0;
        }

        return 0;
    }

    /// <summary>Replaces the temporary PDF with copies of the specified pages.</summary>
    /// <param name="manager">The page exporter.</param>
    /// <param name="stream">The temporary PDF.</param>
    /// <param name="start">The first page index.</param>
    /// <param name="count">The number of pages.</param>
    /// <param name="cancellationToken">Stops the export.</param>
    /// <returns>The number of pages written.</returns>
    private static async Task<int> WritePartAsync(IPageManager manager, Stream stream, int start, int count, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        stream.SetLength(0);
        stream.Position = 0;
        _ = await manager.Extract(CopyRange(start, count), stream).ToTask(cancellationToken).ConfigureAwait(false);
        return count;
    }

    /// <summary>Asks how many pages should go into each part.</summary>
    /// <returns>A signal that completes when the choice or export ends.</returns>
    [ReactiveCommand(CanExecute = nameof(_canEdit))]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> SplitByPageCount() => SplitByRule(
        new(UiText.Get("Split by Page Count"), UiText.Get("Pages per file"), "10", UiText.Get("Choose Folder"), false),
        false);

    /// <summary>Asks for the maximum actual size of each PDF part.</summary>
    /// <returns>A signal that completes when the choice or export ends.</returns>
    [ReactiveCommand(CanExecute = nameof(_canEdit))]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> SplitByFileSize() => SplitByRule(
        new(UiText.Get("Split by File Size"), UiText.Get("Maximum size per file in MiB"), "10", UiText.Get("Choose Folder"), false),
        true);

    /// <summary>Asks for the rule and destination, then saves the parts.</summary>
    /// <param name="prompt">The question shown before choosing a folder.</param>
    /// <param name="bySize">Whether the value is a size in mebibytes.</param>
    /// <returns>A signal that completes when the choice or export ends.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> SplitByRule(TextPrompt prompt, bool bySize) => Run(
        manager => SplitRuleInteraction.Handle(prompt).ToSignal().SwitchMap(text => ChooseSplitFolder(manager, text, bySize)),
        UiText.Get("Could not save the PDF parts. Check the destination for parts already saved."),
        false);

    /// <summary>Validates the requested limit and asks for the output folder.</summary>
    /// <param name="manager">The page exporter.</param>
    /// <param name="text">The entered limit.</param>
    /// <param name="bySize">Whether the limit is a size in mebibytes.</param>
    /// <returns>The outcome of the export.</returns>
    private IObservable<PageManagementOperationResult> ChooseSplitFolder(IPageManager manager, string? text, bool bySize)
    {
        if (text is null)
        {
            return Signal.Return(default(PageManagementOperationResult));
        }

        if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.CurrentCulture, out var limit) || limit < 1)
        {
            _owner.SetNotice(LocalizedMessage.Get(UiText, "Enter a whole number greater than zero."));
            return Signal.Return(default(PageManagementOperationResult));
        }

        var name = Path.GetFileNameWithoutExtension(_owner.FileName);
        return SplitFolderInteraction.Handle(RxVoid.Default).ToSignal()
            .SwitchMap(folder => string.IsNullOrWhiteSpace(folder)
                ? Signal.Return(default(PageManagementOperationResult))
                : Signal.FromAsync(token => WriteSplitAsync(manager, folder, name, _owner.PageCount, limit, bySize, token))
                    .SubscribeOn(TaskPoolSequencer.Default)
                    .TakeUntil(_lifetime)
                    .ObserveOn(RxSchedulers.MainThreadScheduler)
                    .Select(result => DescribeSplit(result, folder)));
    }

    /// <summary>Reports what was saved and which page could not fit, if any.</summary>
    /// <param name="result">The completed split.</param>
    /// <param name="folder">The output folder.</param>
    /// <returns>An operation that leaves the open document as it was.</returns>
    private PageManagementOperationResult DescribeSplit(PageSplitResult result, string folder)
    {
        _owner.SetNotice(result.OversizedPage == 0
            ? LocalizedMessage.Format(UiText, "Saved {0} PDF parts in {1}.", result.Written, folder)
            : LocalizedMessage.Format(UiText, "Saved {0} PDF parts in {1}. Page {2} exceeds the limit on its own.", result.Written, folder, result.OversizedPage));
        return default;
    }

    /// <summary>The output of splitting a PDF.</summary>
    /// <param name="Written">The number of parts saved.</param>
    /// <param name="OversizedPage">The first oversized page number, or zero for none.</param>
    [System.Diagnostics.DebuggerDisplay("PageSplitResult: {Written} written, oversized page {OversizedPage}")]
    internal readonly record struct PageSplitResult(int Written, int OversizedPage);
}
