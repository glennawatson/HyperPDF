// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Annotations;
using ReactiveUI;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Markup;

/// <summary>Filters, sorts and refreshes the list of comments.</summary>
internal static class CommentListMixins
{
    /// <summary>The sort order by page, the order <see cref="AnnotationsViewModel.Items"/> is kept in.</summary>
    private const int SortByPage = 0;

    /// <summary>The sort order by date, newest first.</summary>
    private const int SortByDate = 1;

    /// <summary>The sort order by author.</summary>
    private const int SortByAuthor = 2;

    /// <summary>The sort order by type.</summary>
    private const int SortByType = 3;

    /// <summary>The sort order by the colour name shown in the list.</summary>
    private const int SortByColor = 4;

    /// <summary>Builds the filter values from the review states after the all-states option.</summary>
    private const int FirstReviewChoice = 1;

    /// <summary>How long the filter text must stay unchanged before the list is filtered.</summary>
    private static readonly TimeSpan TypingDelay = TimeSpan.FromMilliseconds(250);

    /// <summary>The type filter each kind belongs to, by the kind's value.</summary>
    private static readonly int[] KindTypes =
    [

        AnnotationsViewModel.AllTypes,
        AnnotationsViewModel.TextMarksType,
        AnnotationsViewModel.TextMarksType,
        AnnotationsViewModel.TextMarksType,
        AnnotationsViewModel.TextMarksType,
        AnnotationsViewModel.DrawingsType,
        AnnotationsViewModel.NotesType,
        AnnotationsViewModel.TextType,
        AnnotationsViewModel.StampsType,
        AnnotationsViewModel.DrawingsType,
        AnnotationsViewModel.DrawingsType,
        AnnotationsViewModel.DrawingsType,
        AnnotationsViewModel.DrawingsType,
        AnnotationsViewModel.StampsType,
        AnnotationsViewModel.TextType,
        AnnotationsViewModel.DrawingsType,
        AnnotationsViewModel.DrawingsType,
        AnnotationsViewModel.DrawingsType
    ];

    /// <summary>Determines whether an annotation kind belongs to a type filter.</summary>
    /// <param name="kind">The kind.</param>
    /// <param name="type">The filter, an index into <see cref="AnnotationsViewModel.TypeFilterOptions"/>.</param>
    /// <returns><see langword="true"/> when it belongs.</returns>
    internal static bool IsOfType(AnnotationKind kind, int type) => type == AnnotationsViewModel.AllTypes || ((uint)kind < (uint)KindTypes.Length && KindTypes[(int)kind] == type);

    /// <summary>Lists the colour filter choices: all colours, then each named colour.</summary>
    /// <returns>The choices.</returns>
    internal static string[] CreateColorFilterOptions()
    {
        var options = new string[AnnotationColors.All.Length + 1];
        options[0] = "All colours";
        for (var i = 0; i < AnnotationColors.All.Length; i++)
        {
            options[i + 1] = AnnotationColors.All[i].Name;
        }

        return options;
    }

    /// <summary>Compares two items in a sort order, falling back to page order so equal items keep their places.</summary>
    /// <param name="order">The sort order.</param>
    /// <param name="left">The first item.</param>
    /// <param name="right">The second item.</param>
    /// <returns>The comparison.</returns>
    private static int Compare(int order, AnnotationItemViewModel left, AnnotationItemViewModel right)
    {
        var first = order switch
        {
            SortByDate => Nullable.Compare(right.Annotation.Modified, left.Annotation.Modified),
            SortByAuthor => string.Compare(left.AuthorName, right.AuthorName, StringComparison.CurrentCultureIgnoreCase),
            SortByType => string.Compare(left.KindName, right.KindName, StringComparison.CurrentCulture),
            SortByColor => string.Compare(left.ColorName, right.ColorName, StringComparison.CurrentCultureIgnoreCase),
            _ => 0,
        };
        if (first != 0)
        {
            return first;
        }

        var page = left.Annotation.PageIndex.CompareTo(right.Annotation.PageIndex);
        return page != 0 ? page : left.Annotation.Index.CompareTo(right.Annotation.Index);
    }

    /// <summary>Filters, sorts and refreshes the list of comments.</summary>
    /// <param name="comments">The comments of the open document.</param>
    extension(AnnotationsViewModel comments)
    {
        /// <summary>Marks the list as out of date, so the next <see cref="ShowItems"/> rebuilds it from every page.</summary>
        internal void InvalidateItems() => comments.ListStale = true;

        /// <summary>Rebuilds the sidebar list when it is out of date or the document changed; called when the annotations panel is shown.</summary>
        /// <returns><see langword="true"/> when the list was rebuilt.</returns>
        internal bool ShowItems()
        {
            if (!comments.ListStale && ReferenceEquals(comments.ListedEditor, comments.Editor))
            {
                return false;
            }

            comments.RefreshItems();
            return true;
        }

        /// <summary>Rebuilds the sidebar list from every page.</summary>
        internal void RefreshItems()
        {
            var current = comments.Editor;
            comments.ListedEditor = current;
            comments.ListStale = false;
            comments.Items.Clear();
            if (current is not { } editor)
            {
                comments.ApplyFilter();
                return;
            }

            for (var page = 0; page < comments.Owner.PageCount; page++)
            {
                comments.Scratch.Clear();
                editor.GetAnnotations(page, comments.Scratch);
                if (comments.Scratch.Count == 0)
                {
                    continue;
                }

                var label = comments.Owner.GetPageDisplay(page);
                foreach (var annotation in comments.Scratch)
                {
                    comments.Items.Add(comments.CreateItem(editor, annotation, label));
                }
            }

            comments.ApplyFilter();
        }

        /// <summary>Makes a sidebar item for an annotation, with its replies.</summary>
        /// <param name="editor">The editor.</param>
        /// <param name="annotation">The annotation.</param>
        /// <param name="label">The page label.</param>
        /// <returns>The item.</returns>
        internal AnnotationItemViewModel CreateItem(IAnnotationEditor editor, PageAnnotation annotation, string label)
        {
            comments.ReplyScratch.Clear();
            editor.GetReplies(annotation.PageIndex, annotation.Index, comments.ReplyScratch);
            return new(annotation, label, comments.ReplyScratch.Count == 0 ? [] : comments.ReplyScratch.ToArray());
        }

        /// <summary>Filters and sorts the list again as the choices change.</summary>
        /// <returns>The subscriptions.</returns>
        internal IDisposable[] WatchFilters() =>
        [
            comments.WhenChanged(static x => x.FilterText)
                .Skip(1)
                .Throttle(TypingDelay, RxSchedulers.MainThreadScheduler)
                .SubscribeSafe(_ => comments.ApplyTextFilter(), ErrorTrace.Write),
            comments.WhenChanged(static x => x.FilterType, static x => x.FilterColor, static x => x.FilterReview)
                .Skip(1)
                .SubscribeSafe(_ => comments.ApplyFilter(), ErrorTrace.Write),
            comments.WhenChanged(static x => x.FilterAuthor, static x => x.SortOrder)
                .Skip(1)
                .SubscribeSafe(_ => comments.ApplyFilter(), ErrorTrace.Write),
        ];

        /// <summary>Shows the items that pass the filters after the filter text changed, leaving the author choices as they were.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void ApplyTextFilter() => comments.ApplyFilter(false);

        /// <summary>Shows the items that pass the filters, in the chosen order, and offers each author found.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void ApplyFilter() => comments.ApplyFilter(true);

        /// <summary>Shows the items that pass the filters, and offers each author found when asked.</summary>
        /// <param name="refreshAuthors">Whether to read the authors again.</param>
        internal void ApplyFilter(bool refreshAuthors)
        {
            comments.HasNoItems = comments.Items.Count == 0;
            if (comments.HasNoItems)
            {
                // Nothing to filter: clear what is left without building anything.
                comments.VisibleItems.Clear();
                comments.UpdateAuthors([]);
                comments.NoMatches = false;
                return;
            }

            var authors = new SortedSet<string>(StringComparer.CurrentCultureIgnoreCase);
            var text = comments.FilterText.Trim();
            var everything = comments.ShowsEverything(text);
            var shown = new List<AnnotationItemViewModel>(comments.Items.Count);
            foreach (var item in comments.Items)
            {
                if (refreshAuthors)
                {
                    _ = authors.Add(item.AuthorName);
                }

                if (everything || comments.Matches(item, text))
                {
                    shown.Add(item);
                }
            }

            // Items are already in page order, so page order needs no sort.
            var order = comments.SortOrder;
            if (order != SortByPage)
            {
                shown.Sort((left, right) => Compare(order, left, right));
            }

            comments.PatchVisible(shown);
            if (refreshAuthors)
            {
                comments.UpdateAuthors(authors);
            }

            comments.NoMatches = comments.VisibleItems.Count == 0;
        }

        /// <summary>Renames the existing all-authors choice while retaining the selected author and visible annotations.</summary>
        internal void RefreshAuthorCaption()
        {
            var everyoneSelected = comments.IsEveryone(comments.FilterAuthor) || string.Equals(comments.FilterAuthor, AnnotationsViewModel.EveryoneName, StringComparison.Ordinal);
            comments.AuthorOptions[0] = AnnotationsViewModel.EveryoneName;
            if (everyoneSelected)
            {
                comments.FilterAuthor = comments.AuthorOptions[0];
            }
        }

        /// <summary>Replaces one page's entries in the list, keeping page order.</summary>
        /// <param name="page">The page.</param>
        internal void RefreshPage(int page)
        {
            // Items are in page order, so the scan stops at the first earlier page.
            var insertAt = 0;
            var removed = false;
            for (var i = comments.Items.Count - 1; i >= 0; i--)
            {
                var itemPage = comments.Items[i].Annotation.PageIndex;
                if (itemPage == page)
                {
                    comments.Items.RemoveAt(i);
                    insertAt = i;
                    removed = true;
                }
                else if (itemPage < page)
                {
                    insertAt = removed ? insertAt : i + 1;
                    break;
                }
            }

            if (comments.Editor is { } editor)
            {
                comments.Scratch.Clear();
                editor.GetAnnotations(page, comments.Scratch);
                var label = comments.Owner.GetPageDisplay(page);
                foreach (var annotation in comments.Scratch)
                {
                    comments.Items.Insert(Math.Min(insertAt, comments.Items.Count), comments.CreateItem(editor, annotation, label));
                    insertAt++;
                }
            }

            comments.ApplyFilter();
        }

        /// <summary>Determines whether an item passes the filters.</summary>
        /// <param name="item">The item.</param>
        /// <param name="text">The trimmed filter text, read once per pass.</param>
        /// <returns><see langword="true"/> when it is shown.</returns>
        private bool Matches(AnnotationItemViewModel item, string text)
        {
            if (comments.FilterReview > 0 && (int)item.Status != comments.FilterReview - FirstReviewChoice)
            {
                return false;
            }

            if (!IsOfType(item.Annotation.Kind, comments.FilterType))
            {
                return false;
            }

            if (comments.FilterColor > 0 && comments.FilterColor < AnnotationsViewModel.ColorFilterOptions.Count
                && !string.Equals(item.ColorName, AnnotationsViewModel.ColorFilterOptions[comments.FilterColor], StringComparison.Ordinal))
            {
                return false;
            }

            return comments.MatchesAuthor(item) && (text.Length == 0 || item.SearchText.Contains(text, StringComparison.CurrentCultureIgnoreCase));
        }

        /// <summary>Checks the active author choice against the annotation.</summary>
        /// <param name="item">The annotation to check.</param>
        /// <returns>Whether the chosen author admits the annotation.</returns>
        private bool MatchesAuthor(AnnotationItemViewModel item) =>
            comments.FilterAuthor is not { Length: > 0 } author || comments.IsEveryone(author) || string.Equals(item.AuthorName, author, StringComparison.Ordinal);

        /// <summary>Determines whether every filter is at its show-everything choice.</summary>
        /// <param name="text">The trimmed filter text.</param>
        /// <returns><see langword="true"/> when nothing is filtered out.</returns>
        private bool ShowsEverything(string text) =>
            text.Length == 0 && comments.FilterType == AnnotationsViewModel.AllTypes && comments.FilterColor == 0 && comments.FilterReview == 0
            && (comments.FilterAuthor is not { Length: > 0 } author || comments.IsEveryone(author));

        /// <summary>Brings the visible list to exactly these items, changing only the stretch that differs so unchanged rows keep their place, focus and pick.</summary>
        /// <param name="shown">The items to show.</param>
        private void PatchVisible(List<AnnotationItemViewModel> shown)
        {
            var limit = Math.Min(shown.Count, comments.VisibleItems.Count);
            var head = 0;
            while (head < limit && ReferenceEquals(shown[head], comments.VisibleItems[head]))
            {
                head++;
            }

            var tail = 0;
            while (tail < limit - head && ReferenceEquals(shown[shown.Count - 1 - tail], comments.VisibleItems[comments.VisibleItems.Count - 1 - tail]))
            {
                tail++;
            }

            for (var i = comments.VisibleItems.Count - tail - 1; i >= head; i--)
            {
                comments.VisibleItems.RemoveAt(i);
            }

            for (var i = head; i < shown.Count - tail; i++)
            {
                comments.VisibleItems.Insert(i, shown[i]);
            }
        }

        /// <summary>Updates the author choices in place, keeping the chosen author when it is still there.</summary>
        /// <param name="authors">The authors found, in order.</param>
        private void UpdateAuthors(SortedSet<string> authors)
        {
            var index = 1;
            foreach (var author in authors)
            {
                if (index < comments.AuthorOptions.Count && string.Equals(comments.AuthorOptions[index], author, StringComparison.Ordinal))
                {
                    index++;
                    continue;
                }

                comments.AuthorOptions.Insert(index, author);
                index++;
            }

            while (comments.AuthorOptions.Count > index)
            {
                var removed = comments.AuthorOptions[^1];
                comments.AuthorOptions.RemoveAt(comments.AuthorOptions.Count - 1);
                if (string.Equals(removed, comments.FilterAuthor, StringComparison.Ordinal))
                {
                    comments.FilterAuthor = comments.AuthorOptions[0];
                }
            }
        }

        /// <summary>Tests the stable first choice rather than comparing against a freshly translated label.</summary>
        /// <param name="author">The selected author label.</param>
        /// <returns>Whether all authors are selected.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool IsEveryone(string author) => string.Equals(author, comments.AuthorOptions[0], StringComparison.Ordinal);
    }
}
