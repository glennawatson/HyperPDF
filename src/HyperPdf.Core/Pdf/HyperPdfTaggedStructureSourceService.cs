// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Reading;

namespace HyperPdf.Engine;

/// <summary>Provides ITaggedStructureSource through the owning document.</summary>
internal sealed class HyperPdfTaggedStructureSourceService : ITaggedStructureSource
{
    /// <summary>The document owning this feature's resources.</summary>
    private readonly HyperPdfDocument _owner;

    /// <summary>Initializes a new instance of the <see cref="HyperPdfTaggedStructureSourceService"/> class.</summary>
    /// <param name="owner">The owning document.</param>
    internal HyperPdfTaggedStructureSourceService(HyperPdfDocument owner) => _owner = owner;

    /// <inheritdoc/>
    public IDocument Document => _owner;

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool GetTaggedBlocks(int pageIndex, List<TaggedBlock> output) => HyperPdfDocumentTaggedStructure.GetTaggedBlocks(
            _owner,
            pageIndex,
            output);
}
