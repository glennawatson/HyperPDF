// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using SkiaSharp;

namespace HyperPdfLibrary.Rendering;

/// <summary>Owns one drawing session's reusable pixel wrappers and grayscale paint.</summary>
internal sealed class RenderSurface : IDisposable
{
    /// <summary>The weight of red in luminance.</summary>
    private const float LumaRed = 0.299F;

    /// <summary>The weight of green in luminance.</summary>
    private const float LumaGreen = 0.587F;

    /// <summary>The weight of blue in luminance.</summary>
    private const float LumaBlue = 0.114F;

    /// <summary>The grayscale paint, made the first time a grayscale page is drawn.</summary>
    private SKPaint? _grayPaint;

    /// <summary>Initializes a new instance of the <see cref="RenderSurface"/> class.</summary>
    internal RenderSurface()
    {
        Bitmap = new();
        Pixmap = new();
        Canvas = new(Bitmap);
    }

    /// <summary>Gets the bitmap that borrows the pinned target.</summary>
    internal SKBitmap Bitmap { get; }

    /// <summary>Gets the reusable pixel description.</summary>
    internal SKPixmap Pixmap { get; }

    /// <summary>Gets the reusable canvas wrapper.</summary>
    internal BorrowedPixelCanvas Canvas { get; }

    /// <summary>Gets the paint that renders a layer in grayscale; a colour page never makes it.</summary>
    internal SKPaint GrayPaint => _grayPaint ??= CreateGrayPaint();

    /// <summary>Gets or sets a value indicating whether the holder has been disposed.</summary>
    internal bool IsDisposed { get; set; }

    /// <summary>Creates a grayscale paint without allocating caller-buffer drawing wrappers.</summary>
    /// <returns>The owned paint.</returns>
    internal static SKPaint CreateGrayPaint()
    {
        ReadOnlySpan<float> gray =
        [
            LumaRed, LumaGreen, LumaBlue, 0, 0,
            LumaRed, LumaGreen, LumaBlue, 0, 0,
            LumaRed, LumaGreen, LumaBlue, 0, 0,
            0, 0, 0, 1, 0,
        ];
        return new() { ColorFilter = SKColorFilter.CreateColorMatrix(gray) };
    }

    /// <summary>Disposes the grayscale paint when one was made.</summary>
    internal void DisposeGrayPaint()
    {
        _grayPaint?.Dispose();
        _grayPaint = null;
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    void IDisposable.Dispose() => BorrowedPixelDrawing.Close(this);
}
