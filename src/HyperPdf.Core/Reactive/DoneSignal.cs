// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.Core.Reactive;

/// <summary>A signal that gives one value and ends as soon as it is subscribed to, kept once so code run on every pointer move makes none.</summary>
public static class DoneSignal
{
    /// <summary>Gets the signal. It holds no state, so any number of subscribers can share it.</summary>
    public static IObservable<RxVoid> Instance { get; } = Signal.Return(RxVoid.Default);
}
