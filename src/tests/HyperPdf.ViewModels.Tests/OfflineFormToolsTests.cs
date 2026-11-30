// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;
using HyperPdf.Core.Forms;
using HyperPdf.TestAssets;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks local file and page workflows with a real PDF engine.</summary>
public sealed class OfflineFormToolsTests
{
    /// <summary>Checks a printed form can become fillable through the review command.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task CreatesOnlyApprovedDetectedFields(CancellationToken token)
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("printed.pdf", TestPdf.CreateFlatForm())]);
        var tab = main.SelectedTab!;
        var design = tab.FormDesign;
        using var review = design.ReviewDetectedFieldsInteraction.RegisterHandler(static context =>
        {
            context.Input.SetSelected(0, true);
            context.SetOutput(true);
        });

        _ = await design.DetectFieldsCommand.Execute().ToTask(token);
        var editor = DocumentFeature<IFormDesigner>.Get(tab.TryGetDocument())!;
        var fields = await editor.GetFields().ToTask(token);

        await Assert.That(fields.Length).IsEqualTo(1);
        await Assert.That(fields[0].Kind).IsEqualTo(FormFieldKind.Text);
    }
}
