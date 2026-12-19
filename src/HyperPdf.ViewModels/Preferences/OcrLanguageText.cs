// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Ocr;

namespace HyperPdf.ViewModels.Preferences;

/// <summary>Puts the recognition languages into words.</summary>
internal static class OcrLanguageText
{
    /// <summary>Describes packs for people, for example "English and German".</summary>
    /// <param name="packs">The packs.</param>
    /// <returns>The description.</returns>
    internal static string DescribePacks(ReadOnlySpan<OcrLanguagePack> packs)
    {
        if (packs.IsEmpty)
        {
            return string.Empty;
        }

        var names = new string[packs.Length];
        for (var i = 0; i < names.Length; i++)
        {
            names[i] = packs[i].Name;
        }

        return names.Length == 1 ? names[0] : UiText.Format("{0} and {1}", string.Join(", ", names, 0, names.Length - 1), names[^1]);
    }

    /// <summary>Describes where a language's data is.</summary>
    /// <param name="downloaded">Whether its pack is downloaded.</param>
    /// <param name="bundled">Whether its data ships with the app.</param>
    /// <param name="onComputer">Whether its data is elsewhere on this computer.</param>
    /// <param name="pack">The pack.</param>
    /// <returns>The status.</returns>
    internal static string DescribeState(bool downloaded, bool bundled, bool onComputer, OcrLanguagePack pack)
    {
        if (downloaded)
        {
            return UiText.Get("Downloaded");
        }

        if (bundled)
        {
            return UiText.Get("Included");
        }

        return onComputer ? UiText.Get("On this computer") : UiText.Format("Not downloaded, {0}", OcrLanguageCatalog.DescribeSize(pack.Bytes));
    }
}
