// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text.Json;

namespace HyperPdf.Http.Updates;

/// <summary>
/// Keeps GitHub's last list of releases on disk, so every window and every start that day knows of a new version without asking GitHub
/// again. A list that cannot be read counts as none; the next look fetches a new one.
/// </summary>
internal static class ReleaseListFile
{
    /// <summary>Writes the list, replacing the one before only once the new one is whole.</summary>
    /// <param name="path">The file.</param>
    /// <param name="releases">The list.</param>
    /// <param name="cancellationToken">Stops the write.</param>
    /// <returns>A task that completes once the list is kept, or could not be.</returns>
    internal static async Task SaveAsync(string path, GitHubRelease[] releases, CancellationToken cancellationToken)
    {
        var part = $"{path}.{Guid.NewGuid():N}.part";
        try
        {
            _ = Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            var stream = new FileStream(part, FileMode.CreateNew, FileAccess.Write, FileShare.None, 0, true);
            await using (stream.ConfigureAwait(false))
            {
                await JsonSerializer.SerializeAsync(stream, releases, UpdateJsonContext.Default.GitHubReleaseArray, cancellationToken).ConfigureAwait(false);
            }

            File.Move(part, path, true);
        }
        catch (IOException)
        {
            // The list is a saving on GitHub's limits; the look itself still succeeded.
        }
        catch (UnauthorizedAccessException)
        {
            // As above.
        }
        finally
        {
            File.Delete(part);
        }
    }

    /// <summary>Reads the list.</summary>
    /// <param name="path">The file.</param>
    /// <param name="cancellationToken">Stops the read.</param>
    /// <returns>The list, or <see langword="null"/> when there is none or it cannot be read.</returns>
    internal static async Task<GitHubRelease[]?> LoadAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 0, true);
            await using (stream.ConfigureAwait(false))
            {
                return await JsonSerializer.DeserializeAsync(stream, UpdateJsonContext.Default.GitHubReleaseArray, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }
}
