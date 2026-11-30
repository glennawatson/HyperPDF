// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Forms.Detection;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.FormFilling;

/// <summary>Reviews the blank areas that can become fillable fields in the current page.</summary>
[DebuggerDisplay("DetectedFormFieldsViewModel: page {PageIndex}, {SelectedCount} selected")]
public sealed partial class DetectedFormFieldsViewModel : ReactiveObject
{
    /// <summary>Which field suggestions were selected.</summary>
    private readonly bool[] _selected;

    /// <summary>The labels drawn over detected fields.</summary>
    private readonly string[] _numbers;

    /// <summary>Initializes a new instance of the <see cref="DetectedFormFieldsViewModel"/> class.</summary>
    /// <param name="pageIndex">The current page.</param>
    /// <param name="regions">The area suggestions.</param>
    internal DetectedFormFieldsViewModel(int pageIndex, List<FormRegion> regions)
    {
        PageIndex = pageIndex;
        Regions = regions;
        _selected = new bool[regions.Count];
        _numbers = new string[regions.Count];
        for (var i = 0; i < _numbers.Length; i++)
        {
            _numbers[i] = (i + 1).ToString(CultureInfo.CurrentCulture);
        }
    }

    /// <summary>Gets the location of all suggested fields.</summary>
    public int PageIndex { get; }

    /// <summary>Gets the candidates in detector order.</summary>
    public IReadOnlyList<FormRegion> Regions { get; }

    /// <summary>Gets the number of candidates selected.</summary>
    [Reactive]
    public partial int SelectedCount { get; private set; }

    /// <summary>Gets whether a candidate is selected.</summary>
    /// <param name="index">The candidate index.</param>
    /// <returns>Whether the candidate is selected.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool IsSelected(int index) => _selected[index];

    /// <summary>Gets a field's number as shown on the page.</summary>
    /// <param name="index">The suggested field's index.</param>
    /// <returns>The field number.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public string Number(int index) => _numbers[index];

    /// <summary>Ticks or unticks a candidate.</summary>
    /// <param name="index">The candidate index.</param>
    /// <param name="selected">Whether it is selected.</param>
    public void SetSelected(int index, bool selected)
    {
        if ((uint)index >= (uint)_selected.Length || _selected[index] == selected)
        {
            return;
        }

        _selected[index] = selected;
        SelectedCount += selected ? 1 : -1;
    }

    /// <summary>Changes the selection of all items together.</summary>
    /// <param name="selected">Whether to tick each item.</param>
    public void SetAll(bool selected)
    {
        Array.Fill(_selected, selected);
        SelectedCount = selected ? _selected.Length : 0;
    }
}
