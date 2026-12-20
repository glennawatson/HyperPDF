// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Platform.MacOS;

/// <summary>Asks Finder to show a file.</summary>
internal static class FinderCalls
{
    /// <summary>Reveals a file in the Finder.</summary>
    /// <param name="full">The full path.</param>
    /// <returns><see langword="true"/> when the file exists and the Finder was asked to show it.</returns>
    internal static bool Reveal(string full)
    {
        if (!File.Exists(full))
        {
            return false;
        }

        Foundation.InPool(() =>
        {
            var url = Foundation.FileUrl(full);
            var urls = NativeMethods.Send(NativeMethods.GetClass("NSArray"), NativeMethods.Selector("arrayWithObject:"), url);
            var workspace = NativeMethods.Send(NativeMethods.GetClass("NSWorkspace"), NativeMethods.Selector("sharedWorkspace"));
            _ = NativeMethods.Send(workspace, NativeMethods.Selector("activateFileViewerSelectingURLs:"), urls);
        });
        return true;
    }
}
