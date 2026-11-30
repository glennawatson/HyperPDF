// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Archiving;
using HyperPdf.Core.Documents;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.Engine;

/// <summary>Provides IArchiveCopyWriter through the owning document.</summary>
internal sealed class HyperPdfArchiveCopyWriterService : IArchiveCopyWriter
{
    /// <summary>The document owning this feature's resources.</summary>
    private readonly HyperPdfDocument _owner;

    /// <summary>Initializes a new instance of the <see cref="HyperPdfArchiveCopyWriterService"/> class.</summary>
    /// <param name="owner">The owning document.</param>
    internal HyperPdfArchiveCopyWriterService(HyperPdfDocument owner) => _owner = owner;

    /// <inheritdoc/>
    public IDocument Document => _owner;

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<ArchiveCopyResult> WriteArchiveCopy(Stream destination, ArchiveLevel level) =>
        Signal.FromAsync(token => HyperPdfDocumentArchiveCopy.WriteAsync(_owner, destination, level, token));
}
