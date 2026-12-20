// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core;

namespace HyperPdf.Ocr;

/// <summary>Finds the folder the language data is in.</summary>
internal static class OcrDataFolders
{
    /// <summary>The environment variable the language data folder can be named in.</summary>
    private const string DataVariable = "TESSDATA_PREFIX";

    /// <summary>The folder name the language data is kept in.</summary>
    private const string DataFolder = "tessdata";

    /// <summary>Where distributions and installers put the language data, on this kind of computer.</summary>
    private static readonly string[] DataDirectories = FullyQualifiedDirectories(
    [
        "/usr/share/tesseract-ocr/5/tessdata",
        "/usr/share/tesseract/tessdata",
        "/usr/share/tessdata",
        "/usr/share/tesseract-ocr/4.00/tessdata",
        "/usr/local/share/tessdata",
        "/opt/homebrew/share/tessdata",
        @"C:\Program Files\Tesseract-OCR\tessdata",
    ]);

    /// <summary>Finds the directory holding the language data for every language in a language string.</summary>
    /// <param name="language">The language, for example <c>eng+deu</c>.</param>
    /// <returns>The directory, or <see langword="null"/> when the data is not installed.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static string? FindDataDirectory(string language) => FindDataDirectory(language, null);

    /// <summary>
    /// Finds one directory holding the language data for every language in a language string. Downloaded packs come
    /// first, then the data shipped with the app, then any the person or their system installed.
    /// </summary>
    /// <param name="language">The language, for example <c>eng+deu</c>.</param>
    /// <param name="packDirectory">The folder of downloaded language packs, or <see langword="null"/>.</param>
    /// <returns>The directory, or <see langword="null"/> when the data is not installed.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static string? FindDataDirectory(string language, string? packDirectory) =>
        FindDataDirectory(language, packDirectory, new());

    /// <summary>Finds installed language data using paths held by the caller.</summary>
    /// <param name="language">The languages separated by a plus sign.</param>
    /// <param name="packDirectory">The downloaded pack folder, or null.</param>
    /// <param name="paths">The caller's path cache.</param>
    /// <returns>The folder, or null when none holds every language.</returns>
    internal static string? FindDataDirectory(string language, string? packDirectory, DataFilePaths paths)
    {
        ArgumentNullException.ThrowIfNull(language);
        if (!string.IsNullOrEmpty(packDirectory) && HasLanguages(packDirectory, language, paths))
        {
            return packDirectory;
        }

        if (ManagedOcrEngine.BundledDataDirectory is { } bundled && HasLanguages(bundled, language, paths))
        {
            return bundled;
        }

        var configured = Environment.GetEnvironmentVariable(DataVariable);
        if (!string.IsNullOrEmpty(configured) && HasLanguages(configured, language, paths))
        {
            return configured;
        }

        foreach (var directory in DataDirectories)
        {
            if (HasLanguages(directory, language, paths))
            {
                return directory;
            }
        }

        return null;
    }

    /// <summary>
    /// Keeps the folders that are complete paths on this kind of computer. A Windows path on Linux or macOS is a name
    /// relative to the current folder, so checking it would build a full path from the current folder on every check.
    /// </summary>
    /// <param name="candidates">The folders.</param>
    /// <returns>The ones that are complete paths here.</returns>
    internal static string[] FullyQualifiedDirectories(string[] candidates)
    {
        var kept = new List<string>(candidates.Length);
        foreach (var candidate in candidates)
        {
            if (Path.IsPathFullyQualified(candidate))
            {
                kept.Add(candidate);
            }
        }

        return [.. kept];
    }

    /// <summary>Finds the language data shipped beside the app.</summary>
    /// <returns>The folder, or <see langword="null"/> when the app ships none.</returns>
    internal static string? FindBundledDataDirectory()
    {
        var beside = Path.Combine(AppDataFolder.Folder, DataFolder);
        return Directory.Exists(beside) ? beside : null;
    }

    /// <summary>Determines whether a directory holds the data for every language in a language string.</summary>
    /// <param name="directory">The directory.</param>
    /// <param name="language">The languages separated by <c>+</c>.</param>
    /// <param name="paths">The caller's cached paths.</param>
    /// <returns><see langword="true"/> when all are present.</returns>
    private static bool HasLanguages(string directory, string language, DataFilePaths paths)
    {
        foreach (var range in language.AsSpan().Split('+'))
        {
            // File.Exists takes a string, so each path is built once and kept.
            if (!File.Exists(paths.Of(directory, language.AsSpan()[range])))
            {
                return false;
            }
        }

        return true;
    }
}
