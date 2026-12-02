// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Rendering;
using HyperPdf.Rendering.Cpu;
using HyperPdf.Windowing.Rendering;

namespace HyperPdf.Windowing.Tests;

/// <summary>
/// Checks that a CPU frame drawn only where its draws changed from the frame before shows exactly what drawing it whole shows: a
/// page, bars kept between frames, a see-through shade over the window and a clipped dialog, while one thing in it changes.
/// </summary>
public sealed class CpuChangedAreaTests
{
    /// <summary>The frame's width in pixels.</summary>
    private const int Width = 64;

    /// <summary>The frame's height in pixels.</summary>
    private const int Height = 48;

    /// <summary>The height of the bar.</summary>
    private const int BarHeight = 8;

    /// <summary>The side of the page picture before it is scaled.</summary>
    private const int PageSize = 16;

    /// <summary>The side of the text picture.</summary>
    private const int TextSize = 6;

    /// <summary>The frames drawn.</summary>
    private const int Frames = 6;

    /// <summary>The frame at which something changes.</summary>
    private const int ChangeAt = 3;

    /// <summary>The colour behind the page.</summary>
    private const uint Canvas = 0xFF303030;

    /// <summary>The colour the window is cleared to when the clear changes.</summary>
    private const uint OtherCanvas = 0xFF404040;

    /// <summary>The opaque colour of the bar.</summary>
    private const uint Bar = 0xFFE0E0E0;

    /// <summary>The see-through mark on the bar.</summary>
    private const uint Highlight = 0x403060C0;

    /// <summary>The see-through shade over the window behind a dialog.</summary>
    private const uint Shade = 0x80000000;

    /// <summary>The opaque colour of the dialog.</summary>
    private const uint Dialog = 0xFFF5F5F5;

    /// <summary>The opaque colour of the text box.</summary>
    private const uint Field = 0xFFFFFFFF;

    /// <summary>The colour of the text box once it is chosen.</summary>
    private const uint ChosenField = 0xFFFFF0C0;

    /// <summary>The byte the page picture's channels hold first.</summary>
    private const byte FirstInk = 0x30;

    /// <summary>The byte the page picture's channels hold after it is written again.</summary>
    private const byte SecondInk = 0x90;

    /// <summary>The alpha of the text picture, which lets the box show through.</summary>
    private const byte TextAlpha = 0x80;

    /// <summary>The bytes of one pixel.</summary>
    private const int BytesPerPixel = 4;

    /// <summary>The offset of the alpha byte in a pixel.</summary>
    private const int AlphaOffset = 3;

    /// <summary>The left and top of the dialog's clip.</summary>
    private const int ClipAt = 10;

    /// <summary>The width of the dialog's clip.</summary>
    private const int ClipWidth = 40;

    /// <summary>The height of the dialog's clip.</summary>
    private const int ClipHeight = 30;

    /// <summary>The left of the text box.</summary>
    private const int FieldLeft = 16;

    /// <summary>The top of the text box.</summary>
    private const int FieldTop = 20;

    /// <summary>The width of the text box.</summary>
    private const int FieldWidth = 20;

    /// <summary>How far the text box or the mark moves when it moves.</summary>
    private const int Move = 9;

    /// <summary>How far the clip moves when it moves.</summary>
    private const int ClipMove = 2;

    /// <summary>The top of the page.</summary>
    private const int PageTop = 10;

    /// <summary>The width of the page once it is scaled.</summary>
    private const int PageWidth = 33;

    /// <summary>The height of the page once it is scaled.</summary>
    private const int PageHeight = 27;

    /// <summary>The number of shades the stripes of the page take in turn.</summary>
    private const int Stripes = 2;

    /// <summary>What changes part way through the frames.</summary>
    public enum Change
    {
        /// <summary>Nothing changes.</summary>
        None = 0,

        /// <summary>The text box takes another colour.</summary>
        FieldColour = 1,

        /// <summary>The text box and its text move.</summary>
        FieldMoved = 2,

        /// <summary>The page picture is written again with other pixels.</summary>
        PageWritten = 3,

        /// <summary>The mark on the bar moves, inside the group kept between frames.</summary>
        HighlightMoved = 4,

        /// <summary>The dialog's clip moves, so the frame is drawn whole.</summary>
        ClipMoved = 5,

        /// <summary>The window is cleared to another colour, so the frame is drawn whole.</summary>
        ClearChanged = 6,
    }

    /// <summary>Every frame is the frame drawing it whole gives, whatever changes in it.</summary>
    /// <param name="change">What changes part way through.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(Change.None)]
    [Arguments(Change.FieldColour)]
    [Arguments(Change.FieldMoved)]
    [Arguments(Change.PageWritten)]
    [Arguments(Change.HighlightMoved)]
    [Arguments(Change.ClipMoved)]
    [Arguments(Change.ClearChanged)]
    public async Task ChangedAreaLooksLikeAWholeFrame(Change change)
    {
        using var changing = NewBackend();
        using var whole = NewBackend();
        using var page = NewPage(changing);
        using var wholePage = NewPage(whole);
        using var text = NewText(changing);
        using var wholeText = NewText(whole);
        var differences = 0;
        for (var frame = 0; frame < Frames; frame++)
        {
            var changed = frame >= ChangeAt ? change : Change.None;
            if (frame == ChangeAt && change == Change.PageWritten)
            {
                FillPage(page, SecondInk);
                FillPage(wholePage, SecondInk);
            }

            using (var pass = changing.BeginFrame())
            {
                DrawScene(pass, page, text, changed);
            }

            // The other backend is given another frame in between, so it draws every frame whole.
            using (var pass = whole.BeginFrame())
            {
                pass.Clear(Bar);
            }

            using (var pass = whole.BeginFrame())
            {
                DrawScene(pass, wholePage, wholeText, changed);
            }

            differences += CountDifferences(changing.FramePixels, whole.FramePixels);
        }

        await Assert.That(differences).IsEqualTo(0);
        await Assert.That(whole.ChangedAreaFrames).IsEqualTo(0);
    }

    /// <summary>A frame where only a small part changes is drawn there alone, and one that changes the clip or the clear is drawn whole.</summary>
    /// <param name="change">What changes part way through.</param>
    /// <param name="expected">Whether the frame that changes is drawn only where it changed.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(Change.FieldColour, true)]
    [Arguments(Change.FieldMoved, true)]
    [Arguments(Change.PageWritten, true)]
    [Arguments(Change.HighlightMoved, true)]
    [Arguments(Change.ClipMoved, false)]
    [Arguments(Change.ClearChanged, false)]
    public async Task OnlyAFrameThatKeepsItsClearAndClipIsDrawnInPart(Change change, bool expected)
    {
        using var backend = NewBackend();
        using var page = NewPage(backend);
        using var text = NewText(backend);
        using (var pass = backend.BeginFrame())
        {
            DrawScene(pass, page, text, Change.None);
        }

        if (change == Change.PageWritten)
        {
            FillPage(page, SecondInk);
        }

        using (var pass = backend.BeginFrame())
        {
            DrawScene(pass, page, text, change);
        }

        await Assert.That(backend.ChangedAreaFrames > 0).IsEqualTo(expected);
    }

    /// <summary>Draws the scene: a page, a bar kept between frames, a shade over everything and a clipped dialog with a text box.</summary>
    /// <param name="pass">The frame pass.</param>
    /// <param name="page">The page picture.</param>
    /// <param name="text">The text picture.</param>
    /// <param name="change">What is changed.</param>
    private static void DrawScene(IFramePass pass, IRenderSurface page, IRenderSurface text, Change change)
    {
        pass.Clear(change == Change.ClearChanged ? OtherCanvas : Canvas);
        pass.DrawSurface(page, new(BarHeight, PageTop, PageWidth, PageHeight), true);
        DrawBar(pass, change == Change.HighlightMoved);
        pass.FillRect(new(0, 0, Width, Height), Shade);
        var clipAt = change == Change.ClipMoved ? ClipAt - ClipMove : ClipAt;
        pass.SetClip(new(clipAt, clipAt, ClipWidth, ClipHeight));
        pass.FillRect(new(0, 0, Width, Height), Dialog);
        var left = change == Change.FieldMoved ? FieldLeft + Move : FieldLeft;
        pass.FillRect(new(left, FieldTop, FieldWidth, BarHeight), change == Change.FieldColour ? ChosenField : Field);
        pass.DrawSurface(text, new(left + 1, FieldTop + 1, TextSize, TextSize), false);
        pass.ClearClip();
    }

    /// <summary>Draws the bar as the window draws its controls: a trial first, and for real when the kept pixels do not match.</summary>
    /// <param name="pass">The frame pass.</param>
    /// <param name="moved">Whether the mark is in its second place.</param>
    private static void DrawBar(IFramePass pass, bool moved)
    {
        if (pass.BeginKeptTrial())
        {
            DrawBarDraws(pass, moved);
            if (pass.EndKeptTrial())
            {
                return;
            }
        }

        pass.BeginKeptGroup();
        DrawBarDraws(pass, moved);
        pass.EndKeptGroup();
    }

    /// <summary>Draws the bar and the see-through mark on it.</summary>
    /// <param name="pass">The frame pass.</param>
    /// <param name="moved">Whether the mark is in its second place.</param>
    private static void DrawBarDraws(IFramePass pass, bool moved)
    {
        pass.FillRect(new(0, 0, Width, BarHeight), Bar);
        pass.FillRect(new(moved ? Move + Move : Move, 0, Move, BarHeight), Highlight);
    }

    /// <summary>Makes a backend with a frame.</summary>
    /// <returns>The backend.</returns>
    private static CpuRenderBackend NewBackend()
    {
        var backend = new CpuRenderBackend(static (_, _, _) => { });
        backend.Resize(new(Width, Height));
        return backend;
    }

    /// <summary>Makes an opaque page picture with a pattern, so scaling it smoothly blends neighbours.</summary>
    /// <param name="backend">The backend that draws it.</param>
    /// <returns>The picture.</returns>
    private static IRenderSurface NewPage(CpuRenderBackend backend)
    {
        var picture = backend.Surfaces.Create(PageSize, PageSize);
        FillPage(picture, FirstInk);
        return picture;
    }

    /// <summary>Writes a page picture's pixels: stripes of two shades, every pixel opaque.</summary>
    /// <param name="picture">The picture.</param>
    /// <param name="ink">The byte the darker stripes hold.</param>
    private static void FillPage(IRenderSurface picture, byte ink) =>
        _ = picture.Write(ink, static (target, in value) =>
        {
            var pixels = target.Pixels;
            for (var i = 0; i < pixels.Length; i += BytesPerPixel)
            {
                var shade = (i / BytesPerPixel) % Stripes == 0 ? value : byte.MaxValue;
                pixels.Slice(i, AlphaOffset).Fill(shade);
                pixels[i + AlphaOffset] = byte.MaxValue;
            }

            return true;
        });

    /// <summary>Makes a see-through text picture.</summary>
    /// <param name="backend">The backend that draws it.</param>
    /// <returns>The picture.</returns>
    private static IRenderSurface NewText(CpuRenderBackend backend)
    {
        var picture = backend.Surfaces.Create(TextSize, TextSize);
        _ = picture.Write(0, static (target, in _) =>
        {
            target.Pixels.Clear();
            for (var i = AlphaOffset; i < target.Pixels.Length; i += BytesPerPixel)
            {
                target.Pixels[i] = TextAlpha;
            }

            return true;
        });
        return picture;
    }

    /// <summary>Counts the bytes that differ between two frames.</summary>
    /// <param name="first">One frame.</param>
    /// <param name="second">The other.</param>
    /// <returns>The number of bytes that differ.</returns>
    private static int CountDifferences(ReadOnlySpan<byte> first, ReadOnlySpan<byte> second)
    {
        var differences = 0;
        for (var i = 0; i < first.Length; i++)
        {
            if (first[i] != second[i])
            {
                differences++;
            }
        }

        return differences;
    }
}
