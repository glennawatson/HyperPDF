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
            rows[i] = Describe(i + 1, regions[i]);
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

    /// <summary>Describes a candidate for its row.</summary>
    /// <param name="number">The candidate's number, from 1.</param>
    /// <param name="region">The candidate.</param>
    /// <returns>The row's text.</returns>
    private static string Describe(int number, PdfFormRegion region) => region.Kind switch
    {
        PdfFormRegionKind.Box => UiText.Format("{0}. A box to write in", number),
        PdfFormRegionKind.Comb => UiText.Format("{0}. A row of {1} boxes, one character each", number, region.Cells),
        _ => UiText.Format("{0}. A line to write on", number),
    };

    /// <summary>Ticks every candidate.</summary>
    [ReactiveCommand]
    private void ChooseAll() => ChosenRows = ChoiceRows.All(Regions.Count);

    /// <summary>Clears every tick.</summary>
    [ReactiveCommand]
    private void ChooseNone() => ChosenRows = [];
}
