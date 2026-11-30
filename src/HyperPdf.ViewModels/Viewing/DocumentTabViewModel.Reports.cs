// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using ReactiveUI.Primitives.Extensions;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Writes snapshots of the open tab's search results or filtered comments.</summary>
public sealed partial class DocumentTabViewModel
{
    /// <summary>Asks where to save a local report, then replaces the destination only after the complete report is written.</summary>
    /// <param name="suffix">The report type and file extension.</param>
    /// <param name="write">Writes the report to a temporary stream.</param>
    /// <returns>A signal that ends when saving ends.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal IObservable<RxVoid> SaveLocalReport(string suffix, Func<Stream, CancellationToken, Task<bool>> write) =>
        ExportInteraction.Handle(string.Concat(ExportName, suffix)).ToSignal()
            .SwitchMap(path => SaveReportTo(path, Path.GetExtension(suffix), write))
            .Catch<RxVoid, IOException>(error => ExportFailed(error.Message))
            .Catch<RxVoid, UnauthorizedAccessException>(error => ExportFailed(error.Message));

    /// <summary>Writes the report to the path the reader chose.</summary>
    /// <param name="path">The destination, or null if cancelled.</param>
    /// <param name="extension">The extension the writer produces.</param>
    /// <param name="write">Writes the report to a temporary stream.</param>
    /// <returns>A signal ending after the report is written.</returns>
    private IObservable<RxVoid> SaveReportTo(string? path, string extension, Func<Stream, CancellationToken, Task<bool>> write)
    {
        if (string.IsNullOrEmpty(path))
        {
            return Signal.Return(RxVoid.Default);
        }

        return string.Equals(Path.GetExtension(path), extension, StringComparison.OrdinalIgnoreCase)
            ? CopyFile.WriteSignal(path, $".{Guid.NewGuid():N}.tmp", stream => Signal.FromAsync(token => write(stream, token)), static saved => saved)
                .Do(_ => SetNotice(LocalizedMessage.Format(UiText, "Saved the report to {0}.", Path.GetFileName(path))))
                .AsSignal()
            : ExportFailed(UiText.Format("Use the {0} file extension for this report.", extension));
    }
}
