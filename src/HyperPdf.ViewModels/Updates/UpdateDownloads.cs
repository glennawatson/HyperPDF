// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.ViewModels.Updates;

/// <summary>Keeps the update download folder to the one version being installed.</summary>
internal static class UpdateDownloads
{
    /// <summary>Deletes the files earlier updates downloaded. A file still open, such as an installer that is running, is left.</summary>
    /// <param name="folder">The update download folder.</param>
    internal static void Clear(string folder)
    {
        if (!Directory.Exists(folder))
        {
            return;
        }

        foreach (var file in Directory.EnumerateFiles(folder))
        {
            try
            {
                File.Delete(file);
            }
            catch (IOException error)
            {
                ErrorTrace.Write(error);
            }
            catch (UnauthorizedAccessException error)
            {
                ErrorTrace.Write(error);
            }
        }
    }
}
