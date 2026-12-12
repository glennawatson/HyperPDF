// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPresentation.Core.Input;

namespace HyperPdf.Presentation.Tests;

/// <summary>Checks the arrow key steps.</summary>
public sealed class ScreenStepTests
{
    /// <summary>An arrow moves a whole step in its direction.</summary>
    /// <param name="key">The arrow.</param>
    /// <param name="x">The expected horizontal sign.</param>
    /// <param name="y">The expected vertical sign.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(Key.Left, -1, 0)]
    [Arguments(Key.Right, 1, 0)]
    [Arguments(Key.Up, 0, -1)]
    [Arguments(Key.Down, 0, 1)]
    public async Task ArrowMovesAWholeStep(Key key, int x, int y)
    {
        var step = ScreenStep.FromArrow(key, KeyModifiers.None);

        await Assert.That(step.X).IsEqualTo(x * SignatureMarkLayout.MoveStep);
        await Assert.That(step.Y).IsEqualTo(y * SignatureMarkLayout.MoveStep);
    }

    /// <summary>Shift makes the step fine.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ShiftMakesAFineStep()
    {
        var step = ScreenStep.FromArrow(Key.Right, KeyModifiers.Shift);

        await Assert.That(step.X).IsEqualTo(SignatureMarkLayout.FineMoveStep);
    }

    /// <summary>Other keys and other modifiers give no step.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task OtherKeysAndModifiersGiveNoStep()
    {
        await Assert.That(ScreenStep.FromArrow(Key.Enter, KeyModifiers.None).IsEmpty).IsTrue();
        await Assert.That(ScreenStep.FromArrow(Key.Left, KeyModifiers.Control).IsEmpty).IsTrue();
        await Assert.That(ScreenStep.FromArrow(Key.Left, KeyModifiers.Shift | KeyModifiers.Alt).IsEmpty).IsTrue();
    }
}
