// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Windows.Input;
using HyperPdf.ViewModels;
using HyperPdf.ViewModels.Help;
using HyperPdf.ViewModels.Markup;
using HyperPdf.ViewModels.Services;
using HyperPdf.ViewModels.Sidebar;
using HyperPdf.ViewModels.Viewing;
using HyperPdf.Viewer.Icons;
using HyperPresentation.Controls.Elements;
using HyperPresentation.Controls.Shapes;
using HyperPresentation.Core.Layout;

namespace HyperPdf.Viewer.Chrome;

/// <summary>Binds the generated menu bar and toolbar to the active document.</summary>
internal sealed partial class ViewerHeader : IDisposable
{
    /// <summary>The window's control host.</summary>
    private readonly ElementHost _host;

    /// <summary>Commands for the selected document, indexed by the real control that fires them.</summary>
    private readonly Dictionary<ToolButton, Target> _targets = [];

    /// <summary>Click subscriptions for the lifetime of this header.</summary>
    private readonly MultipleDisposable _clicks = [];

    /// <summary>The window's PDF artwork.</summary>
    private IconRuns? _icons;

    /// <summary>Initializes a new instance of the <see cref="ViewerHeader"/> class.</summary>
    /// <param name="host">The window's control host.</param>
    internal ViewerHeader(ElementHost host) => _host = host;

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => _clicks.Dispose();

    /// <summary>Hides the bars during presentation or distraction-free reading.</summary>
    internal void Hide()
    {
        Content.IsVisible = false;
        ClearTargets();
    }

    /// <summary>Finds the actual button opening a document menu.</summary>
    /// <param name="command">The menu command.</param>
    /// <returns>The button's box, or an empty box.</returns>
    internal LayoutRect Anchor(ICommand? command)
    {
        foreach (var target in _targets)
        {
            if (target.Key.IsVisible && ReferenceEquals(target.Value.Command, command))
            {
                return target.Key.Bounds;
            }
        }

        return default;
    }

    /// <summary>Updates the generated controls and measures the header at the available width.</summary>
    /// <param name="main">The window state.</param>
    /// <param name="look">The reader's preferences.</param>
    /// <param name="width">The available width.</param>
    /// <param name="actions">Commands supplied by the window.</param>
    /// <returns>The bottom of the header below the tabs.</returns>
    internal int Arrange(MainViewModel main, ChromeLook look, int width, ChromeActions actions)
    {
        _icons = look.Icons;
        ClearTargets();
        Content.IsVisible = true;
        Content.Width = width;
        var tab = main.SelectedTab is { IsLoaded: true } selected ? selected : null;
        Menus.IsVisible = !actions.UsesNativeMenu;
        if (Menus.IsVisible)
        {
            MenuBar.Bind(main, Menus);
        }

        BindDocument(main, tab, actions);
        SizeDividers(Tools);
        SizeDividers(MarkTools);
        ShowToolLabels(look.ShowLabels);
        BindOptionalBars(tab, actions);
        return look.Metrics.TabHeight + (int)Math.Ceiling(ElementLayout.Measure(_host.Look, Content).Height);
    }

    /// <summary>Exposes the arranged controls to the viewer's input and accessibility routes.</summary>
    /// <param name="items">Receives the control targets.</param>
    /// <param name="actions">The commands supplied by the window.</param>
    internal void AddTargets(List<ChromeItem> items, ChromeActions actions)
    {
        if (Menus.IsVisible)
        {
            MenuBar.AddTargets(items, Menus, actions.ShowBarMenu);
        }

        AddToolTargets(items, Tools);
        AddToolTargets(items, MarkTools);
        AddToolTargets(items, EditTools);
        AddToolTargets(items, MediaTools);
    }

    /// <summary>Says which page is shown.</summary>
    /// <param name="tab">The tab shown, or <see langword="null"/>.</param>
    /// <returns>The text, such as "Page 3 of 40".</returns>
    private static string PageText(DocumentTabViewModel? tab) =>
        tab is { PageCount: > 0 } ? UiText.Format("Page {0} of {1}", tab.CurrentPageIndex + 1, tab.PageCount) : UiText.Get("No pages");

    /// <summary>Releases commands from the previous document without reconnecting the buttons.</summary>
    private void ClearTargets()
    {
        foreach (var button in _targets.Keys)
        {
            _targets[button] = default;
        }
    }

    /// <summary>Updates the annotation and media rows for the selected tab.</summary>
    /// <param name="tab">The loaded document.</param>
    /// <param name="actions">The window commands.</param>
    private void BindOptionalBars(DocumentTabViewModel? tab, ChromeActions actions)
    {
        MarkTools.IsVisible = tab is { AnnotationsInUse.IsAnnotating: true };
        if (MarkTools.IsVisible)
        {
            BindMarks(tab!.Annotations, actions);
        }

        EditTools.IsVisible = tab is { ContentEditIfMade.IsEditing: true };
        if (EditTools.IsVisible)
        {
            BindEdit(tab!);
        }

        MediaTools.IsVisible = tab?.MediaIfMade is { } media && ChromeMediaBar.IsShown(media);
        if (MediaTools.IsVisible)
        {
            BindMedia(tab!.MediaIfMade!);
        }
    }

    /// <summary>Applies the reader's preference for labels beside toolbar icons.</summary>
    /// <param name="show">Whether optional labels are shown.</param>
    private void ShowToolLabels(bool show)
    {
        foreach (var element in Tools.Children)
        {
            if (element is not ToolButton { Icon: not null } button)
            {
                continue;
            }

            button.ShowText = button == View || (show && button != Previous && button != Next
                && button != ZoomOut && button != ZoomIn && button != FitWidth && button != FitPage);
        }
    }

    /// <summary>Gives wrapping rows upright dividers that scale with the controls.</summary>
    /// <param name="bar">The generated toolbar.</param>
    private void SizeDividers(HyperPresentation.Controls.Elements.ToolBar bar)
    {
        foreach (var element in bar.Children)
        {
            if (element is Separator separator)
            {
                separator.Height = _host.Look.Metrics.IconSize;
            }
        }
    }

    /// <summary>Uses the generated toolbar's bounds and state for each visible target.</summary>
    /// <param name="items">Receives the control targets.</param>
    /// <param name="bar">The generated toolbar.</param>
    private void AddToolTargets(List<ChromeItem> items, HyperPresentation.Controls.Elements.ToolBar bar)
    {
        if (!bar.IsVisible)
        {
            return;
        }

        foreach (var element in bar.Children)
        {
            if (element is Label { IsVisible: true } label)
            {
                items.Add(new(ChromeItemKind.Label, null, 0, label.Text, label.Bounds, true, false) { Hosted = true });
                continue;
            }

            if (element is Separator separator)
            {
                items.Add(new(ChromeItemKind.Separator, null, 0, string.Empty, separator.Bounds, true, false) { Hosted = true });
                continue;
            }

            if (element is ToolButton { IsVisible: true } button && _targets.TryGetValue(button, out var target))
            {
                items.Add(new(ChromeItemKind.Button, target.Command, items.Count, button.Text, button.Bounds, button.IsEnabled, button.IsChecked)
                {
                    Parameter = target.Parameter,
                    Hosted = true,
                    Control = button,
                    Icon = (button.Icon as PdfToolIcon)?.Icon ?? ChromeIcon.None,
                    HidesText = !button.ShowText,
                    Help = button.ToolTip,
                    ShowsMenuMark = button.Glyph == GlyphKind.ChevronDown,
                    Trait = ToolTrait(button),
                });
            }
        }
    }

    /// <summary>Identifies controls that open another list of commands.</summary>
    /// <param name="button">The generated control.</param>
    /// <returns>The role the viewer exposes to assistive tools.</returns>
    private ChromeItemTrait ToolTrait(ToolButton button)
    {
        if (button == View || button == Zoom || button == MoreMarks)
        {
            return ChromeItemTrait.OpensMore;
        }

        return button.IsToggle ? ChromeItemTrait.Switch : ChromeItemTrait.None;
    }

    /// <summary>Connects the active tab's commands to the main toolbar.</summary>
    /// <param name="main">The window state.</param>
    /// <param name="tab">The loaded document.</param>
    /// <param name="actions">The window commands.</param>
    private void BindDocument(MainViewModel main, DocumentTabViewModel? tab, ChromeActions actions)
    {
        Set(Open, ChromeIcon.Open, UiText.Get("Open"), main.OpenCommand, true);
        Set(Save, ChromeIcon.Save, UiText.Get("Save"), main.SelectedTab?.SaveCommand, main.SelectedTab is { HasUnsavedChanges: true });
        Set(Print, ChromeIcon.Print, UiText.Get("Print"), tab?.PrintCommand, tab is not null);
        Set(Annotate, ChromeIcon.Highlight, UiText.Get("Annotate"), actions.ToggleAnnotate, tab is { CanAnnotate: true });
        Annotate.IsChecked = tab is { AnnotationsInUse.IsAnnotating: true };
        Toggle(FillSign, ChromeIcon.FillSign, UiText.Get("Fill & Sign"), tab?.ToggleFillAndSignCommand, tab is { FillAndSignIfMade.IsActive: true });
        Toggle(Edit, ChromeIcon.Cursor, UiText.Get("Edit"), tab?.ToggleContentEditingCommand, tab is { ContentEditIfMade.IsEditing: true });
        Toggle(Organise, ChromeIcon.Thumbnails, UiText.Get("Organise"), tab?.ToggleOrganisePagesCommand, tab is { PagesInUse.IsOrganising: true });
        Set(Find, ChromeIcon.Search, UiText.Get("Find"), tab is not null ? actions.ShowFind : null, tab is not null);
        Toggle(Focus, ChromeIcon.Focus, UiText.Get("Focus"), tab?.ToggleFocusModeCommand, tab is { FocusModeIfMade.IsOn: true });
        Toggle(ReadAloud, ChromeIcon.Speaker, UiText.Get("Read Aloud"), tab?.ToggleReadAloudCommand, tab is { ReadAloudIfMade.IsOpen: true });
        Toggle(Sidebar, ChromeIcon.Sidebar, UiText.Get("Side panel"), tab?.ToggleSidebarCommand, tab is { SidebarVisible: true });
        BindNavigation(tab, actions);
        BindZoom(tab, actions);
    }

    /// <summary>Connects the page and history controls.</summary>
    /// <param name="tab">The loaded document.</param>
    /// <param name="actions">The window commands.</param>
    private void BindNavigation(DocumentTabViewModel? tab, ChromeActions actions)
    {
        Set(Back, ChromeIcon.Back, UiText.Get("Back"), tab?.GoBackCommand, tab is { CanGoBack: true });
        Set(Forward, ChromeIcon.Forward, UiText.Get("Forward"), tab?.GoForwardCommand, tab is { CanGoForward: true });
        Set(Previous, ChromeIcon.PageUp, UiText.Get("Previous"), tab?.PreviousPageCommand, tab is { CurrentPageIndex: > 0 });
        Set(Next, ChromeIcon.PageDown, UiText.Get("Next"), tab?.NextPageCommand, tab is not null && tab.CurrentPageIndex < tab.PageCount - 1);
        Set(Page, ChromeIcon.None, PageText(tab), tab is not null ? actions.GoToPage : null, tab is not null);
        Set(View, ChromeIcon.Dual, UiText.Get("View"), actions.ShowView, tab is not null);
    }

    /// <summary>Connects the zoom and fit controls.</summary>
    /// <param name="tab">The loaded document.</param>
    /// <param name="actions">The window commands.</param>
    private void BindZoom(DocumentTabViewModel? tab, ChromeActions actions)
    {
        Set(ZoomOut, ChromeIcon.ZoomOut, UiText.Get("Zoom out"), tab?.ZoomOutCommand, tab is not null);
        Set(Zoom, ChromeIcon.None, tab?.ZoomText ?? "100%", actions.ShowZoom, tab is not null);
        Set(ZoomIn, ChromeIcon.ZoomIn, UiText.Get("Zoom in"), tab?.ZoomInCommand, tab is not null);
        Set(FitWidth, ChromeIcon.FitWidth, UiText.Get("Fit width"), tab?.FitWidthCommand, tab is not null);
        Set(FitPage, ChromeIcon.FitPage, UiText.Get("Fit page"), tab?.FitPageCommand, tab is not null);
        Zoom.ToolTip = Descriptions.ZoomMenu;
    }

    /// <summary>Connects the controls of an annotation session.</summary>
    /// <param name="marks">The active session.</param>
    /// <param name="actions">The window commands.</param>
    private void BindMarks(AnnotationsViewModel marks, ChromeActions actions)
    {
        foreach (var element in MarkTools.Children)
        {
            if (element is not ToolButton { IsToggle: true } button || !Enum.TryParse<AnnotationTool>(button.Name, true, out var tool))
            {
                continue;
            }

            var icon = ChromeMarkBar.IconOf(tool);
            Set(button, icon, ChromeMarkBar.NameOf(tool), marks.SetToolCommand, true, tool);
            button.IsChecked = marks.Tool == tool;
            button.ToolTip = ButtonHelp.Marking(icon) ?? button.Text;
        }

        Set(MoreMarks, ChromeIcon.More, UiText.Get("More…"), actions.ShowMoreMarks, true);
        Set(MarkColor, ChromeIcon.Shape, UiText.Format("Colour: {0}", marks.ColorName), marks.SetColorCommand, true, ChromeMarkBar.NextColor(marks));
        Set(MarkWidth, ChromeIcon.LineWidth, marks.LineWidthName, marks.SetLineWidthCommand, true, ChromeMarkBar.NextWidth(marks));
        Set(Undo, ChromeIcon.Undo, UiText.Get("Undo"), marks.UndoCommand, marks.CanUndo);
        Set(Redo, ChromeIcon.Redo, UiText.Get("Redo"), marks.RedoCommand, marks.CanRedo);
        Set(DeleteMark, ChromeIcon.Close, UiText.Get("Delete"), marks.DeleteCommand, marks.Selected is not null);
    }

    /// <summary>Connects the generated editor row to the active PDF.</summary>
    /// <param name="tab">The document being edited.</param>
    private void BindEdit(DocumentTabViewModel tab)
    {
        var edit = tab.ContentEdit;
        EditTitle.Text = UiText.Get("Edit tools");
        SetEditAction(Retype, ChromeIcon.Text, UiText.Get("Retype text"), edit.EditPickedTextCommand);
        SetEditAction(RemovePicked, ChromeIcon.Close, UiText.Get("Remove picked"), edit.RemovePickedCommand);
        SetEditAction(UndoEdit, ChromeIcon.Undo, UiText.Get("Undo"), tab.Pages.UndoCommand);
        SetEditAction(RedoEdit, ChromeIcon.Redo, UiText.Get("Redo"), tab.Pages.RedoCommand);
        SetEditAction(SavePdf20, ChromeIcon.Save, UiText.Get("Save PDF 2.0 copy"), tab.Copies.Pdf20.RunCommand);
        SetEditAction(FinishEdit, ChromeIcon.Done, UiText.Get("Done"), edit.ToggleEditingCommand);
    }

    /// <summary>Offers an editing action only while it can run.</summary>
    /// <param name="button">The generated control.</param>
    /// <param name="icon">Its artwork.</param>
    /// <param name="text">Its name.</param>
    /// <param name="command">Its document command.</param>
    private void SetEditAction(ToolButton button, ChromeIcon icon, string text, ICommand command)
    {
        var enabled = command.CanExecute(null);
        button.IsVisible = enabled;
        Set(button, icon, text, command, enabled);
    }

    /// <summary>Connects the controls of the current PDF media player.</summary>
    /// <param name="media">The document's media.</param>
    private void BindMedia(DocumentMediaViewModel media)
    {
        var player = media.Player;
        Set(Play, ChromeIcon.Play, UiText.Get("Play"), player.PlayCommand, player.CanPlay);
        Set(Pause, ChromeIcon.Pause, UiText.Get("Pause"), player.PauseCommand, player.CanPause);
        Set(Stop, ChromeIcon.Stop, UiText.Get("Stop"), player.StopCommand, player.CanMove);
        Set(SkipBack, ChromeIcon.PreviousSentence, UiText.Get("Back ten seconds"), player.SkipBackCommand, player.CanMove);
        Set(SkipForward, ChromeIcon.NextSentence, UiText.Get("Forward ten seconds"), player.SkipForwardCommand, player.CanMove);
        Set(ShowPicture, ChromeIcon.Media, UiText.Get("Show the picture"), media.ShowPlayerCommand, player.HasPicture);
        ShowPicture.IsVisible = player.HasPicture;
        MediaClock.Text = player.Clock;
        MediaCaption.Text = player.Caption.Length > 0 ? player.Caption : player.Status;
    }

    /// <summary>Updates a document toggle.</summary>
    /// <param name="button">The generated control.</param>
    /// <param name="icon">Its artwork.</param>
    /// <param name="text">Its name.</param>
    /// <param name="command">Its document command.</param>
    /// <param name="on">The current setting.</param>
    private void Toggle(ToolButton button, ChromeIcon icon, string text, ICommand? command, bool on)
    {
        Set(button, icon, text, command, command is not null);
        button.IsChecked = on;
    }

    /// <summary>Updates a document command without a parameter.</summary>
    /// <param name="button">The generated control.</param>
    /// <param name="icon">Its artwork.</param>
    /// <param name="text">Its name.</param>
    /// <param name="command">Its document command.</param>
    /// <param name="enabled">Whether the document allows this action.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Set(ToolButton button, ChromeIcon icon, string text, ICommand? command, bool enabled) =>
        Set(button, icon, text, command, enabled, null);

    /// <summary>Updates the properties and command of a generated button.</summary>
    /// <param name="button">The generated control.</param>
    /// <param name="icon">Its artwork.</param>
    /// <param name="text">Its name.</param>
    /// <param name="command">Its document command.</param>
    /// <param name="enabled">Whether the document allows this action.</param>
    /// <param name="parameter">The document value to pass when clicked.</param>
    private void Set(ToolButton button, ChromeIcon icon, string text, ICommand? command, bool enabled, object? parameter)
    {
        if (_targets.TryAdd(button, default))
        {
            _clicks.Add(button.Clicked.SubscribeSafe(_ => Activate(button), ErrorTrace.Write));
        }

        _targets[button] = new(command, parameter);
        button.Text = text;
        button.ToolTip = ButtonHelp.Toolbar(icon) ?? text;
        button.IsEnabled = enabled;
        if (icon != ChromeIcon.None && button.Icon is null && _icons is { } runs)
        {
            button.Icon = new PdfToolIcon(runs, icon);
        }
    }

    /// <summary>Invokes a command against the currently selected document.</summary>
    /// <param name="button">The pressed control.</param>
    private void Activate(ToolButton button)
    {
        var target = _targets[button];
        if (target.Command is { } command && command.CanExecute(target.Parameter))
        {
            command.Execute(target.Parameter);
        }
    }

    /// <summary>The command and parameter of an active PDF tool.</summary>
    /// <param name="Command">The command.</param>
    /// <param name="Parameter">The document value it accepts.</param>
    private readonly record struct Target(ICommand? Command, object? Parameter);
}
