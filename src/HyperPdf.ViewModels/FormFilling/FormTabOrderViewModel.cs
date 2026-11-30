// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.FormFilling;

/// <summary>Previews and changes the form fields' keyboard order on one page.</summary>
[DebuggerDisplay("FormTabOrderViewModel: page {PageIndex}, {Stops.Count} fields")]
public sealed partial class FormTabOrderViewModel : ReactiveObject
{
    /// <summary>The widgets in the proposed focus order.</summary>
    private readonly List<FormTabStop> _stops;

    /// <summary>The text of each number on the page.</summary>
    private readonly string[] _numbers;

    /// <summary>Initializes a new instance of the <see cref="FormTabOrderViewModel"/> class.</summary>
    /// <param name="pageIndex">The page being reviewed.</param>
    /// <param name="stops">The widgets in their existing focus order.</param>
    internal FormTabOrderViewModel(int pageIndex, List<FormTabStop> stops)
    {
        PageIndex = pageIndex;
        _stops = stops;
        _numbers = new string[stops.Count];
        for (var i = 0; i < _numbers.Length; i++)
        {
            _numbers[i] = (i + 1).ToString(CultureInfo.CurrentCulture);
        }
    }

    /// <summary>Gets the zero-based page index.</summary>
    public int PageIndex { get; }

    /// <summary>Gets the widgets in the proposed order.</summary>
    public IReadOnlyList<FormTabStop> Stops => _stops;

    /// <summary>Gets the currently selected position.</summary>
    [Reactive]
    public partial int SelectedIndex { get; private set; } = -1;

    /// <summary>Gets a number that changes when the proposed order changes.</summary>
    [Reactive]
    public partial int Version { get; private set; }

    /// <summary>Gets the display number for a position.</summary>
    /// <param name="index">The zero-based position.</param>
    /// <returns>The number as drawn on the page.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public string Number(int index) => _numbers[index];

    /// <summary>Selects a field in the proposed order.</summary>
    /// <param name="index">The zero-based position.</param>
    public void Select(int index)
    {
        if ((uint)index < (uint)_stops.Count)
        {
            SelectedIndex = index;
        }
    }

    /// <summary>Moves the selected field one position earlier or later.</summary>
    /// <param name="offset">The distance to move.</param>
    public void Move(int offset)
    {
        var current = SelectedIndex;
        var next = current + offset;
        if ((uint)current >= (uint)_stops.Count || (uint)next >= (uint)_stops.Count)
        {
            return;
        }

        var moved = _stops[current];
        _stops.RemoveAt(current);
        _stops.Insert(next, moved);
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
}
