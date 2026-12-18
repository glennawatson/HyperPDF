// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Platform;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels;

/// <summary>Takes one document off the recent list shown on the start page.</summary>
public sealed partial class MainViewModel
{
    /// <summary>Gets or sets the recent document chosen on the start page.</summary>
    [Reactive]
    public partial RecentDocument? SelectedRecent { get; set; }

    /// <summary>Gets whether a recent document is chosen.</summary>
    private IObservable<bool> HasSelectedRecent => this.WhenChanged(static main => main.SelectedRecent).Select(static recent => recent is not null);

    /// <summary>Forgets the recent document chosen.</summary>
    [ReactiveCommand(CanExecute = nameof(HasSelectedRecent))]
    private void RemoveSelectedRecent()
    {
        if (SelectedRecent is not { } recent)
        {
            return;
        }

        SelectedRecent = null;
        RemoveRecent(recent);
    }
}
