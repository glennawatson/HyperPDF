// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Geometry;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Markup;

/// <summary>Links selected text to an address or a page.</summary>
internal static class CommentLinkMixins
{
    /// <summary>Links selected text to an address or a page.</summary>
    /// <param name="comments">The comments of the open document.</param>
    extension(AnnotationsViewModel comments)
    {
        /// <summary>Adds one link on each page over the lines selected on it.</summary>
        /// <param name="lines">The selected lines, by page.</param>
        /// <param name="target">The address or page typed.</param>
        /// <returns>The completion value.</returns>
        internal RxVoid LinkLines(IReadOnlyDictionary<int, List<PageRect>> lines, string target)
        {
            var added = 0;
            foreach (var page in lines)
            {
                if (page.Value.Count == 0)
                {
                    continue;
                }

                var area = page.Value[0];
                for (var i = 1; i < page.Value.Count; i++)
                {
                    area = area.Union(page.Value[i]);
                }

                if (comments.AddLink(page.Key, area, target))
                {
                    added++;
                }
            }

            if (added == 0)
            {
                comments.Owner.SetNotice(LocalizedMessage.Literal(UiText.Get(
                    "That is not a web address or a page of this document. Type an address such as https://example.com, or page: and a page number.")));
            }

            return RxVoid.Default;
        }
    }
}
