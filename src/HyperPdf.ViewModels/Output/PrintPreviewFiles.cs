// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Printing;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Output;

/// <summary>Makes, writes and deletes the files a print preview shows.</summary>
internal static class PrintPreviewFiles
{
    /// <summary>Describes a sheet count.</summary>
    /// <param name="sheets">The sheets.</param>
    /// <returns>The description.</returns>
    internal static string DescribeSheets(int sheets) => sheets == 1 ? UiText.Get("1 sheet") : UiText.Format("{0} sheets", sheets);

    /// <summary>Deletes a file, ignoring failures.</summary>
    /// <param name="path">The file.</param>
    internal static void Delete(string? path)
    {
        if (path is null)
        {
            return;
        }

        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    /// <summary>Writes the chosen pages to a new temporary file.</summary>
    /// <param name="exporter">The document.</param>
    /// <param name="pages">The pages.</param>
    /// <param name="layout">The sheet layout.</param>
    /// <returns>The file, or <see langword="null"/> on failure.</returns>
    internal static string? Build(IPageExporter exporter, int[] pages, in SheetLayout layout)
    {
        var path = Path.Combine(Path.GetTempPath(), $"hyperpdf-print-{Guid.NewGuid():N}.pdf");
        try
        {
            bool written;
            using (var stream = File.Create(path))
            {
                written = exporter.ExportPages(pages, layout, stream);
            }

            if (written)
            {
                return path;
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }

        Delete(path);
        return null;
    }

    /// <summary>Writes the sheets and hands the file to the pending owner, which deletes it if the build was replaced meanwhile.</summary>
    /// <param name="pending">Owns the file until it is shown.</param>
    /// <param name="exporter">The document.</param>
    /// <param name="pages">The pages.</param>
    /// <param name="layout">The sheet layout.</param>
    /// <returns>The completion value.</returns>
    internal static RxVoid Write(PendingPrintFile pending, IPageExporter exporter, int[] pages, in SheetLayout layout)
    {
        pending.Set(Build(exporter, pages, layout));
        return RxVoid.Default;
    }
}
