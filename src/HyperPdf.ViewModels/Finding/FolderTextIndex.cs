// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using HyperPdf.Core.Documents;

namespace HyperPdf.ViewModels.Finding;

/// <summary>Stores extracted text beside the app's other local data, one replaceable record per PDF.</summary>
internal static class FolderTextIndex
{
    /// <summary>The version of its file format.</summary>
    private const int Version = 1;

    /// <summary>The most source text kept in one record.</summary>
    private const int MaximumCharacters = 8_388_608;

    /// <summary>The largest index record a search will load.</summary>
    private const long MaximumBytes = 67_108_864;

    /// <summary>Finds the index directory used for a folder the reader selected.</summary>
    /// <param name="folder">The selected source folder.</param>
    /// <returns>The folder's own directory of indexed PDF text.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static string DirectoryFor(string folder) => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "hyperpdf",
        "search-index",
        Key(Path.TrimEndingDirectorySeparator(folder)));

    /// <summary>Reads the saved text if the PDF has the same length and timestamp.</summary>
    /// <param name="index">The source folder's index directory.</param>
    /// <param name="path">The PDF file.</param>
    /// <param name="token">Cancels reading.</param>
    /// <returns>The indexed pages, or null when the PDF needs to be searched directly.</returns>
    internal static async Task<string[]?> ReadAsync(string index, string path, CancellationToken token)
    {
        try
        {
            var source = new FileInfo(path);
            var entryPath = EntryPath(index, path);
            if (!source.Exists || !File.Exists(entryPath))
            {
                return null;
            }

            await using var input = new FileStream(entryPath, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 1, FileOptions.Asynchronous);
            if (input.Length > MaximumBytes)
            {
                return null;
            }

            var entry = await JsonSerializer.DeserializeAsync(input, FolderTextIndexJsonContext.Default.IndexedPdfText, token).ConfigureAwait(false);
            source.Refresh();
            return entry is { Version: Version, Pages: not null } && source.Exists
                   && entry.Length == source.Length && entry.ModifiedTicks == source.LastWriteTimeUtc.Ticks ? entry.Pages : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    /// <summary>Builds a current index record without keeping an open PDF.</summary>
    /// <param name="engine">The local document engine.</param>
    /// <param name="index">The source folder's index directory.</param>
    /// <param name="path">The PDF file to index.</param>
    /// <param name="token">Cancels reading and writing.</param>
    /// <returns>Whether a usable index entry exists.</returns>
    internal static async Task<bool> BuildAsync(IDocumentEngine engine, string index, string path, CancellationToken token)
    {
        try
        {
            if (await ReadAsync(index, path, token).ConfigureAwait(false) is not null)
            {
                return true;
            }

            var source = new FileInfo(path);
            var size = source.Length;
            var modified = source.LastWriteTimeUtc.Ticks;
            var pages = await ReadPagesAsync(engine, path, token).ConfigureAwait(false);
            source.Refresh();
            if (pages is null || !source.Exists || source.Length != size || source.LastWriteTimeUtc.Ticks != modified)
            {
                return false;
            }

            return await WriteAsync(index, path, new(Version, size, modified, pages), token).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or DocumentOpenException)
        {
            return false;
        }
    }

    /// <summary>Removes the saved text index for a chosen folder.</summary>
    /// <param name="folder">The source folder.</param>
    internal static void Clear(string folder)
    {
        var index = DirectoryFor(folder);
        if (Directory.Exists(index))
        {
            Directory.Delete(index, true);
        }
    }

    /// <summary>Extracts the page text without retaining open PDF data in the index.</summary>
    /// <param name="engine">The local document engine.</param>
    /// <param name="path">The PDF file.</param>
    /// <param name="token">Cancels reading.</param>
    /// <returns>Page text, or null if the PDF exceeds the index limit.</returns>
    private static async Task<string[]?> ReadPagesAsync(IDocumentEngine engine, string path, CancellationToken token)
    {
        using var document = await engine.Load(path, null).ToTask(token).ConfigureAwait(false);
        var pages = new string[document.PageCount];
        var remaining = MaximumCharacters;
        for (var page = 0; page < pages.Length; page++)
        {
            token.ThrowIfCancellationRequested();
            _ = await document.PreparePage(page).ToTask(token).ConfigureAwait(false);
            var length = document.GetCharacterCount(page);
            if (length > remaining)
            {
                return null;
            }

            pages[page] = document.GetText(page, 0, length);
            remaining -= pages[page].Length;
            if (remaining < 0)
            {
                return null;
            }
        }

        return pages;
    }

    /// <summary>Writes a complete index record before replacing its cache file.</summary>
    /// <param name="index">The source folder's index directory.</param>
    /// <param name="path">The original PDF.</param>
    /// <param name="entry">The extracted text and source file details.</param>
    /// <param name="token">Cancels writing.</param>
    /// <returns>Whether the record was saved.</returns>
    private static async Task<bool> WriteAsync(string index, string path, IndexedPdfText entry, CancellationToken token)
    {
        if (OperatingSystem.IsWindows())
        {
            _ = Directory.CreateDirectory(index);
        }
        else
        {
            _ = Directory.CreateDirectory(index, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        using var copy = new TemporaryCopy(Path.Combine(index, $".{Guid.NewGuid():N}.tmp"));
        await JsonSerializer.SerializeAsync(copy.Stream, entry, FolderTextIndexJsonContext.Default.IndexedPdfText, token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        if (copy.Stream.Length > MaximumBytes)
        {
            return false;
        }

        copy.MoveTo(EntryPath(index, path));
        return true;
    }

    /// <summary>Names a record without placing the original path in a file name.</summary>
    /// <param name="index">The folder's index.</param>
    /// <param name="path">The PDF.</param>
    /// <returns>The record path.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string EntryPath(string index, string path) => Path.Combine(index, $"{Key(path)}.json");

    /// <summary>Derives a stable key from a local path.</summary>
    /// <param name="path">The file or folder path.</param>
    /// <returns>The path's hash in hexadecimal.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string Key(string path) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(path))));
}
