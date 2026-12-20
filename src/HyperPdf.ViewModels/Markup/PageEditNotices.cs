// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;
using HyperPdfLibrary;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Markup;

/// <summary>Words what is picked on a page, and tells which failures a reader is told about.</summary>
internal static class PageEditNotices
{
    /// <summary>Names an object for the status line: its kind, and its words when it is text.</summary>
    /// <param name="info">The object.</param>
    /// <returns>The description.</returns>
    internal static string Describe(in PageObjectInfo info) => info.Kind switch
    {
        PageObjectKind.Text => UiText.Format("text “{0}”", info.Text),
        PageObjectKind.Image => UiText.Get("picture"),
        PageObjectKind.Drawing => UiText.Get("drawing"),
        _ => UiText.Get("object"),
    };

    /// <summary>Waits for a page read to end, whether it ends before or after the wait begins.</summary>
    /// <param name="finished">What the read ends.</param>
    /// <returns>A signal that gives one value when the read has ended.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IObservable<RxVoid> Waiting(Signal<RxVoid> finished) =>
        finished.Count().Select(static _ => RxVoid.Default);

    /// <summary>Tells whether a failure is one an edit reports to the reader rather than a bug.</summary>
    /// <param name="error">The failure.</param>
    /// <returns><see langword="true"/> for a file, parser or argument failure.</returns>
    internal static bool IsEditFailure(Exception error) =>
        error is PdfException or InvalidDataException or IOException or InvalidOperationException or ArgumentOutOfRangeException;
}
