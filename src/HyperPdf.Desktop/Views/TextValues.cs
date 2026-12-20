// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.ViewModels.Viewing;

namespace HyperPdf.Desktop.Views;

/// <summary>Turns view model text into the values layouts bind elements to.</summary>
public static class TextValues
{
    /// <summary>Gets the icon of the play button: pause while reading, otherwise play.</summary>
    /// <param name="isPlaying">Whether text is being read aloud.</param>
    /// <returns>The icon's name.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static string PlayIcon(bool isPlaying) => isPlaying ? "Pause" : "Play";

    /// <summary>Gets whether there is text to show, so an element with nothing to say takes no room.</summary>
    /// <param name="text">The text.</param>
    /// <returns><see langword="true"/> when the text is not null or empty.</returns>
    public static bool HasText(string? text) => !string.IsNullOrEmpty(text);

    /// <summary>Gets whether there is no text, so a hint shows until there is something to say.</summary>
    /// <param name="text">The text.</param>
    /// <returns><see langword="true"/> when the text is null or empty.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool HasNoText(string? text) => string.IsNullOrEmpty(text);

    /// <summary>Gets whether there is a document to show, so its pane takes no room without one.</summary>
    /// <param name="tab">The document's view model.</param>
    /// <returns><see langword="true"/> when there is one.</returns>
    public static bool IsOpen(DocumentTabViewModel? tab) => tab is not null;

    /// <summary>Gets the row of an open document in a list: its name, then the folder that tells it from another of the same name.</summary>
    /// <param name="tab">The document's view model.</param>
    /// <returns>The row.</returns>
    public static string DocumentRow(DocumentTabViewModel tab)
    {
        ArgumentNullException.ThrowIfNull(tab);
        return tab.Folder.Length == 0 ? tab.FileName : $"{tab.FileName} · {tab.Folder}";
    }

    /// <summary>Gets the name of a file without its folders, as a menu of recent documents shows it.</summary>
    /// <param name="path">The file's path.</param>
    /// <returns>The file's name.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static string FileName(string path) => Path.GetFileName(path);
}
