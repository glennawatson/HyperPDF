// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using BenchmarkDotNet.Attributes;
using HyperPdf.Core.Navigation;

namespace HyperPdf.Benchmarks;

/// <summary>Measures one auto-scroll frame, smooth and stepped. Auto-scroll runs every frame, so its step must not allocate.</summary>
public class AutoScrollBenchmarks
{
    /// <summary>One frame at 60 frames per second.</summary>
    private const double Frame = 1D / 60D;

    /// <summary>The auto-scroll sums.</summary>
    private readonly AutoScroller _scroller = new();

    /// <summary>Moves smooth auto-scroll on one frame.</summary>
    /// <returns>The distance.</returns>
    [Benchmark]
    public double SmoothAutoScrollFrame() => _scroller.Advance(Frame, AutoScroller.DefaultSpeed, stepByLine: false);

    /// <summary>Moves stepped auto-scroll, for reduced motion, on one frame.</summary>
    /// <returns>The distance.</returns>
    [Benchmark]
    public double SteppedAutoScrollFrame() => _scroller.Advance(Frame, AutoScroller.DefaultSpeed, stepByLine: true);
}
