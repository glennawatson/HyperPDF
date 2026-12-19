// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Documents;
using ReactiveUI;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Sidebar;

/// <summary>An outline (bookmark) entry in the sidebar.</summary>
[DebuggerDisplay("OutlineItemViewModel: {Title}")]
public sealed partial class OutlineItemViewModel : ReactiveObject, ILocalisationChildren
{
    /// <summary>The title stored in the document.</summary>
    private readonly string _title;

    /// <summary>Initializes a new instance of the <see cref="OutlineItemViewModel"/> class.</summary>
    /// <param name="node">The outline node.</param>
    public OutlineItemViewModel(OutlineNode node)
        : this(node, true)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="OutlineItemViewModel"/> class.</summary>
    /// <param name="node">The outline node.</param>
    /// <param name="ignoreColours">Whether the colour the document gives the title is left out, so the title has the theme's text colour.</param>
    public OutlineItemViewModel(OutlineNode node, bool ignoreColours)
    {
        ArgumentNullException.ThrowIfNull(node);
        _title = node.Title;
        Target = node.Target;
        Id = node.Id;
        IsExpanded = node.IsOpen;
        IsBold = node.Style?.Bold ?? false;
        IsItalic = node.Style?.Italic ?? false;
        Colour = ignoreColours ? null : node.Style?.Color;
        var children = new OutlineItemViewModel[node.Children.Length];
        for (var i = 0; i < children.Length; i++)
        {
            children[i] = new(node.Children[i], ignoreColours);
        }

        Children = children;
    }

    /// <summary>Gets a value indicating whether the document asks for the title in bold.</summary>
    public bool IsBold { get; }

    /// <summary>Gets a value indicating whether the document asks for the title in italics.</summary>
    public bool IsItalic { get; }

    /// <summary>Gets the colour the title is shown in as 0xRRGGBB, or <see langword="null"/> for the theme's text colour.</summary>
    public uint? Colour { get; }

    /// <summary>Gets the entry's object number, which the bookmark editor names it by; 0 when it cannot be edited.</summary>
    public int Id { get; }

    /// <summary>Gets the title.</summary>
    public string Title => string.IsNullOrWhiteSpace(_title) ? UiText.Get("(untitled)") : _title;

    /// <summary>Gets the navigation target.</summary>
    public LinkTarget Target { get; }

    /// <summary>Gets the child entries.</summary>
    public OutlineItemViewModel[] Children { get; }

    /// <summary>Gets or sets a value indicating whether the entry is expanded.</summary>
    [Reactive]
    public partial bool IsExpanded { get; set; }

    /// <inheritdoc/>
    void ILocalisationChildren.Refresh(HashSet<object> visited)
    {
        this.RaisePropertyChanged(nameof(Title));
        LocalisationRefresh.RefreshCore(Children, visited);
    }
}
