// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using HyperPresentation.Core.Rendering;
using PackageRuns = HyperPresentation.Text.TextRuns;
using TextRun = HyperPresentation.Text.TextRun;

namespace HyperPdf.Viewer.Text;

/// <summary>Measures viewer labels and remembers text shortened for a particular control width.</summary>
[DebuggerDisplay("TextRuns: {_fits.Count} fitted labels")]
public sealed class TextRuns : IDisposable
{
    /// <summary>Maximum number of fitted labels retained per window.</summary>
    private const int Capacity = 768;

    /// <summary>The window's shared font and glyph surfaces.</summary>
    private readonly PackageRuns _runs;

    /// <summary>Labels shortened to a control's available width.</summary>
    private readonly Dictionary<TextFitKey, string> _fits = [];

    /// <summary>Initializes a new instance of the <see cref="TextRuns"/> class.</summary>
    /// <param name="surfaces">The surfaces of the render backend that draws the window.</param>
    public TextRuns(IRenderSurfaceFactory surfaces) => _runs = new(surfaces);

    /// <summary>Measures a piece of text without drawing it.</summary>
    /// <param name="text">The text.</param>
    /// <param name="style">How it looks.</param>
    /// <returns>The width in device pixels.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int Measure(ReadOnlySpan<char> text, TextStyle style) => _runs.Measure(text, style.Font);

    /// <summary>Gets the height of a line of text.</summary>
    /// <param name="style">How the text looks.</param>
    /// <returns>The height in device pixels.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int LineHeight(TextStyle style) => _runs.LineHeight(style.Font);

    /// <summary>Gets a piece of text as a surface, drawing it the first time it is asked for.</summary>
    /// <param name="text">The text.</param>
    /// <param name="style">How it looks.</param>
    /// <returns>The drawn text.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public TextRun Get(string text, TextStyle style) => _runs.Get(text, style.Font, style.Color);

    /// <summary>Measures a whole piece of text, keeping the width so the next layout that shows the same text does not measure it again.</summary>
    /// <param name="text">The text.</param>
    /// <param name="style">How it looks.</param>
    /// <returns>The width in device pixels.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int Width(string text, TextStyle style) => _runs.Width(text, style.Font);

    /// <inheritdoc/>
    public void Dispose()
    {
        _fits.Clear();
        _runs.Dispose();
    }

    /// <summary>Finds text that was cut short to fit a width before.</summary>
    /// <param name="text">The whole text.</param>
    /// <param name="style">How it looks.</param>
    /// <param name="width">The width it must fit, in device pixels.</param>
    /// <returns>The cut text, or <see langword="null"/> when this text has not been cut to this width.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal string? FindFit(string text, TextStyle style, int width) => _fits.GetValueOrDefault(new(text, style, width));

    /// <summary>Keeps text cut short to fit a width, so the next layout does not cut it again.</summary>
    /// <param name="text">The whole text.</param>
    /// <param name="style">How it looks.</param>
    /// <param name="width">The width it fits.</param>
    /// <param name="fitted">The text as cut.</param>
    /// <returns>The text kept.</returns>
    internal string KeepFit(string text, TextStyle style, int width, string fitted)
    {
        if (_fits.Count >= Capacity)
        {
            _fits.Clear();
        }

        _fits[new(text, style, width)] = fitted;
        return fitted;
    }
}
