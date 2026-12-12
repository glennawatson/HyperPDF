// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.IO;
using System.Runtime.CompilerServices;

namespace HyperPdf.Scripts;

/// <summary>Validates local paths supplied to the repository's command-line tools.</summary>
internal static class ToolPath
{
    /// <summary>Resolves a local path without accepting parent traversal or device paths.</summary>
    /// <param name="path">A relative path or an explicitly selected absolute path.</param>
    /// <returns>The full path.</returns>
    /// <exception cref="ArgumentException">The path is not a local filesystem path.</exception>
    internal static string FullPath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (HasParentSegment(path)
            || (Path.IsPathRooted(path) && !Path.IsPathFullyQualified(path))
            || (OperatingSystem.IsWindows() && path.Replace('/', '\\').StartsWith(@"\\", StringComparison.Ordinal)))
        {
            throw new ArgumentException("Use a local path without parent-directory segments.", nameof(path));
        }

        var fullPath = Path.GetFullPath(path);
        if (OperatingSystem.IsWindows() && fullPath.AsSpan(Path.GetPathRoot(fullPath)!.Length).Contains(':'))
        {
            throw new ArgumentException("Alternate data streams are not supported.", nameof(path));
        }

        return fullPath;
    }

    /// <summary>Gets an existing file without accepting a file symlink.</summary>
    /// <param name="path">The requested full path.</param>
    /// <returns>The file.</returns>
    /// <exception cref="FileNotFoundException">The file is missing or is a link.</exception>
    internal static FileInfo ExistingFile(string path)
    {
        var file = new FileInfo(path);
        if (!file.Exists || file.LinkTarget is not null)
        {
            throw new FileNotFoundException("Expected an existing file, not a symbolic link.", path);
        }

        return file;
    }

    /// <summary>Gets file enumeration settings that do not follow symbolic links.</summary>
    /// <param name="recursive">Whether to scan subdirectories.</param>
    /// <returns>The enumeration settings.</returns>
    internal static EnumerationOptions Files(bool recursive) =>
        new() { RecurseSubdirectories = recursive, AttributesToSkip = FileAttributes.ReparsePoint, IgnoreInaccessible = false };

    /// <summary>Lists traces in a selected directory or opens one trace by its path.</summary>
    /// <param name="path">A trace file or a directory containing traces.</param>
    /// <returns>The trace files.</returns>
    /// <exception cref="ArgumentException">The selected file is not a trace.</exception>
    internal static string[] TraceFiles(string path)
    {
        var fullPath = FullPath(path);
        if (Directory.Exists(fullPath))
        {
            return Directory.GetFiles(fullPath, "*.nettrace", Files(true));
        }

        var file = ExistingFile(fullPath);
        return file.Extension.Equals(".nettrace", StringComparison.OrdinalIgnoreCase)
            ? [file.FullName]
            : throw new ArgumentException("Expected an EventPipe .nettrace file.", nameof(path));
    }

    /// <summary>Builds a child path and rejects existing links below the selected root.</summary>
    /// <param name="root">The selected directory.</param>
    /// <param name="relative">A relative child path.</param>
    /// <returns>The child's full path.</returns>
    /// <exception cref="ArgumentException">The relative path escapes the selected directory.</exception>
    /// <exception cref="IOException">A path component is a symbolic link.</exception>
    internal static string ChildPath(string root, string relative)
    {
        var parts = relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (Path.IsPathRooted(relative) || HasParentSegment(relative))
        {
            throw new ArgumentException("Expected a path under the selected directory.", nameof(relative));
        }

        var path = root;
        foreach (var part in parts)
        {
            path = Path.Combine(path, part);
            FileSystemInfo item = Directory.Exists(path) ? new DirectoryInfo(path) : new FileInfo(path);
            if (item.LinkTarget is not null)
            {
                throw new IOException($"The output path contains a symbolic link: {path}");
            }
        }

        return path;
    }

    /// <summary>Checks for parent-directory segments, including segments Windows trims before opening.</summary>
    /// <param name="path">The path as supplied.</param>
    /// <returns>Whether it contains a parent traversal.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool HasParentSegment(string path) =>
        Array.Exists(
            path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            static part => part == ".." || (OperatingSystem.IsWindows() && part.TrimEnd(' ') == ".."));
}
