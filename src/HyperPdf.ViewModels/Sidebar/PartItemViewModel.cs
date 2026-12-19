// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Documents;
using ReactiveUI;

namespace HyperPdf.ViewModels.Sidebar;

/// <summary>An entry of the document parts tree: a part with its name, metadata and the pages it covers.</summary>
[DebuggerDisplay("PartItemViewModel: {Name} {PagesText}")]
public sealed class PartItemViewModel : ReactiveObject, ILocalisationChildren
{
    /// <summary>Initializes a new instance of the <see cref="PartItemViewModel"/> class.</summary>
    /// <param name="part">The part.</param>
    /// <param name="children">The entries listed under this one.</param>
    public PartItemViewModel(DocumentPart part, PartItemViewModel[] children)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(children);
        Name = part.Name;
        Details = part.Details;
        PagesText = DocumentPartText.DescribePages(part.StartPage, part.EndPage);
        Children = children;
        TargetPage = part.StartPage ?? DocumentPartText.FirstTarget(children);
        SpokenName = DocumentPartText.Speak(part, PagesText);
    }

    /// <summary>Gets the part's name.</summary>
    public string Name { get; }

    /// <summary>Gets the part's metadata as "key: value" pairs, or an empty string.</summary>
    public string Details { get; }

    /// <summary>Gets a value indicating whether the part has metadata to show.</summary>
    public bool HasDetails => Details.Length > 0;

    /// <summary>Gets the pages the part covers in words, such as "Pages 2 to 3", or an empty string for a part that only groups others.</summary>
    public string PagesText { get; }

    /// <summary>Gets the parts listed under this one.</summary>
    public PartItemViewModel[] Children { get; }

    /// <summary>Gets the zero based page choosing the part goes to: its first page, or the first page of the first part inside it; <see langword="null"/> when there is none.</summary>
    public int? TargetPage { get; }

    /// <summary>Gets how a screen reader says the entry.</summary>
    public string SpokenName { get; }

    /// <inheritdoc/>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    void ILocalisationChildren.Refresh(HashSet<object> visited) => LocalisationRefresh.RefreshCore(Children, visited);
}
