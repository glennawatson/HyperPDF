// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Presentation;
using HyperPdfLibrary.Features;
using HyperPresentation.Core.Layout;

namespace HyperPdf.Core.Tests.Presentation;

/// <summary>Checks the part of the page a reveal effect leaves covered.</summary>
public sealed class TransitionCurtainTests
{
    /// <summary>The width of the area the page fills.</summary>
    private const double Width = 400;

    /// <summary>The height of the area the page fills.</summary>
    private const double Height = 200;

    /// <summary>A run that started so long ago that it has finished.</summary>
    private const long LongAgoSeconds = 1000;

    /// <summary>Most of the width, for a wipe that has only just begun.</summary>
    private const double NearlyAll = 0.9;

    /// <summary>Hardly any opacity, for a fade that is over.</summary>
    private const double NearlyNone = 0.1;

    /// <summary>The rectangles a split opening out from the middle leaves.</summary>
    private const int TwoSides = 2;

    /// <summary>The rectangles of the frame a box growing out leaves.</summary>
    private const int FrameRectangles = 4;

    /// <summary>A few cells, which may already be open a moment after a dissolve starts.</summary>
    private const int FewCells = 6;

    /// <summary>The cells a dissolve is made of.</summary>
    private const int Cells = 192;

    /// <summary>Seconds a run has been playing, for a run whose length is twice this.</summary>
    private const long HalfwayAgoSeconds = 50;

    /// <summary>The length of that run in seconds.</summary>
    private const double WholeSeconds = 100;

    /// <summary>The strips blinds are made of.</summary>
    private const int Strips = 8;

    /// <summary>A run that has not started playing yet.</summary>
    private const double NotStarted = 0;

    /// <summary>The effect just started shows the whole area covered by a wipe, and one that is over shows none.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task WipeShrinksFromFullToNothing()
    {
        // A long effect, so a slow machine's delay between starting and measuring still leaves it at the start.
        var slow = Run(TransitionEffect.Wipe, 0, false, false, 0);
        var started = Get(slow with { Step = slow.Step with { DurationSeconds = LongAgoSeconds } });
        var over = Get(Run(TransitionEffect.Wipe, 0, false, false, -LongAgoSeconds));

        await Assert.That(started.Rectangles.Length).IsEqualTo(1);
        await Assert.That(started.Rectangles[0].Width).IsGreaterThan(Width * NearlyAll);
        await Assert.That(over.Rectangles.Length).IsEqualTo(1);
        await Assert.That(over.Rectangles[0].Width).IsLessThan(1);
    }

    /// <summary>A fade covers the whole area with an opacity that falls as it plays.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task FadeCoversTheAreaWithFallingOpacity()
    {
        var curtain = Get(Run(TransitionEffect.Fade, 0, false, false, -LongAgoSeconds));

        await Assert.That(curtain.Rectangles.Length).IsEqualTo(1);
        await Assert.That(curtain.Rectangles[0]).IsEqualTo(Area());
        await Assert.That(curtain.Opacity).IsLessThan(NearlyNone);
    }

    /// <summary>A split opening out leaves two sides covered, and one closing in leaves the middle.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task SplitLeavesTwoSidesOrTheMiddle()
    {
        var outward = Get(Run(TransitionEffect.Split, 0, true, false, 0));
        var inward = Get(Run(TransitionEffect.Split, 0, true, true, 0));

        await Assert.That(outward.Rectangles.Length).IsEqualTo(TwoSides);
        await Assert.That(inward.Rectangles.Length).IsEqualTo(1);
    }

    /// <summary>A box growing out leaves the frame around it, which is four rectangles, and one shrinking in leaves one.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task BoxLeavesAFrameOrABox()
    {
        var outward = Get(Run(TransitionEffect.Box, 0, false, false, 0));
        var inward = Get(Run(TransitionEffect.Box, 0, false, true, 0));

        await Assert.That(outward.Rectangles.Length).IsEqualTo(FrameRectangles);
        await Assert.That(inward.Rectangles.Length).IsEqualTo(1);
    }

    /// <summary>Blinds cover a strip each, and every strip is more open as the effect plays.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task BlindsLeaveEveryStripPartlyCovered()
    {
        var slow = Run(TransitionEffect.Blinds, 0, false, false, 0);
        var started = Get(slow with { Step = slow.Step with { DurationSeconds = LongAgoSeconds } });
        var over = Get(Run(TransitionEffect.Blinds, 0, false, false, -LongAgoSeconds));
        var columns = Get(Run(TransitionEffect.Blinds, 0, true, false, 0));

        await Assert.That(started.Rectangles.Length).IsEqualTo(Strips);
        await Assert.That(started.Rectangles[0].Height).IsGreaterThan(Height / Strips * NearlyAll);
        await Assert.That(over.Rectangles[0].Height).IsLessThan(1);
        await Assert.That(columns.Rectangles[0].Height).IsEqualTo(Height);
    }

    /// <summary>A dissolve and a glitter start with the whole page covered in cells and end with none, and a glitter opens the top left first.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task DissolveAndGlitterOpenCellByCell()
    {
        var dissolve = Run(TransitionEffect.Dissolve, 0, false, false, 0);
        var started = Get(dissolve with { Step = dissolve.Step with { DurationSeconds = LongAgoSeconds } });
        var over = Get(Run(TransitionEffect.Dissolve, 0, false, false, -LongAgoSeconds));
        var glitter = Run(TransitionEffect.Glitter, 0, false, false, -HalfwayAgoSeconds);
        var midway = Get(glitter with { Step = glitter.Step with { DurationSeconds = WholeSeconds } });

        await Assert.That(started.Rectangles.Length).IsGreaterThan(Cells - FewCells);
        await Assert.That(over.Rectangles.Length).IsEqualTo(0);
        await Assert.That(midway.Rectangles.Length).IsBetween(1, Cells - 1);
        await Assert.That(Array.Exists(midway.Rectangles, static cell => cell.X < 1 && cell.Y < 1)).IsFalse();
    }

    /// <summary>A slide covers nothing, as it moves the page itself, and the page is far from its place when it starts and in it when it ends.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task SlideMovesThePageAndCoversNothing()
    {
        var started = TransitionTiming.GetSlideOffset(0, 0, Width, Height);
        var finished = TransitionTiming.GetSlideOffset(0, 1, Width, Height);

        await Assert.That(Get(Run(TransitionEffect.Slide, 0, false, false, 0)).Rectangles.Length).IsEqualTo(0);
        await Assert.That(Math.Abs(started.X)).IsEqualTo(Width);
        await Assert.That(finished.X).IsEqualTo(0);
        await Assert.That(finished.Y).IsEqualTo(0);
    }

    /// <summary>No effect, or a run that is not playing, has no curtain.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task SomeRunsHaveNoCurtain()
    {
        var stopped = Run(TransitionEffect.Wipe, 0, false, false, 0) with { IsRunning = false };

        await Assert.That(Get(Run(TransitionEffect.None, 0, false, false, 0)).Rectangles.Length).IsEqualTo(0);
        await Assert.That(Get(stopped).Rectangles.Length).IsEqualTo(0);
    }

    /// <summary>Too little room for the rectangles gives no curtain.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task TooLittleRoomGivesNoCurtain() =>
        await Assert.That(CountInto(new LayoutRect[1])).IsEqualTo(0);

    /// <summary>Starting a run for a page with no effect, or none at all, does not play.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task NoEffectStartsNoRun()
    {
        var none = TransitionRun.Start(Step(TransitionEffect.None, 0, false, false), Stopwatch.GetTimestamp());
        var absent = TransitionRun.Start(null, Stopwatch.GetTimestamp());
        var wipe = TransitionRun.Start(Step(TransitionEffect.Wipe, 0, false, false), Stopwatch.GetTimestamp());

        await Assert.That(none.IsRunning).IsFalse();
        await Assert.That(absent.IsRunning).IsFalse();
        await Assert.That(wipe.IsRunning).IsTrue();
        await Assert.That(wipe.Progress).IsGreaterThanOrEqualTo(NotStarted);
    }

    /// <summary>Makes the area the page fills.</summary>
    /// <returns>The area.</returns>
    private static LayoutRect Area() => new(0, 0, Width, Height);

    /// <summary>Asks for the curtain of a run.</summary>
    /// <param name="run">The run.</param>
    /// <returns>The covered rectangles and their opacity.</returns>
    private static Curtain Get(in TransitionRun run)
    {
        var buffer = new LayoutRect[TransitionCurtain.MaxRectangles];
        var count = TransitionCurtain.GetRectangles(run, Area(), buffer, out var opacity);
        return new(buffer[..count], opacity);
    }

    /// <summary>Asks for the curtain of a wipe into a buffer of a given size.</summary>
    /// <param name="buffer">The buffer.</param>
    /// <returns>How many rectangles were written.</returns>
    private static int CountInto(LayoutRect[] buffer) =>
        TransitionCurtain.GetRectangles(Run(TransitionEffect.Wipe, 0, false, false, 0), Area(), buffer, out _);

    /// <summary>Makes a run of an effect that started a number of seconds ago.</summary>
    /// <param name="effect">The effect.</param>
    /// <param name="direction">The direction in degrees.</param>
    /// <param name="vertical">Whether a split runs vertically.</param>
    /// <param name="inward">Whether the effect moves inwards.</param>
    /// <param name="startedSeconds">The seconds after now it started; negative for the past.</param>
    /// <returns>The run.</returns>
    private static TransitionRun Run(TransitionEffect effect, int direction, bool vertical, bool inward, long startedSeconds) =>
        new(true, Step(effect, direction, vertical, inward), Stopwatch.GetTimestamp() + (Stopwatch.Frequency * startedSeconds));

    /// <summary>Makes a step of an effect.</summary>
    /// <param name="effect">The effect.</param>
    /// <param name="direction">The direction in degrees.</param>
    /// <param name="vertical">Whether a split runs vertically.</param>
    /// <param name="inward">Whether the effect moves inwards.</param>
    /// <returns>The step.</returns>
    private static PresentationStep Step(TransitionEffect effect, int direction, bool vertical, bool inward) =>
        new(1, PdfTransitionStyle.Wipe, effect, 1, vertical, inward, direction, false, null);

    /// <summary>The rectangles a curtain covers and how opaque they are.</summary>
    /// <param name="Rectangles">The covered rectangles.</param>
    /// <param name="Opacity">The opacity.</param>
    private readonly record struct Curtain(LayoutRect[] Rectangles, double Opacity);
}
