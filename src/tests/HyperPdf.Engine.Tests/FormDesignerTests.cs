// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;
using HyperPdf.Core.Forms;
using HyperPdf.Core.Geometry;
using HyperPdf.TestAssets;
using HyperPdfLibrary.Document;
using HyperPdfLibrary.Objects;
using HyperPdfLibrary.Writing;
using ReactiveUI.Primitives;

namespace HyperPdf.Engine.Tests;

/// <summary>Tests designing form fields through a HyperPDF document.</summary>
public sealed class FormDesignerTests
{
    /// <summary>The name of the text field.</summary>
    private const string TextName = "Name";

    /// <summary>The left edge of the first widget.</summary>
    private const float Left = 72;

    /// <summary>The top edge of the first widget.</summary>
    private const float Top = 100;

    /// <summary>The width of a widget.</summary>
    private const float Width = 200;

    /// <summary>The height of a widget.</summary>
    private const float Height = 24;

    /// <summary>How far a moved rectangle may differ, in points.</summary>
    private const float Tolerance = 0.01F;

    /// <summary>The character limit set by a change.</summary>
    private const int Limit = 20;

    /// <summary>A page the document does not have.</summary>
    private const int MissingPage = 5;

    /// <summary>The name after the rename.</summary>
    private const string PersonName = "Person.Name";

    /// <summary>A field can be created, read back with its widget where it was placed, changed, renamed and removed, each as one undo step.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task FieldIsCreatedChangedRenamedAndRemoved()
    {
        using var pair = new HyperPdfTestDocument(TestPdf.Create(1));
        var designer = DocumentFeature<IFormDesigner>.Get(pair.Document)!;
        var bounds = new PageRect(Left, Top, Width, Height);

        var created = await designer.CreateField(new(FormFieldKind.Text, TextName, [new(0, bounds)]) { Value = "Ada" }).ToTask();
        var fields = await designer.GetFields().ToTask();
        var widget = fields.Single().Widgets.Single();

        await Assert.That(created.Succeeded).IsTrue();
        await Assert.That(fields.Single().Kind).IsEqualTo(FormFieldKind.Text);
        await Assert.That(fields.Single().Value).IsEqualTo("Ada");
        await Assert.That(widget.Bounds.Left).IsEqualTo(Left).Within(Tolerance);
        await Assert.That(widget.Bounds.Top).IsEqualTo(Top).Within(Tolerance);
        await Assert.That(widget.Bounds.Width).IsEqualTo(Width).Within(Tolerance);

        var changed = await designer.ChangeField(TextName, new() { Value = "Grace", MaxLength = Limit }).ToTask();
        var renamed = await designer.RenameField(TextName, PersonName).ToTask();
        fields = await designer.GetFields().ToTask();

        await Assert.That(changed.Succeeded).IsTrue();
        await Assert.That(renamed.Succeeded).IsTrue();
        await Assert.That(fields.Single().Name).IsEqualTo(PersonName);
        await Assert.That(fields.Single().Value).IsEqualTo("Grace");
        await Assert.That(fields.Single().MaxLength).IsEqualTo(Limit);

        var moved = await designer.MoveWidget(PersonName, 0, new(Left, Top + Height, Width, Height)).ToTask();
        var removed = await designer.RemoveField(PersonName).ToTask();

        await Assert.That(moved.Succeeded).IsTrue();
        await Assert.That(removed.Succeeded).IsTrue();
        await Assert.That((await designer.GetFields().ToTask()).Length).IsEqualTo(0);
    }

    /// <summary>A name that is already used and a field that does not exist are refused with a reason.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task RefusalsComeBackWithAReason()
    {
        using var pair = new HyperPdfTestDocument(TestPdf.Create(1));
        var designer = DocumentFeature<IFormDesigner>.Get(pair.Document)!;
        var design = new FormFieldDesign(FormFieldKind.Text, TextName, [new(0, new(Left, Top, Width, Height))]);
        _ = await designer.CreateField(design).ToTask();

        var duplicate = await designer.CreateField(design).ToTask();
        var missing = await designer.RemoveField("Nothing").ToTask();
        var offPage = await designer.CreateField(design with { Name = "Other", Widgets = [new(MissingPage, new(Left, Top, Width, Height))] }).ToTask();

        await Assert.That(duplicate.Succeeded).IsFalse();
        await Assert.That(duplicate.Problem).IsNotNull();
        await Assert.That(missing.Succeeded).IsFalse();
        await Assert.That(missing.Problem).IsNotNull();
        await Assert.That(offPage.Succeeded).IsFalse();
    }

    /// <summary>Persists a reordered form while leaving a note in its annotation slot.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task SetsKeyboardOrderWithoutMovingTheNote(CancellationToken token)
    {
        using var pair = new HyperPdfTestDocument(TestPdf.CreateWithFreeText());
        var designer = DocumentFeature<IFormDesigner>.Get(pair.Document)!;
        var order = DocumentFeature<IFormOrder>.Get(pair.Document)!;
        var first = new FormFieldDesign(FormFieldKind.Text, TextName, [new(0, new(Left, Top, Width, Height))]);
        var second = first with { Name = PersonName, Widgets = [new(0, new(Left, Top + Height, Width, Height))] };

        var created = await designer.CreateFields([first, second]).ToTask(token);
        var before = await designer.GetFields().ToTask(token);
        var sequence = new List<int>();
        order.GetTabOrder(0, sequence);
        sequence.Reverse();
        var changed = await order.SetTabOrder(0, [.. sequence]).ToTask(token);
        var bytes = HyperPdfTestDocument.Save(pair.Editor);
        using var reopened = new HyperPdfTestDocument(bytes);
        var after = await DocumentFeature<IFormDesigner>.Get(reopened.Document)!.GetFields().ToTask(token);

        await Assert.That(created.Succeeded).IsTrue();
        await Assert.That(changed.Succeeded).IsTrue();
        await Assert.That(after.Single(static field => field.Name == TextName).Widgets.Single().Index)
            .IsEqualTo(before.Single(static field => field.Name == PersonName).Widgets.Single().Index);
        await Assert.That(HyperPdfTestDocument.Read(reopened.Editor, 0)[0].Kind).IsEqualTo(HyperPdf.Core.Annotations.AnnotationKind.TextBox);
    }

    /// <summary>Uses annotation order in the syntax supported by the PDF version.</summary>
    /// <param name="pdf20">Whether the file is PDF 2.0.</param>
    /// <param name="token">Cancels the edit.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task TabOrderUsesVersionSpecificSyntax(bool pdf20, CancellationToken token)
    {
        using var test = new HyperPdfTestDocument(TestPdf.CreateForm("/Tabs /R", false));
        if (pdf20)
        {
            _ = PdfDocumentVersioning.RaiseVersion(test.Document.Document, PdfVersion.Pdf20);
        }

        var order = DocumentFeature<IFormOrder>.Get(test.Document)!;
        List<int> widgets = [];
        order.GetTabOrder(0, widgets);
        widgets.Reverse();

        var changed = await order.SetTabOrder(0, [.. widgets]).ToTask(token);
        using var reopened = PdfDocumentReader.Open(HyperPdfTestDocument.Save(test.Editor), null);
        var page = PdfDocumentPages.GetPage(reopened, 0).Dictionary;

        await Assert.That(changed.Succeeded).IsTrue();
        await Assert.That(page.IsName(KnownName.Tabs, KnownName.A)).IsEqualTo(pdf20);
        await Assert.That(page.Get(KnownName.Tabs).IsNull).IsEqualTo(!pdf20);
    }

    /// <summary>Refuses annotation order changes for structure order and for a PDF/UA claim.</summary>
    /// <param name="tabs">The existing tab entry.</param>
    /// <param name="claimUa">Whether metadata names PDF/UA.</param>
    /// <param name="token">Cancels the edit.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments("/Tabs /S", false)]
    [Arguments("/Tabs /R", true)]
    public async Task RefusesStructureOrderAndAccessibilityClaims(string tabs, bool claimUa, CancellationToken token)
    {
        using var test = new HyperPdfTestDocument(TestPdf.CreateForm(tabs, claimUa));
        var order = DocumentFeature<IFormOrder>.Get(test.Document)!;
        List<int> before = [];
        order.GetTabOrder(0, before);
        var requested = before.ToArray();
        Array.Reverse(requested);

        var refused = await order.SetTabOrder(0, requested).ToTask(token);
        List<int> after = [];
        order.GetTabOrder(0, after);

        await Assert.That(refused.Succeeded).IsFalse();
        await Assert.That(refused.Problem).Contains("Tags panel");
        await Assert.That(after.SequenceEqual(before)).IsTrue();
    }
}
