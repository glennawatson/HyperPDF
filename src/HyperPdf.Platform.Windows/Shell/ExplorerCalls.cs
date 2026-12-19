// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Platform.Windows.Shell;

/// <summary>Asks File Explorer to show a file.</summary>
internal static class ExplorerCalls
{
    /// <summary>The apartment-threaded COM model the shell expects.</summary>
    private const uint ApartmentThreaded = 0x2;

    /// <summary>Selects a file in Explorer.</summary>
    /// <param name="filePath">The full path.</param>
    /// <returns><see langword="true"/> when Explorer accepted the request.</returns>
    internal static bool Show(string filePath)
    {
        var initialized = NativeMethods.CoInitializeEx(0, ApartmentThreaded);
        var item = NativeMethods.ILCreateFromPath(filePath);
        try
        {
            return item != 0 && NativeMethods.SHOpenFolderAndSelectItems(item, 0, 0, 0) >= 0;
        }
        finally
        {
            if (item != 0)
            {
                NativeMethods.ILFree(item);
            }

            if (initialized >= 0)
            {
                NativeMethods.CoUninitialize();
            }
        }
    }
}
