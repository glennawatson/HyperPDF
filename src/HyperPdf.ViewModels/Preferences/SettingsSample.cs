// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Forms;
using HyperPdf.Core.Geometry;
using HyperPdf.Core.Rendering;
using HyperPdf.Engine;
using HyperPdf.ViewModels.Rendering;

namespace HyperPdf.ViewModels.Preferences;

/// <summary>
/// The sample document that comes with the app, opened with an engine of its own so drawing it never changes the reader's documents. Its
/// first three pages show what the sharpness choices change and the last what the colours do.
/// </summary>
/// <param name="engine">Opens the document, sharing the installed fonts with the app's engine.</param>
[DebuggerDisplay("SettingsSample: Open={_document is not null}")]
internal sealed class SettingsSample(HyperPdfEngine engine) : IDisposable
{
    /// <summary>The page with a form field, which shows the colours.</summary>
    private const int ColoursPage = 3;

    /// <summary>The pixels a point takes on a screen of 96 dots an inch, where sharpness shows the most.</summary>
    private const float ScreenScale = 96F / 72F;

    /// <summary>The scale the page of colours is drawn at.</summary>
    private const float ColoursScale = 2F;

    /// <summary>How many times bigger each pixel of the sharpness samples is shown, so the difference can be seen.</summary>
    private const int Magnification = 2;

    /// <summary>The bytes in a BGRA pixel.</summary>
    private const int PixelBytes = 4;

    /// <summary>Keeps one drawing at a time, as the sharpness is the document's and not the drawing's.</summary>
    private readonly Lock _gate = new();

    /// <summary>The document, or <see langword="null"/> until it is first drawn.</summary>
    private IDocument? _document;

    /// <summary>What was drawn last, whose pictures a change that does not touch them keeps.</summary>
    private SettingsDrawing? _last;

    /// <summary>Whether the window has closed, after which nothing is drawn.</summary>
    private bool _closed;

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (_gate)
        {
            _closed = true;
            _document?.Dispose();
            _document = null;
            _last = null;
        }
    }

    /// <summary>Makes a picture bigger by repeating each pixel, so its pixels can be seen as they are.</summary>
    /// <param name="picture">The picture.</param>
    /// <param name="times">How many times bigger.</param>
    /// <returns>The bigger picture.</returns>
    internal static PageImageSource Magnify(in PageImageSource picture, int times)
    {
        var from = picture.Pixels.Span;
        var stride = picture.Width * PixelBytes;
        var wide = stride * times;
        var pixels = new byte[wide * picture.Height * times];
        for (var y = 0; y < picture.Height; y++)
        {
            var row = pixels.AsSpan(y * times * wide, wide);
            var line = from.Slice(y * stride, stride);
            for (var x = 0; x < wide; x += PixelBytes)
            {
                line.Slice(x / PixelBytes / times * PixelBytes, PixelBytes).CopyTo(row[x..]);
            }

            for (var copy = 1; copy < times; copy++)
            {
                row.CopyTo(pixels.AsSpan(((y * times) + copy) * wide));
            }
        }

        return new(pixels, picture.Width * times, picture.Height * times);
    }

    /// <summary>Draws every sample.</summary>
    /// <param name="look">The settings in use and the ones being tried.</param>
    /// <param name="token">Stops the drawing when newer choices replace it.</param>
    /// <returns>The pictures, or <see langword="null"/> when the window has closed.</returns>
    internal SettingsPictures? Draw(SettingsLook look, CancellationToken token)
    {
        lock (_gate)
        {
            if (_closed)
            {
                return null;
            }

            var document = _document ??= engine.OpenSettingsSample();
            var last = _last;
            SettingsPictures pictures = new(
                Compare(document, SharpnessDemonstration.Text, look, last, token),
                Compare(document, SharpnessDemonstration.Lines, look, last, token),
                Compare(document, SharpnessDemonstration.Pictures, look, last, token),
                last is not null && last.Look with { Now = look.Now } == look ? last.Pictures.Page : DrawColours(document, look, token));
            _last = new(look, pictures);
            return pictures;
        }
    }

    /// <summary>Gets the size a page is drawn at.</summary>
    /// <param name="document">The document.</param>
    /// <param name="page">The page.</param>
    /// <param name="scale">The pixels in a point.</param>
    /// <returns>The size.</returns>
    private static PixelSize SizeOf(IDocument document, int page, float scale)
    {
        var size = document.GetPageSize(page);
        return new((int)MathF.Round(size.Width * scale), (int)MathF.Round(size.Height * scale));
    }

    /// <summary>Draws a page whole, as screens show it.</summary>
    /// <param name="document">The document.</param>
    /// <param name="page">The page.</param>
    /// <param name="scale">The pixels in a point.</param>
    /// <param name="size">The size at that scale.</param>
    /// <param name="pixels">Receives the pixels.</param>
    private static void DrawPage(IDocument document, int page, float scale, PixelSize size, Span<byte> pixels) =>
        _ = document.Render(new(page, scale, PageRotation.None, 0, 0, RenderFlags.Annotations), new(pixels, size.Width, size.Height, size.Width * PixelBytes));

    /// <summary>Draws a sample with the sharpness in use and with the one being tried.</summary>
    /// <param name="document">The document.</param>
    /// <param name="sample">The sample.</param>
    /// <param name="look">The settings.</param>
    /// <param name="last">What was drawn last.</param>
    /// <param name="token">Stops the drawing.</param>
    /// <returns>The two pictures.</returns>
    private static SamplePair Compare(IDocument document, SharpnessDemonstration sample, SettingsLook look, SettingsDrawing? last, CancellationToken token)
    {
        var drawn = last?.Pictures.Of(sample) ?? default;
        var now = last?.Look.Now == look.Now ? drawn.Now : DrawSample(document, sample, look.Now, token);
        if (look.Chosen == look.Now)
        {
            return new(now, now);
        }

        return new(now, last?.Look.Chosen == look.Chosen ? drawn.Chosen : DrawSample(document, sample, look.Chosen, token));
    }

    /// <summary>Draws a sample with some sharpness, each pixel big enough to see.</summary>
    /// <param name="document">The document.</param>
    /// <param name="sample">The sample.</param>
    /// <param name="sharpness">The sharpness.</param>
    /// <param name="token">Stops the drawing.</param>
    /// <returns>The picture.</returns>
    private static PageImageSource DrawSample(IDocument document, SharpnessDemonstration sample, RenderSharpness sharpness, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        SetSharpness(document, sharpness);
        var size = SizeOf(document, (int)sample, ScreenScale);
        var pixels = ArrayPool<byte>.Shared.Rent(size.Bytes);
        try
        {
            DrawPage(document, (int)sample, ScreenScale, size, pixels.AsSpan(0, size.Bytes));
            return Magnify(new(pixels.AsMemory(0, size.Bytes), size.Width, size.Height), Magnification);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(pixels);
        }
    }

    /// <summary>Draws the page of colours in the paper and ink being tried, with its form field marked.</summary>
    /// <param name="document">The document.</param>
    /// <param name="look">The settings.</param>
    /// <param name="token">Stops the drawing.</param>
    /// <returns>The picture.</returns>
    private static PageImageSource DrawColours(IDocument document, SettingsLook look, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        SetSharpness(document, look.Chosen);
        if (DocumentFeature<IFormHighlight>.Get(document) is { } tinted)
        {
            tinted.Highlight = look.Highlight;
        }

        var size = SizeOf(document, ColoursPage, ColoursScale);
        var pixels = new byte[size.Bytes];
        DrawPage(document, ColoursPage, ColoursScale, size, pixels);
        PageToneValues.ToSheetTone(look.Tone).Apply(pixels);
        return new(pixels, size.Width, size.Height);
    }

    /// <summary>Has the document draw with some sharpness.</summary>
    /// <param name="document">The document.</param>
    /// <param name="sharpness">The sharpness.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void SetSharpness(IDocument document, RenderSharpness sharpness)
    {
        if (DocumentFeature<IRenderSharpness>.Get(document) is { } drawn)
        {
            drawn.Sharpness = sharpness;
        }
    }

    /// <summary>The size of a picture.</summary>
    /// <param name="Width">Its width in pixels.</param>
    /// <param name="Height">Its height in pixels.</param>
    private readonly record struct PixelSize(int Width, int Height)
    {
        /// <summary>Gets the bytes its pixels take.</summary>
        internal int Bytes => Width * Height * PixelBytes;
    }

    /// <summary>The pictures drawn for some settings.</summary>
    /// <param name="Look">The settings.</param>
    /// <param name="Pictures">The pictures.</param>
    private sealed record SettingsDrawing(SettingsLook Look, SettingsPictures Pictures);
}
