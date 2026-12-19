// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Windows.Input;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using HyperPdf.TestAssets;
using HyperPdf.ViewModels.Markup;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks the menu commands that change what is picked on a page, by what the page holds afterwards.</summary>
public sealed class PageObjectMenuTests
{
    /// <summary>How far a box may be from where it should be, in points.</summary>
    private const float Tolerance = 1.5F;

    /// <summary>The side of the pictures the tests put on a page, in pixels.</summary>
    private const int PictureSide = 2;

    /// <summary>The bytes of each pixel of those pictures.</summary>
    private const int PixelBytes = 3;

    /// <summary>What the status line says once an object is added.</summary>
    private const string AddedText = "Added. Drag its handles to size it, or drag it to move it.";

    /// <summary>What the status line says once the line ends are changed.</summary>
    private const string EndsText = "Changed the line ends.";

    /// <summary>What the status line says once the line corners are changed.</summary>
    private const string CornersText = "Changed the line corners.";

    /// <summary>What the status line says once the dashes are changed.</summary>
    private const string DashesText = "Changed the dashes.";

    /// <summary>What the status line says once an object is turned.</summary>
    private const string TurnedText = "Turned.";

    /// <summary>What the status line says once an object is flipped.</summary>
    private const string FlippedText = "Flipped.";

    /// <summary>What the status line says once the line colour is changed.</summary>
    private const string LineColourText = "Changed the line colour.";

    /// <summary>Red, as a menu entry passes it.</summary>
    private const string RedHex = "FF0000";

    /// <summary>The share a crop command cuts off the left side.</summary>
    private const string CropLeft = "left:10";

    /// <summary>Gets the commands that work on one picked object.</summary>
    /// <returns>The cases.</returns>
    public static IEnumerable<PageObjectMenuCase> OneObject() =>
    [
        new("turn right", PageObjectKind.Drawing, static edit => edit.TurnRightCommand, null, TurnedText, IsTurned),
        new("turn left", PageObjectKind.Drawing, static edit => edit.TurnLeftCommand, null, TurnedText, IsTurned),
        new("flip across", PageObjectKind.Image, static edit => edit.FlipAcrossCommand, null, FlippedText, IsInPlace),
        new("flip down", PageObjectKind.Image, static edit => edit.FlipDownCommand, null, FlippedText, IsInPlace),
        new("grow", PageObjectKind.Image, static edit => edit.GrowPickedCommand, null, "Resized.", static (before, after) => after.Bounds.Width > before.Bounds.Width + 1),
        new("shrink", PageObjectKind.Image, static edit => edit.ShrinkPickedCommand, null, "Resized.", static (before, after) => after.Bounds.Width < before.Bounds.Width - 1),
        new("duplicate", PageObjectKind.Drawing, static edit => edit.DuplicateObjectCommand, null, "Duplicated.", static (before, after) => after.Index != before.Index),
        new("bring to front", PageObjectKind.Drawing, static edit => edit.BringToFrontCommand, null, "Brought to the front.", static (before, after) => after.Index > before.Index),
        new("bring forward", PageObjectKind.Drawing, static edit => edit.BringForwardCommand, null, "Brought forward one step.", IsInPlace),
        new("send back", PageObjectKind.Image, static edit => edit.SendBackwardCommand, null, "Sent back one step.", IsInPlace),
        new("send to back", PageObjectKind.Image, static edit => edit.SendToBackCommand, null, "Sent to the back.", static (before, after) => after.Index < before.Index),
        new("fill", PageObjectKind.Drawing, static edit => edit.SetPickedFillCommand, RedHex, "Changed the fill colour.", IsInPlace),
        new("line colour", PageObjectKind.Drawing, static edit => edit.SetPickedLineCommand, "00FF00", LineColourText, IsInPlace),
        new("dotted", PageObjectKind.Drawing, static edit => edit.SetPickedDashCommand, nameof(PageLineDash.Dotted), DashesText, IsInPlace),
        new("dash and dot", PageObjectKind.Drawing, static edit => edit.SetPickedDashCommand, nameof(PageLineDash.DashDot), DashesText, IsInPlace),
        new("solid", PageObjectKind.Drawing, static edit => edit.SetPickedDashCommand, nameof(PageLineDash.Solid), DashesText, IsInPlace),
        new("round ends", PageObjectKind.Drawing, static edit => edit.SetPickedCapCommand, nameof(PageLineCap.Round), EndsText, IsInPlace),
        new("square ends", PageObjectKind.Drawing, static edit => edit.SetPickedCapCommand, nameof(PageLineCap.Square), EndsText, IsInPlace),
        new("flat ends", PageObjectKind.Drawing, static edit => edit.SetPickedCapCommand, nameof(PageLineCap.Butt), EndsText, IsInPlace),
        new("round corners", PageObjectKind.Drawing, static edit => edit.SetPickedJoinCommand, nameof(PageLineJoin.Round), CornersText, IsInPlace),
        new("cut corners", PageObjectKind.Drawing, static edit => edit.SetPickedJoinCommand, nameof(PageLineJoin.Bevel), CornersText, IsInPlace),
        new("sharp corners", PageObjectKind.Drawing, static edit => edit.SetPickedJoinCommand, nameof(PageLineJoin.Miter), CornersText, IsInPlace),
        new("font", PageObjectKind.Text, static edit => edit.ApplyTextFontCommand, null, "Changed the font.", static (before, after) => after.Text == before.Text),
        new("text size", PageObjectKind.Text, static edit => edit.SetPickedTextSizeCommand, "24", "Changed the font.", static (before, after) => after.Bounds.Width > before.Bounds.Width + 1),
        new("crop a picture", PageObjectKind.Image, static edit => edit.CropPickedPictureCommand, CropLeft, "Cropped the picture.", IsInPlace),
        new("crop a drawing", PageObjectKind.Drawing, static edit => edit.CropPickedPictureCommand, CropLeft, "Cropped it.", IsInPlace),
    ];

    /// <summary>Each menu command changes the picked object, keeps an object picked and tells nobody of a failure.</summary>
    /// <param name="menu">The command and what it should do.</param>
    /// <returns>A task.</returns>
    [Test]
    [MethodDataSource(nameof(OneObject))]
    public async Task MenuCommandChangesThePickedObject(PageObjectMenuCase menu)
    {
        using var page = await EditedPage.OpenAsync();
        var before = await page.PickAsync(menu.Kind);

        await page.RunAsync(menu.Command(page.Edit), menu.Parameter, menu.Status);
        var after = page.Edit.Selected;

        using (Assert.Multiple())
        {
            await Assert.That(after).IsNotNull();
            await Assert.That(page.Tab.ContentVersion).IsGreaterThan(0);
            await Assert.That(after!.Object.Kind).IsEqualTo(menu.Kind);
            await Assert.That(menu.Holds(before, after.Object)).IsTrue().Because($"it was {before.Index} at {before.Bounds} and is {after.Object.Index} at {after.Object.Bounds}");
            await Assert.That(page.Tab.Notice).IsNull();
        }
    }

    /// <summary>The colours chosen in a menu are the ones the object is then painted with.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ColoursFromTheMenuPaintTheObject()
    {
        const uint Red = 0xFFFF0000;
        const uint Green = 0xFF00FF00;
        using var page = await EditedPage.OpenAsync();
        _ = await page.PickAsync(PageObjectKind.Drawing);

        await page.RunAsync(page.Edit.SetPickedFillCommand, RedHex, "Changed the fill colour.");
        await page.RunAsync(page.Edit.SetPickedLineCommand, "00FF00", LineColourText);
        var style = await page.Editor.ReadStyle(0, page.Edit.Selected!.Object.Index).ToTask();

        using (Assert.Multiple())
        {
            await Assert.That(style.Fill).IsEqualTo(Red);
            await Assert.That(style.Stroke).IsEqualTo(Green);
        }
    }

    /// <summary>With nothing picked, no menu command touches the page.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task MenuCommandsLeaveThePageAloneWithNothingPicked()
    {
        using var page = await EditedPage.OpenAsync();
        var before = await page.ReadAsync(0);
        ICommand[] many =
        [
            page.Edit.AlignLeftCommand, page.Edit.SpreadAcrossCommand, page.Edit.CopyPickedObjectCommand, page.Edit.CutPickedObjectCommand,
            page.Edit.PasteObjectCommand, page.Edit.EditPickedParagraphCommand, page.Edit.EditPickedTextCommand, page.Edit.RemovePickedCommand,
        ];

        foreach (var menu in OneObject())
        {
            menu.Command(page.Edit).Execute(menu.Parameter);
        }

        foreach (var command in many)
        {
            command.Execute(null);
        }

        var after = await page.ReadAsync(0);

        using (Assert.Multiple())
        {
            await Assert.That(after).IsEquivalentTo(before);
            await Assert.That(page.Edit.Selected).IsNull();
            await Assert.That(page.Edit.Clipboard).IsNull();
            await Assert.That(page.Tab.ContentVersion).IsEqualTo(0);
        }
    }

    /// <summary>Words a menu entry should never pass change nothing.</summary>
    /// <param name="words">The words.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments("")]
    [Arguments("nothing")]
    [Arguments("-1")]
    [Arguments("middle:10")]
    [Arguments("left:60")]
    public async Task WordsThatMeanNothingChangeNothing(string words)
    {
        using var page = await EditedPage.OpenAsync();
        _ = await page.PickAsync(PageObjectKind.Image);
        var status = page.Edit.Status;
        ICommand[] commands =
        [
            page.Edit.SetPickedFillCommand, page.Edit.SetPickedLineCommand, page.Edit.SetPickedOpacityCommand, page.Edit.SetPickedBlendCommand,
            page.Edit.SetPickedGradientCommand, page.Edit.SetPickedTextSizeCommand, page.Edit.CropPickedPictureCommand, page.Edit.ChooseTextFamilyCommand,
        ];

        foreach (var command in commands)
        {
            command.Execute(words);
        }

        using (Assert.Multiple())
        {
            await Assert.That(page.Edit.Status).IsEqualTo(status);
            await Assert.That(page.Edit.NewTextFamily).IsEqualTo(PageTextFamily.Sans);
            await Assert.That(page.Tab.ContentVersion).IsEqualTo(0);
        }
    }

    /// <summary>Lining up puts the chosen edge or middle of every object in one line.</summary>
    /// <param name="alignment">What to line up.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(PageObjectAlignment.Left)]
    [Arguments(PageObjectAlignment.Centre)]
    [Arguments(PageObjectAlignment.Right)]
    [Arguments(PageObjectAlignment.Top)]
    [Arguments(PageObjectAlignment.Middle)]
    [Arguments(PageObjectAlignment.Bottom)]
    public async Task LinesUpEveryPickedObject(PageObjectAlignment alignment)
    {
        using var page = await EditedPage.OpenAsync();
        ((ICommand)page.Edit.PickEveryObjectCommand).Execute(null);
        _ = await TestWait.UntilAsync(() => page.Edit.PickedCount > 1);
        var count = page.Edit.PickedCount;
        ICommand command = alignment switch
        {
            PageObjectAlignment.Left => page.Edit.AlignLeftCommand,
            PageObjectAlignment.Centre => page.Edit.AlignCentreCommand,
            PageObjectAlignment.Right => page.Edit.AlignRightCommand,
            PageObjectAlignment.Top => page.Edit.AlignTopCommand,
            PageObjectAlignment.Middle => page.Edit.AlignMiddleCommand,
            _ => page.Edit.AlignBottomCommand,
        };

        await page.RunAsync(command, null, "Lined up.");
        var places = Array.ConvertAll([page.Edit.Selected!, .. page.Edit.Group], pick => PlaceOf(pick.Object.Bounds, alignment));

        using (Assert.Multiple())
        {
            await Assert.That(page.Edit.PickedCount).IsEqualTo(count);
            await Assert.That(places.Max() - places.Min()).IsLessThan(Tolerance);
        }
    }

    /// <summary>Several picked objects turn, flip, spread and are removed together, and each is one step to undo.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ChangesSeveralPickedObjectsTogether()
    {
        using var page = await EditedPage.OpenAsync();
        var before = await page.ReadAsync(0);
        _ = await page.Edit.PickEveryObject(0).ToTask();
        var box = page.Edit.GroupBounds();

        await page.RunAsync(page.Edit.TurnRightCommand, null, TurnedText);
        var turned = page.Edit.GroupBounds();
        await page.RunAsync(page.Edit.FlipAcrossCommand, null, FlippedText);
        await page.RunAsync(page.Edit.FlipDownCommand, null, FlippedText);
        await page.RunAsync(page.Edit.SetPickedLineCommand, RedHex, LineColourText);
        await page.RunAsync(page.Edit.SpreadAcrossCommand, null, "Spread evenly.");
        await page.RunAsync(page.Edit.SpreadDownCommand, null, "Spread evenly.");
        await page.RunAsync(page.Edit.RemovePickedCommand, null, "Removed.");
        var removed = await page.ReadAsync(0);
        _ = await page.Tab.Pages.UndoCommand.Execute().ToTask();
        var restored = await page.ReadAsync(0);

        using (Assert.Multiple())
        {
            await Assert.That(turned.Width).IsEqualTo(box.Height).Within(Tolerance);
            await Assert.That(turned.Height).IsEqualTo(box.Width).Within(Tolerance);
            await Assert.That(removed).IsEmpty();
            await Assert.That(page.Edit.Selected).IsNull();
            await Assert.That(restored.Length).IsEqualTo(before.Length);
        }
    }

    /// <summary>Pressing more objects adds them to the pick, pressing one again takes it out, and the first pick hands over to the next.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ExtendingThePickAddsAndTakesOut()
    {
        using var page = await EditedPage.OpenAsync();
        var all = await page.ReadAsync(0);
        _ = await page.Edit.Press(0, OpenPages.MiddleOf(all[0].Bounds), false).ToTask();

        _ = await page.Edit.ExtendPick(0, OpenPages.MiddleOf(all[1].Bounds)).ToTask();
        _ = await page.Edit.ExtendPick(0, OpenPages.MiddleOf(all[2].Bounds)).ToTask();
        var three = page.Edit.PickedCount;
        var overSecond = page.Edit.IsOverPicked(0, OpenPages.MiddleOf(all[1].Bounds));
        var overFourth = page.Edit.IsOverPicked(0, OpenPages.MiddleOf(all[3].Bounds));
        _ = await page.Edit.ExtendPick(0, OpenPages.MiddleOf(all[2].Bounds)).ToTask();
        var two = page.Edit.PickedCount;
        _ = await page.Edit.ExtendPick(0, OpenPages.MiddleOf(all[0].Bounds)).ToTask();
        var handedOver = page.Edit.Selected!.Object.Index;
        _ = await page.Edit.ExtendPick(0, OpenPages.MiddleOf(all[1].Bounds)).ToTask();
        _ = await page.Edit.ExtendPick(-1, default).ToTask();

        using (Assert.Multiple())
        {
            await Assert.That(three).IsEqualTo(all.Length - 1);
            await Assert.That(overSecond).IsTrue();
            await Assert.That(overFourth).IsFalse();
            await Assert.That(two).IsEqualTo(all.Length - 1 - 1);
            await Assert.That(handedOver).IsEqualTo(all[1].Index);
            await Assert.That(page.Edit.PickedCount).IsEqualTo(0);
        }
    }

    /// <summary>The menus add a shape, a line and text in the middle of the page, and pick what was added.</summary>
    /// <param name="kind">What to add.</param>
    /// <param name="expected">The kind of object the page then holds.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(PageObjectDraftKind.Rectangle, PageObjectKind.Drawing)]
    [Arguments(PageObjectDraftKind.Ellipse, PageObjectKind.Drawing)]
    [Arguments(PageObjectDraftKind.Line, PageObjectKind.Drawing)]
    [Arguments(PageObjectDraftKind.Text, PageObjectKind.Text)]
    public async Task AddsAnObjectAndPicksIt(PageObjectDraftKind kind, PageObjectKind expected)
    {
        using var page = await EditedPage.OpenAsync();
        var before = await page.ReadAsync(0);
        ICommand command = kind switch
        {
            PageObjectDraftKind.Rectangle => page.Edit.AddRectangleCommand,
            PageObjectDraftKind.Ellipse => page.Edit.AddEllipseCommand,
            PageObjectDraftKind.Line => page.Edit.AddLineCommand,
            _ => page.Edit.AddTextCommand,
        };

        await page.RunAsync(command, null, AddedText);
        var after = await page.ReadAsync(0);

        using (Assert.Multiple())
        {
            await Assert.That(after.Length).IsEqualTo(before.Length + 1);
            await Assert.That(page.Edit.Selected?.Object.Kind).IsEqualTo(expected);
        }
    }

    /// <summary>The font chosen in the menu is the one new text is set in.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task NewTextTakesTheFontChosen()
    {
        using var page = await EditedPage.OpenAsync();

        ((ICommand)page.Edit.ChooseTextFamilyCommand).Execute(nameof(PageTextFamily.Serif));
        ((ICommand)page.Edit.ToggleTextBoldCommand).Execute(null);
        ((ICommand)page.Edit.ToggleTextItalicCommand).Execute(null);
        await page.RunAsync(page.Edit.AddTextCommand, null, AddedText);

        using (Assert.Multiple())
        {
            await Assert.That(page.Edit.NewTextFamily).IsEqualTo(PageTextFamily.Serif);
            await Assert.That(page.Edit.NewTextBold).IsTrue();
            await Assert.That(page.Edit.NewTextItalic).IsTrue();
            await Assert.That(page.Edit.Selected!.Object.Text).IsEqualTo("New text");
        }
    }

    /// <summary>Cutting takes the object off its page, and pasting puts it on the page shown.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task CutAndPasteMovesAnObjectToThePageShown()
    {
        using var page = await EditedPage.OpenAsync();
        var before = await page.ReadAsync(0);
        _ = await page.PickAsync(PageObjectKind.Drawing);

        ((ICommand)page.Edit.CopyPickedObjectCommand).Execute(null);
        var copied = page.Edit.Clipboard;
        page.Tab.CurrentPageIndex = 1;
        await page.RunAsync(page.Edit.PasteObjectCommand, null, "Pasted.");
        var pasted = await page.ReadAsync(1);
        _ = await page.PickAsync(PageObjectKind.Drawing);
        await page.RunAsync(page.Edit.CutPickedObjectCommand, null, "Removed.");
        var left = await page.ReadAsync(0);

        using (Assert.Multiple())
        {
            await Assert.That(copied).IsNotNull();
            await Assert.That(pasted.Length).IsEqualTo(1);
            await Assert.That(pasted[0].Kind).IsEqualTo(PageObjectKind.Drawing);
            await Assert.That(left.Length).IsEqualTo(before.Length - 1);
        }
    }

    /// <summary>A chosen picture is placed on the page and picked; giving up the choice adds nothing.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task PlacesAChosenPicture()
    {
        using var page = await EditedPage.OpenAsync();
        using var file = new PictureFile(U3dPng.Rgb(PictureSide, PictureSide, new byte[PictureSide * PictureSide * PixelBytes]));
        var before = await page.ReadAsync(0);
        string? chosen = null;
        using var choose = page.Tab.Annotations.ChoosePictureInteraction.RegisterHandler(context => context.SetOutput(chosen));

        ((ICommand)page.Edit.AddPictureCommand).Execute(null);
        var givenUp = await page.ReadAsync(0);
        chosen = file.Path;
        await page.RunAsync(page.Edit.AddPictureCommand, null, AddedText);
        var after = await page.ReadAsync(0);

        using (Assert.Multiple())
        {
            await Assert.That(givenUp.Length).IsEqualTo(before.Length);
            await Assert.That(after.Length).IsEqualTo(before.Length + 1);
            await Assert.That(page.Edit.Selected!.Object.Kind).IsEqualTo(PageObjectKind.Image);
            await Assert.That(page.Edit.Selected.Object.Index).IsNotEqualTo(before[1].Index);
        }
    }

    /// <summary>A file that is not a picture, and a file that is missing, are told to the reader and leave the page alone.</summary>
    /// <param name="replace">Whether the picked picture is replaced, rather than a new one added.</param>
    /// <param name="missing">Whether the file is missing.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(false, false)]
    [Arguments(false, true)]
    [Arguments(true, false)]
    [Arguments(true, true)]
    public async Task APictureThatCannotBeReadIsToldToTheReader(bool replace, bool missing)
    {
        using var page = await EditedPage.OpenAsync();
        using var file = new PictureFile("not a picture"u8.ToArray());
        var before = await page.ReadAsync(0);
        _ = await page.PickAsync(PageObjectKind.Image);
        using var choose = page.Tab.Annotations.ChoosePictureInteraction.RegisterHandler(context => context.SetOutput(missing ? $"{file.Path}.gone" : file.Path));
        ICommand command = replace ? page.Edit.ReplacePickedPictureCommand : page.Edit.AddPictureCommand;

        command.Execute(null);
        _ = await TestWait.UntilAsync(() => page.Tab.Notice is not null, () => page.Edit.Status);

        await Assert.That((await page.ReadAsync(0)).Length).IsEqualTo(before.Length);
    }

    /// <summary>Another picture is drawn in place of the picked one, in the same frame.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ReplacesThePickedPictureInItsFrame()
    {
        using var page = await EditedPage.OpenAsync();
        using var file = new PictureFile(U3dPng.Rgb(PictureSide, PictureSide, new byte[PictureSide * PictureSide * PixelBytes]));
        var before = await page.PickAsync(PageObjectKind.Image);
        using var choose = page.Tab.Annotations.ChoosePictureInteraction.RegisterHandler(context => context.SetOutput(file.Path));

        await page.RunAsync(page.Edit.ReplacePickedPictureCommand, null, "Replaced the picture.");

        await Assert.That(IsInPlace(before, page.Edit.Selected!.Object)).IsTrue();
    }

    /// <summary>The picked picture is saved to the file chosen, under a name that says which page it came from.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task SavesThePickedPicture()
    {
        using var page = await EditedPage.OpenAsync();
        using var file = new PictureFile([]);
        _ = await page.PickAsync(PageObjectKind.Image);
        var offered = string.Empty;
        using var save = page.Tab.PageTools.SaveImageInteraction.RegisterHandler(context =>
        {
            offered = context.Input;
            context.SetOutput(file.Path);
        });

        await page.RunAsync(page.Edit.SavePickedPictureCommand, null, "Saved the picture.");

        using (Assert.Multiple())
        {
            await Assert.That(offered).StartsWith("picture-1.");
            await Assert.That(new FileInfo(file.Path).Length).IsGreaterThan(0);
        }
    }

    /// <summary>A folder that does not exist is told to the reader when the picture is saved there.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task APictureThatCannotBeSavedIsToldToTheReader()
    {
        using var page = await EditedPage.OpenAsync();
        using var file = new PictureFile([]);
        _ = await page.PickAsync(PageObjectKind.Image);
        using var save = page.Tab.PageTools.SaveImageInteraction.RegisterHandler(context => context.SetOutput(Path.Combine($"{file.Path}.gone", "picture.png")));

        ((ICommand)page.Edit.SavePickedPictureCommand).Execute(null);
        _ = await TestWait.UntilAsync(() => page.Tab.Notice is not null, () => page.Edit.Status);

        await Assert.That(page.Tab.Notice!).Contains("Could not save the picture.");
    }

    /// <summary>Picture commands say what to pick first when a picture is not picked.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task PictureCommandsSayWhatToPickFirst()
    {
        using var page = await EditedPage.OpenAsync();

        await page.RunAsync(page.Edit.AddLinkToPickedCommand, null, "Pick something first.");
        _ = await page.PickAsync(PageObjectKind.Drawing);
        await page.RunAsync(page.Edit.ReplacePickedPictureCommand, null, "Pick a picture first.");
        await page.RunAsync(page.Edit.SavePickedPictureCommand, null, "Pick a picture first.");
        await page.RunAsync(page.Edit.EditPickedPictureOutsideCommand, null, "Pick a picture to change in another program first.");

        await Assert.That(page.Tab.ContentVersion).IsEqualTo(0);
    }

    /// <summary>A web address typed for the picked object becomes a link, and words that are no address are told to the reader.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task LinksThePickedObject()
    {
        using var page = await EditedPage.OpenAsync();
        _ = await page.PickAsync(PageObjectKind.Drawing);
        var typed = "not an address";
        using var ask = page.Edit.LinkPromptInteraction.RegisterHandler(context => context.SetOutput(typed));

        ((ICommand)page.Edit.AddLinkToPickedCommand).Execute(null);
        var refused = page.Tab.Notice;
        typed = " https://example.com ";
        await page.RunAsync(page.Edit.AddLinkToPickedCommand, null, "Added the link.");

        await Assert.That(refused).IsNotNull();
    }

    /// <summary>The picked picture opens in another program, and a save there changes it on the page.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ASaveInAnotherProgramChangesThePicture()
    {
        using var page = await EditedPage.OpenAsync();
        var before = await page.PickAsync(PageObjectKind.Image);
        var opened = string.Empty;
        using var open = page.Edit.ExternalEditInteraction.RegisterHandler(context =>
        {
            opened = context.Input;
            context.SetOutput(true);
        });

        await page.RunAsync(page.Edit.EditPickedPictureOutsideCommand, null, "Change the picture in the other program and save it there. It changes here when you do.");
        await File.WriteAllBytesAsync(opened, U3dPng.Rgb(PictureSide, PictureSide, new byte[PictureSide * PictureSide * PixelBytes]));
        File.SetLastWriteTimeUtc(opened, DateTime.UnixEpoch);
        _ = await TestWait.UntilAsync(() => page.Edit.Status == "Changed the picture from the other program.", () => $"{page.Edit.Status} {page.Tab.Notice}");
        var changed = page.Edit.Selected;
        Directory.Delete(Path.GetDirectoryName(opened)!, true);

        await Assert.That(IsInPlace(before, changed!.Object)).IsTrue();
    }

    /// <summary>When no program opens the picture, the reader is told where the file is.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task SaysWhereThePictureIsWhenNoProgramOpensIt()
    {
        using var page = await EditedPage.OpenAsync();
        _ = await page.PickAsync(PageObjectKind.Image);
        var opened = string.Empty;
        using var open = page.Edit.ExternalEditInteraction.RegisterHandler(context =>
        {
            opened = context.Input;
            context.SetOutput(false);
        });

        ((ICommand)page.Edit.EditPickedPictureOutsideCommand).Execute(null);
        _ = await TestWait.UntilAsync(() => page.Tab.Notice is not null, () => page.Edit.Status);
        var kept = File.Exists(opened);
        Directory.Delete(Path.GetDirectoryName(opened)!, true);

        using (Assert.Multiple())
        {
            await Assert.That(kept).IsTrue();
            await Assert.That(page.Tab.Notice!).Contains(opened);
        }
    }

    /// <summary>Tells whether an object was turned a quarter turn about its middle.</summary>
    /// <param name="before">The object before.</param>
    /// <param name="after">The object after.</param>
    /// <returns>Whether it was.</returns>
    private static bool IsTurned(PageObjectInfo before, PageObjectInfo after) =>
        MathF.Abs(after.Bounds.Width - before.Bounds.Height) < Tolerance && MathF.Abs(after.Bounds.Height - before.Bounds.Width) < Tolerance;

    /// <summary>Tells whether an object kept its box.</summary>
    /// <param name="before">The object before.</param>
    /// <param name="after">The object after.</param>
    /// <returns>Whether it did.</returns>
    private static bool IsInPlace(PageObjectInfo before, PageObjectInfo after) =>
        MathF.Abs(after.Bounds.Left - before.Bounds.Left) < Tolerance
        && MathF.Abs(after.Bounds.Top - before.Bounds.Top) < Tolerance
        && MathF.Abs(after.Bounds.Width - before.Bounds.Width) < Tolerance
        && MathF.Abs(after.Bounds.Height - before.Bounds.Height) < Tolerance;

    /// <summary>Gets the edge or middle of a box that lining up compares.</summary>
    /// <param name="box">The box.</param>
    /// <param name="alignment">What is lined up.</param>
    /// <returns>The place.</returns>
    private static float PlaceOf(PageRect box, PageObjectAlignment alignment) => alignment switch
    {
        PageObjectAlignment.Left => box.Left,
        PageObjectAlignment.Centre => OpenPages.MiddleOf(box).X,
        PageObjectAlignment.Right => box.Right,
        PageObjectAlignment.Top => box.Top,
        PageObjectAlignment.Middle => OpenPages.MiddleOf(box).Y,
        _ => box.Bottom,
    };
}
