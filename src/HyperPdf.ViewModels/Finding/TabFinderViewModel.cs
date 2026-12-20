// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Tabs;
using HyperPdf.ViewModels.Viewing;
using ReactiveUI;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Finding;

/// <summary>Finds one of the open documents by words in its name, title or folder, for a window with more tabs than its strip can show.</summary>
[DebuggerDisplay("TabFinderViewModel: {Query}, {Found.Count} found")]
public sealed partial class TabFinderViewModel : ReactiveObject, IDisposable
{
    /// <summary>The open tabs.</summary>
    private readonly DocumentTabViewModel[] _tabs;

    /// <summary>What the finder matches of each tab.</summary>
    private readonly TabSummary[] _summaries;

    /// <summary>The places of the tabs that match, kept so each letter typed uses the same room.</summary>
    private readonly int[] _matches;

    /// <summary>Follows what is typed.</summary>
    private readonly IDisposable _typing;

    /// <summary>Initializes a new instance of the <see cref="TabFinderViewModel"/> class with every tab listed.</summary>
    /// <param name="tabs">The open tabs.</param>
    /// <param name="shown">The tab shown now, which is chosen first.</param>
    public TabFinderViewModel(IReadOnlyCollection<DocumentTabViewModel> tabs, DocumentTabViewModel? shown)
    {
        ArgumentNullException.ThrowIfNull(tabs);
        _tabs = [.. tabs];
        _summaries = Array.ConvertAll(_tabs, static tab => new TabSummary(tab.FileName, tab.Title, tab.Folder));
        _matches = new int[_tabs.Length];
        Found = _tabs;
        Selected = shown;
        Answered = Signal.Merge(GoCommand, CancelCommand);
        _typing = this.WhenChanged(static finder => finder.Query).Skip(1).SubscribeSafe(Find, ErrorTrace.Write);
    }

    /// <summary>Gets the answers: <see langword="true"/> to go to the chosen document, <see langword="false"/> to stay.</summary>
    public IObservable<bool> Answered { get; }

    /// <summary>Gets or sets the words typed.</summary>
    [Reactive]
    public partial string Query { get; set; } = string.Empty;

    /// <summary>Gets the tabs that match the words.</summary>
    [Reactive]
    public partial IReadOnlyList<DocumentTabViewModel> Found { get; private set; }

    /// <summary>Gets or sets the chosen tab.</summary>
    [Reactive]
    public partial DocumentTabViewModel? Selected { get; set; }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => _typing.Dispose();

    /// <summary>Stays on the document shown.</summary>
    /// <returns>Always <see langword="false"/>.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool Cancel() => false;

    /// <summary>Lists the tabs that match the words and chooses the first, so Enter goes to it.</summary>
    /// <param name="query">The words.</param>
    private void Find(string query)
    {
        var count = TabFilter.Filter(query, _summaries, _matches);
        var found = new DocumentTabViewModel[count];
        for (var i = 0; i < count; i++)
        {
            found[i] = _tabs[_matches[i]];
        }

        Found = found;
        Selected = count == 0 ? null : found[0];
    }

    /// <summary>Goes to the chosen document.</summary>
    /// <returns><see langword="true"/> when there is one.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool Go() => Selected is not null;
}
