// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.ViewModels.Dialogs;
using HyperPdfLibrary.Forms.Detection;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.FormFilling;

/// <summary>Reviews the blank areas that can become fillable fields in the current page.</summary>
[DebuggerDisplay("DetectedFormFieldsViewModel: page {PageIndex}, {SelectedCount} selected")]
public sealed partial class DetectedFormFieldsViewModel : ReactiveObject
{
    /// <summary>Initializes a new instance of the <see cref="DetectedFormFieldsViewModel"/> class.</summary>
    /// <param name="pageIndex">The current page.</param>
    /// <param name="regions">The area suggestions.</param>
    internal DetectedFormFieldsViewModel(int pageIndex, List<PdfFormRegion> regions)
    {
        PageIndex = pageIndex;
        Regions = regions;
        var rows = new string[regions.Count];
        for (var i = 0; i < rows.Length; i++)
        {
            rows[i] = DetectedFieldText.Describe(i + 1, regions[i]);
        }

        Rows = rows;
    }

    /// <summary>Gets the location of all suggested fields.</summary>
    public int PageIndex { get; }

    /// <summary>Gets the candidates in detector order.</summary>
    public IReadOnlyList<PdfFormRegion> Regions { get; }

    /// <summary>Gets each candidate's row in the list: its number and what kind of area it is.</summary>
    public IReadOnlyList<string> Rows { get; }

    /// <summary>Gets or sets the positions of the ticked candidates, in order.</summary>
    [Reactive(nameof(SelectedCount))]
    public partial IReadOnlyList<int> ChosenRows { get; set; } = [];

    /// <summary>Gets the number of candidates selected.</summary>
    public int SelectedCount => ChosenRows.Count;

    /// <summary>Ticks every candidate.</summary>
    [ReactiveCommand]
    private void ChooseAll() => ChosenRows = ChoiceRows.All(Regions.Count);

    /// <summary>Clears every tick.</summary>
    [ReactiveCommand]
    private void ChooseNone() => ChosenRows = [];
}
