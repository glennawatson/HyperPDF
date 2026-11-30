// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;
using ReactiveUI.Binding;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Output;

/// <summary>Previews the effect of paper cleanup and deskew before saving a new PDF.</summary>
[DebuggerDisplay("ScanCleanupViewModel: angle {Angle}, clean paper {CleanPaper}")]
public sealed partial class ScanCleanupViewModel : ReactiveObject, IDisposable
{
    /// <summary>The maximum adjustment allowed in either direction.</summary>
    private const float MaximumDegrees = 5F;

    /// <summary>How long to wait for a pause before rebuilding the preview.</summary>
    private static readonly TimeSpan PreviewDelay = TimeSpan.FromMilliseconds(120);

    /// <summary>Owns the previews while the dialog is open.</summary>
    private readonly IDisposable _previews;

    /// <summary>Initializes a new instance of the <see cref="ScanCleanupViewModel"/> class.</summary>
    /// <param name="original">The preview of the unedited page.</param>
    internal ScanCleanupViewModel(PageImageSource original)
    {
        Original = original;
        Cleaned = original;
        _previews = this.WhenChanged(static m => m.Angle, static m => m.CleanPaper, static (angle, clean) => new PreviewOptions(angle, clean))
            .Throttle(PreviewDelay, RxSchedulers.MainThreadScheduler)
            .SwitchMap(options => Signal.FromAsync(token => Task.FromResult(Preview(original, options, token))).SubscribeOn(TaskPoolSequencer.Default))
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .SubscribeSafe(picture => Cleaned = picture, ErrorTrace.Write);
    }

    /// <summary>Gets or sets the small rotation, in degrees.</summary>
    [Reactive]
    public partial string Angle { get; set; } = "0";

    /// <summary>Gets or sets whether to reduce paper noise and light marks.</summary>
    [Reactive]
    public partial bool CleanPaper { get; set; } = true;

    /// <summary>Gets or sets whether the original image is shown.</summary>
    [Reactive]
    public partial bool ShowOriginal { get; set; }

    /// <summary>Gets or sets whether the copy uses a high-resolution lossless image.</summary>
    [Reactive]
    public partial bool KeepTextSharp { get; set; } = true;

    /// <summary>Gets the cleaned preview.</summary>
    [Reactive]
    public partial PageImageSource Cleaned { get; private set; }

    /// <summary>Gets the original preview.</summary>
    public PageImageSource Original { get; }

    /// <summary>Gets whether the rotation is within the allowed range.</summary>
    public bool IsValid => TryAngle(Angle, out _);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => _previews.Dispose();

    /// <summary>Reads a valid rotation from the edit.</summary>
    /// <param name="degrees">Receives the adjustment.</param>
    /// <returns>Whether the input is valid.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal bool TryGetAngle(out float degrees) => TryAngle(Angle, out degrees);

    /// <summary>Reads a small clockwise or anticlockwise rotation.</summary>
    /// <param name="text">The input in the current language.</param>
    /// <param name="degrees">Receives the angle when valid.</param>
    /// <returns>Whether the value describes a small angle.</returns>
    private static bool TryAngle(string text, out float degrees) =>
        float.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out degrees) && MathF.Abs(degrees) <= MaximumDegrees;

    /// <summary>Applies the currently edited settings to the preview.</summary>
    /// <param name="original">The original preview.</param>
    /// <param name="options">The edited settings.</param>
    /// <param name="token">Stops the preview render.</param>
    /// <returns>The rendered preview.</returns>
    private static PageImageSource Preview(PageImageSource original, PreviewOptions options, CancellationToken token) =>
        TryAngle(options.Angle, out var degrees) ? ScanImageCleanup.Apply(original, degrees, options.CleanPaper, token) : original;

    /// <summary>The current preview choices.</summary>
    /// <param name="Angle">The requested angle.</param>
    /// <param name="CleanPaper">Whether paper cleanup is on.</param>
    private readonly record struct PreviewOptions(string Angle, bool CleanPaper);
}
