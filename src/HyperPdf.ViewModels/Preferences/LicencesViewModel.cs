// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Licences;
using ReactiveUI;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Preferences;

/// <summary>
/// The Licences window: this application's own licence first, then every component grouped by licence. The search box
/// narrows the components by name, version, licence, origin and copyright; the chosen component's full licence text
/// can be copied.
/// </summary>
[DebuggerDisplay("LicencesViewModel: {Version}: {Search}: {Nodes.Count} licences")]
public sealed partial class LicencesViewModel : ReactiveObject, IDisposable, ILocalisationChildren
{
    /// <summary>Owns the subscriptions.</summary>
    private readonly MultipleDisposable _subscriptions = [];

    /// <summary>The notices being shown.</summary>
    private readonly NoticeDocument _document;

    /// <summary>Initializes a new instance of the <see cref="LicencesViewModel"/> class.</summary>
    /// <param name="document">The notices to show.</param>
    public LicencesViewModel(NoticeDocument document)
        : this(
        document,
        LicenceLists.ReadAppVersion())
    {
    }

    /// <summary>Initializes a new instance of the <see cref="LicencesViewModel"/> class.</summary>
    /// <param name="document">The notices to show.</param>
    /// <param name="version">The application version to show.</param>
    public LicencesViewModel(NoticeDocument document, string version)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(version);
        _document = document;
        Version = version;
        Nodes = [..LicenceLists.Build(document, string.Empty, Version)];
        SelectedNode = LicenceLists.FirstEntry(Nodes);
        _detailTitleHelper = this.WhenChanged(static vm => vm.SelectedNode).Select(LicenceLists.TitleOf).ToProperty(this, static vm => vm.DetailTitle);
        _detailsHelper = this.WhenChanged(static vm => vm.SelectedNode).Select(node => LicenceLists.DetailsOf(node, Version)).ToProperty(this, static vm => vm.Details);
        _licenceTextHelper = this.WhenChanged(static vm => vm.SelectedNode).Select(static node => node?.Entry?.Text ?? NothingChosen).ToProperty(this, static vm => vm.LicenceText);
        _subscriptions.Add(_detailTitleHelper);
        _subscriptions.Add(_detailsHelper);
        _subscriptions.Add(_licenceTextHelper);
        _subscriptions.Add(this.WhenChanged(static vm => vm.Search).SubscribeSafe(_ => Refresh(), ErrorTrace.Write));
    }

    /// <summary>Gets the interaction that puts text on the clipboard.</summary>
    public Interaction<string, RxVoid> CopyInteraction { get; } = new();

    /// <summary>Gets this application's version, such as <c>2.4.0</c>.</summary>
    public string Version { get; }

    /// <summary>Gets the version line shown under the window heading, such as <c>Version 2.4.0</c>.</summary>
    public string VersionHeading => Version.Length == 0 ? "HyperPDF" : UiText.Format("Version {0}", Version);

    /// <summary>Gets or sets the words the components are narrowed by.</summary>
    [Reactive]
    public partial string Search { get; set; } = string.Empty;

    /// <summary>Gets the licence headings with the components below them that match the search.</summary>
    [Reactive(nameof(Summary))]
    public partial LicenceNode[] Nodes { get; private set; } = [];

    /// <summary>Gets or sets the chosen row.</summary>
    [Reactive]
    public partial LicenceNode? SelectedNode { get; set; }

    /// <summary>Gets what was last done, for screen readers, such as "Copied the licence text."</summary>
    [Reactive]
    public partial string Status { get; private set; } = string.Empty;

    /// <summary>Gets the heading of the chosen row.</summary>
    [ObservableAsProperty]
    public partial string DetailTitle { get; }

    /// <summary>Gets the licence, version, origin, copyright and link of the chosen component.</summary>
    [ObservableAsProperty]
    public partial string Details { get; }

    /// <summary>Gets the full licence text of the chosen component.</summary>
    [ObservableAsProperty]
    public partial string LicenceText { get; }

    /// <summary>Gets a short count of what the search shows, such as "12 components".</summary>
    public string Summary => LicenceLists.CountText(Nodes);

    /// <summary>Gets the origin text of this application's own entry.</summary>
    internal static string ThisApplication => UiText.Get("This application");

    /// <summary>Gets the text shown when the search finds nothing.</summary>
    internal static string NothingFound => UiText.Get("No component matches your search.");

    /// <summary>Gets the text shown when no component is chosen.</summary>
    private static string NothingChosen => UiText.Get("Choose a component to read its licence.");

    /// <summary>Gets said after the text is copied.</summary>
    private static string CopiedMessage => UiText.Get("Copied the licence text.");

    /// <inheritdoc/>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public void Dispose() => _subscriptions.Dispose();

    /// <summary>Asks the window to close.</summary>
    [ReactiveCommand]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    private static void Close()
    {
    }

    /// <inheritdoc/>
    void ILocalisationChildren.Refresh(HashSet<object> visited)
    {
        this.RaisePropertyChanged(nameof(VersionHeading));
        this.RaisePropertyChanged(nameof(Summary));
    }

    /// <summary>Rebuilds the rows for the search and keeps the chosen component when it still matches.</summary>
    private void Refresh()
    {
        var previous = SelectedNode?.Entry;
        Nodes = [..LicenceLists.Build(_document, Search, Version)];
        SelectedNode = (previous is null ? null : LicenceLists.Find(Nodes, previous)) ?? LicenceLists.FirstEntry(Nodes);
    }

    /// <summary>Puts the chosen licence text on the clipboard.</summary>
    /// <returns>A signal that ends once the text is on the clipboard.</returns>
    [ReactiveCommand]
    private IObservable<RxVoid> Copy() =>
        SelectedNode?.Entry is not { } entry
            ? Signal.Return(RxVoid.Default)
            : CopyInteraction.Handle(entry.Text).ToSignal().Select(_ => Copied());

    /// <summary>Says the text was copied.</summary>
    /// <returns>The completion value.</returns>
    private RxVoid Copied()
    {
        Status = CopiedMessage;
        return RxVoid.Default;
    }
}
