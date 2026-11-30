// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;
using HyperPdfLibrary;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Output;

/// <summary>Shows the selected ink or excess combined coverage for one page.</summary>
[DebuggerDisplay("InkProofViewModel: mode {SelectedView}")]
public sealed partial class InkProofViewModel : ReactiveObject
{
    /// <summary>The largest coverage limit accepted, including spot inks.</summary>
    private const int MaximumLimit = 1_000;

    /// <summary>The document's ink preview.</summary>
    private readonly IPageInkPreview _preview;

    /// <summary>The inks reported on the page.</summary>
    private readonly string[] _inks;

    /// <summary>The page being previewed.</summary>
    private readonly int _page;

    /// <summary>Initializes a new instance of the <see cref="InkProofViewModel"/> class.</summary>
    /// <param name="preview">Renders the chosen page.</param>
    /// <param name="page">The zero-based page number.</param>
    /// <param name="inks">The ink names.</param>
    internal InkProofViewModel(IPageInkPreview preview, int page, string[] inks)
    {
        _preview = preview;
        _page = page;
        _inks = inks;
        Views = [UiText.Get("Combined ink coverage"), .. inks];
    }

    /// <summary>Gets the names presented in the preview selector.</summary>
    public IReadOnlyList<string> Views { get; }

    /// <summary>Gets or sets the selected view.</summary>
    [Reactive]
    public partial int SelectedView { get; set; }

    /// <summary>Gets or sets the allowed coverage for the combined view.</summary>
    [Reactive]
    public partial string Limit { get; set; } = "300";

    /// <summary>Gets the rendered preview.</summary>
    [Reactive]
    public partial PageImageSource Picture { get; private set; }

    /// <summary>Gets the result or progress of the preview.</summary>
    [Reactive]
    public partial string Status { get; private set; } = UiText.Get("Choose a view and select Update Preview.");

    /// <summary>Renders the requested view.</summary>
    /// <returns>A signal ending with the updated preview.</returns>
    [ReactiveCommand]
    private IObservable<RxVoid> UpdatePreview()
    {
        var index = SelectedView;
        if ((uint)index >= (uint)Views.Count)
        {
            return Signal.Return(RxVoid.Default);
        }

        var limit = 0;
        if (index == 0 && (!int.TryParse(Limit, NumberStyles.Integer, CultureInfo.CurrentCulture, out limit) || limit is < 0 or > MaximumLimit))
        {
            Status = UiText.Format("Enter a whole percentage from 0 to {0}.", MaximumLimit);
            return Signal.Return(RxVoid.Default);
        }

        var plate = index == 0 ? null : _inks[index - 1];
        Picture = default;
        Status = UiText.Get("Preparing the ink preview…");
        return Signal.FromAsync(token => _preview.ShowAsync(_page, _inks, plate, limit, token)).SubscribeOn(TaskPoolSequencer.Default)
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Select(proof => Show(proof, plate, limit))
            .Catch<RxVoid, PdfException>(_ => Signal.Return(Show(default, plate, limit)))
            .Catch<RxVoid, ObjectDisposedException>(_ => Signal.Return(Show(default, plate, limit)));
    }

    /// <summary>Displays the finished preview and its description.</summary>
    /// <param name="proof">The preview.</param>
    /// <param name="plate">The individual plate, when selected.</param>
    /// <param name="limit">The chosen coverage limit.</param>
    /// <returns>The completion value.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private RxVoid Show(in PageInkProof proof, string? plate, int limit)
    {
        Picture = proof.Image;
        if (Picture.Pixels.IsEmpty)
        {
            Status = UiText.Get("Could not preview the inks on this page.");
            return RxVoid.Default;
        }

        Status = plate is null
            ? UiText.Format("Peak {0}%. Orange highlights the {1:0.##}% of the page above {2}% coverage.", proof.Peak, proof.AreaOverLimit, limit)
            : UiText.Format("{0} plate. Darker areas use more of this ink.", UiText.Get(plate));
        return RxVoid.Default;
    }
}
