// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Optimizing;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.Engine;

/// <summary>Provides IDocumentOptimizer through the owning document.</summary>
internal sealed class HyperPdfDocumentOptimizerService : IDocumentOptimizer
{
    /// <summary>The document owning this feature's resources.</summary>
    private readonly HyperPdfDocument _owner;

    /// <summary>Initializes a new instance of the <see cref="HyperPdfDocumentOptimizerService"/> class.</summary>
    /// <param name="owner">The owning document.</param>
    internal HyperPdfDocumentOptimizerService(HyperPdfDocument owner) => _owner = owner;

    /// <inheritdoc/>
    public IDocument Document => _owner;

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<OptimizeReport> Optimize(Stream destination, OptimizeSettings settings, IProgress<OptimizeProgress>? progress) =>
        Signal.FromAsync(token => HyperPdfDocumentOptimization.OptimizeAsync(
            _owner,
            destination,
            settings,
            progress,
            token));
}
