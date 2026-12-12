// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using BenchmarkDotNet.Attributes;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using HyperPdf.Core.Tests.Fakes;
using HyperPdf.ViewModels.Rendering;
using HyperPresentation.Controls.Sheets;

namespace HyperPdf.Benchmarks;

/// <summary>Measures what the page view's sheet source adds to the document's own sizing and rendering, which the sheet view calls for every tile.</summary>
public class DocumentSheetsBenchmarks
{
    /// <summary>The pages in the document.</summary>
    private const int Pages = 200;

    /// <summary>The side of a tile in pixels.</summary>
    private const int Tile = 64;

    /// <summary>The bytes per pixel.</summary>
    private const int Bytes = 4;

    /// <summary>The tile identity.</summary>
    private const int Id = 3;

    /// <summary>The page width in points.</summary>
    private const float PageWidth = 612F;

    /// <summary>The page height in points.</summary>
    private const float PageHeight = 792F;

    /// <summary>The page render the document takes.</summary>
    private static readonly PageRenderInfo PageRender = new(1, 1, PageRotation.None, 0, 0, RenderFlags.None);

    /// <summary>The same render as the sheet view asks for it.</summary>
    private static readonly SheetRender SheetRender = new(1, 1, 0, 0);

    /// <summary>The pixels of one tile.</summary>
    private readonly byte[] _pixels = new byte[Tile * Tile * Bytes];

    /// <summary>The document.</summary>
    private IDocument _document = null!;

    /// <summary>The document's pages as sheets.</summary>
    private DocumentSheets _sheets = null!;

    /// <summary>Opens the document.</summary>
    [GlobalSetup]
    public void Setup()
    {
        var sizes = new PageSize[Pages];
        Array.Fill(sizes, new(PageWidth, PageHeight));
        _document = new FakeDocument("/docs/benchmark.pdf", sizes);
        _sheets = new(_document, Id);
    }

    /// <summary>Closes the document.</summary>
    [GlobalCleanup]
    public void Cleanup() => _document.Dispose();

    /// <summary>Sizes every page through the document.</summary>
    /// <returns>The total height, so the work is kept.</returns>
    [Benchmark(Baseline = true)]
    public float SizeThroughDocument()
    {
        var total = 0F;
        for (var page = 0; page < Pages; page++)
        {
            total += _document.GetPageSize(page).Height;
        }

        return total;
    }

    /// <summary>Sizes every page through the sheet source.</summary>
    /// <returns>The total height, so the work is kept.</returns>
    [Benchmark]
    public float SizeThroughSheets()
    {
        var total = 0F;
        for (var page = 0; page < Pages; page++)
        {
            total += _sheets.SizeOf(page).Height;
        }

        return total;
    }

    /// <summary>Renders one tile through the document.</summary>
    /// <returns>Whether it was drawn.</returns>
    [Benchmark]
    public bool RenderThroughDocument() => _document.Render(PageRender, new(_pixels, Tile, Tile, Tile * Bytes));

    /// <summary>Renders one tile through the sheet source.</summary>
    /// <returns>Whether it was drawn.</returns>
    [Benchmark]
    public bool RenderThroughSheets() => _sheets.Render(SheetRender, new(_pixels, Tile, Tile, Tile * Bytes));
}
