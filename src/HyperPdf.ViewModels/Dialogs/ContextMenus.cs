// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Windows.Input;
using HyperPdf.Core.Annotations;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Forms;
using HyperPdf.Core.Geometry;

namespace HyperPdf.ViewModels.Dialogs;

/// <summary>What the right-click menus hold, worded and wired here so every render head offers the same choices.</summary>
public static class ContextMenus
{
    /// <summary>Builds the menu for selected text: copy, then the ways to mark it.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="copy">The command that copies text.</param>
    /// <param name="selectedText">The selected text.</param>
    /// <param name="lines">The selected lines of each page.</param>
    /// <param name="readFrom">Where reading aloud would start.</param>
    /// <returns>The entries.</returns>
    public static List<MenuEntry> ForSelection(DocumentTabViewModel tab, ICommand copy, string selectedText, IReadOnlyDictionary<int, List<PageRect>> lines, CharacterPosition readFrom)
    {
        ArgumentNullException.ThrowIfNull(tab);
        ArgumentNullException.ThrowIfNull(copy);
        ArgumentNullException.ThrowIfNull(lines);
        var annotations = tab.Annotations;
        var editable = annotations.CanAnnotate;
        var mark = annotations.MarkSelectionCommand;
        return
        [

            MenuEntry.Item(UiText.Get("_Copy"), "Ctrl+C", copy, selectedText, true, "Copy"),
            MenuEntry.Item(UiText.Get("_Read Aloud from Here"), null, tab.ReadAloud.ReadFromCharacterCommand, readFrom, true, "Speaker"),
            MenuEntry.Separator(),
            MenuEntry.Submenu(
                UiText.Get("_Highlight"),
                editable,
                [..ColorItems(mark, lines, static (selected, color) => new MarkSelectionRequest(AnnotationKind.Highlight, color, selected))]).WithIcon("Highlight"),
            MenuEntry.Item(UiText.Get("_Underline"), null, mark, new MarkSelectionRequest(AnnotationKind.Underline, annotations.Color, lines), editable, "Underline"),
            MenuEntry.Item(UiText.Get("_Strike Out"), null, mark, new MarkSelectionRequest(AnnotationKind.StrikeOut, AnnotationColors.Clay, lines), editable, "Strike"),
            MenuEntry.Item(UiText.Get("S_quiggly Underline"), null, mark, new MarkSelectionRequest(AnnotationKind.Squiggly, AnnotationColors.Clay, lines), editable),
            MenuEntry.Separator(),
            MenuEntry.Item(UiText.Get("_Link the Selected Text…"), null, annotations.LinkSelectionCommand, lines, editable, "Follow")
        ];
    }

    /// <summary>Builds the menu for an annotation: its note, its colour and removing it.</summary>
    /// <param name="annotations">The annotation state.</param>
    /// <param name="annotation">The annotation.</param>
    /// <returns>The entries.</returns>
    public static List<MenuEntry> ForAnnotation(AnnotationsViewModel annotations, PageAnnotation annotation)
    {
        ArgumentNullException.ThrowIfNull(annotations);
        ArgumentNullException.ThrowIfNull(annotation);
        var name = AnnotationNames.Get(annotation.Kind);
        List<MenuEntry> items = [MenuEntry.Title(name)];
        if (annotation.Kind == AnnotationKind.TextBox)
        {
            // A text box's contents are its text, edited on the page rather than as a note.
            items.Add(MenuEntry.Item(UiText.Get("_Edit Text"), "Enter", annotations.EditSelectedTextCommand, null, true, "Text"));
            items.Add(MenuEntry.Item(UiText.Get("Text _Properties…"), null, annotations.EditTextPropertiesCommand, null, true));
        }
        else
        {
            items.Add(
                MenuEntry.Item(annotation.Contents.Length > 0 ? UiText.Get("_Edit Note") : UiText.Get("Add _Note"), null, annotations.OpenBubbleForCommand, null, true, "Note"));
        }

        items.AddRange(
            [

            MenuEntry.Item(UiText.Get("_Reply"), null, annotations.ReplyInBubbleForCommand, null, true),
            MenuEntry.Submenu(UiText.Get("_Status"), true, [..StatusItems(annotations, annotation)]),
            MenuEntry.Submenu(
                    UiText.Get("C_olour"),
                    true,
                    [..ColorItems(annotations.RecolorAnnotationCommand, annotation, static (picked, color) => new AnnotationColorChoice(picked, color))]),
            MenuEntry.Separator(),
            MenuEntry.Item(UiText.Format("_Delete {0}", name), "Delete", annotations.DeleteCommand, null, true, "Close")
        ]);
        return items;
    }

    /// <summary>Builds the menu for a blank page: add a note or text where the pointer is.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="location">The page and point in page space.</param>
    /// <returns>The entries.</returns>
    public static List<MenuEntry> ForPage(DocumentTabViewModel tab, PageLocation location)
    {
        ArgumentNullException.ThrowIfNull(tab);
        var annotations = tab.Annotations;
        var editable = annotations.CanAnnotate;
        var bookmarks = tab.OutlineEditing;
        var pages = tab.PageTools;
        var marking = tab.AnnotationsInUse is { Tool: not AnnotationTool.Select };
        return
        [

            MenuEntry.Item(UiText.Get("_Read Aloud from Here"), null, tab.ReadAloud.ReadFromPointCommand, location, true, "Speaker"),
            MenuEntry.Separator(),
            MenuEntry.Item(UiText.Get("Add _Note Here"), null, annotations.BeginNoteBubbleHereCommand, location, editable, "Note"),
            MenuEntry.Item(UiText.Get("_Type Text Here"), null, annotations.TypeTextHereCommand, location, editable, "Text"),
            MenuEntry.Item(UiText.Get("_Annotate…"), null, annotations.StartCommand, null, editable, "Highlight"),
            MenuEntry.Item(UiText.Get("Add a Boo_kmark Here…"), null, bookmarks.AddCommand, null, ((ICommand)bookmarks.AddCommand).CanExecute(null), "Outline"),
            MenuEntry.Separator(),
            MenuEntry.Radio(UiText.Get("_Select Text"), pages.SetPageToolCommand, MenuParameters.Of(PageTool.SelectText), !marking && pages.PageTool == PageTool.SelectText),
            MenuEntry.Radio(UiText.Get("_Hand"), pages.SetPageToolCommand, MenuParameters.Of(PageTool.Hand), !marking && pages.PageTool == PageTool.Hand),
            MenuEntry.Radio(UiText.Get("_Zoom to Area"), pages.SetPageToolCommand, MenuParameters.Of(PageTool.ZoomArea), !marking && pages.PageTool == PageTool.ZoomArea),
            MenuEntry.Separator(),
            MenuEntry.Item(UiText.Get("_Back"), null, tab.GoBackCommand, null, tab.CanGoBack, "Back"),
            MenuEntry.Item(UiText.Get("For_ward"), null, tab.GoForwardCommand, null, tab.CanGoForward, "Forward"),
            MenuEntry.Separator(),
            MenuEntry.Item(UiText.Get("Rotate _Left"), null, tab.RotateLeftCommand, null, true, "RotateLeft"),
            MenuEntry.Item(UiText.Get("Rotate _Right"), null, tab.RotateRightCommand, null, true, "RotateRight"),
            MenuEntry.Separator(),
            MenuEntry.Item(UiText.Get("F_ind…"), "Ctrl+F", tab.FindCommand, null, true, "Search"),
            MenuEntry.Item(UiText.Get("_Print…"), "Ctrl+P", tab.Printing.PrintCommand, null, tab.IsLoaded, "Print")
        ];
    }

    /// <summary>Builds the menu for a link on the page: following it and copying its address, then what the page itself offers.</summary>
    /// <param name="tab">The document tab.</param>
    /// <param name="link">The link under the pointer.</param>
    /// <param name="location">The page point under the pointer.</param>
    /// <param name="copy">The command that copies text.</param>
    /// <returns>The entries.</returns>
    public static List<MenuEntry> ForLink(DocumentTabViewModel tab, PageLink link, PageLocation location, ICommand copy)
    {
        ArgumentNullException.ThrowIfNull(tab);
        ArgumentNullException.ThrowIfNull(copy);
        var items = ForPage(tab, location);
        var address = link.Target.Uri;
        items.InsertRange(
            0,
            [
                MenuEntry.Item(UiText.Get("_Open the Link"), null, tab.FollowLinkCommand, link.Target, true, "Follow"),
                MenuEntry.Item(UiText.Get("_Copy the Link Address"), null, copy, address, !string.IsNullOrEmpty(address), "Copy"),
                MenuEntry.Separator()
            ]);
        return items;
    }

    /// <summary>Builds the menu of a choice field's options, with the current one ticked.</summary>
    /// <param name="forms">The form state.</param>
    /// <param name="field">The field.</param>
    /// <returns>The entries.</returns>
    public static List<MenuEntry> ForChoices(FormsViewModel forms, FormField field)
    {
        ArgumentNullException.ThrowIfNull(forms);
        ArgumentNullException.ThrowIfNull(field);
        var items = new List<MenuEntry>(field.Options.Length);
        for (var i = 0; i < field.Options.Length; i++)
        {
            items.Add(MenuEntry.Radio(field.Options[i], forms.ChooseOptionCommand, new FormChoice(field, i), i == field.SelectedOption));
        }

        return items;
    }

    /// <summary>Builds one item per review status.</summary>
    /// <param name="annotations">The annotation state.</param>
    /// <param name="annotation">The comment.</param>
    /// <returns>The entries.</returns>
    private static List<MenuEntry> StatusItems(AnnotationsViewModel annotations, PageAnnotation annotation)
    {
        var command = annotations.SetAnnotationStatusCommand;
        return
        [

            MenuEntry.Item(UiText.Get("_Accepted"), null, command, new AnnotationStatusChoice(annotation, ReviewState.Accepted), true),
            MenuEntry.Item(UiText.Get("_Rejected"), null, command, new AnnotationStatusChoice(annotation, ReviewState.Rejected), true),
            MenuEntry.Item(UiText.Get("_Cancelled"), null, command, new AnnotationStatusChoice(annotation, ReviewState.Cancelled), true),
            MenuEntry.Item(UiText.Get("C_ompleted"), null, command, new AnnotationStatusChoice(annotation, ReviewState.Completed), true)
        ];
    }

    /// <summary>Builds one named colour item per annotation colour.</summary>
    /// <typeparam name="TState">The type of what the colour applies to.</typeparam>
    /// <param name="command">The command a colour is chosen with.</param>
    /// <param name="state">What the colour applies to.</param>
    /// <param name="parameter">Makes the command parameter from the state and the colour.</param>
    /// <returns>The entries.</returns>
    private static List<MenuEntry> ColorItems<TState>(ICommand command, TState state, Func<TState, uint, object> parameter)
    {
        var items = new List<MenuEntry>(AnnotationColors.All.Length);
        foreach (var (name, color) in AnnotationColors.All)
        {
            items.Add(MenuEntry.Item(UiText.Get(name), null, command, parameter(state, color), true).WithSwatch(color));
        }

        return items;
    }
}
