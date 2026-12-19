// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Platform;
using HyperPdf.Core.Spelling;
using HyperPdf.Engine;

namespace HyperPdf.Platform;

/// <summary>
/// What Windows gives the viewer. Each platform project declares this class with the same members, so an app head calls the
/// one of the project it references.
/// </summary>
public static class PlatformDesktop
{
    /// <summary>Lets any process take the foreground (ASFW_ANY).</summary>
    private const uint AnyProcess = uint.MaxValue;

    /// <summary>Creates the desktop integration.</summary>
    /// <returns>The Windows integration.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static IDesktopPlatform Create() => new Windows.WindowsPlatform(new HyperPdfEngine());

    /// <summary>
    /// Lets a running window come to the front when this launch hands it its files. Only the launch that has the foreground may allow it.
    /// </summary>
    /// <returns>Empty, as Windows has no token to pass on.</returns>
    public static string TakeForegroundRight()
    {
        _ = Windows.NativeMethods.AllowSetForegroundWindow(AnyProcess);
        return string.Empty;
    }

    /// <summary>Creates Windows' own spell checker, or one from word lists when it has no dictionary.</summary>
    /// <param name="culture">The reader's language.</param>
    /// <param name="ownWordLists">The folder of the reader's own word lists.</param>
    /// <returns>The spell checker; it reports whether a dictionary was found.</returns>
    public static ISpellChecker CreateSpellChecker(CultureInfo culture, string ownWordLists)
    {
        if (new Windows.Spelling.WindowsSpellChecker() is { IsAvailable: true } windows)
        {
            return windows;
        }

        string[] folders = [ownWordLists, .. WordListSpellChecker.SystemFolders];
        return new WordListSpellChecker(WordListSpellChecker.FindWordList(culture, folders));
    }
}
