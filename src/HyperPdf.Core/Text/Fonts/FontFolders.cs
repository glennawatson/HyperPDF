// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Core.Text.Fonts;

/// <summary>Finds and reads the font files of the system's folders.</summary>
internal static class FontFolders
{
    /// <summary>Lists the font files under some folders, in the order the folders and their files are listed.</summary>
    /// <param name="directories">The folders, searched with their sub-folders.</param>
    /// <returns>The paths.</returns>
    internal static List<string> FontFiles(IEnumerable<string> directories)
    {
        var paths = new List<string>();
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.System };
        foreach (var directory in directories)
        {
            if (!Directory.Exists(directory))
            {
                continue;
            }

            foreach (var path in Directory.EnumerateFiles(directory, "*", options))
            {
                if (IsFontFile(path))
                {
                    paths.Add(path);
                }
            }
        }

        return paths;
    }

    /// <summary>Reads one font file, skipping it when it cannot be read.</summary>
    /// <param name="path">The file.</param>
    /// <returns>Its faces, or <see langword="null"/> when it has none or cannot be read.</returns>
    internal static FontFace[]? ReadFile(string path)
    {
        try
        {
            var faces = new List<FontFace>(1);
            FontFaceReader.Read(path, faces);
            return faces.Count == 0 ? null : [.. faces];
        }
        catch (IOException)
        {
            // A font that disappears or is locked while scanning is skipped.
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            // A font the user cannot read is skipped.
            return null;
        }
    }

    /// <summary>Determines whether a file name is a TrueType or OpenType font or collection.</summary>
    /// <param name="path">The path.</param>
    /// <returns><see langword="true"/> for font files.</returns>
    private static bool IsFontFile(string path)
    {
        var extension = Path.GetExtension(path.AsSpan());
        return extension.Equals(".ttf", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".otf", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".ttc", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".otc", StringComparison.OrdinalIgnoreCase);
    }
}
