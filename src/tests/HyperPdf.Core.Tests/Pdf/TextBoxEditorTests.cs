// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Annotations;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Text;

namespace HyperPdf.Engine.Tests;

/// <summary>Checks that text boxes written to a page are read back with the same words, look and place.</summary>
public sealed class TextBoxEditorTests
{
    /// <summary>The left edge of the boxes written by the tests.</summary>
    private const float Left = 72F;

    /// <summary>The top edge of the boxes written by the tests.</summary>
    private const float Top = 100F;

    /// <summary>The width a long line wraps at.</summary>
    private const float Wrap = 120F;

    /// <summary>The colour of the boxes' text.</summary>
    private const uint Red = 0xFF0000U;

    /// <summary>The size of the boxes' text, in points.</summary>
    private const float Size = 14F;

    /// <summary>The number of boxes in a comb.</summary>
    private const int Cells = 8;

    /// <summary>A page number that the document does not have.</summary>
    private const int MissingPage = 99;

    /// <summary>A larger font size, in points.</summary>
    private const float LargeSize = 28F;

    /// <summary>A loose line height, as a multiple of the font size.</summary>
    private const float LooseLines = 2F;

    /// <summary>A box's words and format are read back as they were written.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task AddTextBox_ThenGetTextBox_ReturnsTheWordsAndFormat()
    {
        using var test = new HyperPdfTestDocument(1);
        var editor = DocumentFeature<ITextBoxEditor>.Get(test.Document)!;
        var format = new TextFormat(StandardFontFamilies.Serif, Size, Red) { IsBold = true, IsItalic = true, IsUnderline = true, Alignment = TextBoxAlignment.Center };

        var index = editor.AddTextBox(0, new(Left, Top), 0, "Hello box", format);
        var read = editor.GetTextBox(0, index);

        await Assert.That(index).IsGreaterThanOrEqualTo(0);
        await Assert.That(read).IsNotNull();
        await Assert.That(read!.Text).IsEqualTo("Hello box");
        await Assert.That(read.Format.FontFamily).IsEqualTo(StandardFontFamilies.Serif);
        await Assert.That(read.Format.FontSize).IsEqualTo(Size);
        await Assert.That(read.Format.Color).IsEqualTo(Red);
        await Assert.That(read.Format.IsBold).IsTrue();
        await Assert.That(read.Format.IsItalic).IsTrue();
        await Assert.That(read.Format.IsUnderline).IsTrue();
        await Assert.That(read.Format.Alignment).IsEqualTo(TextBoxAlignment.Center);
    }

    /// <summary>The three standard families and the three alignments are each kept.</summary>
    /// <param name="family">The font family.</param>
    /// <param name="alignment">How the lines sit.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments("Helvetica", TextBoxAlignment.Left)]
    [Arguments("Times", TextBoxAlignment.Center)]
    [Arguments("Courier", TextBoxAlignment.Right)]
    public async Task AddTextBox_EachStandardFamilyAndAlignment_IsKept(string family, TextBoxAlignment alignment)
    {
        using var test = new HyperPdfTestDocument(1);
        var editor = DocumentFeature<ITextBoxEditor>.Get(test.Document)!;

        var index = editor.AddTextBox(0, new(Left, Top), Wrap, "One two three four five six seven", new(family, Size, Red) { Alignment = alignment });
        var read = editor.GetTextBox(0, index);

        await Assert.That(read).IsNotNull();
        await Assert.That(read!.Format.FontFamily).IsEqualTo(family);
        await Assert.That(read.Format.Alignment).IsEqualTo(alignment);
        await Assert.That(read.WrapWidth).IsEqualTo(Wrap);
    }

    /// <summary>A wrap width makes a long line taller than the same words with no wrap, and line breaks start new lines.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task AddTextBox_WrapWidthAndLineBreaks_MakeTheBoxTaller()
    {
        using var test = new HyperPdfTestDocument(1);
        var editor = DocumentFeature<ITextBoxEditor>.Get(test.Document)!;
        const string words = "One two three four five six seven eight nine ten";

        var flat = editor.GetTextBox(0, editor.AddTextBox(0, new(Left, Top), 0, words, TextFormat.Default))!;
        var wrapped = editor.GetTextBox(0, editor.AddTextBox(0, new(Left, Top), Wrap, words, TextFormat.Default))!;
        var broken = editor.GetTextBox(0, editor.AddTextBox(0, new(Left, Top), 0, "One\nTwo\nThree", TextFormat.Default))!;

        await Assert.That(wrapped.Bounds.Height).IsGreaterThan(flat.Bounds.Height);
        await Assert.That(broken.Bounds.Height).IsGreaterThan(flat.Bounds.Height);
        await Assert.That(broken.Text).Contains("Two");
    }

    /// <summary>A comb of evenly spaced cells and a custom line and character spacing are kept.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task AddTextBox_CombAndSpacing_AreKept()
    {
        using var test = new HyperPdfTestDocument(1);
        var editor = DocumentFeature<ITextBoxEditor>.Get(test.Document)!;
        var format = TextFormat.Default with { CombCells = Cells };

        var comb = editor.GetTextBox(0, editor.AddTextBox(0, new(Left, Top), 0, "12345678", format));
        var spaced = editor.GetTextBox(0, editor.AddTextBox(0, new(Left, Top), 0, "Spaced", TextFormat.Default with { LineSpacing = LooseLines, CharacterSpacing = 1F }));

        await Assert.That(comb).IsNotNull();
        await Assert.That(comb!.Format.CombCells).IsEqualTo(Cells);
        await Assert.That(spaced).IsNotNull();
        await Assert.That(spaced!.Format.LineSpacing).IsEqualTo(LooseLines);
        await Assert.That(spaced.Format.CharacterSpacing).IsEqualTo(1F);
    }

    /// <summary>The first baseline lies below the top of the box, and grows with the font size.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task GetFirstBaseline_IsBelowTheTopAndGrowsWithTheSize()
    {
        using var test = new HyperPdfTestDocument(1);
        var editor = DocumentFeature<ITextBoxEditor>.Get(test.Document)!;

        var small = editor.GetFirstBaseline("Hello", TextFormat.Default);
        var large = editor.GetFirstBaseline("Hello", TextFormat.Default with { FontSize = LargeSize });

        await Assert.That(small).IsGreaterThan(0F);
        await Assert.That(large).IsGreaterThan(small);
    }

    /// <summary>An index with no annotation, or an annotation that is not a text box, reads as nothing.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task GetTextBox_WithoutATextBox_ReturnsNull()
    {
        using var test = new HyperPdfTestDocument(1);
        var editor = DocumentFeature<ITextBoxEditor>.Get(test.Document)!;

        await Assert.That(editor.GetTextBox(0, 0)).IsNull();
        await Assert.That(editor.GetTextBox(0, MissingPage)).IsNull();
        await Assert.That(editor.GetTextBox(MissingPage, 0)).IsNull();
    }

    /// <summary>A page that does not exist takes no text box.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task AddTextBox_OnAMissingPage_ReturnsMinusOne()
    {
        using var test = new HyperPdfTestDocument(1);
        var editor = DocumentFeature<ITextBoxEditor>.Get(test.Document)!;

        await Assert.That(editor.AddTextBox(MissingPage, new(Left, Top), 0, "Nowhere", TextFormat.Default)).IsEqualTo(-1);
    }
}
