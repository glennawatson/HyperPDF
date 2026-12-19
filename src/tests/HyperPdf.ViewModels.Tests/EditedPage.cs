// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Windows.Input;
using HyperPdf.Core.Documents;
using HyperPdf.TestAssets;
using HyperPdf.ViewModels.Markup;
using HyperPdf.ViewModels.Viewing;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>A document in Edit mode whose first page holds a drawing, a picture and two lines of text, none of them touching.</summary>
internal sealed class EditedPage : IDisposable
{
    /// <summary>The first line of text on the page.</summary>
    internal const string FirstLine = "Hello";

    /// <summary>The open document.</summary>
    private readonly OpenPages _pages;

    /// <summary>Initializes a new instance of the <see cref="EditedPage"/> class.</summary>
    /// <param name="pages">The open document.</param>
    private EditedPage(OpenPages pages) => _pages = pages;

    /// <summary>Gets the document's tab.</summary>
    internal DocumentTabViewModel Tab => _pages.Tab;

    /// <summary>Gets the editing of the page.</summary>
    internal PageContentEditViewModel Edit => _pages.Tab.ContentEdit;

    /// <summary>Gets the page editor of the document.</summary>
    internal IPageContentEditor Editor => DocumentFeature<IPageContentEditor>.Get(Tab.TryGetDocument())!;

    /// <inheritdoc/>
    public void Dispose() => _pages.Dispose();

    /// <summary>Opens the document and turns Edit mode on.</summary>
    /// <returns>The page, once its objects are read.</returns>
    internal static async Task<EditedPage> OpenAsync()
    {
        var pages = await OpenPages.OpenAsync(MiniPdf.Build(
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R 7 0 R] /Count 2 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 200 200] /Resources << /Font << /F1 5 0 R >> /XObject << /Im 6 0 R >> >> /Contents 4 0 R >>",
            MiniPdf.Stream(
                string.Empty,
                "0 0 1 rg 1 0 0 RG 2 w 20 140 40 30 re B q 40 0 0 20 100 120 cm /Im Do Q 0 g BT /F1 12 Tf 20 60 Td (Hello) Tj ET BT /F1 12 Tf 90 20 Td (World) Tj ET"),
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>",
            MiniPdf.Stream("/Type /XObject /Subtype /Image /Width 2 /Height 2 /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /ASCIIHexDecode", "FF000000FF000000FFFFFFFF>"),
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 200 200] >>"));
        var page = new EditedPage(pages);
        _ = await page.Edit.ToggleEditingCommand.Execute().ToTask();
        _ = await page.Edit.Load(0).ToTask();
        _ = await TestWait.UntilAsync(() => page.Edit.Pages.ContainsKey(0));
        return page;
    }

    /// <summary>Reads what a page is made of from the document.</summary>
    /// <param name="page">The page.</param>
    /// <returns>The objects.</returns>
    internal Task<PageObjectInfo[]> ReadAsync(int page) => Editor.ReadObjects(page).ToTask();

    /// <summary>Picks the first object of a kind.</summary>
    /// <param name="kind">The kind.</param>
    /// <returns>The object.</returns>
    internal async Task<PageObjectInfo> PickAsync(PageObjectKind kind)
    {
        var found = Array.Find(await ReadAsync(0), item => item.Kind == kind);
        _ = await Edit.Press(0, OpenPages.MiddleOf(found.Bounds), false).ToTask();
        return found;
    }

    /// <summary>Runs a menu command and waits for what it says once it is done.</summary>
    /// <param name="command">The command.</param>
    /// <param name="parameter">What the menu entry passes.</param>
    /// <param name="status">What the status line says once it is done.</param>
    /// <returns>A task that ends once the status says so.</returns>
    internal async Task RunAsync(ICommand command, object? parameter, string status)
    {
        Edit.Status = string.Empty;
        command.Execute(parameter);
        _ = await TestWait.UntilAsync(() => Edit.Status == status, () => $"status: '{Edit.Status}'; notice: '{Tab.Notice}'");
    }
}
