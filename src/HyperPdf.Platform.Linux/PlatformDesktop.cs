// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Platform;
using HyperPdf.Core.Spelling;

namespace HyperPdf.Platform;

/// <summary>
/// What a Linux desktop gives the viewer. Each platform project declares this class with the same members, so an app head
/// calls the one of the project it references.
/// </summary>
public static class PlatformDesktop
{
    /// <summary>Creates the desktop integration.</summary>
    /// <returns>The KDE Plasma and freedesktop integration.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static IDesktopPlatform Create() => new Linux.KdePlatform();

    /// <summary>Gets what lets a running window come to the front when this launch hands it its files.</summary>
    /// <returns>The token the launcher gave this launch, or empty.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static string TakeForegroundRight() => Environment.GetEnvironmentVariable("XDG_ACTIVATION_TOKEN") ?? string.Empty;

    /// <summary>Creates the spell checker for a language from the system's word lists and the reader's own.</summary>
    /// <param name="culture">The reader's language.</param>
    /// <param name="ownWordLists">The folder of the reader's own word lists.</param>
    /// <returns>The spell checker; it reports whether a dictionary was found.</returns>
    public static ISpellChecker CreateSpellChecker(CultureInfo culture, string ownWordLists)
    {
        string[] folders = [ownWordLists, .. WordListSpellChecker.SystemFolders];
        return new WordListSpellChecker(WordListSpellChecker.FindWordList(culture, folders));
    }
}
