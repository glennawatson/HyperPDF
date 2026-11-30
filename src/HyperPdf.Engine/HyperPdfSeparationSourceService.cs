// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.Engine;

/// <summary>Provides ISeparationSource through the owning document.</summary>
internal sealed class HyperPdfSeparationSourceService : ISeparationSource
{
    /// <summary>The document owning this feature's resources.</summary>
    private readonly HyperPdfDocument _owner;

    /// <summary>Initializes a new instance of the <see cref="HyperPdfSeparationSourceService"/> class.</summary>
    /// <param name="owner">The owning document.</param>
    internal HyperPdfSeparationSourceService(HyperPdfDocument owner) => _owner = owner;

    /// <inheritdoc/>
    public IDocument Document => _owner;

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<DocumentSeparations> ReadSeparations() =>
        Signal.FromAsync(token => HyperPdfSeparations.GetSeparationsAsync(_owner, token).AsTask());

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public DocumentSeparations GetSeparations() => HyperPdfSeparations.GetSeparations(_owner);
}
