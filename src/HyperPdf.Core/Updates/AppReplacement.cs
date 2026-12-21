// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.IO.Compression;

namespace HyperPdf.Core.Updates;

/// <summary>
/// Puts a downloaded version in place of the running one: an AppImage file, or a macOS app bundle. The new copy is made beside the old
/// one first and then renamed over it, so a failure part of the way leaves the old copy whole. The running program keeps the files
/// it already opened, and the new version runs from the next start.
/// </summary>
public static class AppReplacement
{
    /// <summary>The start of the name of a file made to see whether a folder can be written to.</summary>
    private const string WriteCheckPrefix = ".hyperpdf-write-check-";

    /// <summary>The start of the name of a new copy made beside the old one.</summary>
    private const string StagedPrefix = ".hyperpdf-update-";

    /// <summary>The start of the name the old bundle is moved to while the new one takes its place.</summary>
    private const string PreviousPrefix = ".hyperpdf-previous-";

    /// <summary>The pattern of an app bundle's folder name.</summary>
    private const string BundlePattern = "*.app";

    /// <summary>The format of a GUID with no separators.</summary>
    private const string GuidFormat = "N";

    /// <summary>The bits that let the owner, the group and everyone run a file.</summary>
    private const UnixFileMode RunBits = UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;

    /// <summary>Determines whether the folder holding a file or bundle lets this user put a new one in its place.</summary>
    /// <param name="path">The file or bundle.</param>
    /// <returns><see langword="true"/> when a file could be made beside it.</returns>
    public static bool CanReplace(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        if (Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(path)) is not { Length: > 0 } folder || !Directory.Exists(folder))
        {
            return false;
        }

        var probePath = Path.Combine(folder, WriteCheckPrefix + Guid.NewGuid().ToString(GuidFormat));
        try
        {
            using var probe = new FileStream(probePath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Puts a downloaded version in place of the copy an update targets: an AppImage over the AppImage, or a zipped bundle over the bundle.</summary>
    /// <param name="target">The copy, whose route replaces it in place.</param>
    /// <param name="downloaded">The downloaded file.</param>
    /// <param name="cancellationToken">Stops the work before the old copy is touched.</param>
    /// <returns>A task that completes once the new version is in place.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the copy is not one that is replaced in place.</exception>
    public static Task ReplaceAsync(UpdateTarget target, string downloaded, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(target);
        return target switch
        {
            { Route: UpdateRoute.ReplaceInPlace, Kind: InstallKind.AppImage } => ReplaceFileAsync(downloaded, target.ReplacedPath, cancellationToken),
            { Route: UpdateRoute.ReplaceInPlace, Kind: InstallKind.MacAppBundle } => ReplaceBundleAsync(downloaded, target.ReplacedPath, cancellationToken),
            _ => throw new InvalidOperationException("This copy of the viewer is not updated in place."),
        };
    }

    /// <summary>Puts a downloaded file in place of another, such as a new AppImage over the running one, keeping it runnable.</summary>
    /// <param name="downloaded">The downloaded file, which stays where it is.</param>
    /// <param name="target">The file to replace.</param>
    /// <param name="cancellationToken">Stops the copy before the old file is touched.</param>
    /// <returns>A task that completes once the new file is in place.</returns>
    public static async Task ReplaceFileAsync(string downloaded, string target, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(downloaded);
        ArgumentException.ThrowIfNullOrEmpty(target);
        var staged = Path.Combine(Path.GetDirectoryName(target) ?? string.Empty, StagedPrefix + Guid.NewGuid().ToString(GuidFormat));
        try
        {
            // Copied beside the target first, as the download may be on another disk, where a move is not one step.
            await CopyAsync(downloaded, staged, cancellationToken).ConfigureAwait(false);
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(staged, (File.Exists(target) ? File.GetUnixFileMode(target) : File.GetUnixFileMode(downloaded)) | RunBits);
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(staged, target, true);
        }
        finally
        {
            File.Delete(staged);
        }
    }

    /// <summary>Puts the app bundle inside a downloaded zip in place of a bundle.</summary>
    /// <param name="zip">The downloaded zip holding one app bundle.</param>
    /// <param name="bundle">The bundle to replace.</param>
    /// <param name="cancellationToken">Stops the unpacking before the old bundle is touched.</param>
    /// <returns>A task that completes once the new bundle is in place.</returns>
    /// <exception cref="InvalidDataException">Thrown when the zip holds no app bundle.</exception>
    public static async Task ReplaceBundleAsync(string zip, string bundle, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(zip);
        ArgumentException.ThrowIfNullOrEmpty(bundle);
        bundle = Path.TrimEndingDirectorySeparator(bundle);
        var parent = Path.GetDirectoryName(bundle) ?? string.Empty;
        var name = Guid.NewGuid().ToString(GuidFormat);
        var unpacked = Path.Combine(parent, StagedPrefix + name);
        var previous = Path.Combine(parent, PreviousPrefix + name);
        try
        {
            // Made first, as a zip with nothing in it makes no folder.
            _ = Directory.CreateDirectory(unpacked);
            await ZipFile.ExtractToDirectoryAsync(zip, unpacked, cancellationToken).ConfigureAwait(false);
            var fresh = FirstBundleIn(unpacked) ?? throw new InvalidDataException("The download holds no app.");
            cancellationToken.ThrowIfCancellationRequested();
            Directory.Move(bundle, previous);
            try
            {
                Directory.Move(fresh, bundle);
            }
            catch
            {
                Directory.Move(previous, bundle);
                throw;
            }

            DeleteFolder(previous);
        }
        finally
        {
            DeleteFolder(unpacked);
        }
    }

    /// <summary>Copies a file to a new file.</summary>
    /// <param name="from">The file to copy.</param>
    /// <param name="to">The new file, which must not exist yet.</param>
    /// <param name="cancellationToken">Stops the copy.</param>
    /// <returns>A task that completes once the copy is written.</returns>
    private static async Task CopyAsync(string from, string to, CancellationToken cancellationToken)
    {
        await using var source = new FileStream(from, FileMode.Open, FileAccess.Read, FileShare.Read, 1, FileOptions.Asynchronous | FileOptions.SequentialScan);
        await using var copy = new FileStream(to, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.Asynchronous);
        await source.CopyToAsync(copy, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Finds the app bundle at the top of an unpacked zip.</summary>
    /// <param name="folder">The unpacked zip.</param>
    /// <returns>The bundle's folder, or <see langword="null"/> when there is none.</returns>
    private static string? FirstBundleIn(string folder)
    {
        using var found = Directory.EnumerateDirectories(folder, BundlePattern).GetEnumerator();
        return found.MoveNext() ? found.Current : null;
    }

    /// <summary>Deletes a folder made along the way, leaving it when it cannot be deleted, as the update itself is done.</summary>
    /// <param name="folder">The folder.</param>
    private static void DeleteFolder(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }
        }
        catch (IOException)
        {
            // Left for the reader; it holds nothing the viewer uses.
        }
        catch (UnauthorizedAccessException)
        {
            // Likewise.
        }
    }
}
