// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using BenchmarkDotNet.Attributes;
using HyperPdf.Core.Forms;
using HyperPdf.Core.Rendering;
using HyperPdf.Engine;
using HyperPdf.ViewModels.Preferences;

namespace HyperPdf.Benchmarks;

/// <summary>Measures drawing the sample pages of Preferences after a choice, which decides how quickly a sample follows the pointer.</summary>
public class SettingsSampleBenchmarks
{
    /// <summary>Settings as a new install has them.</summary>
    private static readonly SettingsLook Plain = new(RenderSharpness.Default, RenderSharpness.Default, FormHighlight.Default, PageTone.None);

    /// <summary>The same with another paper and ink.</summary>
    private static readonly SettingsLook Toned = Plain with { Tone = new(0xFF1D2B3A, 0xFFF5E6C8) };

    /// <summary>The same with other text edges.</summary>
    private static readonly SettingsLook Sharp = Plain with { Chosen = RenderSharpness.Default with { TextEdges = TextEdgeChoice.Sharp } };

    /// <summary>The samples.</summary>
    private SettingsSample _sample = null!;

    /// <summary>Whether the last look drawn was the plain one.</summary>
    private bool _plain;

    /// <summary>Opens the sample document and draws it once.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _sample = new(new HyperPdfEngine());
        _ = _sample.Draw(Plain, CancellationToken.None);
    }

    /// <summary>Closes the sample document.</summary>
    [GlobalCleanup]
    public void Cleanup() => _sample.Dispose();

    /// <summary>Draws after the page colours changed.</summary>
    /// <returns>The width of the page of colours.</returns>
    [Benchmark]
    public int ChangeColours() => Draw(Toned);

    /// <summary>Draws after a sharpness choice changed.</summary>
    /// <returns>The width of the page of colours.</returns>
    [Benchmark]
    public int ChangeSharpness() => Draw(Sharp);

    /// <summary>Draws one look and the plain one in turn.</summary>
    /// <param name="look">The look.</param>
    /// <returns>The width of the page of colours.</returns>
    private int Draw(SettingsLook look)
    {
        _plain = !_plain;
        return _sample.Draw(_plain ? look : Plain, CancellationToken.None)!.Page.Width;
    }
}
