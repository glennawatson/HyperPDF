// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Annotations;
using HyperPdf.Core.Forms;
using HyperPdf.TestAssets;
using HyperPdf.ViewModels.Viewing;
using HyperPresentation.Controls.Sheets;
using HyperPresentation.Core.Accessibility;
using HyperPresentation.Core.Input;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Tests for what a screen reader is told of the pages, and what it can ask of them.</summary>
public sealed class PageReaderTests
{
    /// <summary>The pages of the documents.</summary>
    private const int Pages = 3;

    /// <summary>A place in a page's text.</summary>
    private const int Place = 5;

    /// <summary>Verifies a page is named by its place, and read by its text and blocks.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Page_IsNamedAndReadByItsBlocks()
    {
        using var open = await OpenPages.OpenAsync(StructuredTestPdf.CreateTagged());

        var page = open.Surface.Reader.Read(0)!;

        using (Assert.Multiple())
        {
            await Assert.That(page.Name).StartsWith("Page 1");
            await Assert.That(page.Text).IsNotEmpty();
            await Assert.That(page.Parts.Any(static part => part is { Role: AccessibleRole.Heading, HeadingLevel: > 0 })).IsTrue();
            await Assert.That(page.Parts.All(part => part.Area.Width > 0 && page.Text.Contains(part.Name, StringComparison.Ordinal))).IsTrue();
            await Assert.That(page.Caret).IsEqualTo(-1);
            await Assert.That(page.SelectionStart).IsEqualTo(-1);
            await Assert.That(open.Surface.Reader.Read(Pages + Pages)).IsNull();
        }
    }

    /// <summary>Verifies the items of a list say their place in it.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Lists_CountTheirItems()
    {
        using var open = await OpenPages.OpenAsync(StructuredTestPdf.CreateTagged());

        var items = open.Surface.Reader.Read(0)!.Parts.Where(static part => part.Role == AccessibleRole.ListItem).ToArray();

        await Assert.That(items).IsNotEmpty();
        await Assert.That(items[0].Position).IsEqualTo(1);
        await Assert.That(items[^1].Position).IsEqualTo(items.Length);
        await Assert.That(items[^1].SetSize).IsEqualTo(items.Length);
    }

    /// <summary>Verifies cells, captions and notes say what they are, and text in another language names it.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Notes_SayWhatRolesDoNot()
    {
        using var open = await OpenPages.OpenAsync(MiniPdf.Build(
            "<< /Type /Catalog /Pages 2 0 R /MarkInfo << /Marked true >> /StructTreeRoot 6 0 R /Lang (en-GB) >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 400 400] /Resources 5 0 R /Contents 4 0 R /StructParents 0 >>",
            MiniPdf.Stream(
                string.Empty,
                """
                /TD << /MCID 0 >> BDC BT /F1 12 Tf 50 300 Td (Nine) Tj ET EMC
                /Caption << /MCID 1 >> BDC BT /F1 12 Tf 50 200 Td (Sales) Tj ET EMC
                /Note << /MCID 2 >> BDC BT /F1 12 Tf 50 100 Td (Voir) Tj ET EMC
                """),
            "<< /Font << /F1 << /Type /Font /Subtype /Type1 /BaseFont /Helvetica >> >> >>",
            "<< /Type /StructTreeRoot /K [7 0 R] /ParentTree << /Nums [0 [10 0 R 11 0 R 12 0 R]] >> /ParentTreeNextKey 1 >>",
            "<< /Type /StructElem /S /Document /P 6 0 R /K [8 0 R 11 0 R 12 0 R] >>",
            "<< /Type /StructElem /S /Table /P 7 0 R /K [9 0 R] >>",
            "<< /Type /StructElem /S /TR /P 8 0 R /K [10 0 R] >>",
            "<< /Type /StructElem /S /TD /P 9 0 R /Pg 3 0 R /K 0 >>",
            "<< /Type /StructElem /S /Caption /P 7 0 R /Pg 3 0 R /K 1 >>",
            "<< /Type /StructElem /S /Note /P 7 0 R /Pg 3 0 R /K 2 /Lang (fr) >>"));

        var parts = open.Surface.Reader.Read(0)!.Parts.ToDictionary(static part => part.Name, static part => $"{part.Role}: {part.Description}");

        using (Assert.Multiple())
        {
            await Assert.That(parts["Nine"]).IsEqualTo("TableCell: Table cell, row 1, column 1");
            await Assert.That(parts["Sales"]).IsEqualTo("Label: Caption");
            await Assert.That(parts["Voir"]).IsEqualTo("Paragraph: Footnote, language fr");
        }
    }

    /// <summary>Verifies the caret goes where a reader puts it, and that the selection is told where it is in the text.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task CaretAndSelection_AreInTheText()
    {
        using var open = await OpenPages.TextAsync(Pages);
        var reader = open.Surface.Reader;
        var text = reader.Read(0)!.Text;
        var version = open.Surface.ReadingVersion;

        var moved = reader.MoveCaret(0, Place);
        var elsewhere = reader.MoveCaret(1, Place);
        var at = reader.Read(0)!;
        var changed = open.Surface.ReadingVersion;
        _ = open.Press(Key.Right, KeyModifiers.Shift);
        var one = reader.Read(0)!;
        open.Tab.Selection.Begin(new(0, 0));
        _ = open.Tab.Selection.MoveFocus(new(Pages - 1, 1));
        var middle = reader.Read(1)!;

        using (Assert.Multiple())
        {
            await Assert.That(moved).IsTrue();
            await Assert.That(elsewhere).IsFalse();
            await Assert.That(at.Caret).IsEqualTo(Place);
            await Assert.That(changed).IsGreaterThan(version);
            await Assert.That(open.Tab.IsCaretMode).IsTrue();
            await Assert.That(text[one.SelectionStart..one.SelectionEnd]).IsEqualTo("1");
            await Assert.That(middle.SelectionStart).IsEqualTo(0);
            await Assert.That(middle.SelectionEnd).IsEqualTo(middle.Text.Length);
        }
    }

    /// <summary>Verifies a form's fields are parts with their own roles and states, which a reader can focus and press.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Fields_ArePressedAndFocused()
    {
        using var open = await OpenPages.OpenAsync(TestPdf.CreateForm());
        var reader = open.Surface.Reader;
        var page = reader.Read(0)!;
        var field = IndexOf(page, AccessibleRole.Edit);
        var box = IndexOf(page, AccessibleRole.CheckBox);
        var wasTicked = page.Parts[box].States == AccessibleStates.Checked;

        var focused = reader.Focus(0, field);
        var withFocus = reader.Read(0)!;
        var pressed = reader.Press(0, box);
        var ticked = reader.Read(0)!;

        using (Assert.Multiple())
        {
            await Assert.That(page.FocusedPart).IsEqualTo(-1);
            await Assert.That(page.Parts[field].Text).IsNotNull();
            await Assert.That(focused).IsTrue();
            await Assert.That(withFocus.FocusedPart).IsEqualTo(field);
            await Assert.That(pressed).IsTrue();
            await Assert.That(open.FieldsOn(0).First(static item => item.Kind == FormFieldKind.CheckBox).IsChecked).IsEqualTo(!wasTicked);
            await Assert.That(ticked.Parts[box].States == AccessibleStates.Checked).IsEqualTo(!wasTicked);
            await Assert.That(reader.Press(0, page.Parts.Count)).IsFalse();
            await Assert.That(reader.Focus(1, field)).IsFalse();
        }
    }

    /// <summary>Verifies F2 types in a text box that is picked on the page while the bookmarks are not shown.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Rename_TypesInThePickedTextBox()
    {
        using var open = await OpenPages.OpenAsync(TestPdf.CreateWithFreeText());
        var annotations = open.Tab.Annotations;
        annotations.Select(open.CommentsOn(0).First(static comment => comment.Kind == AnnotationKind.TextBox));

        _ = await open.Tab.RenameSelectionCommand.Execute().ToTask();

        await Assert.That(annotations.TextEdit).IsNotNull();
    }

    /// <summary>Verifies a place in joined text finds the nearest character that is on the page.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task CharacterAt_SkipsAddedCharacters()
    {
        int[] map = [0, -1, Place, -1];

        await Assert.That(PageReadings.CharacterAt(null, Place)).IsEqualTo(Place);
        await Assert.That(PageReadings.CharacterAt(map, 1)).IsEqualTo(Place);
        await Assert.That(PageReadings.CharacterAt(map, map.Length)).IsEqualTo(Place + 1);
        await Assert.That(PageReadings.CharacterAt([-1], 0)).IsEqualTo(0);
    }

    /// <summary>Finds the first part with a role.</summary>
    /// <param name="page">The page.</param>
    /// <param name="role">The role.</param>
    /// <returns>Its place.</returns>
    private static int IndexOf(SheetReading page, AccessibleRole role)
    {
        for (var i = 0; i < page.Parts.Count; i++)
        {
            if (page.Parts[i].Role == role)
            {
                return i;
            }
        }

        return -1;
    }
}
