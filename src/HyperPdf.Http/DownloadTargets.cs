// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Http;

/// <summary>Finds where a download is written.</summary>
internal static class DownloadTargets
{
    /// <summary>Gets a file's path inside a folder, refusing names that would place it outside.</summary>
    /// <param name="directory">The folder.</param>
    /// <param name="localName">The file's path inside the folder.</param>
    /// <returns>The full path.</returns>
    /// <exception cref="InvalidDataException">Thrown when the name leaves the folder.</exception>
    internal static string TargetIn(string directory, string localName)
    {
        var root = Path.GetFullPath(directory);
        var target = Path.GetFullPath(Path.Combine(root, localName));
        if (!target.StartsWith(Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new InvalidDataException($"{localName} is outside the download folder.");
        }

        return target;
    }
}
