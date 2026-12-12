// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections;
using System.Globalization;
using HyperPdf.Core.Printing;
using HyperPdf.ViewModels;
using HyperPdf.ViewModels.Output;
using HyperPdf.ViewModels.Preferences;
using HyperPdf.Viewer.Icons;
using HyperPresentation.Core.Input;
using HyperPresentation.Core.Rendering;
using HyperPresentation.Windowing.Rendering;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.Primitives.Extensions;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.Viewer.Chrome.Forms;

/// <summary>Describes the windows about one document or the app itself: document properties, licences and printing.</summary>
internal static class DocumentForms
{
    /// <summary>The row of the licences window that searches the components.</summary>
    private const int SearchRow = 0;

    /// <summary>The rows of the licences window that each choose a component.</summary>
    private const int ComponentRow = 1;

    /// <summary>The row of the licences window that copies the licence shown.</summary>
    private const int CopyRow = 2;

    /// <summary>The row of the print window that chooses where the print goes.</summary>
    private const int TargetRow = 0;

    /// <summary>The row of the print window that chooses which pages print.</summary>
    private const int PagesRow = 1;

    /// <summary>The row of the print window that lists the pages to print.</summary>
    private const int CustomPagesRow = 2;

    /// <summary>The row of the print window that sets the copies.</summary>
    private const int CopiesRow = 3;

    /// <summary>The row of the print window that chooses the layout.</summary>
    private const int LayoutRow = 4;

    /// <summary>The row of the print window that turns colour on or off.</summary>
    private const int ColourRow = 5;

    /// <summary>The row of the print window that turns printing on both sides on or off.</summary>
    private const int TwoSidedRow = 6;

    /// <summary>The row of the print window that includes or leaves out notes and marks.</summary>
    private const int MarksRow = 7;

    /// <summary>The row of the print window that shows the sheet before the one shown.</summary>
    private const int PreviousSheetRow = 8;

    /// <summary>The row of the print window that shows the sheet after the one shown.</summary>
    private const int NextSheetRow = 9;

    /// <summary>The row of the print window that chooses how many pages go on each sheet.</summary>
    private const int PagesPerSheetRow = 10;

    /// <summary>The row of the print window that chooses the paper size.</summary>
    private const int PaperRow = 11;

    /// <summary>The row of the print window that chooses how the pages fit the paper.</summary>
    private const int ScalingRow = 12;

    /// <summary>The row of the print window that sets the custom scale.</summary>
    private const int ScalePercentRow = 13;

    /// <summary>The row of the print window that chooses the edge sheets turn on when both sides print.</summary>
    private const int BindingRow = 14;

    /// <summary>The row of the print window that prints with the computer's own print window instead.</summary>
    private const int SystemDialogRow = 15;

    /// <summary>How far one press of a scale button moves the scale, in percent.</summary>
    private const int ScaleStep = 5;

    /// <summary>The copies a print can make.</summary>
    private static readonly FormRange CopiesRange = new(1, PrintPreviewViewModel.MostCopies, 1);

    /// <summary>The custom scales a print can use, in percent.</summary>
    private static readonly FormRange ScaleRange = new(PrintScale.MinPercent, PrintScale.MaxPercent, ScaleStep);

    // The lists of names are made once: each follows a change of language by itself, so the print window, which is laid out
    // again on every change, reads them without making them again.
    /// <summary>The names of the pages a print can cover, in the order of <see cref="PrintPageChoice"/>.</summary>
    private static readonly IReadOnlyList<string> PageChoices = UiText.CreateChoices(["All pages", "The page shown", "Pages I list"]);

    /// <summary>The names of the ways a printer can print: in colour first, then in black and white.</summary>
    private static readonly IReadOnlyList<string> ColourChoices = UiText.CreateChoices(["Colour", "Black and white"]);

    /// <summary>The names of the paper sizes, in the order of <see cref="PaperSize"/>.</summary>
    private static readonly IReadOnlyList<string> PaperChoices = UiText.CreateChoices(["A4", "Letter", "A3", "A5", "Legal", "Tabloid"]);

    /// <summary>The names of the ways the pages fit the paper, in the order of <see cref="PrintScaling"/>.</summary>
    private static readonly IReadOnlyList<string> ScalingChoices = UiText.CreateChoices(["Fit to paper", "Actual size", "Shrink oversized pages", "Custom scale"]);

    /// <summary>The names of the edges sheets turn on, in the order of <see cref="DuplexBinding"/>.</summary>
    private static readonly IReadOnlyList<string> BindingChoices = UiText.CreateChoices(["Long edge", "Short edge"]);

    /// <summary>The numbers of pages a sheet can hold, written out, in the order of <see cref="PrintPreviewViewModel.PagesPerSheetChoices"/>.</summary>
    private static readonly string[] PagesPerSheetNames = Array.ConvertAll(SheetGrid.Choices, static count => count.ToString(CultureInfo.CurrentCulture));

    /// <summary>Makes the document properties window.</summary>
    /// <param name="properties">The properties.</param>
    /// <returns>What the window shows.</returns>
    internal static FormRequest Properties(PropertiesViewModel properties) => new(
        properties.Title,
        form =>
        {
            foreach (var entry in properties.Entries)
            {
                form.Pair(entry.DisplayName, entry.DisplayValue);
            }
        },
        null,
        null,
        Signal.Never<RxVoid>(),
        null,
        static _ => EmptyDisposable.Instance);

    /// <summary>Makes the licences window: the notices of everything the app is built from, with a search.</summary>
    /// <param name="licences">The licences.</param>
    /// <returns>What the window shows.</returns>
    internal static FormRequest Licences(LicencesViewModel licences) => new(
        UiText.Get("Licences"),
        form => DescribeLicences(form, licences),
        null,
        null,
        Signal.Merge(
            licences.WhenChanged(static l => l.Nodes).AsSignal(),
            licences.WhenChanged(static l => l.SelectedNode).AsSignal(),
            licences.WhenChanged(static l => l.Status).AsSignal(),
            licences.WhenChanged(static l => l.LicenceText).AsSignal()),
        null,
        edits => new MultipleDisposable(
            edits.WriteRow(SearchRow, licences, static (l, edit) => l.Search = edit.Text),
            edits.WriteRow(ComponentRow, licences, static (l, edit) => l.SelectedNode = edit.Target as LicenceNode),
            edits.WhereRow(CopyRow).AsSignal().InvokeCommand(licences.CopyCommand)));

    /// <summary>Makes the print window.</summary>
    /// <param name="print">The print settings.</param>
    /// <param name="pictures">Draws the sheet shown beside the settings, in the room it is given.</param>
    /// <returns>What the window shows.</returns>
    internal static FormRequest Print(PrintPreviewViewModel print, Func<PrintPreviewPage, SurfaceSize, IRenderSurface?> pictures) => new(
        UiText.Format("Print {0}", print.FileName),
        form => DescribePrint(form, print),
        UiText.Get("Print"),
        () => print.IsReady,
        Signal.Merge(
            print.WhenChanged(static p => p.IsBuilding).AsSignal(),
            print.WhenChanged(static p => p.Summary).AsSignal(),
            print.WhenChanged(static p => p.SelectedTarget).AsSignal(),
            print.WhenChanged(static p => p.PageChoice).AsSignal(),
            ((IList)print.Targets).CollectionChanges.AsSignal(),
            print.WhenChanged(static p => p.SelectedSheetIndex).AsSignal(),
            print.WhenChanged(static p => p.LayoutIndex).AsSignal(),
            print.WhenChanged(static p => p.PagesPerSheetIndex).AsSignal(),
            print.WhenChanged(static p => p.Scaling).AsSignal(),
            print.WhenChanged(static p => p.TwoSided).AsSignal(),
            print.WhenChanged(static p => p.Copies).AsSignal(),
            ((IList)print.Sheets).CollectionChanges.AsSignal()),
        room => ShownSheet(print) is { } sheet ? pictures(sheet, room) : null,
        edits => new MultipleDisposable(
            edits.WriteRow(TargetRow, print, static (p, edit) => p.SelectedTarget = (uint)edit.Index < (uint)p.Targets.Count ? p.Targets[edit.Index] : p.SelectedTarget),
            edits.WriteRow(PagesRow, print, static (p, edit) => p.PageChoice = (PrintPageChoice)edit.Index),
            edits.WriteRow(CustomPagesRow, print, static (p, edit) => p.CustomPages = edit.Text),
            edits.WriteRow(CopiesRow, print, static (p, edit) => p.Copies = ReadNumber(edit.Text, p.Copies)),
            edits.WriteRow(LayoutRow, print, static (p, edit) => p.LayoutIndex = edit.Index),
            edits.WriteRow(PagesPerSheetRow, print, static (p, edit) => p.PagesPerSheetIndex = edit.Index),
            edits.WriteRow(PaperRow, print, static (p, edit) => p.Paper = (PaperSize)edit.Index),
            edits.WriteRow(ScalingRow, print, static (p, edit) => p.Scaling = (PrintScaling)edit.Index),
            edits.WriteRow(ScalePercentRow, print, static (p, edit) => p.ScalePercent = ReadNumber(edit.Text, p.ScalePercent)),
            edits.WriteRow(BindingRow, print, static (p, edit) => p.Binding = (DuplexBinding)edit.Index),
            edits.WriteRow(ColourRow, print, static (p, edit) => p.Colour = edit.Index == 0),
            edits.WriteRow(TwoSidedRow, print, static (p, edit) => p.TwoSided = edit.On),
            edits.WriteRow(MarksRow, print, static (p, edit) => p.IncludeAnnotations = edit.On),
            edits.WriteRow(PreviousSheetRow, print, static (p, _) => p.SelectedSheetIndex = Math.Max(0, p.SelectedSheetIndex - 1)),
            edits.WriteRow(NextSheetRow, print, static (p, _) => p.SelectedSheetIndex = Math.Min(p.Sheets.Count - 1, p.SelectedSheetIndex + 1)),
            edits.WhereRow(SystemDialogRow).AsSignal().InvokeCommand(print.SystemDialogCommand)))
    {
        AcceptIcon = ChromeIcon.Print,
        AcceptTextNow = () => AcceptText(print.Destination),
        PictureFirst = true,
        Answered = print.Answered,
        Shortcut = new(Key.P, KeyModifiers.Control | KeyModifiers.Shift, print.SystemDialogCommand),
    };

    /// <summary>Finds the sheet the print window shows a picture of.</summary>
    /// <param name="print">The print settings.</param>
    /// <returns>The chosen sheet, the first sheet when none is chosen, or <see langword="null"/> while the sheets are being made.</returns>
    private static PrintPreviewPage? ShownSheet(PrintPreviewViewModel print) =>
        print.Sheets.Count == 0 ? null : print.Sheets[Math.Clamp(print.SelectedSheetIndex, 0, print.Sheets.Count - 1)];

    /// <summary>
    /// Gets the words of the print window's main button, which say what it does: print to the printer, go on to save a PDF file,
    /// or go on to the computer's own print window.
    /// </summary>
    /// <param name="destination">Where the print goes.</param>
    /// <returns>The words.</returns>
    private static string AcceptText(PrintDestination destination) => destination switch
    {
        PrintDestination.Printer => UiText.Get("Print"),
        PrintDestination.SaveAsPdf => UiText.Get("Save…"),
        _ => UiText.Get("Print…"),
    };

    /// <summary>
    /// Reads a whole number as it is typed. Text that is not yet a number, such as an empty box before a new number is
    /// typed, keeps the number there was, so the user can clear the box and type another.
    /// </summary>
    /// <param name="text">The typed text.</param>
    /// <param name="current">The number kept when the text is not a whole number.</param>
    /// <returns>The number.</returns>
    private static int ReadNumber(string text, int current) => int.TryParse(text, NumberStyles.None, CultureInfo.CurrentCulture, out var number) ? number : current;

    /// <summary>Adds the rows of the licences window.</summary>
    /// <param name="form">Receives the rows.</param>
    /// <param name="licences">The licences.</param>
    private static void DescribeLicences(FormBuilder form, LicencesViewModel licences)
    {
        form.Text(licences.VersionHeading);
        form.Field(UiText.Get("Find a component"), licences.Search, SearchRow);
        form.Text(licences.Summary);
        foreach (var node in licences.Nodes)
        {
            AddNode(form, licences, node, string.Empty);
        }

        if (licences.SelectedNode is null)
        {
            return;
        }

        form.Heading(licences.DetailTitle);
        form.Text(licences.Details);
        form.Action(ChromeIcon.Copy, UiText.Get("Copy this licence"), true, CopyRow, null);
        form.Text(licences.LicenceText);
    }

    /// <summary>Adds a component and the components under it.</summary>
    /// <param name="form">Receives the rows.</param>
    /// <param name="licences">The licences.</param>
    /// <param name="node">The component.</param>
    /// <param name="indent">The space that sets the component in under its parent.</param>
    private static void AddNode(FormBuilder form, LicencesViewModel licences, LicenceNode node, string indent)
    {
        var chosen = ReferenceEquals(node, licences.SelectedNode);
        form.Action(chosen ? ChromeIcon.RadioOn : ChromeIcon.RadioOff, $"{indent}{node.Title}", true, ComponentRow, node);
        foreach (var child in node.Children)
        {
            AddNode(form, licences, child, $"{indent}    ");
        }
    }

    /// <summary>Adds the rows that say how pages go on the paper: how many to a sheet, the paper size, how pages fit it and the custom scale. Each shows only when it applies.</summary>
    /// <param name="form">Receives the rows.</param>
    /// <param name="print">The print settings.</param>
    private static void DescribeSheetSettings(FormBuilder form, PrintPreviewViewModel print)
    {
        if (print.LayoutIndex == 0)
        {
            form.Choice(UiText.Get("Pages per sheet"), PagesPerSheetNames, print.PagesPerSheetIndex, PagesPerSheetRow, UiText.Get("Choose how many pages to fit on each sheet of paper."));
        }

        if (print.ShowsPaper)
        {
            form.Choice(UiText.Get("Paper size"), PaperChoices, (int)print.Paper, PaperRow, UiText.Get("Choose the size of the paper."));
        }

        if (print.ShowsScaling)
        {
            form.Choice(
                UiText.Get("Page size"),
                ScalingChoices,
                (int)print.Scaling,
                ScalingRow,
                UiText.Get("Choose how big each page prints: filling the paper, at its true size, shrunk only when too big, or at a chosen scale."));
        }

        if (!print.ShowsScalePercent)
        {
            return;
        }

        form.Number(UiText.Get("Scale (%)"), print.ScalePercent, in ScaleRange, ScalePercentRow, UiText.Get("Set the scale as a percentage of the page's true size, from 10 to 400."));
    }

    /// <summary>Adds the rows that only a printer uses: the copies, colour and printing on both sides. Save as PDF and the computer's own print window have no use for them.</summary>
    /// <param name="form">Receives the rows.</param>
    /// <param name="print">The print settings.</param>
    private static void DescribePrinterSettings(FormBuilder form, PrintPreviewViewModel print)
    {
        form.Number(UiText.Get("Copies"), print.Copies, in CopiesRange, CopiesRow, UiText.Get("Choose how many copies to print."));
        form.Choice(UiText.Get("Colour"), ColourChoices, print.Colour ? 0 : 1, ColourRow, UiText.Get("Choose to print in colour or in black and white."));
        form.Toggle(UiText.Get("Print on both sides"), print.TwoSided, TwoSidedRow, UiText.Get("Print on both sides of the paper."));
        if (!print.TwoSided)
        {
            return;
        }

        form.Choice(UiText.Get("Turn pages"), BindingChoices, (int)print.Binding, BindingRow, UiText.Get("Choose which edge the paper turns on when printing on both sides."));
        form.Text(UiText.Get("If the backs are upside down, try the other edge."));
    }

    /// <summary>Adds the rows of the print window: how many sheets print, then where they go, then how pages go on the paper.</summary>
    /// <param name="form">Receives the rows.</param>
    /// <param name="print">The print settings.</param>
    private static void DescribePrint(FormBuilder form, PrintPreviewViewModel print)
    {
        form.Text(print.IsBuilding ? UiText.Get("Getting the pages ready…") : print.Summary);
        var targets = new string[print.Targets.Count];
        for (var i = 0; i < targets.Length; i++)
        {
            targets[i] = print.Targets[i].Label;
        }

        var chosen = print.SelectedTarget is { } target ? print.Targets.IndexOf(target) : -1;
        form.Choice(UiText.Get("Destination"), targets, chosen, TargetRow, UiText.Get("Choose a printer, save as a PDF file or use the system print dialog."));
        form.Choice(UiText.Get("Pages"), PageChoices, (int)print.PageChoice, PagesRow, UiText.Get("Choose which pages to print: all, the current page or your own list."));
        if (print.PageChoice == PrintPageChoice.Custom)
        {
            form.Field(UiText.Get("Page range"), print.CustomPages, CustomPagesRow, UiText.Get("Type the pages to print, such as 1-3, 7."));
        }

        if (print.Destination == PrintDestination.Printer)
        {
            DescribePrinterSettings(form, print);
        }

        form.Choice(
            UiText.Get("Layout"),
            PrintPreviewViewModel.LayoutChoices,
            print.LayoutIndex,
            LayoutRow,
            UiText.Get("Choose normal pages, a folded booklet or a poster made from several sheets."));
        DescribeSheetSettings(form, print);
        form.Toggle(UiText.Get("Include notes and marks"), print.IncludeAnnotations, MarksRow, UiText.Get("Print the highlights, notes and other annotations too."));
        if (print.Destination == PrintDestination.SystemDialog)
        {
            form.Text(UiText.Get("The printer, copies and paper are chosen in the next step."));
        }

        // The words of the button already name the shortcut, so it needs no help of its own.
        form.Action(ChromeIcon.Print, UiText.Get("Print using system dialog… (Ctrl+Shift+P)"), true, SystemDialogRow);
        DescribeSheetChoice(form, print);
    }

    /// <summary>Adds the line under the picture of the sheet: a button to the sheet before, which sheet is shown, and a button to the next sheet.</summary>
    /// <param name="form">Receives the rows.</param>
    /// <param name="print">The print settings.</param>
    private static void DescribeSheetChoice(FormBuilder form, PrintPreviewViewModel print)
    {
        if (ShownSheet(print) is not { } sheet)
        {
            return;
        }

        var at = print.Sheets.IndexOf(sheet);
        form.PictureAction(ChromeIcon.Back, UiText.Get("Show the sheet before"), at > 0, PreviousSheetRow);
        form.PictureText(UiText.Format("Sheet shown: {0}", sheet.Caption));
        form.PictureAction(ChromeIcon.Forward, UiText.Get("Show the next sheet"), at < print.Sheets.Count - 1, NextSheetRow);
    }
}
