// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using HyperPdf.Core.Spelling;

namespace HyperPdf.Core.Tests.Spelling;

/// <summary>Checks the word list file names tried for each language.</summary>
public sealed class WordListNamesTests
{
    /// <summary>Verifies that the reader's own list for the exact language comes first, then the language's, then the packages' names.</summary>
    /// <param name="culture">The language's name.</param>
    /// <param name="first">The name of the package list that fits best.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments("en-GB", "british-english")]
    [Arguments("en-CA", "canadian-english")]
    [Arguments("en-AU", "australian-english")]
    [Arguments("en-US", "american-english")]
    [Arguments("de-DE", "ngerman")]
    [Arguments("fr-FR", "french")]
    [Arguments("es-ES", "spanish")]
    [Arguments("it-IT", "italian")]
    [Arguments("pt-BR", "portuguese")]
    [Arguments("nl-NL", "dutch")]
    [Arguments("sv-SE", "swedish")]
    [Arguments("da-DK", "danish")]
    [Arguments("nb-NO", "bokmaal")]
    [Arguments("fi-FI", "finnish")]
    [Arguments("pl-PL", "polish")]
    [Arguments("ca-ES", "catalan")]
    public async Task For_Language_PutsTheReadersListFirstThenThePackageNames(string culture, string first)
    {
        var names = WordListNames.For(CultureInfo.GetCultureInfo(culture));

        await Assert.That(names[0]).IsEqualTo($"{culture}.txt");
        await Assert.That(names[1]).IsEqualTo($"{culture.Split('-')[0]}.txt");
        await Assert.That(names[2]).IsEqualTo(first);
    }

    /// <summary>Verifies that a language with no package list only has the reader's own lists.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task For_LanguageWithNoPackageList_HasOnlyTheReadersLists() =>
        await Assert.That(WordListNames.For(CultureInfo.GetCultureInfo("ja-JP"))).IsEquivalentTo(["ja-JP.txt", "ja.txt"]);

    /// <summary>Verifies that a missing language is a mistake in the caller.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task For_NoLanguage_Throws() =>
        await Assert.That(static () => WordListNames.For(null!)).Throws<ArgumentNullException>();
}
