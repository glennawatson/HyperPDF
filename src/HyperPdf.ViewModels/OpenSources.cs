// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Creation;
using HyperPdf.Engine;

namespace HyperPdf.ViewModels;

/// <summary>Makes files to open from the clipboard and from links.</summary>
internal static class OpenSources
{
    /// <summary>Writes the clipboard text with an embedded font and line breaks between the copied lines.</summary>
    /// <param name="text">The clipboard text.</param>
    /// <param name="destination">The PDF stream.</param>
    /// <returns>A signal giving the new document's details.</returns>
    internal static IObservable<DocumentCreationResult> WriteClipboardPdf(string text, Stream destination)
    {
        var lines = text.ReplaceLineEndings("\n").Split('\n');
        var blocks = new CreationBlock[lines.Length];
        for (var i = 0; i < lines.Length; i++)
        {
            blocks[i] = new CreationParagraph(lines[i]);
        }

        return new HyperPdfDocumentCreator().Create(new(blocks) { UseBundledSansFont = true }, destination);
    }

    /// <summary>Converts a path or <c>file://</c> URI to a full local path.</summary>
    /// <param name="item">The item.</param>
    /// <returns>The path, or <see langword="null"/> when it is not local.</returns>
    internal static string? ToLocalPath(string item)
    {
        if (string.IsNullOrWhiteSpace(item))
        {
            return null;
        }

        if (Uri.TryCreate(item, UriKind.Absolute, out var uri) && uri.IsFile)
        {
            return uri.LocalPath;
        }

        return Path.IsPathRooted(item) || !item.Contains("://", StringComparison.Ordinal) ? Path.GetFullPath(item) : null;
    }
}
