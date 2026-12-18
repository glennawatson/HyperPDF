// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Annotations;

namespace HyperPdf.ViewModels.Markup;

/// <summary>Writes the line a comment's review history shows for one reply or status change.</summary>
public static class ReviewHistoryText
{
    /// <summary>Makes the words of a reply's line: who wrote it, any status it set, and what it says.</summary>
    /// <param name="reply">The reply.</param>
    /// <returns>The words.</returns>
    public static string Describe(AnnotationReply reply)
    {
        ArgumentNullException.ThrowIfNull(reply);
        var author = reply.Author.Length > 0 ? reply.Author : UiText.Get("Unknown author");
        var state = StateName(reply.State);
        if (reply.Contents.Length == 0)
        {
            return state.Length == 0 ? author : UiText.Format("{0} marked it {1}", author, state);
        }

        return state.Length == 0
            ? UiText.Format("{0}: {1}", author, reply.Contents)
            : UiText.Format("{0} marked it {1}: {2}", author, state, reply.Contents);
    }

    /// <summary>Gets a review status in words, or empty for none.</summary>
    /// <param name="state">The status.</param>
    /// <returns>The words.</returns>
    private static string StateName(ReviewState state) => state switch
    {
        ReviewState.Accepted => UiText.Get("accepted"),
        ReviewState.Rejected => UiText.Get("rejected"),
        ReviewState.Cancelled => UiText.Get("cancelled"),
        ReviewState.Completed => UiText.Get("completed"),
        _ => string.Empty,
    };
}
