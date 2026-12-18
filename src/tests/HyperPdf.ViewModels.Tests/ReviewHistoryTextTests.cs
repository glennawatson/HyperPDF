// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Annotations;
using HyperPdf.ViewModels.Markup;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks the line a comment's review history shows for each reply and status change.</summary>
public sealed class ReviewHistoryTextTests
{
    /// <summary>Verifies that each status is named in the reply's line, with the author and the words.</summary>
    /// <param name="state">The status the reply set.</param>
    /// <param name="word">The word that names it.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(ReviewState.Accepted, "accepted")]
    [Arguments(ReviewState.Rejected, "rejected")]
    [Arguments(ReviewState.Cancelled, "cancelled")]
    [Arguments(ReviewState.Completed, "completed")]
    public async Task Describe_ReplyWithStatusAndWords_NamesAuthorStatusAndWords(ReviewState state, string word) =>
        await Assert.That(ReviewHistoryText.Describe(new(0, "Looks fine", "Sam", state))).IsEqualTo($"Sam marked it {word}: Looks fine");

    /// <summary>Verifies that a status change with no words names the author and the status only.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Describe_StatusWithNoWords_NamesAuthorAndStatus() =>
        await Assert.That(ReviewHistoryText.Describe(new(0, string.Empty, "Sam", ReviewState.Accepted))).IsEqualTo("Sam marked it accepted");

    /// <summary>Verifies that a plain reply shows the author and the words.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Describe_ReplyWithNoStatus_ShowsAuthorAndWords() =>
        await Assert.That(ReviewHistoryText.Describe(new(0, "Please check page 3", "Sam", ReviewState.None))).IsEqualTo("Sam: Please check page 3");

    /// <summary>Verifies that an empty reply with no status gives only the author, and a missing author is named as unknown.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Describe_EmptyReply_GivesTheAuthorOrAnUnknownOne()
    {
        await Assert.That(ReviewHistoryText.Describe(new(0, string.Empty, "Sam", ReviewState.None))).IsEqualTo("Sam");
        await Assert.That(ReviewHistoryText.Describe(new(0, "Hello", string.Empty, ReviewState.None))).IsEqualTo("Unknown author: Hello");
    }

    /// <summary>Verifies that a missing reply is a mistake in the caller.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Describe_NoReply_Throws() =>
        await Assert.That(static () => ReviewHistoryText.Describe(null!)).Throws<ArgumentNullException>();
}
