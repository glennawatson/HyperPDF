// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using BenchmarkDotNet.Attributes;
using HyperPdf.Core.Documents;
using HyperPdf.TestAssets;
using HyperPdf.ViewModels.Tests;

namespace HyperPdf.Benchmarks;

/// <summary>Measures opening an ink preview and updating its coverage limit.</summary>
public class PageInkPreviewBenchmarks
{
    /// <summary>The coverage limit used for the print proof.</summary>
    private const int InkLimit = 200;

    /// <summary>The alternate limit for an already rendered proof.</summary>
    private const int AlternateInkLimit = 300;

    /// <summary>The settings and files created for the run.</summary>
    private TestServices _test = null!;

    /// <summary>The document with CMYK process ink.</summary>
    private IDocument _ink = null!;

    /// <summary>The names of the previewed inks.</summary>
    private string[] _inks = [];

    /// <summary>The preview with its ink plates already rendered.</summary>
    private IPageInkPreviewSession _inkSession = null!;

    /// <summary>Alternates between limits so each update redraws the cached coverage.</summary>
    private int _shownLimit = InkLimit;

    /// <summary>Creates the local inputs outside the measurement.</summary>
    /// <returns>A task.</returns>
    [GlobalSetup]
    public async Task Setup()
    {
        _test = new();
        _ink = Open("ink.pdf", TestPdf.CreateInkProofPage());
        _inks = await DocumentFeature<IPageInkPreview>.Get(_ink)!.ReadInksAsync(0, CancellationToken.None).ConfigureAwait(false);
        _inkSession = DocumentFeature<IPageInkPreview>.Get(_ink)!.Open(0, _inks);
        _ = await _inkSession.ShowAsync(null, InkLimit, CancellationToken.None).ConfigureAwait(false);
    }

    /// <summary>Closes the documents and removes their generated files.</summary>
    [GlobalCleanup]
    public void Cleanup()
    {
        _ink.Dispose();
        _test.Dispose();
    }

    /// <summary>Renders the named plates and measures areas over an ink limit.</summary>
    /// <returns>The combined coverage preview.</returns>
    [Benchmark]
    public Task<PageInkProof> PreviewInkCoverage() =>
        DocumentFeature<IPageInkPreview>.Get(_ink)!.Open(0, _inks).ShowAsync(null, InkLimit, CancellationToken.None);

    /// <summary>Changes the limit after the initial proof has rendered.</summary>
    /// <returns>The updated coverage preview.</returns>
    [Benchmark]
    public Task<PageInkProof> UpdateInkCoverageLimit()
    {
        _shownLimit = _shownLimit == InkLimit ? AlternateInkLimit : InkLimit;
        return _inkSession.ShowAsync(null, _shownLimit, CancellationToken.None);
    }

    /// <summary>Opens a generated local fixture.</summary>
    /// <param name="name">The new file name.</param>
    /// <param name="bytes">The generated PDF.</param>
    /// <returns>The open PDF.</returns>
    private IDocument Open(string name, byte[] bytes) => _test.Services.Engine.Open(_test.CreateDocument(name, bytes), null);
}
