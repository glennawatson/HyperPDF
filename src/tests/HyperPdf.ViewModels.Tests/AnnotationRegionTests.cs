// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Geometry;
using HyperPdf.TestAssets;
using HyperPdfLibrary.Drawing;
using HyperPdfLibrary.Forms.Detection;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Tests for finding places to write on a printed page and starting text in them.</summary>
public sealed class AnnotationRegionTests
{
    /// <summary>The left edge of the place typing starts in.</summary>
    private const float PlaceLeft = 100;

    /// <summary>The top edge of the place typing starts in.</summary>
    private const float PlaceTop = 200;

    /// <summary>The right edge of the place typing starts in.</summary>
    private const float PlaceRight = 300;

    /// <summary>The bottom edge of the place typing starts in.</summary>
    private const float PlaceBottom = 224;

    /// <summary>Half, to find the middle of a place.</summary>
    private const float Half = 0.5F;

    /// <summary>The character boxes in a row of them.</summary>
    private const int RowCells = 8;

    /// <summary>How long a test waits for the page's places to be found.</summary>
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(30);

    /// <summary>How often a test checks whether the places have been found.</summary>
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(20);

    /// <summary>Places on a printed form are found in the background, then a point inside one finds it.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task PrintedForm_PlacesAreFound_AndAPointInsideFindsOne(CancellationToken cancellationToken)
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("printed.pdf", TestPdf.CreateFlatForm())]);
        var annotations = main.SelectedTab!.Annotations;

        _ = annotations.RegionsOn(0);
        await WaitUntilAsync(() => annotations.RegionsOn(0).Length > 0, cancellationToken);
        var regions = annotations.RegionsOn(0);
        var first = regions[0];
        var inside = new PagePoint((first.Bounds.Left + first.Bounds.Right) * Half, (first.Bounds.Top + first.Bounds.Bottom) * Half);

        await Assert.That(regions.Length).IsGreaterThan(0);
        await Assert.That(annotations.RegionsVersion).IsGreaterThan(0);
        await Assert.That(annotations.RegionAt(0, inside)).IsEqualTo(first);
        await Assert.That(annotations.RegionAt(0, new(-1, -1))).IsNull();
    }

    /// <summary>A document that already has fields offers no places to write.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task DocumentWithFields_OffersNoPlaces(CancellationToken cancellationToken)
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("form.pdf", TestPdf.CreateForm())]);
        var annotations = main.SelectedTab!.Annotations;

        await Task.Delay(PollInterval, cancellationToken);

        await Assert.That(annotations.RegionsOn(0).Length).IsEqualTo(0);
    }

    /// <summary>Typing starts inside a place of each kind, at a text size that fits it.</summary>
    /// <param name="kind">The kind of place.</param>
    /// <param name="cells">The character boxes, for a row of them.</param>    /// <returns>A task.</returns>
    [Test]
    [Arguments(PdfFormRegionKind.Underline, 0)]
    [Arguments(PdfFormRegionKind.Box, 0)]
    [Arguments(PdfFormRegionKind.Comb, RowCells)]
    public async Task BeginInRegion_EachKind_StartsTypingThere(PdfFormRegionKind kind, int cells)
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("printed.pdf", TestPdf.CreateFlatForm())]);
        var annotations = main.SelectedTab!.Annotations;
        var region = new PdfFormRegion(new PdfRect(PlaceLeft, PlaceTop, PlaceRight, PlaceBottom), kind, cells);

        var started = annotations.BeginInRegion(0, region);

        await Assert.That(started).IsTrue();
        await Assert.That(annotations.IsEditingText).IsTrue();
        await Assert.That(annotations.TextEdit!.Page).IsEqualTo(0);
        await Assert.That(annotations.CombCells).IsEqualTo(kind == PdfFormRegionKind.Comb ? cells : 0);
        await Assert.That(annotations.TextEdit.Location.X).IsGreaterThanOrEqualTo(PlaceLeft);
        await Assert.That(annotations.TextEdit.WrapWidth).IsGreaterThan(0);
    }

    /// <summary>Waits until a condition holds, or until the wait limit passes, when the assertion that follows reports it.</summary>
    /// <param name="condition">The condition.</param>
    /// <param name="cancellationToken">Ends the wait early.</param>
    /// <returns>A task that completes when the condition holds or the limit passes.</returns>
    private static async Task WaitUntilAsync(Func<bool> condition, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(WaitLimit);
        using var timer = new PeriodicTimer(PollInterval);
        try
        {
            while (!condition())
            {
                _ = await timer.WaitForNextTickAsync(limit.Token);
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
        }
    }
}
