// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;
using HyperPdf.ViewModels.Services;
using HyperPdf.ViewModels.Viewing;
using ReactiveUI;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Concurrency;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.ViewModels.Sidebar;

/// <summary>Reads the tags' texts of the pages near the reader while the tags panel shows.</summary>
internal static class TagTextReading
{
    /// <summary>Gives nothing read, which every page turn with the panel closed gives.</summary>
    private static readonly IObservable<TagTextsFound> NothingRead = Signal.Return(TagTextsFound.None);

    /// <summary>Reads texts as the panel opens, the reader moves and the document changes.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="tags">Gives every tag's row; the tags have been listed by the time each change is followed.</param>
    /// <param name="cache">Receives the texts.</param>
    /// <param name="show">Shows the rows again once there are new texts.</param>
    /// <returns>The watch.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IDisposable Follow(DocumentTabViewModel tab, Func<TagItemViewModel[]> tags, TagTextCache cache, Action show) =>
        Signal.Merge(
                tab.WhenChanged(static t => t.SidebarMode, static t => t.SidebarVisible, static t => t.IsLoaded).Select(static _ => false),
                tab.WhenChanged(static t => t.CurrentPageIndex).Select(static _ => false),
                tab.Pages.WhenChanged(static pages => pages.StructureVersion).Skip(1).Select(static _ => true))
            .SwitchMap(changed => Read(tab, tags, cache, changed))
            .SubscribeSafe(
                found =>
                {
                    if (Keep(cache, found))
                    {
                        show();
                    }
                },
                ErrorTrace.Write);

    /// <summary>Keeps the texts of some pages, the first of each tag being where it starts.</summary>
    /// <param name="cache">Receives the texts.</param>
    /// <param name="found">The texts.</param>
    /// <returns><see langword="true"/> when a tag's text is new or different.</returns>
    internal static bool Keep(TagTextCache cache, TagTextsFound found)
    {
        if (found.Pages.Length == 0)
        {
            return false;
        }

        cache.PagesRead.UnionWith(found.Pages);
        var seen = new HashSet<int>();
        var changed = false;
        foreach (var (tag, text) in found.Texts)
        {
            if (!seen.Add(tag) || (cache.Texts.TryGetValue(tag, out var kept) && kept == text))
            {
                continue;
            }

            cache.Texts[tag] = text;
            changed = true;
        }

        return changed;
    }

    /// <summary>Reads the texts of the pages near the reader that have not been read.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="tags">Gives every tag's row.</param>
    /// <param name="cache">What has been read.</param>
    /// <param name="changed">Whether the document has changed, so each page must be read again.</param>
    /// <returns>A signal giving the texts once, or nothing when there is nothing to read.</returns>
    private static IObservable<TagTextsFound> Read(DocumentTabViewModel tab, Func<TagItemViewModel[]> tags, TagTextCache cache, bool changed)
    {
        if (changed)
        {
            cache.PagesRead.Clear();
        }

        if (!IsShown(tab) || DocumentFeature<ITagEditor>.Get(tab.TryGetDocument()) is not { } editor)
        {
            return NothingRead;
        }

        var pages = TagRows.PagesToRead(tags(), tab.CurrentPageIndex, cache.PagesRead);
        return pages.Length == 0 ? NothingRead : ReadPages(editor, pages);
    }

    /// <summary>Reads the texts of some pages on the pool.</summary>
    /// <param name="editor">Reads the tags.</param>
    /// <param name="pages">The pages.</param>
    /// <returns>A signal giving the texts once.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static IObservable<TagTextsFound> ReadPages(ITagEditor editor, int[] pages) =>
        editor.ReadTexts(pages)
            .SubscribeOn(TaskPoolSequencer.Default)
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Select(texts => new TagTextsFound(pages, texts))
            .Catch<TagTextsFound, ObjectDisposedException>(static _ => NothingRead);

    /// <summary>Gets whether the tags panel shows.</summary>
    /// <param name="tab">The tab.</param>
    /// <returns>Whether it does.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsShown(DocumentTabViewModel tab) => tab is { SidebarVisible: true, SidebarMode: SidebarMode.Tags };
}
