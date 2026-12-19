// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Search;
using HyperPdf.Engine;

namespace HyperPdf.ViewModels.Finding;

/// <summary>Searches the saved text of a folder's documents and words the outcome.</summary>
internal static class FolderSearchRuns
{
    /// <summary>Counts matches in words: "1 match", "3 matches".</summary>
    /// <param name="count">The count.</param>
    /// <returns>The words.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    internal static LocalizedMessage Matches(int count) =>
        LocalizedMessage.Concat(
            LocalizedMessage.Literal($"{count.ToString(CultureInfo.CurrentCulture)} "),
            LocalizedMessage.Get(UiText, count == 1 ? "match" : "matches"));

    /// <summary>Summarises the matches and the files they are in: "12 matches in 3 files".</summary>
    /// <param name="matches">The matches.</param>
    /// <param name="files">The files with matches.</param>
    /// <returns>The words.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    internal static LocalizedMessage Summary(int matches, int files) =>
        LocalizedMessage.Format(UiText, "{0} in {1} {2}", Matches(matches), files, LocalizedMessage.Get(UiText, files == 1 ? "file" : "files"));

    /// <summary>Searches one PDF's saved page text when the record is still current.</summary>
    /// <param name="index">The index directory.</param>
    /// <param name="path">The original PDF.</param>
    /// <param name="query">The text to find.</param>
    /// <param name="options">The usual matching rules.</param>
    /// <param name="token">Cancels loading and searching.</param>
    /// <returns>The matches, or null when there is no valid record.</returns>
    internal static async Task<FolderSearchFile?> SearchIndexedAsync(string index, string path, string query, SearchOptions options, CancellationToken token)
    {
        var pages = await FolderTextIndex.ReadAsync(index, path, token).ConfigureAwait(false);
        return pages is null ? null : HyperPdfIndexedText.Search(path, pages, query, options, FolderSearchViewModel.MaxMatchesPerFile, token);
    }

    /// <summary>Deletes the derived index and returns an expected failure, if any.</summary>
    /// <param name="folder">The selected source folder.</param>
    /// <returns>Why the index could not be cleared, or null.</returns>
    internal static string? ClearIndex(string folder)
    {
        try
        {
            FolderTextIndex.Clear(folder);
            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return exception.Message;
        }
    }
}
