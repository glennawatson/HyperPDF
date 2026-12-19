// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Presentation;
using HyperPresentation.Controls.Sheets;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Turns the way a page asks to appear in a presentation into the way the page view turns to it.</summary>
internal static class PageTurns
{
    /// <summary>Gets how the view turns for a presentation step.</summary>
    /// <param name="step">The step, or <see langword="null"/> when nothing is presented.</param>
    /// <returns>The turn, which takes no time without a step.</returns>
    internal static SheetTurn Of(PresentationStep? step) => step is not { } planned
        ? default
        : new(EffectOf(planned.Effect), planned.DurationSeconds) { Direction = planned.Direction, IsVertical = planned.Vertical, IsInward = planned.Inward, Scale = planned.Scale };

    /// <summary>Gets the view's name for an effect.</summary>
    /// <param name="effect">The effect.</param>
    /// <returns>The view's effect.</returns>
    private static SheetTurnEffect EffectOf(TransitionEffect effect) => effect switch
    {
        TransitionEffect.Fade => SheetTurnEffect.Fade,
        TransitionEffect.Wipe => SheetTurnEffect.Wipe,
        TransitionEffect.Split => SheetTurnEffect.Split,
        TransitionEffect.Box => SheetTurnEffect.Box,
        TransitionEffect.Slide => SheetTurnEffect.Slide,
        TransitionEffect.Blinds => SheetTurnEffect.Blinds,
        TransitionEffect.Dissolve => SheetTurnEffect.Dissolve,
        TransitionEffect.Glitter => SheetTurnEffect.Glitter,
        TransitionEffect.Push => SheetTurnEffect.Push,
        TransitionEffect.Cover => SheetTurnEffect.Cover,
        TransitionEffect.Uncover => SheetTurnEffect.Uncover,
        _ => SheetTurnEffect.None,
    };
}
