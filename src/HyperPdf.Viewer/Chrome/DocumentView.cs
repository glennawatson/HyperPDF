// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.ViewModels;
using HyperPdf.ViewModels.Viewing;
using HyperPresentation.Controls.Elements;
using HyperPresentation.Controls.Painting;
using HyperPresentation.Controls.Shapes;
using HyperPresentation.Controls.Theming;
using HyperPresentation.Core.Layout;
using HyperPresentation.Core.Rendering;
using HyperPresentation.Text;
using HyperPresentation.Windowing.Rendering;

namespace HyperPdf.Viewer.Chrome;

/// <summary>Hosts the document canvas and its surrounding controls on the window's render backend.</summary>
internal sealed partial class DocumentView : IDisposable
{
    /// <summary>The backend-specific rounded shapes.</summary>
    private readonly ShapeCache _shapes;

    /// <summary>The control tree's text surfaces.</summary>
    private readonly FontTextPainter _text;

    /// <summary>The reader colours used by the current look.</summary>
    private ChromeTheme _theme;

    /// <summary>Initializes a new instance of the <see cref="DocumentView"/> class.</summary>
    /// <param name="surfaces">The window's surface factory.</param>
    /// <param name="theme">The reader's colours.</param>
    /// <param name="scale">The window's display scale.</param>
    internal DocumentView(IRenderSurfaceFactory surfaces, in ChromeTheme theme, double scale)
    {
        _shapes = new(surfaces);
        _text = new(surfaces);
        _theme = theme;
        Host = ElementHost.Attach(Content, Look(theme, ControlMetrics.For(scale)));
        Host.OpenMenusOnHover = false;
        Header = new(Host);
        HeaderArea.Add(Header.Content);
    }

    /// <summary>Gets the retained layout and drawing state.</summary>
    internal ElementHost Host { get; }

    /// <summary>Gets the command bars above the document.</summary>
    internal ViewerHeader Header { get; }

    /// <summary>Gets the bindings for document tools in the sidebar and reading toolbar.</summary>
    internal PdfCommandButtons Commands { get; } = new();

    /// <inheritdoc/>
    public void Dispose()
    {
        Host.Dispose();
        Header.Dispose();
        Commands.Dispose();
        Content.Dispose();
        _text.Dispose();
        _shapes.Dispose();
    }

    /// <summary>Draws the document and controls using the shared element painter.</summary>
    /// <param name="pass">The frame.</param>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    internal void Paint(IFramePass pass) => ElementPainter.Paint(pass, Host);

    /// <summary>Applies the reader's colours and display settings.</summary>
    /// <param name="theme">The reader's colours.</param>
    /// <param name="scale">The display scale.</param>
    /// <param name="points">The chosen text size, or null for the default.</param>
    internal void Restyle(in ChromeTheme theme, double scale, double? points)
    {
        var metrics = points is { } size ? ControlMetrics.For(scale, size) : ControlMetrics.For(scale);
        if (theme == _theme && metrics == Host.Look.Metrics)
        {
            return;
        }

        _theme = theme;
        Host.Look = Look(theme, metrics);
    }

    /// <summary>Arranges the footer and the space for PDF content below the toolbars.</summary>
    /// <param name="main">The window state.</param>
    /// <param name="area">The area below the toolbars.</param>
    /// <param name="sidebarWidth">The visible sidebar width.</param>
    /// <param name="look">The viewer metrics.</param>
    internal void Arrange(MainViewModel main, in LayoutRect area, double sidebarWidth, ChromeLook look)
    {
        Commands.ClearTargets();
        TabsArea.Height = Header.Content.IsVisible ? look.Metrics.TabHeight : 0;
        HeaderArea.Height = Header.Content.IsVisible ? ElementLayout.Measure(Host.Look, Header.Content).Height : 0;
        NoticeArea.Height = Math.Max(0, area.Y - TabsArea.Height - HeaderArea.Height);
        Reading.IsVisible = main.SelectedTab is { IsReading: true, ShowsChrome: false };
        Reading.Height = look.Metrics.TabHeight;
        FrameSpace.Width = WindowFrame.ButtonsWidth(look);
        FrameSpace.IsVisible = FrameSpace.Width > 0;
        LeaveReading.Text = UiText.Get("Leave Read Mode");
        var message = main.StatusMessage ?? main.SelectedTab?.ErrorMessage;
        Footer.IsVisible = main.SelectedTab is not { ShowsChrome: false } && !string.IsNullOrEmpty(message);
        Footer.Height = look.Metrics.StatusHeight;
        Dismiss.IsVisible = main.StatusMessage is not null;
        Dismiss.Text = UiText.Get("Dismiss");
        Sidebar.Width = sidebarWidth;
        Sidebar.IsVisible = sidebarWidth > 0;
        Pages.Label = main.SelectedTab?.Title ?? string.Empty;
        SecondPages.Label = Pages.Label;
        Host.Resize(new(0, 0, area.Width, area.Bottom));
        _ = ElementLayout.Update(Host);
        if (Reading.IsVisible)
        {
            ReadingTitle.Text = ChromeText.Fit(Pages.Label, ChromeBars.Style(look.Metrics), (int)ReadingTitle.Bounds.Width, look.Runs);
        }

        if (Footer.IsVisible)
        {
            Notice.Text = ChromeText.Fit(message!, ChromeBars.Style(look.Metrics), (int)Notice.Bounds.Width, look.Runs);
        }
    }

    /// <summary>Includes the reading toolbar in the window's accessibility and input order.</summary>
    /// <param name="items">The visible controls.</param>
    /// <param name="tab">The document being read.</param>
    internal void AddReadingTargets(List<ChromeItem> items, DocumentTabViewModel tab)
    {
        items.Add(new(ChromeItemKind.Label, null, 0, ReadingTitle.Text, ReadingTitle.Bounds, true, false) { Hosted = true });
        items.Add(Commands.Bind(LeaveReading, new(ChromeItemKind.Button, tab.ReadModeCommand, 0, LeaveReading.Text, LeaveReading.Bounds, true, false)));
    }

    /// <summary>Includes the package controls in the window's unified keyboard and screen-reader order.</summary>
    /// <param name="items">The items exposed by the window.</param>
    /// <param name="main">The source of the dismiss command.</param>
    internal void AddStatusTargets(List<ChromeItem> items, MainViewModel main)
    {
        if (!Footer.IsVisible)
        {
            return;
        }

        items.Add(new(ChromeItemKind.Label, null, 0, Notice.Text, Notice.Bounds, true, false) { Hosted = true });
        if (Dismiss.IsVisible)
        {
            items.Add(new(ChromeItemKind.Button, main.DismissStatusCommand, 0, Dismiss.Text, Dismiss.Bounds, true, false) { Hosted = true, Control = Dismiss });
        }
    }

    /// <summary>Builds the package palette from the reader's contrast-adjusted colours.</summary>
    /// <param name="theme">The viewer colours.</param>
    /// <param name="metrics">The scaled control sizes.</param>
    /// <returns>The look shared by the controls.</returns>
    private ControlLook Look(in ChromeTheme theme, in ControlMetrics metrics)
    {
        var palette = SoftPalettes.For(theme.IsDark);
        var window = palette.Window with
        {
            Background = theme.Surface,
            Foreground = theme.Text,
            InactiveForeground = theme.Faded,
            FocusDecoration = theme.Accent,
            HoverDecoration = theme.Border,
        };
        return new(palette with { Window = window, View = window, Button = window, Header = window with { Background = theme.Bar } }, metrics, _shapes, _text)
        {
            ScrollBars = new(true, theme.ScrollTrack, theme.ScrollThumb),
        };
    }
}
