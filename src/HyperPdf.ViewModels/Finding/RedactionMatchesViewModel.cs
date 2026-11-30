// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using HyperPdf.Core.Geometry;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Finding;

/// <summary>Lets a reader choose which page-text matches to mark for redaction.</summary>
[DebuggerDisplay("RedactionMatchesViewModel: {SelectedCount} of {Matches.Count} selected")]
public sealed partial class RedactionMatchesViewModel : ReactiveObject
{
    /// <summary>Which matches the reader ticked.</summary>
    private readonly bool[] _selected;

    /// <summary>Initializes a new instance of the <see cref="RedactionMatchesViewModel"/> class.</summary>
    /// <param name="matches">The page-text matches.</param>
    internal RedactionMatchesViewModel(List<SearchResultItemViewModel> matches)
    {
        Matches = matches;
        _selected = new bool[matches.Count];
    }

    /// <summary>Gets the search results in the order shown.</summary>
    public IReadOnlyList<SearchResultItemViewModel> Matches { get; }

    /// <summary>Gets how many results are ticked.</summary>
    [Reactive]
    public partial int SelectedCount { get; private set; }

    /// <summary>Determines whether a result is ticked.</summary>
    /// <param name="index">The result's position.</param>
    /// <returns>Whether the result is selected.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool IsSelected(int index) => _selected[index];

    /// <summary>Ticks or unticks a match.</summary>
    /// <param name="index">The result's position.</param>
    /// <param name="selected">Whether to tick it.</param>
    public void SetSelected(int index, bool selected)
    {
        if ((uint)index >= (uint)_selected.Length || selected == _selected[index])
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

    /// <summary>Groups the chosen match rectangles by their page.</summary>
    /// <returns>The selected page rectangles.</returns>
    internal Dictionary<int, List<PageRect>> GetBounds()
    {
        var pages = new Dictionary<int, List<PageRect>>();
        for (var i = 0; i < _selected.Length; i++)
        {
            if (!_selected[i] || Matches[i] is not { Hit: { } hit } match)
            {
                continue;
            }

            ref var bounds = ref CollectionsMarshal.GetValueRefOrAddDefault(pages, match.PageIndex, out _);
            (bounds ??= []).AddRange(hit.Bounds);
        }

        return pages;
    }
}
