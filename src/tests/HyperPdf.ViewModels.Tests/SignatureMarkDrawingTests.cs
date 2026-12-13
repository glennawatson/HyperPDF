// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Numerics;
using CsCheck;
using HyperPdf.Core.Annotations;
using ReactiveUI.Primitives;
using PadStroke = HyperPresentation.Controls.Elements.InkStroke;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks the signature window against what the drawing pad gives it.</summary>
public sealed class SignatureMarkDrawingTests
{
    /// <summary>The most strokes in a case.</summary>
    private const int MostStrokes = 6;

    /// <summary>The most points in a stroke.</summary>
    private const int MostPoints = 12;

    /// <summary>The pad's side in pixels.</summary>
    private const float PadSide = 400;

    /// <summary>The number of cases.</summary>
    private const int Cases = 200;

    /// <summary>Gets a stroke of one point or more anywhere on the pad.</summary>
    private static Gen<PadStroke> Strokes { get; } =
        Gen.Select(Gen.Single[0, PadSide], Gen.Single[0, PadSide], static (x, y) => new Vector2(x, y)).Array[1, MostPoints].Select(static points => new PadStroke(points));

    /// <summary>Verifies that every stroke drawn is kept for the pad, makes the mark a drawn one, and that clearing starts again.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task DrawnStrokes_MakeADrawnMarkUntilCleared()
    {
        var checkedCases = 0;
        Strokes.Array[1, MostStrokes].Sample(
            strokes =>
            {
                _ = Interlocked.Increment(ref checkedCases);
                return Holds(strokes);
            },
            iter: Cases);

        await Assert.That(checkedCases).IsGreaterThanOrEqualTo(Cases);
    }

    /// <summary>Runs one case.</summary>
    /// <param name="strokes">The strokes the pad gives.</param>
    /// <returns>Whether the window matched them.</returns>
    private static bool Holds(PadStroke[] strokes)
    {
        using var window = new SignatureMarkViewModel(SignatureMarkKind.Signature, null, static _ => null);
        foreach (var stroke in strokes)
        {
            window.Draw(stroke);
        }

        var drawn = window.Strokes.SequenceEqual(strokes) && window.IsDrawn && window.Result is { Style: SignatureMarkStyle.Drawn };
        using var cleared = window.ClearDrawingCommand.Execute().SubscribeSafe(static _ => { });
        return drawn && window.Strokes.Count == 0 && window.Drawing is null;
    }
}
