// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;

namespace HyperPdf.ViewModels.Output;

/// <summary>Names the files that pages are exported to.</summary>
internal static class ExportPaths
{
    /// <summary>The digits in the page number of a numbered file, so the files sort in page order.</summary>
    private const int NumberWidth = 3;

    /// <summary>Makes the path of one page's file when a format holds one page per file.</summary>
    /// <param name="path">The path the person chose.</param>
    /// <param name="page">The zero based page.</param>
    /// <returns>The path with the page number before the ending.</returns>
    internal static string NumberedPath(string path, int page)
    {
        var extension = Path.GetExtension(path);
        var number = (page + 1).ToString(CultureInfo.InvariantCulture).PadLeft(NumberWidth, '0');
        return string.Concat(path.AsSpan(0, path.Length - extension.Length), "-", number, extension);
    }
}
