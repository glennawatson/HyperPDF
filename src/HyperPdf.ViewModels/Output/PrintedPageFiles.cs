// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Printing;

namespace HyperPdf.ViewModels.Output;

/// <summary>Makes and deletes the files handed to the printer.</summary>
internal static class PrintedPageFiles
{
    /// <summary>Deletes a file, ignoring failures.</summary>
    /// <param name="path">The file.</param>
    /// <returns><see langword="true"/> when deleted.</returns>
    internal static bool TryDelete(string path)
    {
        try
        {
            File.Delete(path);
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

    /// <summary>Writes the given pages of the document to a new file.</summary>
    /// <param name="exporter">The document's page exporter.</param>
    /// <param name="pages">The zero based pages.</param>
    /// <param name="file">The file to create.</param>
    /// <returns><see langword="true"/> when the pages were written.</returns>
    internal static bool ExportPages(IPageExporter exporter, int[] pages, string file)
    {
        using var stream = File.Create(file);
        return exporter.ExportPages(pages, SheetLayout.Default, stream);
    }

    /// <summary>Copies the printed pages to the path the reader chose.</summary>
    /// <param name="owner">The owning tab, which says what went wrong.</param>
    /// <param name="file">The printed pages.</param>
    /// <param name="path">Where to save them, or empty when the choice was given up.</param>
    /// <returns><see langword="true"/> when the pages were saved.</returns>
    internal static bool CopyPrinted(DocumentTabViewModel owner, string file, string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return false;
        }

        try
        {
            File.Copy(file, path, true);
            return true;
        }
        catch (IOException ex)
        {
            owner.SetNotice(LocalizedMessage.Format(UiText, "Could not save: {0}", ex.Message));
        }
        catch (UnauthorizedAccessException ex)
        {
            owner.SetNotice(LocalizedMessage.Format(UiText, "Could not save: {0}", ex.Message));
        }

        return false;
    }
}
