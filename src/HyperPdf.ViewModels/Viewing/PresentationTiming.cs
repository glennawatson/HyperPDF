// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Presentation;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Extensions;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Times the pages of a presentation.</summary>
internal static class PresentationTiming
{
    /// <summary>Waits the time a step's page asked to stay, or never when it asked for none.</summary>
    /// <param name="step">The step.</param>
    /// <returns>A stream that ticks once when the wait is over.</returns>
    internal static IObservable<RxVoid> WaitForAdvance(PresentationStep? step) =>
        step?.AdvanceAfterSeconds is { } seconds ? Signal.Timer(TimeSpan.FromSeconds(seconds), RxSchedulers.MainThreadScheduler).AsSignal() : Signal.Never<RxVoid>();
}
