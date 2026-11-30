// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels;

/// <summary>Opens the local batch actions window.</summary>
public sealed partial class MainViewModel
{
    /// <summary>Gets the interaction that shows a local batch action.</summary>
    public Interaction<BatchActionsViewModel, RxVoid> BatchActionsInteraction { get; } = new();

    /// <summary>Lets the reader prepare and run a reusable action.</summary>
    /// <returns>A signal ending when the window closes.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> ShowBatchActions() => Signal.Using(
        () => new BatchActionsViewModel(_services),
        model => BatchActionsInteraction.Handle(model).ToSignal());
}
