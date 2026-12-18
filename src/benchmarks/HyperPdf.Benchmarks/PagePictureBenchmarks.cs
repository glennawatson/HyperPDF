// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using BenchmarkDotNet.Attributes;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Rendering;
using HyperPdf.Core.Theming;
using HyperPdf.Desktop;
using HyperPdf.TestAssets;
using HyperPdf.ViewModels.Sidebar;
using HyperPresentation.Controls.Elements;
using HyperPresentation.Controls.Theming;

namespace HyperPdf.Benchmarks;

/// <summary>Measures the small page pictures of the side panel and the colours the window takes from a scheme.</summary>
public class PagePictureBenchmarks
{
    /// <summary>The pages of the sample document.</summary>
    private const int Pages = 50;

    /// <summary>The page the pictures are rendered from.</summary>
    private const int Page = 10;

    /// <summary>The tiles read in a pass over a full side panel.</summary>
    private const int Visible = 12;

    /// <summary>The sample document.</summary>
    private BenchmarkPdfDocument _file = null!;

    /// <summary>The document.</summary>
    private IDocument _document = null!;

    /// <summary>Tiles that already hold their pictures.</summary>
    private PageTiles _tiles = null!;

    /// <summary>Opens the document and makes tiles with pictures.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _file = new(TestPdf.Create(Pages));
        _document = _file.Document;
        var picture = PagePictureRender.Render(_document, Page, PageTone.None, CancellationToken.None);
        var tiles = new Tile[Pages];
        tiles.AsSpan().Fill(new("1", picture));
        _tiles = new(tiles, static _ => { });
    }

    /// <summary>Closes the document.</summary>
    [GlobalCleanup]
    public void Cleanup() => _file.Dispose();

    /// <summary>Renders the picture of one page with the page tone of a dark scheme.</summary>
    /// <returns>The picture.</returns>
    [Benchmark]
    public ImagePixels? RenderWithTone() => PagePictureRender.Render(_document, Page, ColorSchemes.CalmNightTone, CancellationToken.None);

    /// <summary>Reads the tiles in view when they already hold their pictures, as drawing a frame does.</summary>
    /// <returns>The number of tiles with a picture.</returns>
    [Benchmark]
    public int ReadVisibleTiles()
    {
        var drawn = 0;
        for (var i = 0; i < Visible; i++)
        {
            if (_tiles[i].Image is not null)
            {
                drawn++;
            }
        }

        return drawn;
    }

    /// <summary>Makes the control palette of a colour scheme.</summary>
    /// <returns>The palette.</returns>
    [Benchmark]
    public ControlPalette PaletteOfScheme() => WindowThemes.ToPalette(ColorSchemes.Dark);
}
