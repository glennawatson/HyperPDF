// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Platform;

namespace HyperPdf.Platform.Linux.Kde;

/// <summary>Reads the Plasma theme from its files.</summary>
internal static class KdeThemeFiles
{
    /// <summary>Reads and parses the file.</summary>
    /// <param name="filePath">The file.</param>
    /// <returns>The palette or <see langword="null"/>.</returns>
    internal static DesktopPalette? Read(string filePath)
    {
        try
        {
            return File.Exists(filePath) ? KdeGlobalsParser.Parse(File.ReadAllText(filePath)) : null;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }
}
