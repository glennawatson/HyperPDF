// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.ViewModels.Output;

/// <summary>Compares the paths of files.</summary>
internal static class FilePaths
{
    /// <summary>Gets whether two paths name the same file, by the rules of the operating system for capital letters.</summary>
    /// <param name="first">One path.</param>
    /// <param name="second">The other path.</param>
    /// <returns><see langword="true"/> when they do.</returns>
    internal static bool AreSame(string first, string second)
    {
        var comparison = OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        return string.Equals(Path.GetFullPath(first), Path.GetFullPath(second), comparison);
    }
}
