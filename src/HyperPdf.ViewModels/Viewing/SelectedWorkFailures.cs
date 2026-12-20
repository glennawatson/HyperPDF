// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Reports work that failed while a tab was selected.</summary>
internal static class SelectedWorkFailures
{
    /// <summary>Shows an error from loading the selected tab; a load that was cancelled because the tab was deselected is not one.</summary>
    /// <param name="error">The failure.</param>
    /// <returns>A signal that ends at once.</returns>
    internal static IObservable<RxVoid> LoadFailed(Exception error)
    {
        if (error is not OperationCanceledException)
        {
            ErrorTrace.Write(error);
        }

        return Signal.Return(RxVoid.Default);
    }
}
