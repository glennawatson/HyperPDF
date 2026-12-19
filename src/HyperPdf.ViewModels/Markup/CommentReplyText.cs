// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text;
using HyperPdf.Core.Annotations;

namespace HyperPdf.ViewModels.Markup;

/// <summary>Puts the replies to a comment into words.</summary>
internal static class CommentReplyText
{
    /// <summary>Appends one reply as "author: text"; bare status changes are left out.</summary>
    /// <param name="text">The text so far.</param>
    /// <param name="reply">The reply.</param>
    internal static void AppendReply(StringBuilder text, AnnotationReply reply)
    {
        if (reply.Contents.Length == 0)
        {
            return;
        }

        _ = text.Append(text.Length > 0 ? "\n" : string.Empty).Append(reply.Author.Length > 0 ? reply.Author : UiText.Get("Reply")).Append(": ").Append(reply.Contents);
    }
}
