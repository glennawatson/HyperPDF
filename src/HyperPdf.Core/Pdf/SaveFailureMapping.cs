// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;
using HyperPdfLibrary.Writing;

namespace HyperPdf.Engine;

/// <summary>Passes the reason a security requirement stopped a save on to the app's report, so the user is told why nothing was saved.</summary>
internal static class SaveFailureMapping
{
    /// <summary>Copies the reason a save stopped to the app's report.</summary>
    /// <param name="writer">The library writer's report.</param>
    /// <param name="caller">The app's report, or <see langword="null"/>.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Copy(PdfSaveReport writer, DocumentSaveReport? caller) => caller?.Failure = writer.Failure;
}
