// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks local file and page workflows with a real PDF engine.</summary>
public sealed class ClipboardPdfTests
{
    /// <summary>Saves copied text as a searchable PDF through the clipboard command.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task ClipboardTextCreatesANewSearchablePdf(CancellationToken token)
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        var path = Path.Combine(test.Directory, "clipboard.pdf");
        using var text = main.ClipboardTextInteraction.RegisterHandler(static context => context.SetOutput("Copied heading\nCafé: €5"));
        using var destination = main.ConvertDestinationInteraction.RegisterHandler(context => context.SetOutput(path));

        _ = await main.CreatePdfFromClipboardTextCommand.Execute().ToTask(token);
        using var created = await test.Services.Engine.Load(path, null).ToTask(token);
        var content = created.GetText(0, 0, created.GetCharacterCount(0));

        await Assert.That(content).Contains("Copied heading");
        await Assert.That(content).Contains("Café: €5");
        var pdf = Encoding.Latin1.GetString(await File.ReadAllBytesAsync(path, token));
        await Assert.That(pdf).Contains("Arimo");
        await Assert.That(pdf).Contains("/FontFile2");
    }
}
