// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using BenchmarkDotNet.Attributes;
using HyperPdf.Core.Presentation;
using HyperPdfLibrary.Features;
using HyperPresentation.Core.Layout;

namespace HyperPdf.Benchmarks;

/// <summary>Measures the maths a page transition runs on every frame.</summary>
public class PageTransitionBenchmarks
{
    /// <summary>The frames in a wheel zoom or a page transition.</summary>
    private const int Frames = 30;

    /// <summary>The seconds a page transition takes.</summary>
    private const double TransitionSeconds = 1;

    /// <summary>The share of a second a reveal has played.</summary>
    private const int HalfASecond = 2;

    /// <summary>The width of the area the curtain covers.</summary>
    private const double CurtainWidth = 1200;

    /// <summary>The height of the area the curtain covers.</summary>
    private const double CurtainHeight = 800;

    /// <summary>The rectangles a curtain is written into.</summary>
    private readonly LayoutRect[] _curtain = new LayoutRect[TransitionCurtain.MaxRectangles];

    /// <summary>A reveal of each effect, each half way through.</summary>
    private TransitionRun[] _reveals = [];

    /// <summary>Makes the reveals.</summary>
    [GlobalSetup]
    public void Setup() => _reveals = CreateReveals();

    /// <summary>Works out the progress of every frame of a page transition.</summary>
    /// <returns>The last progress.</returns>
    [Benchmark]
    public double TransitionFrames()
    {
        var progress = 0.0;
        for (var frame = 1; frame <= Frames; frame++)
        {
            progress = TransitionTiming.GetProgress(TransitionSeconds, frame / (double)Frames);
        }

        return progress;
    }

    /// <summary>Works out the curtain of every reveal effect half way through, as every frame of a transition does.</summary>
    /// <returns>How many rectangles all the curtains are made of.</returns>
    [Benchmark]
    public int CurtainRectangles()
    {
        var area = new LayoutRect(0, 0, CurtainWidth, CurtainHeight);
        var count = 0;
        foreach (var reveal in _reveals)
        {
            count += TransitionCurtain.GetRectangles(reveal, area, _curtain, out _);
        }

        return count;
    }

    /// <summary>Makes a reveal of each effect, half way through.</summary>
    /// <returns>The reveals.</returns>
    private static TransitionRun[] CreateReveals() =>
    [
        Reveal(TransitionEffect.Fade, false),
        Reveal(TransitionEffect.Wipe, false),
        Reveal(TransitionEffect.Split, false),
        Reveal(TransitionEffect.Split, true),
        Reveal(TransitionEffect.Box, false),
        Reveal(TransitionEffect.Box, true),
        Reveal(TransitionEffect.Blinds, false),
    ];

    /// <summary>Makes a reveal that is partly played.</summary>
    /// <param name="effect">The effect.</param>
    /// <param name="flag">Whether it moves inward and runs vertically.</param>
    /// <returns>The run.</returns>
    private static TransitionRun Reveal(TransitionEffect effect, bool flag) =>
        new(true, new(1, PdfTransitionStyle.Wipe, effect, 1, flag, flag, 0, false, null), Stopwatch.GetTimestamp() - (Stopwatch.Frequency / HalfASecond));
}
