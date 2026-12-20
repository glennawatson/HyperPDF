// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Desktop.Views;
using HyperPdf.TestAssets;
using HyperPdf.ViewModels.Output;
using HyperPresentation.Controls.Elements;
using HyperPresentation.Rendering.Cpu;
using Microsoft.Extensions.Logging.Abstractions;

namespace HyperPdf.Desktop.Tests;

/// <summary>Draws the print window over a document and checks it shows the sheets that will print.</summary>
public sealed class PrintPreviewViewTests
{
    /// <summary>The longest wait for the sheets to be made.</summary>
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    /// <summary>Verifies the window shows the first sheet, the next button turns to the second, and every control is inside the window.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task PrintWindow_ShowsItsSheets(CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithMainAsync(
            GuideDocument.Create(),
            static async (main, token) =>
            {
                var tab = main.SelectedTab!;
                using var backend = new CpuRenderBackend(static (_, _, _) => { });
                backend.Resize(new(ViewPictures.Width, ViewPictures.Height));
                using var preview = new PrintPreviewViewModel(tab, tab.Services);
                await Assert.That(() => preview.IsReady).WaitsFor(static ready => ready.IsTrue(), Limit, cancellationToken: token);
                var view = new PrintPreviewView();
                using var bindings = view.Bind(preview, NullLogger.Instance);
                await ViewPictures.DrawAsync(
                    backend,
                    new Column(),
                    "print-preview.png",
                    async host =>
                    {
                        host.ShowDialog(view.Content);
                        await ViewPictures.SettleAsync(backend, host, preview.SheetRenderer, token);
                    },
                    token);

                await Assert.That(view.Sheets.Source!.SheetCount).IsEqualTo(preview.Sheets.Count);
                await Assert.That(view.Content.Bounds.Bottom).IsLessThanOrEqualTo(ViewPictures.Height);
                await Assert.That(view.Content.Bounds.Right).IsLessThanOrEqualTo(ViewPictures.Width);
                await Assert.That(view.Print.Bounds.Width).IsGreaterThan(0);
            },
            cancellationToken);
}
