// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Geometry;
using HyperPdf.ViewModels.Viewing;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks local file and page workflows with a real PDF engine.</summary>
public sealed class PageLayoutGuideTests
{
    /// <summary>Checks the grid moves the leading corner to a page-space intersection.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task GuideGridUsesPageCoordinates()
    {
        const float Left = 15F;
        const float Top = 23F;
        const float Width = 50F;
        const float Height = 45F;
        const float BeforeNextGridLine = 40F;
        const float NearTwoGridLines = 70F;
        const float OneGridLine = 36F;
        const float TwoGridLines = OneGridLine * 2;
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("grid.pdf", 1)]);
        var guides = main.SelectedTab!.Guides;

        var snapped = guides.Snap(new(Left, Top, Width, Height), new(BeforeNextGridLine - Left, NearTwoGridLines - Top));

        await Assert.That(snapped).IsEqualTo(new(OneGridLine - Left, TwoGridLines - Top));
    }

    /// <summary>Snaps right and bottom edges at the same screen distance at each zoom.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task GuideSnapUsesScreenDistanceAndBothEdges(CancellationToken token)
    {
        const float Left = 10F;
        const float Top = 20F;
        const float Width = 30F;
        const float Height = 40F;
        const float Drag = 5F;
        const float Gap = 4F;
        const double ZoomedIn = 2D;
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("guides.pdf", 1)]);
        var guides = main.SelectedTab!.Guides;
        var bounds = new PageRect(Left, Top, Width, Height);
        var delta = new PagePoint(Drag, Drag);
        _ = await guides.StartGuidePlacementCommand.Execute(true).ToTask(token);
        await Assert.That(guides.PlaceGuide(0, new(bounds.Right + Drag + Gap, 0))).IsTrue();
        _ = await guides.StartGuidePlacementCommand.Execute(false).ToTask(token);
        await Assert.That(guides.PlaceGuide(0, new(0, bounds.Bottom + Drag + Gap))).IsTrue();
        _ = await guides.ToggleGuideSnapCommand.Execute().ToTask(token);

        await Assert.That(guides.Snap(0, bounds, delta, 1D)).IsEqualTo(new(Drag + Gap, Drag + Gap));
        await Assert.That(guides.Snap(0, bounds, delta, ZoomedIn)).IsEqualTo(delta);
    }

    /// <summary>Keeps minor ruler ticks at useful fractions of the selected unit.</summary>
    /// <param name="unit">The displayed unit.</param>
    /// <param name="divisions">The expected steps per label.</param>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(PageRulerUnit.Millimetres, 5)]
    [Arguments(PageRulerUnit.Inches, 8)]
    public async Task RulerDividesEachUnitEvenly(PageRulerUnit unit, int divisions, CancellationToken token)
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("ruler.pdf", 1)]);
        var guides = main.SelectedTab!.Guides;

        _ = await guides.ChangeRulerUnitCommand.Execute(unit).ToTask(token);

        await Assert.That(guides.RulerDivisions).IsEqualTo(divisions);
    }
}
