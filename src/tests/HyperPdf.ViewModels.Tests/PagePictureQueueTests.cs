// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using HyperPdf.ViewModels.Sidebar;
using HyperPresentation.Controls.Elements;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Tests the pictures of the side panel's page list.</summary>
public sealed class PagePictureQueueTests
{
    /// <summary>The position of the only page read in the first test.</summary>
    private static readonly int[] OnlyTheSecond = [1];

    /// <summary>Verifies that only a page that is read is rendered, and that its picture arrives on its tile.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ReadingATile_RendersThatPageOnly()
    {
        const int Count = 3;
        const int Read = 1;
        List<int> rendered = [];
        IReadOnlyList<Tile> tiles = [];
        using var queue = new PagePictureQueue(
            Pages(Count),
            page =>
            {
                rendered.Add(page);
                return Picture();
            },
            list => tiles = list);

        await Assert.That(tiles.Count).IsEqualTo(Count);
        await Assert.That(tiles[Read].Caption).IsEqualTo("2");
        _ = await TestWait.UntilAsync(() => tiles[Read].Image is not null);

        await Assert.That(rendered).IsEquivalentTo(OnlyTheSecond);
    }

    /// <summary>Verifies that the oldest picture is let go once more are held than the limit.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task BeyondTheLimit_TheOldestPictureIsLetGo()
    {
        const int Count = PagePictureQueue.Most + 1;
        var renders = 0;
        IReadOnlyList<Tile> tiles = [];
        using var queue = new PagePictureQueue(
            Pages(Count),
            _ =>
            {
                renders++;
                return Picture();
            },
            list => tiles = list);

        for (var page = 0; page < Count; page++)
        {
            var wanted = page;
            _ = await TestWait.UntilAsync(() => tiles[wanted].Image is not null);
        }

        await Assert.That(renders).IsEqualTo(Count);
        await Assert.That(tiles.Count(static tile => tile.Image is not null)).IsEqualTo(PagePictureQueue.Most);
    }

    /// <summary>Verifies that a page whose render gave nothing, or failed, can be asked for again.</summary>
    /// <param name="fails">Whether the first render throws rather than giving nothing.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task ARenderWithNoPicture_IsAskedForAgain(bool fails)
    {
        var renders = 0;
        IReadOnlyList<Tile> tiles = [];
        using var queue = new PagePictureQueue(
            Pages(1),
            _ =>
            {
                if (Interlocked.Increment(ref renders) > 1)
                {
                    return Picture();
                }

                return fails ? throw new InvalidOperationException("The first render fails.") : null;
            },
            list => tiles = list);

        _ = await TestWait.UntilAsync(() => tiles[0].Image is not null);

        await Assert.That(renders).IsGreaterThan(1);
    }

    /// <summary>Makes the pages of a document.</summary>
    /// <param name="count">How many.</param>
    /// <returns>The pages.</returns>
    private static ThumbnailItemViewModel[] Pages(int count)
    {
        var pages = new ThumbnailItemViewModel[count];
        for (var i = 0; i < count; i++)
        {
            pages[i] = new(i, (i + 1).ToString(CultureInfo.InvariantCulture), 1, 1);
        }

        return pages;
    }

    /// <summary>Makes a picture of one pixel.</summary>
    /// <returns>The picture.</returns>
    private static ImagePixels Picture() => new(1, 1, new byte[sizeof(uint)]);
}
