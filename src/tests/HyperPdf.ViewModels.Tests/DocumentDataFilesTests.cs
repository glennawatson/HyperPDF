// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Forms;
using HyperPdf.Core.Text;
using HyperPdf.TestAssets;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Tests the files a document's comments, form answers, text and pictures are saved to and read from.</summary>
public sealed class DocumentDataFilesTests
{
    /// <summary>The words of the comment saved and read back.</summary>
    private const string Words = "Please check this figure";

    /// <summary>The files of answers combined in one spreadsheet.</summary>
    private const int Responses = 2;

    /// <summary>The answer typed in the form.</summary>
    private const string Name = "Ada";

    /// <summary>The side of the picture sample, in pixels.</summary>
    private const int Side = 40;

    /// <summary>Comments saved to a file are added to another copy of the document.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task CommentsGoToAFileAndBack(CancellationToken token)
    {
        using var written = await OpenPages.TextAsync(1);
        _ = written.Tab.Annotations.BeginNoteBubble(0, new(1, 1));
        written.Tab.Annotations.BubbleNoteText = Words;
        _ = written.Tab.Annotations.SaveBubble();
        using var other = await OpenPages.TextAsync(1);
        var file = $"{other.Tab.FilePath}.fdf";
        using var save = written.Tab.ExportInteraction.RegisterHandler(context => context.SetOutput(file));
        using var open = other.Tab.ImportInteraction.RegisterHandler(context => context.SetOutput(file));

        _ = await written.Tab.ExportCommentDataCommand.Execute().ToTask(token);
        var said = written.Tab.Notice;
        _ = await other.Tab.ImportCommentDataCommand.Execute().ToTask(token);

        await Assert.That(said).IsEqualTo("Saved editable comments to pages.pdf.fdf.");
        await Assert.That(other.CommentsOn(0).Single().Contents).IsEqualTo(Words);
        await Assert.That(other.Tab.Notice).IsEqualTo("Imported 1 comments and replies. Skipped 0.");
    }

    /// <summary>A comment file that cannot be read says which files can, and giving up says nothing.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task UnreadableCommentFileSaysSo(CancellationToken token)
    {
        using var pages = await OpenPages.TextAsync(1);
        string? answer = null;
        using var open = pages.Tab.ImportInteraction.RegisterHandler(context => context.SetOutput(answer));

        _ = await pages.Tab.ImportCommentDataCommand.Execute().ToTask(token);
        var given = pages.Tab.Notice;
        answer = $"{pages.Tab.FilePath}.missing.fdf";
        _ = await pages.Tab.ImportCommentDataCommand.Execute().ToTask(token);

        await Assert.That(given).IsNull();
        await Assert.That(pages.Tab.Notice).StartsWith("Could not open the comment data file.");
    }

    /// <summary>The form's answers fill in another copy of the form.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task FormAnswersGoToAFileAndBack(CancellationToken token)
    {
        using var filled = await OpenPages.OpenAsync(TestPdf.CreateForm());
        using var blank = await OpenPages.OpenAsync(TestPdf.CreateForm());
        var text = filled.FieldsOn(0).Find(static field => field is { Kind: FormFieldKind.Text, IsReadOnly: false })!;
        _ = filled.Tab.Forms.Activate(text);
        filled.Tab.Forms.EditText = Name;
        filled.Tab.Forms.Commit();
        var file = $"{blank.Tab.FilePath}.fdf";
        using var save = filled.Tab.ExportInteraction.RegisterHandler(context => context.SetOutput(file));
        using var open = blank.Tab.ImportInteraction.RegisterHandler(context => context.SetOutput(file));

        _ = await filled.Tab.ExportFormDataCommand.Execute(FormDataFormat.Fdf).ToTask(token);
        _ = await blank.Tab.ImportFormDataCommand.Execute().ToTask(token);

        await Assert.That(blank.FieldsOn(0).Find(field => field.Name == text.Name)!.Value).IsEqualTo(Name);
        await Assert.That(blank.Tab.Notice).IsNotEmpty();
    }

    /// <summary>Answers from several files go to one CSV file, a row for each.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task FormResponsesGoToOneSpreadsheet(CancellationToken token)
    {
        var test = new TestServices();
        using var pages = await OpenPages.OpenAsync(TestPdf.CreateForm(), test);
        var tab = pages.Tab;
        var answers = Path.Combine(test.Directory, "answers.xfdf");
        var sheet = Path.Combine(test.Directory, "all.csv");
        var output = answers;
        string[] chosen = [];
        using var save = tab.ExportInteraction.RegisterHandler(context => context.SetOutput(output));
        using var open = tab.FormResponsesInteraction.RegisterHandler(context => context.SetOutput(chosen));
        _ = await tab.ExportFormDataCommand.Execute(FormDataFormat.Xfdf).ToTask(token);
        output = sheet;

        _ = await tab.ExportFormResponsesCommand.Execute().ToTask(token);
        var none = File.Exists(sheet);
        chosen = [answers, answers];
        _ = await tab.ExportFormResponsesCommand.Execute().ToTask(token);
        var lines = await File.ReadAllLinesAsync(sheet, token);

        await Assert.That(none).IsFalse();
        await Assert.That(lines[0]).Contains("Source file");
        await Assert.That(lines.Count(static line => line.Contains("answers.xfdf", StringComparison.Ordinal))).IsEqualTo(Responses);
    }

    /// <summary>The text is saved as HTML and Markdown with each format's own ending.</summary>
    /// <param name="format">The kind of file.</param>
    /// <param name="name">The name suggested.</param>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(DocumentTextFormat.Html, "pages.html")]
    [Arguments(DocumentTextFormat.Markdown, "pages.md")]
    public async Task TextIsSavedInTheFormatAskedFor(DocumentTextFormat format, string name, CancellationToken token)
    {
        var test = new TestServices();
        using var pages = await OpenPages.OpenAsync(TestPdf.Create(1), test);
        var suggested = string.Empty;
        using var save = pages.Tab.ExportInteraction.RegisterHandler(context =>
        {
            suggested = context.Input;
            context.SetOutput(Path.Combine(test.Directory, suggested));
        });

        _ = await pages.Tab.ExportTextCommand.Execute(format).ToTask(token);

        await Assert.That(suggested).IsEqualTo(name);
        await Assert.That(await File.ReadAllTextAsync(Path.Combine(test.Directory, name), token)).Contains(OpenPages.Word);
    }

    /// <summary>A folder that cannot be written to says the file was not saved.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task UnwritableFolderSaysSo(CancellationToken token)
    {
        var test = new TestServices();
        using var pages = await OpenPages.OpenAsync(TestPdf.CreateForm(), test);
        var tab = pages.Tab;
        using var save = tab.ExportInteraction.RegisterHandler(context => context.SetOutput(Path.Combine(test.Directory, "missing", context.Input)));

        _ = await tab.ExportTextCommand.Execute(DocumentTextFormat.PlainText).ToTask(token);
        var text = tab.Notice;
        tab.Notice = null;
        _ = await tab.ExportFormDataCommand.Execute(FormDataFormat.Fdf).ToTask(token);

        await Assert.That(text).StartsWith("Could not save the file: ");
        await Assert.That(tab.Notice).StartsWith("Could not save the file: ");
    }

    /// <summary>The pictures in the document go to the folder chosen, leaving out those smaller than asked.</summary>
    /// <param name="smallest">The smallest size typed.</param>
    /// <param name="files">The files written.</param>
    /// <param name="said">How the notice starts.</param>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments("0", 1, "Saved 1 embedded images in ")]
    [Arguments("500", 0, "No embedded images matched the size you chose.")]
    [Arguments("many", 0, "Could not save the file: Enter a whole number of pixels")]
    public async Task PicturesGoToAFolder(string smallest, int files, string said, CancellationToken token)
    {
        var test = new TestServices();
        using var pages = await OpenPages.OpenAsync(TestPdf.CreateScan(new byte[Side * Side], Side, Side), test);
        var folder = Directory.CreateDirectory(Path.Combine(test.Directory, "pictures")).FullName;
        using var size = pages.Tab.EmbeddedImageMinimumInteraction.RegisterHandler(context => context.SetOutput(smallest));
        using var place = pages.Tab.EmbeddedImageFolderInteraction.RegisterHandler(context => context.SetOutput(folder));

        _ = await pages.Tab.ExportEmbeddedImagesCommand.Execute().ToTask(token);

        await Assert.That(Directory.GetFiles(folder).Length).IsEqualTo(files);
        await Assert.That(pages.Tab.Notice).StartsWith(said);
    }

    /// <summary>A folder that is gone stops the pictures and says how many were saved.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task MissingFolderStopsThePictures(CancellationToken token)
    {
        var test = new TestServices();
        using var pages = await OpenPages.OpenAsync(TestPdf.CreateScan(new byte[Side * Side], Side, Side), test);
        string? typed = null;
        using var size = pages.Tab.EmbeddedImageMinimumInteraction.RegisterHandler(context => context.SetOutput(typed));
        using var place = pages.Tab.EmbeddedImageFolderInteraction.RegisterHandler(context => context.SetOutput(Path.Combine(test.Directory, "gone")));

        _ = await pages.Tab.ExportEmbeddedImagesCommand.Execute().ToTask(token);
        var given = pages.Tab.Notice;
        typed = "0";
        _ = await pages.Tab.ExportEmbeddedImagesCommand.Execute().ToTask(token);

        await Assert.That(given).IsNull();
        await Assert.That(pages.Tab.Notice).StartsWith("The export stopped after saving 0 images.");
    }
}
