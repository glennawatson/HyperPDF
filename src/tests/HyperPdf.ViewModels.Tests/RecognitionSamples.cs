// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperCodecs.Imaging;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using HyperPdf.Core.Ocr;
using HyperPdf.Engine;
using HyperPdf.TestAssets;

namespace HyperPdf.ViewModels.Tests;

/// <summary>The scanned page and recogniser check the text recognition tests share.</summary>
internal static class RecognitionSamples
{
    /// <summary>The scan resolution in pixels per point (300 DPI).</summary>
    private const float ScanScale = 300F / 72F;

    /// <summary>The bytes in a BGRA pixel.</summary>
    private const int BytesPerPixel = 4;

    /// <summary>Checks the text recogniser starts with the English data shipped beside the tests.</summary>
    /// <param name="test">The services.</param>
    /// <exception cref="InvalidOperationException">The shipped recogniser did not start.</exception>
    internal static void RequireEngine(TestServices test)
    {
        using var engine = test.Services.CreateOcrEngine();
        if (!engine.IsAvailable)
        {
            throw new InvalidOperationException($"The text recogniser did not start: {engine.Status}.");
        }
    }

    /// <summary>Renders a document's first page at scanning resolution and wraps it in an image-only PDF.</summary>
    /// <param name="sourcePath">The document.</param>
    /// <returns>The scan.</returns>
    internal static byte[] CreateScan(string sourcePath)
    {
        using var source = new HyperPdfEngine().Open(sourcePath, null);
        var size = source.GetPageSizes()[0];
        var width = (int)MathF.Ceiling(size.Width * ScanScale);
        var height = (int)MathF.Ceiling(size.Height * ScanScale);
        var pixels = new byte[width * height * BytesPerPixel];
        _ = source.Render(new(0, ScanScale, PageRotation.None, 0, 0, RenderFlags.None), new(pixels, width, height, width * BytesPerPixel));
        var grey = new byte[width * height];
        ImageLuma.FromBgra(pixels, grey);
        return TestPdf.CreateScan(grey, width, height);
    }
}
