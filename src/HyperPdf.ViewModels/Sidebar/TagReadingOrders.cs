// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Concurrency;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.ViewModels.Sidebar;

/// <summary>Reads the order a screen reader takes a page's tagged regions in.</summary>
internal static class TagReadingOrders
{
    /// <summary>Gets the answer while the order is hidden, which every page turn gives then.</summary>
    internal static IObservable<TagReadingOrderPage?> None { get; } = Signal.Return<TagReadingOrderPage?>(null);

    /// <summary>Reads a page's ordered regions on the pool.</summary>
    /// <param name="editor">Reads the tags.</param>
    /// <param name="page">The page.</param>
    /// <returns>A signal giving the reading order once, or null when the page has no tagged region.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IObservable<TagReadingOrderPage?> Read(ITagEditor editor, int page) =>
        editor.ReadRegions(page)
            .SubscribeOn(TaskPoolSequencer.Default)
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Select(regions => regions.Length == 0 ? null : new TagReadingOrderPage(page, regions))
            .Catch<TagReadingOrderPage?, ObjectDisposedException>(static _ => None);
}
