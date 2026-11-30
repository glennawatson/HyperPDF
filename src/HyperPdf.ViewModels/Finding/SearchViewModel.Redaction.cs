// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Annotations;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Finding;

/// <summary>Turns chosen page-text search results into unapplied redaction marks.</summary>
public sealed partial class SearchViewModel
{
    /// <summary>The document the search results came from.</summary>
    private int _foundDocumentId;

    /// <summary>The page content version used to find the matches.</summary>
    private int _foundContentVersion;

    /// <summary>The page order version used to find the matches.</summary>
    private int _foundStructureVersion;

    /// <summary>Gets the dialog for choosing page-text matches to mark.</summary>
    public Interaction<RedactionMatchesViewModel, bool> RedactionMatchesInteraction { get; } = new();

    /// <summary>Gets whether the matches still refer to the same page content and order.</summary>
    private bool HaveCurrentMatches => _foundDocumentId == _owner.Source.Id
        && _foundContentVersion == _owner.ContentVersion
        && _foundStructureVersion == (_owner.PagesInUse?.StructureVersion ?? 0);

    /// <summary>Shows the page-text matches and marks the chosen ones in a single undo group.</summary>
    /// <returns>A signal that ends when the selection closes.</returns>
    [ReactiveCommand]
    private IObservable<RxVoid> MarkSearchMatches()
    {
        if (IsSearching || !HasHits)
        {
            _owner.SetNotice(LocalizedMessage.Get(UiText, "Find the text first, then choose the matches to mark for redaction."));
            return Signal.Return(RxVoid.Default);
        }

        if (!HaveCurrentMatches)
        {
            _owner.SetNotice(LocalizedMessage.Get(UiText, "The pages changed. Search again before marking redactions."));
            return Signal.Return(RxVoid.Default);
        }

        var matches = new List<SearchResultItemViewModel>();
        foreach (var result in Results)
        {
            if (result.Hit is { Bounds.Length: > 0 })
            {
                matches.Add(result);
            }
        }

        var selected = new RedactionMatchesViewModel(matches);
        return RedactionMatchesInteraction.Handle(selected).ToSignal().Select(accepted => accepted ? MarkChosenMatches(selected) : RxVoid.Default);
    }

    /// <summary>Marks the chosen rectangles if the PDF is still the one that was searched.</summary>
    /// <param name="selected">The selection confirmed by the reader.</param>
    /// <returns>The completion value.</returns>
    private RxVoid MarkChosenMatches(RedactionMatchesViewModel selected)
    {
        if (!HaveCurrentMatches)
        {
            _owner.SetNotice(LocalizedMessage.Get(UiText, "The pages changed. Search again before marking redactions."));
            return RxVoid.Default;
        }

        if (selected.SelectedCount > 0 && _owner.Annotations.MarkText(AnnotationKind.Redaction, selected.GetBounds(), 0))
        {
            _foundContentVersion = _owner.ContentVersion;
            _owner.SetNotice(LocalizedMessage.Get(UiText, "The chosen text is marked. Use Apply Redactions to remove it from a saved copy."));
        }

        return RxVoid.Default;
    }
}
