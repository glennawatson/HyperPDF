// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Creation;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.Engine;

/// <summary>Creates new PDF documents with the managed HyperPDF library.</summary>
[DebuggerDisplay("HyperPdfDocumentCreator")]
public sealed class HyperPdfDocumentCreator : IDocumentCreator
{
    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<DocumentCreationResult> Create(DocumentCreationRequest request, Stream destination) =>
        Signal.FromAsync(token => DocumentCreation.CreateAsync(request, destination, token).AsTask());
}
