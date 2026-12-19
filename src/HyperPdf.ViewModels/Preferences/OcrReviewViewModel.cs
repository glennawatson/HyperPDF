// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using HyperPdf.Core.Ocr;
using ReactiveUI.Binding;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Preferences;

/// <summary>Shows uncertain recognition one word at a time with the original scan beside it.</summary>
[DebuggerDisplay("OcrReviewViewModel: page {PageIndex}, {Position} of {Count}")]
public sealed partial class OcrReviewViewModel : ReactiveObject, IDisposable
{
    /// <summary>Words below this confidence are offered for targeted review.</summary>
    private const float ReviewConfidence = 75F;

    /// <summary>Owns the cropped preview read.</summary>
    private readonly IDisposable _preview;

    /// <summary>The recognised words, still untouched.</summary>
    private readonly List<OcrWord> _words;

    /// <summary>The positions of words with low confidence.</summary>
    private readonly List<int> _uncertain = [];

    /// <summary>The text the reviewer corrected.</summary>
    private readonly Dictionary<int, string> _corrections = [];

    /// <summary>Whether the review includes all recognised words.</summary>
    private bool _showAll;

    /// <summary>Initializes a new instance of the <see cref="OcrReviewViewModel"/> class.</summary>
    /// <param name="document">The scanned document.</param>
    /// <param name="pageIndex">The page the words came from.</param>
    /// <param name="words">The recognised words.</param>
    internal OcrReviewViewModel(IDocument document, int pageIndex, List<OcrWord> words)
    {
        PageIndex = pageIndex;
        _words = words;
        for (var i = 0; i < words.Count; i++)
        {
            if (words[i].Confidence < ReviewConfidence)
            {
                _uncertain.Add(i);
            }
        }

        _showAll = _uncertain.Count == 0;
        Answered = Signal.Merge(KeepCommand, DiscardCommand);
        _preview = this.WhenChanged(static model => model.Position, static model => model.ShowAll, static (position, all) => new WordPosition(position, all))
            .Do(_ => Preview = default)
            .SwitchMap(selection => DrawCrop(document, CropBounds(selection)))
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .SubscribeSafe(image => Preview = image, ErrorTrace.Write);
    }

    /// <summary>Gets the zero-based page reviewed.</summary>
    public int PageIndex { get; }

    /// <summary>Gets the number of words in the active review list.</summary>
    public int Count => ShowAll ? _words.Count : _uncertain.Count;

    /// <summary>Gets the current position in the active review list.</summary>
    [Reactive(nameof(Original), nameof(Corrected), nameof(PlaceText))]
    public partial int Position { get; private set; }

    /// <summary>Gets or sets a value indicating whether the review includes all recognised words; it stays on when no word is uncertain.</summary>
    public bool ShowAll
    {
        get => _showAll;
        set => SetShowAll(value);
    }

    /// <summary>Gets the image around the reviewed word.</summary>
    [Reactive]
    public partial PageImageSource Preview { get; private set; }

    /// <summary>Gets the uncorrected recognition for the current word.</summary>
    public string Original => _words[WordIndex].Text;

    /// <summary>Gets or sets the proposed text for the current word; empty leaves the word out.</summary>
    public string Corrected
    {
        get => _corrections.GetValueOrDefault(WordIndex) ?? Original;
        set
        {
            SetText(value);
            this.RaisePropertyChanged();
        }
    }

    /// <summary>Gets where the reviewed word is in the list, in plain words.</summary>
    public string PlaceText => UiText.Format("Word {0} of {1}", Position + 1, Count);

    /// <summary>Gets the answer, which closes the window: <see langword="true"/> to keep the corrections.</summary>
    public IObservable<bool> Answered { get; }

    /// <summary>Gets the current word's index in the original result.</summary>
    private int WordIndex => ShowAll ? Position : _uncertain[Position];

    /// <summary>Changes the reviewed spelling.</summary>
    /// <param name="text">The new spelling, or empty to omit the word.</param>
    public void SetText(string text) => _corrections[WordIndex] = text;

    /// <summary>Changes which words are listed.</summary>
    /// <param name="showAll">Whether to show every word.</param>
    public void SetShowAll(bool showAll)
    {
        if (showAll == _showAll || (!showAll && _uncertain.Count == 0))
        {
            return;
        }

        Position = 0;
        _ = this.RaiseAndSetIfChanged(ref _showAll, showAll, nameof(ShowAll));
        this.RaisePropertyChanged(nameof(Count));
        this.RaisePropertyChanged(nameof(Original));
        this.RaisePropertyChanged(nameof(Corrected));
        this.RaisePropertyChanged(nameof(PlaceText));
    }

    /// <summary>Moves within the current list of words.</summary>
    /// <param name="offset">The distance to move.</param>
    public void Move(int offset) => Position = Math.Clamp(Position + offset, 0, Count - 1);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => _preview.Dispose();

    /// <summary>Builds the corrected text layer without changing the source images.</summary>
    /// <returns>The words to write.</returns>
    internal List<OcrWord> CorrectedWords()
    {
        var words = new List<OcrWord>(_words.Count);
        for (var i = 0; i < _words.Count; i++)
        {
            var word = _words[i];
            var text = _corrections.GetValueOrDefault(i) ?? word.Text;
            if (!string.IsNullOrWhiteSpace(text))
            {
                words.Add(word with { Text = text });
            }
        }

        return words;
    }

    /// <summary>Keeps the corrections, which writes them into the page's text layer.</summary>
    /// <returns>Always <see langword="true"/>.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool Keep() => true;

    /// <summary>Leaves the page's text as it was recognised.</summary>
    /// <returns>Always <see langword="false"/>.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool Discard() => false;

    /// <summary>Gets the bounding box corresponding to a captured review position.</summary>
    /// <param name="selection">The review position.</param>
    /// <returns>The original bounding box.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private PageRect CropBounds(WordPosition selection) => _words[selection.All ? selection.Index : _uncertain[selection.Index]].Bounds;

    /// <summary>Renders the selected word's preview off the interface thread.</summary>
    /// <param name="document">The scanned document.</param>
    /// <param name="area">The bounding box of the selected word.</param>
    /// <returns>A signal with the preview image.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<PageImageSource> DrawCrop(IDocument document, PageRect area) =>
        Signal.FromAsync(token => Task.FromResult(OcrReviewPictures.RenderCrop(document, PageIndex, area, token))).SubscribeOn(TaskPoolSequencer.Default);

    /// <summary>Goes to the word before.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Previous() => Move(-1);

    /// <summary>Goes to the word after.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Next() => Move(1);

    /// <summary>A position in the current word list.</summary>
    /// <param name="Index">The position.</param>
    /// <param name="All">Whether the list includes every word.</param>
    private readonly record struct WordPosition(int Index, bool All);
}
