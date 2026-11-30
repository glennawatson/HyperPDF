// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Creation;
using HyperPdf.Engine;
using HyperPdfLibrary;
using HyperPdfLibrary.Fonts.Embedding;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels;

/// <summary>Creates a new PDF directly from text on the clipboard.</summary>
public sealed partial class MainViewModel
{
    /// <summary>Gets the request to read the current window's clipboard text.</summary>
    public Interaction<RxVoid, string?> ClipboardTextInteraction { get; } = new();

    /// <summary>Writes the clipboard text with an embedded font and line breaks between the copied lines.</summary>
    /// <param name="text">The clipboard text.</param>
    /// <param name="destination">The PDF stream.</param>
    /// <returns>A signal giving the new document's details.</returns>
    internal static IObservable<DocumentCreationResult> WriteClipboardPdf(string text, Stream destination)
    {
        var lines = text.ReplaceLineEndings("\n").Split('\n');
        var blocks = new CreationBlock[lines.Length];
        for (var i = 0; i < lines.Length; i++)
        {
            blocks[i] = new CreationParagraph(lines[i]);
        }

        var font = PdfBundledFonts.GetFontFile(PdfBundledFontFamily.Sans, false, false);
        return new HyperPdfDocumentCreator().Create(new(blocks) { Font = font is null ? null : new(font, 0) }, destination);
    }

    /// <summary>Reads copied text and asks where to save the new PDF.</summary>
    /// <returns>A signal ending with the export or cancellation.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> CreatePdfFromClipboardText() => ClipboardTextInteraction.Handle(RxVoid.Default).ToSignal()
        .SwitchMap(ChooseClipboardPdfPath);

    /// <summary>Uses the copied text to suggest a new document.</summary>
    /// <param name="text">The copied text, or null if there is none.</param>
    /// <returns>A signal ending with the export or cancellation.</returns>
    private IObservable<RxVoid> ChooseClipboardPdfPath(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            SetStatusMessage(LocalizedMessage.Get(UiText, "Copy some text, then choose Create PDF from Clipboard Text again."));
            return Signal.Return(RxVoid.Default);
        }

        return ConvertDestinationInteraction.Handle(UiText.Get("Clipboard text.pdf")).ToSignal()
            .SwitchMap(path => string.IsNullOrEmpty(path) ? Signal.Return(RxVoid.Default) : SaveClipboardPdf(text, path));
    }

    /// <summary>Saves a PDF, then opens it as a new tab.</summary>
    /// <param name="text">The copied text.</param>
    /// <param name="path">The chosen file.</param>
    /// <returns>A signal ending when the PDF is ready.</returns>
    private IObservable<RxVoid> SaveClipboardPdf(string text, string path)
    {
        if (!string.Equals(Path.GetExtension(path), ".pdf", StringComparison.OrdinalIgnoreCase))
        {
            SetStatusMessage(LocalizedMessage.Get(UiText, "Use the .pdf file extension."));
            return Signal.Return(RxVoid.Default);
        }

        return CopyFile.WriteSignal(path, $".{Guid.NewGuid():N}.tmp", stream => Signal.Defer(() => WriteClipboardPdf(text, stream)), static written => written.PageCount > 0)
            .Select(written => OpenClipboardPdf(written, path))
            .Catch<RxVoid, PdfException>(ConversionFailed)
            .Catch<RxVoid, IOException>(ConversionFailed)
            .Catch<RxVoid, UnauthorizedAccessException>(ConversionFailed);
    }

    /// <summary>Opens the completed PDF or describes why there is no file to open.</summary>
    /// <param name="result">The outcome of writing the PDF.</param>
    /// <param name="path">The file to open.</param>
    /// <returns>The completion value.</returns>
    private RxVoid OpenClipboardPdf(DocumentCreationResult result, string path)
    {
        if (result.PageCount > 0)
        {
            Open([path]);
        }
        else
        {
            SetStatusMessage(LocalizedMessage.Get(UiText, "The clipboard text did not produce a page."));
        }

        return RxVoid.Default;
    }
}
