// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using HyperPdf.Core.Annotations;
using HyperPdf.ViewModels.Markup;

namespace HyperPdf.ViewModels.Sidebar;

/// <summary>Finds rows in the list of comments.</summary>
internal static class CommentRows
{
    /// <summary>Finds the row of a comment.</summary>
    /// <param name="rows">The rows shown.</param>
    /// <param name="comment">The comment, or <see langword="null"/> for none.</param>
    /// <returns>The row, or <see langword="null"/> when the list does not show the comment.</returns>
    internal static AnnotationItemViewModel? Find(ObservableCollection<AnnotationItemViewModel> rows, PageAnnotation? comment)
    {
        for (var i = 0; comment is not null && i < rows.Count; i++)
        {
            if (rows[i].Annotation == comment)
            {
                return rows[i];
            }
        }

        return null;
    }
}
