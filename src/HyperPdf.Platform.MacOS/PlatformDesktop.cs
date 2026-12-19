// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Platform;
using HyperPdf.Core.Spelling;

namespace HyperPdf.Platform;

/// <summary>
/// What macOS gives the viewer. Each platform project declares this class with the same members, so an app head calls the one
/// of the project it references.
/// </summary>
public static class PlatformDesktop
{
    /// <summary>Creates the desktop integration.</summary>
    /// <returns>The macOS integration.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static IDesktopPlatform Create() => new MacOS.MacPlatform();

    /// <summary>Gets what lets a running window come to the front when this launch hands it its files. macOS needs nothing.</summary>
    /// <returns>Empty.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static string TakeForegroundRight() => string.Empty;

    /// <summary>Creates the Mac's own spell checker, or one from word lists when it has no dictionary.</summary>
    /// <param name="culture">The reader's language.</param>
    /// <param name="ownWordLists">The folder of the reader's own word lists.</param>
    /// <returns>The spell checker; it reports whether a dictionary was found.</returns>
    public static ISpellChecker CreateSpellChecker(CultureInfo culture, string ownWordLists)
    {
        if (new MacOS.Spelling.MacSpellChecker() is { IsAvailable: true } mac)
        {
            return mac;
        }

        string[] folders = [ownWordLists, .. WordListSpellChecker.SystemFolders];
        return new WordListSpellChecker(WordListSpellChecker.FindWordList(culture, folders));
    }
}
