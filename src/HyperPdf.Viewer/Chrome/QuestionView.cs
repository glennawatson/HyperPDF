// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.ViewModels.Services;
using HyperPdf.Viewer.Text;
using HyperPresentation.Controls.Elements;
using HyperPresentation.Controls.Painting;
using HyperPresentation.Windowing.Rendering;
using HyperPresentation.Windowing.Windows;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.Viewer.Chrome;

/// <summary>A generated modal dialog for confirmations and single-line questions.</summary>
internal sealed partial class QuestionView : IDisposable, ITextClipboard
{
    /// <summary>The dialog's frame and keyboard target.</summary>
    private readonly ElementHost _host;

    /// <summary>The text wrapped inside the question.</summary>
    private readonly string _message;

    /// <summary>The application window providing clipboard access.</summary>
    private readonly IPlatformWindow _window;

    /// <summary>The dialog's one answer.</summary>
    private readonly Signal<bool> _answer = new();

    /// <summary>The connections between the generated controls and the PDF interaction.</summary>
    private readonly MultipleDisposable _bindings = [];

    /// <summary>The width and type size the message was last wrapped to.</summary>
    private TextFitKey? _wrapped;

    /// <summary>Initializes a new instance of the <see cref="QuestionView"/> class.</summary>
    /// <param name="window">The application window.</param>
    /// <param name="look">The reader's current appearance.</param>
    /// <param name="title">The dialog title.</param>
    /// <param name="message">The question.</param>
    /// <param name="accept">The positive action.</param>
    /// <param name="prompt">The text entry settings, or null for a confirmation.</param>
    internal QuestionView(IPlatformWindow window, ControlLook look, string title, string message, string accept, PromptRequest? prompt)
    {
        _message = message;
        _window = window;
        _host = ElementHost.Attach(new Column(), look);
        Reader = ElementAccessibility.Attach(_host);
        Content.Title = title;
        Accept.Text = accept;
        Cancel.Text = UiText.Get("Cancel");
        Accept.IsDefault = prompt is not null;
        Cancel.IsDefault = prompt is null;
        Entry.IsVisible = prompt is not null;
        Entry.Kind = prompt is { Masked: true } ? TextFieldKind.Password : TextFieldKind.Text;
        Entry.Placeholder = prompt?.Label ?? string.Empty;
        Entry.Text = prompt?.Text ?? string.Empty;
        _host.ShowDialog(Content);
        _host.Focus(prompt is null ? null : Entry);
        _bindings.Add(Accept.Clicked.SubscribeSafe(_ => _answer.OnNext(true), ErrorTrace.Write));
        _bindings.Add(Cancel.Clicked.SubscribeSafe(_ => _answer.OnNext(false), ErrorTrace.Write));
        _bindings.Add(Content.Closed.SubscribeSafe(_ => _answer.OnNext(false), ErrorTrace.Write));
    }

    /// <summary>Gets the control tree published for the modal question.</summary>
    internal ElementAccessibility Reader { get; }

    /// <summary>Gets the answer supplied by the shared buttons or Escape.</summary>
    internal IObservable<bool> Answer => _answer.Take(1);

    /// <summary>Gets the version of the question's focus, text and selection.</summary>
    internal int Version { get; private set; }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    string? ITextClipboard.GetText() => _window.GetClipboardText();

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    void ITextClipboard.SetText(string text) => _window.SetClipboardText(text);

    /// <inheritdoc/>
    public void Dispose()
    {
        _bindings.Dispose();
        Reader.Dispose();
        _answer.Dispose();
        _host.Dispose();
        _host.Content.Dispose();
        Content.Dispose();
    }

    /// <summary>Routes a raw platform event directly to the package dialog.</summary>
    /// <param name="input">The window event.</param>
    internal void Handle(in WindowEvent input)
    {
        _ = ElementInput.Handle(_host, input);
        Version++;
        _window.RequestFrame();
    }

    /// <summary>Draws the package dialog over the document.</summary>
    /// <param name="pass">The window frame.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Paint(IFramePass pass) => ElementPainter.Paint(pass, _host);

    /// <summary>Measures the question when the window or reading size changes.</summary>
    /// <param name="place">The current window metrics.</param>
    internal void Layout(in OverlayPlace place)
    {
        _host.Clipboard = this;
        _host.Look = place.Look.Document.Host.Look;
        var margin = _host.Look.Metrics.Margin;
        var width = Math.Max(1, Math.Min(place.Metrics.DialogWidth, place.Size.Width - margin - margin));
        Content.Width = width;
        Wrap(place, Math.Max(1, width - margin - margin));
        _host.Resize(new(0, 0, place.Size.Width, place.Size.Height));
        _ = ElementLayout.Update(_host);
    }

    /// <summary>Wraps the message when its available width or text size changes.</summary>
    /// <param name="place">The current text metrics.</param>
    /// <param name="width">The message width.</param>
    private void Wrap(in OverlayPlace place, int width)
    {
        var key = new TextFitKey(_message, ChromeBars.Style(place.Metrics), width);
        if (_wrapped == key)
        {
            return;
        }

        _wrapped = key;
        var lines = new List<string>();
        ChromeText.Wrap(_message, key.Style, width, place.Runs, lines);
        while (Message.Children.Count > lines.Count)
        {
            var last = Message.Children[^1];
            _ = Message.Remove(last);
            last.Dispose();
        }

        for (var i = 0; i < lines.Count; i++)
        {
            if (i == Message.Children.Count)
            {
                Message.Add(new Label());
            }

            ((Label)Message.Children[i]).Text = lines[i];
        }
    }
}
