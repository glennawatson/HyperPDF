// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.InteropServices;
using HyperPdf.Core.Geometry;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Finding;

/// <summary>Lets a reader choose which page-text matches to mark for redaction.</summary>
[DebuggerDisplay("RedactionMatchesViewModel: {SelectedCount} of {Matches.Count} selected")]
public sealed partial class RedactionMatchesViewModel : ReactiveObject
{
    /// <summary>Initializes a new instance of the <see cref="RedactionMatchesViewModel"/> class.</summary>
    /// <param name="matches">The page-text matches.</param>
    internal RedactionMatchesViewModel(List<SearchResultItemViewModel> matches) => Matches = matches;

    /// <summary>Gets the search results in the order shown.</summary>
    public IReadOnlyList<SearchResultItemViewModel> Matches { get; }

    /// <summary>Gets or sets the positions of the ticked matches, in order.</summary>
    [Reactive(nameof(SelectedCount))]
    public partial IReadOnlyList<int> ChosenRows { get; set; } = [];

    /// <summary>Gets how many results are ticked.</summary>
    public int SelectedCount => ChosenRows.Count;

    /// <summary>Groups the chosen match rectangles by their page.</summary>
    /// <returns>The selected page rectangles.</returns>
    internal Dictionary<int, List<PageRect>> GetBounds()
    {
        var pages = new Dictionary<int, List<PageRect>>();
        foreach (var row in ChosenRows)
        {
            if ((uint)row >= (uint)Matches.Count || Matches[row] is not { Hit: { } hit } match)
            {
                continue;
            }

            ref var bounds = ref CollectionsMarshal.GetValueRefOrAddDefault(pages, match.PageIndex, out _);
            (bounds ??= []).AddRange(hit.Bounds);
        }

        return pages;
    }

    /// <summary>Ticks every match.</summary>
    [ReactiveCommand]
    private void ChooseAll() => ChosenRows = ChoiceRows.All(Matches.Count);

    /// <summary>Clears every tick.</summary>
    [ReactiveCommand]
    private void ChooseNone() => ChosenRows = [];
}
