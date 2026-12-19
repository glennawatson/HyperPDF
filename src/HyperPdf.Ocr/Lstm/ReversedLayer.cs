// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.Ocr.Lstm;

/// <summary>Runs a layer on the picture mirrored or with its axes swapped, then puts the result back the right way round.</summary>
[DebuggerDisplay("ReversedLayer: {Name}, {_kind}")]
public sealed class ReversedLayer : NetworkLayer
{
    /// <summary>What is done to the picture before and after the inner layer.</summary>
    private readonly NetworkType _kind;

    /// <summary>The layer that runs on the changed picture.</summary>
    private readonly NetworkLayer _inner;

    /// <summary>Initializes a new instance of the <see cref="ReversedLayer"/> class.</summary>
    /// <param name="name">The layer's name.</param>
    /// <param name="kind"><see cref="NetworkType.XReversed"/>, <see cref="NetworkType.YReversed"/> or <see cref="NetworkType.XYTranspose"/>.</param>
    /// <param name="inner">The layer that runs on the changed picture.</param>
    public ReversedLayer(string name, NetworkType kind, NetworkLayer inner)
        : base(name, inner.Inputs, inner.Outputs)
    {
        _kind = kind;
        _inner = inner;
    }

    /// <inheritdoc/>
    public override int XScale => _inner.XScale;

    /// <inheritdoc/>
    public override FeatureMap Forward(FeatureMap input, RecognitionScratch scratch)
    {
        var changed = Reorder(input, scratch);
        var result = _inner.Forward(changed, scratch);
        var restored = Reorder(result, scratch);
        scratch.Return(changed);
        if (!ReferenceEquals(result, changed))
        {
            scratch.Return(result);
        }

        return restored;
    }

    /// <summary>Mirrors or transposes a picture. Doing it twice gives the original.</summary>
    /// <param name="source">The picture.</param>
    /// <param name="scratch">The working memory.</param>
    /// <returns>The changed picture.</returns>
    private FeatureMap Reorder(FeatureMap source, RecognitionScratch scratch) => _kind switch
    {
        NetworkType.XReversed => LayerOrder.Mirror(source, true, scratch),
        NetworkType.YReversed => LayerOrder.Mirror(source, false, scratch),
        _ => LayerOrder.Transpose(source, scratch),
    };
}
