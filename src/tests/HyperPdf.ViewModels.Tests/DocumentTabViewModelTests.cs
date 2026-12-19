// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Layout;
using HyperPdf.Core.Settings;
using HyperPdf.TestAssets;
using HyperPresentation.Controls.Sheets;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Tests <see cref="DocumentTabViewModel"/>: moving through the pages, the view of them, reopening and locked files.</summary>
public sealed class DocumentTabViewModelTests
{
    /// <summary>The pages of the documents.</summary>
    private const int Pages = 5;

    /// <summary>The last page's index.</summary>
    private const int LastPage = Pages - 1;

    /// <summary>The index of the page typed as 3.</summary>
    private const int ThirdPage = 2;

    /// <summary>The password of the locked sample.</summary>
    private static readonly string Password = TestPassphrase.Create();

    /// <summary>The first and last page buttons, and typing a page, move the reader; typed words that are no page put the number back.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task GoesToThePageAskedFor(CancellationToken token)
    {
        using var pages = await OpenPages.TextAsync(Pages);
        var tab = pages.Tab;

        _ = await tab.LastPageCommand.Execute().ToTask(token);
        var last = tab.CurrentPageIndex;
        _ = await tab.FirstPageCommand.Execute().ToTask(token);
        var first = tab.CurrentPageIndex;
        tab.PageEntry = " 3 ";
        _ = await tab.GoToPageEntryCommand.Execute().ToTask(token);
        var typed = tab.CurrentPageIndex;
        tab.PageEntry = "nowhere";
        _ = await tab.GoToPageEntryCommand.Execute().ToTask(token);

        await Assert.That(last).IsEqualTo(LastPage);
        await Assert.That(first).IsEqualTo(0);
        await Assert.That(typed).IsEqualTo(ThirdPage);
        await Assert.That(tab.PageEntry).IsEqualTo("3");
        await Assert.That(tab.GetPageDisplay(Pages)).IsEqualTo("6");
    }

    /// <summary>A page number past the end goes to the last page, and Back and Forward step through the jumps.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task StepsBackAndForwardThroughTheJumps(CancellationToken token)
    {
        using var pages = await OpenPages.TextAsync(Pages);
        var tab = pages.Tab;

        tab.PageEntry = "99";
        _ = await tab.GoToPageEntryCommand.Execute().ToTask(token);
        var jumped = tab.CurrentPageIndex;
        tab.ReportPosition(new(jumped, 0), jumped);
        _ = await tab.GoBackCommand.Execute().ToTask(token);
        var back = tab.CurrentPageIndex;
        tab.ReportPosition(new(back, 0), back);
        _ = await tab.GoForwardCommand.Execute().ToTask(token);

        await Assert.That(jumped).IsEqualTo(LastPage);
        await Assert.That(back).IsEqualTo(0);
        await Assert.That(tab.CurrentPageIndex).IsEqualTo(LastPage);
    }

    /// <summary>Scrolling past the pages keeps the page number inside the document.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task FollowsTheScrolledPage(CancellationToken token)
    {
        using var pages = await OpenPages.TextAsync(Pages);
        var tab = pages.Tab;

        _ = await tab.ReportScrolledPageCommand.Execute(1).ToTask(token);
        var scrolled = tab.CurrentPageIndex;
        _ = await tab.ReportScrolledPageCommand.Execute(Pages + Pages).ToTask(token);

        await Assert.That(scrolled).IsEqualTo(1);
        await Assert.That(tab.CurrentPageIndex).IsEqualTo(LastPage);
    }

    /// <summary>The zoom steps, the typed percentage and the fit modes set how big the pages are.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task ZoomsThePages(CancellationToken token)
    {
        const double Large = 1.5;
        using var pages = await OpenPages.TextAsync(1);
        var tab = pages.Tab;

        _ = await tab.FitPageCommand.Execute().ToTask(token);
        var fitted = tab.ZoomMode;
        _ = await tab.FitWidthCommand.Execute().ToTask(token);
        var wide = tab.ZoomMode;
        _ = await tab.ZoomResetCommand.Execute().ToTask(token);
        _ = await tab.ZoomInCommand.Execute().ToTask(token);
        var larger = tab.Zoom;
        _ = await tab.ZoomOutCommand.Execute().ToTask(token);
        var back = tab.Zoom;
        _ = await tab.SetZoomCommand.Execute("150").ToTask(token);
        var typed = tab.Zoom;
        _ = await tab.SetZoomCommand.Execute("-5").ToTask(token);
        var refused = tab.Zoom;
        _ = await tab.ReportUserZoomCommand.Execute(1).ToTask(token);

        await Assert.That(fitted).IsEqualTo(ZoomMode.FitPage);
        await Assert.That(wide).IsEqualTo(ZoomMode.FitWidth);
        await Assert.That(larger).IsGreaterThan(1);
        await Assert.That(back).IsEqualTo(1);
        await Assert.That(typed).IsEqualTo(Large);
        await Assert.That(refused).IsEqualTo(Large);
        await Assert.That(tab.ZoomMode).IsEqualTo(ZoomMode.Free);
        await Assert.That(tab.ZoomText).IsEqualTo("100%");
    }

    /// <summary>Turning the pages goes round through all four ways and back.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task TurnsThePages(CancellationToken token)
    {
        using var pages = await OpenPages.TextAsync(1);
        var tab = pages.Tab;

        _ = await tab.RotateLeftCommand.Execute().ToTask(token);
        var left = tab.Rotation;
        _ = await tab.RotateLeftCommand.Execute().ToTask(token);
        var over = tab.Rotation;
        _ = await tab.RotateRightCommand.Execute().ToTask(token);
        _ = await tab.RotateRightCommand.Execute().ToTask(token);

        await Assert.That(left).IsEqualTo(SheetRotation.CounterClockwise);
        await Assert.That(over).IsNotEqualTo(left);
        await Assert.That(tab.Rotation).IsEqualTo(SheetRotation.None);
    }

    /// <summary>The layout and scrolling menus set their choice by name, and a name that is none changes nothing.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task ChoosesTheLayoutByName(CancellationToken token)
    {
        using var pages = await OpenPages.TextAsync(Pages);
        var tab = pages.Tab;

        _ = await tab.SetLayoutCommand.Execute(nameof(PageLayoutMode.Dual)).ToTask(token);
        _ = await tab.SetLayoutCommand.Execute("Sideways").ToTask(token);
        _ = await tab.SetScrollModeCommand.Execute(nameof(ScrollMode.Wrapped)).ToTask(token);
        _ = await tab.SetScrollModeCommand.Execute("Sideways").ToTask(token);
        var flowing = tab.IsPageByPage;
        _ = await tab.TogglePageByPageCommand.Execute().ToTask(token);

        await Assert.That(tab.LayoutMode).IsEqualTo(PageLayoutMode.Dual);
        await Assert.That(tab.ScrollMode).IsEqualTo(ScrollMode.Wrapped);
        await Assert.That(flowing).IsFalse();
        await Assert.That(tab.IsPageByPage).IsTrue();
    }

    /// <summary>The sidebar hides and shows, and each panel's switch chooses it; switching one off leaves the choice to the one switched on.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task ChoosesTheSidebarPanel(CancellationToken token)
    {
        using var pages = await OpenPages.TextAsync(1);
        var tab = pages.Tab;
        var shown = tab.SidebarVisible;

        _ = await tab.ToggleSidebarCommand.Execute().ToTask(token);
        var toggled = tab.SidebarVisible;
        tab.IsOutlineMode = true;
        var outline = tab.SidebarMode;
        tab.IsAttachmentsMode = true;
        tab.IsOutlineMode = false;
        var attachments = tab.IsAttachmentsMode;
        tab.IsSearchMode = true;
        var search = tab.IsSearchMode;
        tab.IsThumbnailsMode = true;

        await Assert.That(toggled).IsNotEqualTo(shown);
        await Assert.That(outline).IsEqualTo(SidebarMode.Outline);
        await Assert.That(attachments).IsTrue();
        await Assert.That(search).IsTrue();
        await Assert.That(tab.IsThumbnailsMode).IsTrue();
    }

    /// <summary>Caret browsing, presenting and read mode switch on and off, and a notice goes away when dismissed.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task SwitchesTheReadingModes(CancellationToken token)
    {
        using var pages = await OpenPages.TextAsync(1);
        var tab = pages.Tab;

        _ = await tab.ToggleCaretModeCommand.Execute().ToTask(token);
        _ = await tab.PresentCommand.Execute().ToTask(token);
        var presenting = tab.IsPresenting;
        _ = await tab.StopPresentingCommand.Execute().ToTask(token);
        _ = await tab.ReadModeCommand.Execute().ToTask(token);
        var reading = tab.IsReading;
        _ = await tab.ReadModeCommand.Execute().ToTask(token);
        tab.Notice = "Something happened";
        var said = tab.Notice;
        _ = await tab.DismissNoticeCommand.Execute().ToTask(token);

        await Assert.That(tab.IsCaretMode).IsTrue();
        await Assert.That(presenting).IsTrue();
        await Assert.That(tab.IsPresenting).IsFalse();
        await Assert.That(reading).IsTrue();
        await Assert.That(tab.IsReading).IsFalse();
        await Assert.That(said).IsEqualTo("Something happened");
        await Assert.That(tab.Notice).IsNull();
    }

    /// <summary>A file changed on disk offers to reload, waits when told to, and reloads on the same page.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task OffersToReloadAChangedFile(CancellationToken token)
    {
        var test = new TestServices();
        test.Services.Settings.FileChangeAction = FileChangeAction.AskToReload;
        using var pages = await OpenPages.OpenAsync(TestPdf.Create(Pages), test);
        var tab = pages.Tab;
        _ = await tab.LastPageCommand.Execute().ToTask(token);

        await File.WriteAllBytesAsync(tab.FilePath, TestPdf.Create(Pages + 1), token);
        tab.CheckChangedFile();
        var offered = tab.HasPendingReload;
        _ = await tab.DismissReloadCommand.Execute().ToTask(token);
        var dismissed = tab.HasPendingReload;
        _ = await tab.ReloadCommand.Execute().ToTask(token);
        _ = await TestWait.UntilAsync(() => tab.IsLoaded && tab.PageCount == Pages + 1);

        await Assert.That(offered).IsTrue();
        await Assert.That(dismissed).IsFalse();
        await Assert.That(tab.CurrentPageIndex).IsEqualTo(LastPage);
    }

    /// <summary>With reloading left to the app, a changed file is read again by itself.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task ReloadsAChangedFileByItself(CancellationToken token)
    {
        var test = new TestServices();
        test.Services.Settings.FileChangeAction = FileChangeAction.ReloadAutomatically;
        using var pages = await OpenPages.OpenAsync(TestPdf.Create(1), test);
        var tab = pages.Tab;

        await File.WriteAllBytesAsync(tab.FilePath, TestPdf.Create(Pages), token);
        tab.CheckChangedFile();

        await Assert.That(await TestWait.UntilAsync(() => tab.IsLoaded && tab.PageCount == Pages)).IsTrue();
    }

    /// <summary>A locked file asks for its password, asks again after a wrong one, and opens with the right one.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task OpensALockedFileWithItsPassword(CancellationToken token)
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        main.Open([test.CreateDocument("locked.pdf", UserPasswordPdf.Create(Password, Password))]);
        var tab = main.SelectedTab!;
        _ = await TestWait.UntilAsync(() => tab.NeedsPassword);
        var document = tab.TryGetDocument();

        tab.PasswordEntry = "wrong";
        _ = await tab.SubmitPasswordCommand.Execute().ToTask(token);
        var again = tab.NeedsPassword;
        tab.PasswordEntry = Password;
        _ = await tab.SubmitPasswordCommand.Execute().ToTask(token);

        await Assert.That(document).IsNull();
        await Assert.That(again).IsTrue();
        await Assert.That(tab.NeedsPassword).IsFalse();
        await Assert.That(tab.PasswordEntry).IsEmpty();
        await Assert.That(tab.IsLoaded).IsTrue();
        await Assert.That(tab.PageCount).IsEqualTo(1);
    }

    /// <summary>A damaged file says why it cannot be shown, and gives no document.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task DamagedFileSaysWhy()
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        main.Open([test.CreateDocument("damaged.pdf", "not a PDF"u8.ToArray())]);
        var tab = main.SelectedTab!;

        _ = await TestWait.UntilAsync(() => tab.ErrorMessage is { Length: > 0 });

        await Assert.That(tab.IsLoaded).IsFalse();
        await Assert.That(tab.TryGetDocument()).IsNull();
        await Assert.That(tab.Save(tab.FilePath)).IsFalse();
    }

    /// <summary>The certificate file is chosen in a picker, and is asked for before trying again without one.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task AsksForTheCertificateFile(CancellationToken token)
    {
        using var pages = await OpenPages.TextAsync(1);
        var tab = pages.Tab;
        var answer = "recipient.p12";
        using var picker = tab.CertificateBrowseInteraction.RegisterHandler(context => context.SetOutput(answer));

        _ = await tab.SubmitCertificateCommand.Execute().ToTask(token);
        var asked = tab.CertificateError;
        _ = await tab.BrowseCertificateCommand.Execute().ToTask(token);
        var chosen = tab.CertificatePathEntry;
        answer = null;
        _ = await tab.BrowseCertificateCommand.Execute().ToTask(token);
        var kept = tab.CertificatePathEntry;
        tab.CertificatePasswordEntry = Password;
        _ = await tab.SubmitCertificateCommand.Execute().ToTask(token);

        await Assert.That(asked).IsEqualTo("Choose a certificate file first.");
        await Assert.That(chosen).IsEqualTo("recipient.p12");
        await Assert.That(kept).IsEqualTo(chosen);
        await Assert.That(tab.CertificatePasswordEntry).IsEmpty();
        await Assert.That(tab.CertificateError).IsEqualTo("The certificate file 'recipient.p12' could not be read.");
        await Assert.That(tab.NeedsCertificate).IsTrue();
    }

    /// <summary>Save As writes the copy where asked, and giving up writes nothing.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task SavesACopyWhereAsked(CancellationToken token)
    {
        var test = new TestServices();
        using var pages = await OpenPages.OpenAsync(TestPdf.Create(1), test);
        var tab = pages.Tab;
        string? suggested = null;
        string? answer = null;
        using var picker = tab.SaveAsInteraction.RegisterHandler(context =>
        {
            suggested = context.Input;
            context.SetOutput(answer);
        });
        var destination = Path.Combine(test.Directory, "copy.pdf");

        _ = await tab.SaveAsCommand.Execute().ToTask(token);
        var none = File.Exists(destination);
        answer = destination;
        _ = await tab.SaveAsCommand.Execute().ToTask(token);

        await Assert.That(suggested).IsEqualTo("pages.pdf");
        await Assert.That(none).IsFalse();
        await Assert.That(File.Exists(destination)).IsTrue();
    }
}
