// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using HyperPdf.Core.Annotations;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using HyperPdf.Core.Search;
using HyperPresentation.Core.Reactive;

namespace HyperPdf.ViewModels.Finding;

/// <summary>Finds search terms in page text and optional local bookmarks and notes.</summary>
/// <param name="document">The locally opened PDF.</param>
/// <param name="query">The terms and matching options.</param>
/// <param name="bookmarks">Whether bookmark titles are searched.</param>
/// <param name="comments">Whether comment text and replies are searched.</param>
/// <param name="cancellationToken">Stops reading additional pages and matches.</param>
internal sealed class AdvancedFind(IDocument document, FindQuery query, bool bookmarks, bool comments, CancellationToken cancellationToken)
{
    /// <summary>Progressively reads pages starting where the search was opened.</summary>
    /// <param name="start">The index of the first page.</param>
    /// <returns>A cold signal of completed pages containing matches.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal IObservable<FindPage> Search(int start) =>
        Signal.Start(ReadBookmarks, TaskPoolSequencer.Default)
            .SwitchMap(index => LazySequence.Concat(ReadPages(start, index)));

    /// <summary>Queues outline entries in document order.</summary>
    /// <param name="pending">The entries left to visit.</param>
    /// <param name="nodes">The sibling entries.</param>
    private static void PushBookmarks(Stack<OutlineNode> pending, OutlineNode[] nodes)
    {
        for (var i = nodes.Length - 1; i >= 0; i--)
        {
            pending.Push(nodes[i]);
        }
    }

    /// <summary>Matches page text and notes, reusing the bookmark index built for the search.</summary>
    /// <param name="start">Where to begin.</param>
    /// <param name="index">Matching bookmarks grouped by destination.</param>
    /// <returns>One lazy signal per page.</returns>
    private IEnumerable<IObservable<FindPage>> ReadPages(int start, Dictionary<int, List<FindLandmark>> index)
    {
        var editor = comments ? DocumentFeature<IAnnotationEditor>.Get(document) : null;
        var scratch = new PageScratch();
        var count = document.PageCount;
        var next = Math.Clamp(start, 0, Math.Max(0, count - 1));
        for (var offset = 0; offset < count && !cancellationToken.IsCancellationRequested; offset++)
        {
            var page = next;
            next = next == count - 1 ? 0 : next + 1;
            var found = index.GetValueOrDefault(page);
            yield return document.PreparePage(page)
                .SwitchMap(_ => Signal.Start(() => ReadPage(page, found, editor, scratch), TaskPoolSequencer.Default))
                .Where(static result => result.Text.Length != 0 || result.Landmarks is { Count: > 0 });
        }
    }

    /// <summary>Checks the prepared page, returning copies of its matching locations.</summary>
    /// <param name="page">The page index.</param>
    /// <param name="found">Matching bookmarks at this page.</param>
    /// <param name="editor">The optional source of comments.</param>
    /// <param name="scratch">The buffers for one sequential search.</param>
    /// <returns>The page's matches.</returns>
    private FindPage ReadPage(int page, List<FindLandmark>? found, IAnnotationEditor? editor, PageScratch scratch)
    {
        if (document.IsDisposed || cancellationToken.IsCancellationRequested)
        {
            return new(page, [], null);
        }

        var text = ReadText(page, scratch);
        if (editor is not null)
        {
            found = AddComments(editor, page, found, scratch);
        }

        return new(page, text, found);
    }

    /// <summary>Collects each matching text location once and keeps it in reading order.</summary>
    /// <param name="page">The page index.</param>
    /// <param name="scratch">The buffers for one sequential search.</param>
    /// <returns>The matched positions and their highlights.</returns>
    private SearchHit[] ReadText(int page, PageScratch scratch)
    {
        var matches = scratch.Matches;
        matches.Clear();
        foreach (var term in query.Terms)
        {
            var before = matches.Count;
            document.Find(page, term, query.Options, matches);
            if (cancellationToken.IsCancellationRequested || (query.RequireAll && before == matches.Count))
            {
                return [];
            }
        }

        matches.Sort(static (left, right) => left.Start == right.Start ? left.Length.CompareTo(right.Length) : left.Start.CompareTo(right.Start));
        return ReadBounds(page, scratch);
    }

    /// <summary>Gets the highlight rectangles, skipping repeated locations.</summary>
    /// <param name="page">The page index.</param>
    /// <param name="scratch">The positions in reading order and buffers for their bounds.</param>
    /// <returns>The distinct hits.</returns>
    private SearchHit[] ReadBounds(int page, PageScratch scratch)
    {
        var bounds = scratch.Bounds;
        var hits = scratch.Hits;
        hits.Clear();
        TextMatch? previous = null;
        foreach (var match in scratch.Matches)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return [];
            }

            if (match == previous)
            {
                continue;
            }

            previous = match;
            bounds.Clear();
            document.GetTextBounds(page, match.Start, match.Length, bounds);
            hits.Add(new(match, [.. bounds]));
        }

        return [.. hits];
    }

    /// <summary>Finds matching bookmark titles with destinations inside the current PDF.</summary>
    /// <returns>The matches by page.</returns>
    private Dictionary<int, List<FindLandmark>> ReadBookmarks()
    {
        var index = new Dictionary<int, List<FindLandmark>>();
        if (!bookmarks || cancellationToken.IsCancellationRequested || document.IsDisposed)
        {
            return index;
        }

        var pending = new Stack<OutlineNode>();
        PushBookmarks(pending, document.GetOutline());
        while (!cancellationToken.IsCancellationRequested && pending.TryPop(out var node))
        {
            PushBookmarks(pending, node.Children);
            AddBookmark(index, node);
        }

        return index;
    }

    /// <summary>Keeps the title of a matching bookmark and its local destination.</summary>
    /// <param name="index">Matches by page.</param>
    /// <param name="node">The bookmark.</param>
    private void AddBookmark(Dictionary<int, List<FindLandmark>> index, OutlineNode node)
    {
        var target = node.Target;
        if (target.Kind != LinkTargetKind.Page || (uint)target.PageIndex >= (uint)document.PageCount || !query.Matches(node.Title))
        {
            return;
        }

        ref var page = ref CollectionsMarshal.GetValueRefOrAddDefault(index, target.PageIndex, out _);
        page ??= [];
        page.Add(new(node.Title, target.Location is { } point ? new PageRect(point.X, point.Y, 0, 0) : null, true));
    }

    /// <summary>Finds notes and replies and navigates each match to its parent mark.</summary>
    /// <param name="editor">The document's annotation reader.</param>
    /// <param name="page">The page to search.</param>
    /// <param name="found">The matches already found here.</param>
    /// <param name="scratch">The buffers for one sequential search.</param>
    /// <returns>The matches, including any notes just found.</returns>
    private List<FindLandmark>? AddComments(IAnnotationEditor editor, int page, List<FindLandmark>? found, PageScratch scratch)
    {
        var notes = scratch.Notes;
        var replies = scratch.Replies;
        notes.Clear();
        editor.GetAnnotations(page, notes);
        foreach (var note in notes)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                break;
            }

            found = AddComment(found, note.Contents, note.Bounds);
            replies.Clear();
            editor.GetReplies(page, note.Index, replies);
            foreach (var reply in replies)
            {
                found = AddComment(found, reply.Contents, note.Bounds);
            }
        }

        return found;
    }

    /// <summary>Appends a matching note or reply.</summary>
    /// <param name="found">The results so far.</param>
    /// <param name="text">The comment text.</param>
    /// <param name="bounds">Where it is on the page.</param>
    /// <returns>The updated results.</returns>
    private List<FindLandmark>? AddComment(List<FindLandmark>? found, string text, PageRect bounds)
    {
        if (text.Length != 0 && query.Matches(text))
        {
            found ??= [];
            found.Add(new(text.ReplaceLineEndings(" "), bounds, false));
        }

        return found;
    }

    /// <summary>Buffers reused by the sequential page reader. Published matches own their arrays.</summary>
    private sealed class PageScratch
    {
        /// <summary>Gets the positions of matches on the current page.</summary>
        internal List<TextMatch> Matches { get; } = [];

        /// <summary>Gets the rectangles of the current match.</summary>
        internal List<PageRect> Bounds { get; } = [];

        /// <summary>Gets the highlights to copy for the current page.</summary>
        internal List<SearchHit> Hits { get; } = [];

        /// <summary>Gets the annotations on the current page.</summary>
        internal List<PageAnnotation> Notes { get; } = [];

        /// <summary>Gets the replies to the current annotation.</summary>
        internal List<AnnotationReply> Replies { get; } = [];
    }
}
