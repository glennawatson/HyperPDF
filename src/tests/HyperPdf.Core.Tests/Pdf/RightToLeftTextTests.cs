// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Engine;

namespace HyperPdf.Core.Tests.Pdf;

/// <summary>Checks that the words of a right-to-left line are put back in the order they were typed.</summary>
public sealed class RightToLeftTextTests
{
    /// <summary>The Hebrew word shalom, as drawn: its letters in the order a page stores them.</summary>
    private const string Shalom = "\u05E9\u05DC\u05D5\u05DD";

    /// <summary>The same word with its letters reversed.</summary>
    private const string ShalomReversed = "\u05DD\u05D5\u05DC\u05E9";

    /// <summary>Verifies that a line of right-to-left letters is turned round.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ToTyped_RightToLeftLine_ReversesTheLetters() =>
        await Assert.That(RightToLeftText.ToTyped(Shalom)).IsEqualTo(ShalomReversed);

    /// <summary>Verifies that digits inside a right-to-left line still read left to right.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ToTyped_DigitsInARightToLeftLine_KeepTheirOrder() =>
        await Assert.That(RightToLeftText.ToTyped($"{Shalom} 123")).IsEqualTo($"123 {ShalomReversed}");

    /// <summary>Verifies that text with no right-to-left letter, or with a left-to-right letter beside one, is left as it is.</summary>
    /// <param name="drawn">The drawn words.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments("plain text 123")]
    [Arguments("\u05E9\u05DC\u05D5\u05DD hello")]
    [Arguments("\u05E9\u05DC\u05D5\u05DD \u3042")]
    [Arguments("")]
    public async Task ToTyped_NoRightToLeftLine_IsLeftAsItIs(string drawn) =>
        await Assert.That(RightToLeftText.ToTyped(drawn)).IsEqualTo(drawn);

    /// <summary>Verifies that Arabic letters, whose block ends higher, are turned round too.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ToTyped_ArabicLine_ReversesTheLetters() =>
        await Assert.That(RightToLeftText.ToTyped("\u0645\u0631\u062D\u0628\u0627")).IsEqualTo("\u0627\u0628\u062D\u0631\u0645");

    /// <summary>Verifies that letters from the Arabic presentation forms count as right-to-left.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ToTyped_PresentationFormLetters_AreTurnedRound() =>
        await Assert.That(RightToLeftText.ToTyped("\uFE8D\uFE8E")).IsEqualTo("\uFE8E\uFE8D");
}
