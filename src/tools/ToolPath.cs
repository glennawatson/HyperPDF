// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.IO;
using System.Runtime.CompilerServices;

namespace HyperPdf.Scripts;

/// <summary>Validates local paths supplied to the repository's command-line tools.</summary>
internal static class ToolPath
{
    /// <summary>Resolves a local path without accepting parent traversal, device paths, or a place outside the current folder, the temporary folder and the user's own folder.</summary>
    /// <param name="path">A relative path or an explicitly selected absolute path.</param>
    /// <returns>The full path.</returns>
    /// <exception cref="ArgumentException">The path is not a local filesystem path, or is in none of those folders.</exception>
    internal static string FullPath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!IsLocal(path))
        {
            throw new ArgumentException("Use a local path without parent-directory segments.", nameof(path));
        }

        var fullPath = Path.GetFullPath(path);
        if (HasAlternateStream(fullPath))
        {
            throw new ArgumentException("Alternate data streams are not supported.", nameof(path));
        }

        // The tools work on a checkout, scratch files and the user's own files, so a path anywhere else is a mistake.
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var inside = fullPath.EndsWith(Path.DirectorySeparatorChar) ? fullPath : fullPath + Path.DirectorySeparatorChar;
        if (!inside.StartsWith(Folder(Environment.CurrentDirectory), comparison)
            && !inside.StartsWith(Folder(Path.GetTempPath()), comparison)
            && !inside.StartsWith(Folder(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)), comparison))
        {
            throw new ArgumentException("Use a path under the current folder, the temporary folder or your own folder.", nameof(path));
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

    /// <summary>Finds the viewer in this checkout's build outputs or the standard install directory.</summary>
    /// <param name="path">The executable selected by the operator.</param>
    /// <param name="checkout">The repository checkout.</param>
    /// <returns>The verified executable.</returns>
    /// <exception cref="ArgumentException">The selected path is not a viewer executable in a trusted location.</exception>
    internal static FileInfo ExistingViewer(string path, string checkout)
    {
        var fullPath = FullPath(path);
        var windows = OperatingSystem.IsWindows();
        var comparison = windows ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var executable = windows ? "hyperpdf.exe" : "hyperpdf";
        var head = windows ? "HyperPdf.Head.Windows" : "HyperPdf.Head.Linux";
        var installed = InstalledViewer(executable);

        if (fullPath.Equals(installed, comparison))
        {
            return ExistingFile(installed);
        }

        var relative = Path.GetRelativePath(checkout, fullPath);
        var name = Path.GetFileName(relative);
        var buildPrefix = $"{Path.Combine("src", head, "bin")}{Path.DirectorySeparatorChar}";
        var publishPrefix = $"artifacts{Path.DirectorySeparatorChar}";
        if ((relative.StartsWith(publishPrefix, comparison) && name.Equals(executable, comparison))
            || (relative.StartsWith(buildPrefix, comparison) && name.Equals(windows ? $"{head}.exe" : head, comparison)))
        {
            return ExistingFile(ChildPath(checkout, relative));
        }

        throw new ArgumentException("Select the HyperPDF executable from this checkout or its standard install location.", nameof(path));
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

        var path = FullPath(root);
        foreach (var part in parts)
        {
            // Each part is already one name after the split, so taking the file name only tells readers, and the scanner, that no separator is left.
            path = Path.Combine(path, Path.GetFileName(part));
            FileSystemInfo item = Directory.Exists(path) ? new DirectoryInfo(path) : new FileInfo(path);
            if (item.LinkTarget is not null)
            {
                throw new IOException($"The output path contains a symbolic link: {path}");
            }
        }

        return path;
    }

    /// <summary>Checks a path as supplied is a plain local path: no parent segments, no drive-relative form and no network share.</summary>
    /// <param name="path">The path as supplied.</param>
    /// <returns>Whether it is a plain local path.</returns>
    private static bool IsLocal(string path) =>
        !HasParentSegment(path)
        && (!Path.IsPathRooted(path) || Path.IsPathFullyQualified(path))
        && !(OperatingSystem.IsWindows() && path.Replace('/', '\\').StartsWith(@"\\", StringComparison.Ordinal));

    /// <summary>Checks whether a full path names an NTFS alternate data stream, which only Windows has.</summary>
    /// <param name="fullPath">The full path.</param>
    /// <returns>Whether it has a colon after the drive.</returns>
    private static bool HasAlternateStream(string fullPath) =>
        OperatingSystem.IsWindows() && fullPath.AsSpan(Path.GetPathRoot(fullPath)!.Length).Contains(':');

    /// <summary>Gets a folder's full path ending with a separator, so a path can be tested for being under it.</summary>
    /// <param name="folder">The folder.</param>
    /// <returns>The full path with a trailing separator.</returns>
    private static string Folder(string folder)
    {
        var full = Path.GetFullPath(folder);
        return full.EndsWith(Path.DirectorySeparatorChar) ? full : full + Path.DirectorySeparatorChar;
    }

    /// <summary>Gets the viewer path used by the standard installer.</summary>
    /// <param name="executable">The filename of the executable.</param>
    /// <returns>The installed executable path.</returns>
    private static string InstalledViewer(string executable) =>
        OperatingSystem.IsWindows()
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Glenn Watson", "Hyper PDF Viewer", executable)
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "lib", "hyperpdf", executable);

    /// <summary>Checks for parent-directory segments, including segments Windows trims before opening.</summary>
    /// <param name="path">The path as supplied.</param>
    /// <returns>Whether it contains a parent traversal.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool HasParentSegment(string path) =>
        Array.Exists(
            path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            static part => part == ".." || (OperatingSystem.IsWindows() && part.TrimEnd(' ') == ".."));
}
