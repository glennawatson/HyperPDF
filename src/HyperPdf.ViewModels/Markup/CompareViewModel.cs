// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;
using HyperPdf.ViewModels.Viewing;
using HyperPdfLibrary;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Concurrency;
using ReactiveUI.Primitives.Signals;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Markup;

/// <summary>Compares the open document with another file and lists the pages and document properties that differ.</summary>
[DebuggerDisplay("CompareViewModel: {Differences.Length} pages differ")]
public sealed partial class CompareViewModel : ReactiveObject
{
    /// <summary>The percent that means the whole page.</summary>
    private const double WholePercent = 100;

    /// <summary>The tab whose document is compared.</summary>
    private readonly DocumentTabViewModel _owner;

    /// <summary>The services that open the other file.</summary>
    private readonly AppServices _services;

    /// <summary>Initializes a new instance of the <see cref="CompareViewModel"/> class.</summary>
    /// <param name="owner">The tab whose document is compared.</param>
    /// <param name="services">The services that open the other file.</param>
    public CompareViewModel(DocumentTabViewModel owner, AppServices services)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(services);
        _owner = owner;
        _services = services;
    }

    /// <summary>Gets the window's title.</summary>
    public string Title { get; } = UiText.Get("Compare with Another Document");

    /// <summary>Gets the interaction that asks which file to compare with; the output is its path, or <see langword="null"/> when the choice is given up.</summary>
    public Interaction<RxVoid, string?> ChooseFileInteraction { get; } = new();

    /// <summary>Gets the interaction that shows the result.</summary>
    public Interaction<CompareViewModel, RxVoid> ShowInteraction { get; } = new();

    /// <summary>Gets the pages that differ.</summary>
    [Reactive]
    public partial ComparedPage[] Differences { get; private set; } = [];

    /// <summary>Gets the document information properties that differ.</summary>
    [Reactive]
    public partial DocumentMetadataDifference[] MetadataDifferences { get; private set; } = [];

    /// <summary>Gets the words that say what the comparison found.</summary>
    [Reactive]
    public partial string Result { get; private set; } = string.Empty;

    /// <summary>Makes the words of the line of a differing page.</summary>
    /// <param name="page">The page.</param>
    /// <returns>The words.</returns>
    public static string Describe(ComparedPage page)
    {
        ArgumentNullException.ThrowIfNull(page);
        return page.Kind switch
        {
            DocumentPageChangeKind.Inserted => page.Added > 0
                ? UiText.Format("Page {0}: inserted in the other document ({1} words added). Press to go to it.", page.Page + 1, page.Added)
                : UiText.Format("Page {0}: inserted in the other document. Press to go to it.", page.Page + 1),
            DocumentPageChangeKind.Deleted => page.Removed > 0
                ? UiText.Format("Page {0}: removed from the other document ({1} words removed). Press to go to it.", page.Page + 1, page.Removed)
                : UiText.Format("Page {0}: removed from the other document. Press to go to it.", page.Page + 1),
            DocumentPageChangeKind.Moved => UiText.Format("Page {0}: moved to page {1} in the other document. Press to go to it.", page.Page + 1, page.OtherPage + 1),
            _ when page.RotationChanged && page.Added + page.Removed == 0 =>
                UiText.Format("Page {0}: rotated in the other document. Press to go to it.", page.Page + 1),
            _ => page.Added + page.Removed == 0
                ? UiText.Format("Page {0}: the words are the same, but {1}% of the page looks different. Press to go to it.", page.Page + 1, Math.Round(page.LookChange * WholePercent))
                : UiText.Format("Page {0}: {1} words added, {2} words removed. Press to go to it.", page.Page + 1, page.Added, page.Removed),
        };
    }

    /// <summary>Goes to a page that differs.</summary>
    /// <param name="page">The page.</param>
    public void GoTo(ComparedPage page)
    {
        ArgumentNullException.ThrowIfNull(page);
        if (_owner.PageCount > 0)
        {
            _owner.GoToPage(Math.Clamp(page.Page, 0, _owner.PageCount - 1));
        }
    }

    /// <summary>Converts an engine comparison report into view-model differences.</summary>
    /// <param name="report">The engine comparison report.</param>
    /// <returns>The view-model outcome.</returns>
    private static CompareOutcome ToOutcome(DocumentComparisonReport report)
    {
        var pages = new List<ComparedPage>(report.Pages.Count);
        foreach (var page in report.Pages)
        {
            pages.Add(new(page.Page, page.WordsAdded, page.WordsRemoved)
            {
                LookChange = page.LookChange,
                Kind = page.Kind,
                OtherPage = page.AfterPage,
                RotationChanged = page.RotationChanged,
                ChangedRegions = page.ChangedRegions,
            });
        }

        return new(pages, [..report.Metadata]);
    }

    /// <summary>Builds the summary line for a completed comparison.</summary>
    /// <param name="found">The completed comparison outcome.</param>
    /// <returns>The plain-language summary.</returns>
    private static string BuildResultText(CompareOutcome found)
    {
        if (found.Pages.Count == 0 && found.Metadata.Length == 0)
        {
            return UiText.Get("The words and the look of the two documents are the same.");
        }

        if (found.Pages.Count == 0)
        {
            return UiText.Format("The pages look and read the same; {0} document properties differ.", found.Metadata.Length);
        }

        return found.Metadata.Length == 0
            ? UiText.Format("{0} pages differ in their words or in how they look. Text in pictures is not compared.", found.Pages.Count)
            : UiText.Format("{0} pages and {1} document properties differ. Text in pictures is not compared.", found.Pages.Count, found.Metadata.Length);
    }

    /// <summary>Asks for a file, compares it with the open document and shows the pages that differ.</summary>
    /// <returns>A signal that ends when the window is closed.</returns>
    [ReactiveCommand]
    private IObservable<RxVoid> Compare()
    {
        if (_owner.TryGetDocument() is not { } current)
        {
            return Signal.Return(RxVoid.Default);
        }

        return ChooseFileInteraction.Handle(RxVoid.Default).ToSignal()
            .SwitchMap(path => path is { Length: > 0 } ? FindDifferences(current, path).SwitchMap(ShowFound) : Signal.Return(RxVoid.Default));
    }

    /// <summary>Opens the other file and compares it on the pool, then hands the result back to the interface thread.</summary>
    /// <param name="current">The open document.</param>
    /// <param name="path">The other file.</param>
    /// <returns>A cold signal giving the comparison outcome, or <see langword="null"/> when the file could not be compared.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<CompareOutcome?> FindDifferences(IDocument current, string path) =>
        Signal.FromAsync(token => RunAsync(current, path, token), _owner.LifetimeToken)
            .SubscribeOn(TaskPoolSequencer.Default)
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Catch<CompareOutcome?, Exception>(Unreadable);

    /// <summary>Says the other file could not be compared.</summary>
    /// <param name="error">The failure.</param>
    /// <returns>A signal giving <see langword="null"/> for an expected failure, or failing with the same error.</returns>
    private IObservable<CompareOutcome?> Unreadable(Exception error)
    {
        var expected = error is DocumentOpenException or PdfException or IOException or InvalidDataException or InvalidOperationException or UnauthorizedAccessException;
        if (expected)
        {
            _owner.SetNotice(LocalizedMessage.Literal($"{UiText.Get("That file could not be compared.")} {error.Message}"));
        }

        return expected ? Signal.Return<CompareOutcome?>(null) : Signal.Throw<CompareOutcome?>(error);
    }

    /// <summary>Opens the other file and compares it with cancellation support.</summary>
    /// <param name="current">The open document.</param>
    /// <param name="path">The other file.</param>
    /// <param name="cancellationToken">Cancels opening and comparing.</param>
    /// <returns>The pages and metadata properties that differ.</returns>
    private async Task<CompareOutcome?> RunAsync(IDocument current, string path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var other = _services.Engine.Open(path, null);
        return DocumentFeature<IDocumentComparer>.Get(current) is { } comparer
            && await comparer.CompareAsync(other, cancellationToken).ConfigureAwait(false) is { } report
            ? ToOutcome(report)
            : new(DocumentComparer.Compare(current, other, cancellationToken), []);
    }

    /// <summary>Keeps what the comparison found and shows it.</summary>
    /// <param name="found">The outcome, or <see langword="null"/> when the comparison failed.</param>
    /// <returns>A signal that ends when the window is closed.</returns>
    private IObservable<RxVoid> ShowFound(CompareOutcome? found)
    {
        if (found is null)
        {
            return Signal.Return(RxVoid.Default);
        }

        Differences = [..found.Pages];
        MetadataDifferences = found.Metadata;
        Result = BuildResultText(found);
        return ShowInteraction.Handle(this).ToSignal();
    }

    /// <summary>The paired page and metadata results of a comparison.</summary>
    /// <param name="Pages">The differing pages.</param>
    /// <param name="Metadata">The differing document information properties.</param>
    private sealed record CompareOutcome(List<ComparedPage> Pages, DocumentMetadataDifference[] Metadata);
}
