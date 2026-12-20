// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Reading;
using HyperPdf.ViewModels.Markup;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks the spelling of a text being typed.</summary>
public sealed class SpellingChecksTests
{
    /// <summary>A text with one word misspelled.</summary>
    private const string Misspelled = "please recieve the form";

    /// <summary>The length of the misspelled word.</summary>
    private const int WordLength = 7;

    /// <summary>The last misspelled word is offered corrections, and typing on keeps the corrections already looked up.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Of_KeepsTheCorrectionsWhileTheSameWordIsMisspelled()
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("spelling.pdf", 1)]);
        var forms = main.SelectedTab!.Forms;

        var found = new List<TextRange>();
        var first = SpellingChecks.Of(forms, Misspelled, SpellingCheck.None, found);
        var next = SpellingChecks.Of(forms, $"{Misspelled} name", first, found);

        await Assert.That(first.Word).IsEqualTo(new(WordLength, WordLength));
        await Assert.That(first.Suggestions).Contains("receive");
        await Assert.That(next.Suggestions).IsSameReferenceAs(first.Suggestions);
        await Assert.That(next.Misspelled).IsSameReferenceAs(first.Misspelled);
        await Assert.That(SpellingChecks.Of(forms, string.Empty, first, found)).IsSameReferenceAs(SpellingCheck.None);
    }

    /// <summary>A correction replaces its word, and is dropped when the text has become too short to hold it.</summary>
    /// <param name="text">The text now.</param>
    /// <param name="expected">The text the correction leaves.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(Misspelled, "please receive the form")]
    [Arguments("please", "please")]
    public async Task Replace_LeavesATextThatNoLongerHoldsTheWord(string text, string expected) =>
        await Assert.That(SpellingChecks.Replace(text, new(WordLength, WordLength), "receive")).IsEqualTo(expected);
}
