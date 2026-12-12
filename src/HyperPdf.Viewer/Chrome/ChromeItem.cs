// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Windows.Input;
using HyperPdf.Viewer.Icons;
using HyperPresentation.Controls.Elements;
using HyperPresentation.Controls.Painting;
using HyperPresentation.Core.Layout;

namespace HyperPdf.Viewer.Chrome;

/// <summary>One control of the window, laid out: a tab, a button, a menu row, a label.</summary>
/// <param name="Kind">How it is drawn.</param>
/// <param name="Command">The command a press runs, or <see langword="null"/> for a control that runs none.</param>
/// <param name="Index">Which tab, menu entry or list row it stands for.</param>
/// <param name="Text">The text shown, already cut to fit.</param>
/// <param name="Bounds">Where it is in the window, in device pixels.</param>
/// <param name="Enabled">Whether it can be pressed.</param>
/// <param name="Selected">Whether it is the chosen one of its group, such as the tab shown or a ticked menu entry.</param>
[DebuggerDisplay("ChromeItem: {Kind} {Action} '{Text}'")]
public sealed record ChromeItem(ChromeItemKind Kind, ICommand? Command, int Index, string Text, LayoutRect Bounds, bool Enabled, bool Selected)
{
    /// <summary>Initializes a new instance of the <see cref="ChromeItem"/> class for a control of a menu or dialog, whose press is an input to that dialog.</summary>
    /// <param name="kind">How it is drawn.</param>
    /// <param name="action">What a press means to the dialog.</param>
    /// <param name="index">Which menu entry or list row it stands for.</param>
    /// <param name="text">The text shown, already cut to fit.</param>
    /// <param name="bounds">Where it is in the window, in device pixels.</param>
    /// <param name="enabled">Whether it can be pressed.</param>
    /// <param name="selected">Whether it is the chosen one of its group.</param>
    public ChromeItem(ChromeItemKind kind, OverlayAction action, int index, string text, LayoutRect bounds, bool enabled, bool selected)
        : this(kind, (ICommand?)null, index, text, bounds, enabled, selected) => Action = action;

    /// <summary>Gets what is passed to <see cref="Command"/> when the control is pressed.</summary>
    public object? Parameter { get; init; }

    /// <summary>Gets what a press means to the menu or dialog the control is in.</summary>
    public OverlayAction Action { get; init; }

    /// <summary>Gets a value indicating whether a press does anything: runs a command or means something to a dialog.</summary>
    public bool IsPressable => Command is not null || Action != OverlayAction.None;

    /// <summary>Gets what the control is beyond its kind: a switch, a list that opens or a ticked entry.</summary>
    public ChromeItemTrait Trait { get; init; }

    /// <summary>Gets the size the text is drawn at, in device pixels, or 0 for the size of the window's own text.</summary>
    public int TextSize { get; init; }

    /// <summary>Gets the colour, as ARGB, that fills a popup or a panel in place of the theme's, or zero to use the theme's.</summary>
    public uint Ground { get; init; }

    /// <summary>Gets the colour, as ARGB, that the text is drawn in instead of the theme's, or zero to use the theme's.</summary>
    public uint Tint { get; init; }

    /// <summary>Gets a value indicating whether the text is drawn faint, as text away from what is being read is.</summary>
    public bool Dimmed { get; init; }

    /// <summary>Gets the icon drawn before the text, or in place of it when <see cref="HidesText"/> is set.</summary>
    public ChromeIcon Icon { get; init; }

    /// <summary>Gets the side of the icon in device pixels, or 0 for the size of the window's own icons.</summary>
    public int IconSize { get; init; }

    /// <summary>Gets a value indicating whether a button or a row is drawn in a box when nothing points at it, so it is seen to be something to press.</summary>
    public bool Framed { get; init; }

    /// <summary>Gets a value indicating whether only the icon is drawn. The text is still the name a screen reader says.</summary>
    public bool HidesText { get; init; }

    /// <summary>Gets a value indicating whether the text is set in the serif font.</summary>
    public bool Serif { get; init; }

    /// <summary>Gets a value indicating whether a toolbar button shows a chevron after its label.</summary>
    internal bool ShowsMenuMark { get; init; }

    /// <summary>Gets the localised explanation used by the tooltip and accessibility tree.</summary>
    internal string? Help { get; init; }

    /// <summary>
    /// Gets a value indicating whether the explanation is shown when the pointer rests on the control, though it is not a
    /// button. A setting of a dialog sets it. Other controls keep their explanation for a screen reader alone.
    /// </summary>
    internal bool ShowsHelp { get; init; }

    /// <summary>Gets a value indicating whether the generated layout paints this accessibility target.</summary>
    internal bool Hosted { get; init; }

    /// <summary>Gets a value indicating whether the viewer paints a PDF icon and its adjacent label on this tool button.</summary>
    internal bool DecoratedByViewer { get; init; }

    /// <summary>Gets the package menu row, including its shortcut and submenu indicator.</summary>
    internal MenuRow? MenuRow { get; init; }

    /// <summary>Gets the generated tool button activated from the unified window focus order.</summary>
    internal ToolButton? Control { get; init; }

    /// <summary>Invokes the PDF command if it can still run for this document.</summary>
    internal void ExecuteCommand()
    {
        if (Command is { } command && command.CanExecute(Parameter))
        {
            command.Execute(Parameter);
        }
    }
}
