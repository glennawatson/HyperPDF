// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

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
}
