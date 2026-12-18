// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.FormFilling;

/// <summary>Previews and changes the form fields' keyboard order on one page.</summary>
[DebuggerDisplay("FormTabOrderViewModel: page {PageIndex}, {Stops.Count} fields")]
public sealed partial class FormTabOrderViewModel : ReactiveObject
{
    /// <summary>The widgets in the proposed focus order.</summary>
    private readonly ObservableCollection<FormTabStop> _stops;

    /// <summary>Initializes a new instance of the <see cref="FormTabOrderViewModel"/> class.</summary>
    /// <param name="pageIndex">The page being reviewed.</param>
    /// <param name="stops">The widgets in their existing focus order.</param>
    internal FormTabOrderViewModel(int pageIndex, List<FormTabStop> stops)
    {
        PageIndex = pageIndex;
        _stops = new(stops);
    }

    /// <summary>Gets the zero-based page index.</summary>
    public int PageIndex { get; }

    /// <summary>Gets the widgets in the proposed order. A move changes the collection, so a list showing it follows.</summary>
    public ReadOnlyObservableCollection<FormTabStop> Stops => field ??= new(_stops);

    /// <summary>Gets or sets the position of the chosen field, or -1 for none.</summary>
    [Reactive]
    public partial int SelectedIndex { get; set; } = -1;

    /// <summary>Gets a number that changes when the proposed order changes.</summary>
    [Reactive]
    public partial int Version { get; private set; }

    /// <summary>Moves the chosen field one position earlier or later.</summary>
    /// <param name="offset">The distance to move.</param>
    public void Move(int offset)
    {
        var current = SelectedIndex;
        var next = current + offset;
        if ((uint)current >= (uint)_stops.Count || (uint)next >= (uint)_stops.Count)
        {
            return;
        }

        _stops.Move(current, next);
        SelectedIndex = next;
        Version++;
    }

    /// <summary>Gets the existing widget indexes in the new order.</summary>
    /// <returns>The indexes to save.</returns>
    internal int[] ToOrder()
    {
        var order = new int[_stops.Count];
        for (var i = 0; i < order.Length; i++)
        {
            order[i] = _stops[i].WidgetIndex;
        }

        return order;
    }

    /// <summary>Moves the chosen field one place earlier.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void MoveEarlier() => Move(-1);

    /// <summary>Moves the chosen field one place later.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void MoveLater() => Move(1);
}
