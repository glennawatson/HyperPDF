// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using System.Diagnostics;
using HyperPdf.Core.Optimizing;

namespace HyperPdf.Vision;

/// <summary>
/// Describes pictures with Mozilla's distilvit model: a ViT encoder reads the picture, and a distilled GPT-2 decoder writes the
/// caption one token at a time, each time choosing the most likely token that is not on the model's list of words to avoid.
/// The sessions load on first use and are freed when the captioner is disposed. One picture is described at a time.
/// </summary>
[DebuggerDisplay("DistilVitCaptioner: {_directory}")]
public sealed class DistilVitCaptioner : IFigureDescriber, IDisposable
{
    /// <summary>The model folder.</summary>
    private readonly string _directory;

    /// <summary>Held while a picture is described or the sessions are freed.</summary>
    private readonly Lock _gate = new();

    /// <summary>The loaded model, or <see langword="null"/> before the first use.</summary>
    private LoadedModel? _model;

    /// <summary>Whether the captioner has been disposed.</summary>
    private bool _disposed;

    /// <summary>Initializes a new instance of the <see cref="DistilVitCaptioner"/> class.</summary>
    /// <param name="directory">The folder holding the model files.</param>
    public DistilVitCaptioner(string directory)
    {
        ArgumentException.ThrowIfNullOrEmpty(directory);
        _directory = directory;
    }

    /// <summary>Gets a value indicating whether the model is loaded, which tests use to check that disposal frees it.</summary>
    internal bool IsLoaded
    {
        get
        {
            lock (_gate)
            {
                return _model is not null;
            }
        }
    }

    /// <inheritdoc/>
    public string? Describe(ReadOnlySpan<byte> bgra, int width, int height, CancellationToken cancellationToken)
    {
        var input = ArrayPool<float>.Shared.Rent(ImagePreprocessor.InputLength);
        try
        {
            ImagePreprocessor.Prepare(bgra, width, height, input);
            lock (_gate)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                return CaptionInference.Caption(_model ??= CaptionInference.Load(_directory), input, cancellationToken);
            }
        }
        finally
        {
            ArrayPool<float>.Shared.Return(input);
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            _model?.Dispose();
            _model = null;
        }
    }
}
