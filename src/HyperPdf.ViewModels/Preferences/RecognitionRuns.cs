// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Ocr;
using HyperPdf.Http.Ocr;

namespace HyperPdf.ViewModels.Preferences;

/// <summary>Recognises pages and words how it went.</summary>
internal static class RecognitionRuns
{
    /// <summary>
    /// Below this mean word confidence, out of 100, the first page probably is not in the chosen language. Clean English
    /// scans read above 85 with the English data; text in another script reads far lower.
    /// </summary>
    private const float UnsureConfidence = 60;

    /// <summary>Describes the outcome of a run.</summary>
    /// <param name="recognized">Pages given text.</param>
    /// <param name="alreadyText">Pages that already had text.</param>
    /// <param name="pageCount">Pages in the document.</param>
    /// <param name="stopped">Whether the user stopped early.</param>
    /// <returns>The message.</returns>
    internal static string Describe(int recognized, int alreadyText, int pageCount, bool stopped)
    {
        if (alreadyText == pageCount)
        {
            return UiText.Get("Every page already has text, so there was nothing to recognise.");
        }

        var pages = recognized == 1 ? UiText.Get("1 page") : UiText.Format("{0} pages", recognized);
        var prefix = stopped ? UiText.Get("Stopped. ") : string.Empty;
        return recognized == 0
            ? UiText.Format("{0}No text was found on the scanned pages.", prefix)
            : UiText
            .Format("{0}Text recognised on {1}. You can now search, select and copy it. Save to keep it.", prefix, pages);
    }

    /// <summary>Describes the language bar's button for a choice of languages.</summary>
    /// <param name="setup">The text recognition setup.</param>
    /// <param name="codes">The chosen language codes.</param>
    /// <returns>"Download …" when packs are missing, otherwise "Recognise in …".</returns>
    internal static string DescribeAction(OcrSetup setup, ReadOnlySpan<string> codes)
    {
        var needed = setup.PacksNeededFor([..codes], []);
        if (needed.Count > 0)
        {
            var missing = CollectionsMarshal.AsSpan(needed);
            return UiText.Format("Download {0} ({1})", OcrLanguagesViewModel.DescribePacks(missing), OcrLanguageCatalog.DescribeSize(OcrLanguagePackDownloader.TotalBytes(missing)));
        }

        var names = new List<OcrLanguagePack>(codes.Length);
        foreach (var code in codes)
        {
            if (OcrLanguageCatalog.Find(code) is { } pack)
            {
                names.Add(pack);
            }
        }

        return UiText.Format("Recognise in {0}", OcrLanguagesViewModel.DescribePacks(CollectionsMarshal.AsSpan(names)));
    }

    /// <summary>Gets a language's place in <see cref="TextRecognitionViewModel.LanguageNames"/>.</summary>
    /// <param name="code">The language code.</param>
    /// <returns>The index; English when the language is not offered.</returns>
    internal static int IndexOf(string code)
    {
        var packs = OcrLanguageCatalog.Packs;
        for (var i = 0; i < packs.Length; i++)
        {
            if (string.Equals(packs[i].Code, code, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return 0;
    }

    /// <summary>Builds the language names.</summary>
    /// <returns>The names in catalogue order.</returns>
    internal static string[] BuildLanguageNames()
    {
        var packs = OcrLanguageCatalog.Packs;
        var names = new string[packs.Length];
        for (var i = 0; i < names.Length; i++)
        {
            names[i] = packs[i].Name;
        }

        return names;
    }

    /// <summary>Recognises one page and writes its words, unless the page must be checked first and reads too poorly to trust.</summary>
    /// <param name="document">The document.</param>
    /// <param name="writer">The document's text layer writer.</param>
    /// <param name="engine">The recogniser.</param>
    /// <param name="pageIndex">The page.</param>
    /// <param name="words">A reusable list for the words.</param>
    /// <param name="check">Whether to check how well the page reads before writing.</param>
    /// <param name="cancellationToken">Stops the work between the strips rendered.</param>
    /// <returns>What happened.</returns>
    internal static OcrPageResult RecognizeOne(IDocument document, ITextLayerWriter writer, IOcrEngine engine, int pageIndex, List<OcrWord> words, bool check, CancellationToken cancellationToken)
    {
        // The words go back to the page they were read from, even if pages are inserted, deleted or moved meanwhile.
        var pageToken = writer.GetPageToken(pageIndex);
        var status = OcrRunner.RecognizeWords(document, engine, pageIndex, words, cancellationToken);
        if (status != OcrPageStatus.Recognized)
        {
            return new(pageIndex, status, 0);
        }

        return check && OcrRunner.AverageConfidence(words) < UnsureConfidence ? new(pageIndex, OcrPageStatus.Unsure, 0) : OcrRunner.WriteWords(writer, pageIndex, pageToken, words);
    }
}
