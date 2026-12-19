// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core;
using HyperPdf.Core.Documents;

namespace HyperPdf.ViewModels.Markup;

/// <summary>Edits the lines of a paragraph as one text.</summary>
internal static class ParagraphEditMixins
{
    /// <summary>Joins the words of some lines of a page, in the order given, with a space between them.</summary>
    /// <param name="objects">The objects of the page.</param>
    /// <param name="lines">The numbers of the lines.</param>
    /// <returns>The words.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static string JoinLines(PageObjectInfo[] objects, int[] lines) => ParagraphFinder.JoinText(objects, lines);

    /// <summary>Edits the lines of a paragraph as one text.</summary>
    /// <param name="editing">The editing of the page's own text, pictures and shapes.</param>
    extension(PageContentEditViewModel editing)
    {
        /// <summary>Starts retyping every line of the picked text's paragraph as one text. A line with no paragraph around it is retyped alone.</summary>
        /// <returns><see langword="true"/> when a text object is picked.</returns>
        internal bool BeginParagraphEdit()
        {
            if (editing.Selected is not { Object.Kind: PageObjectKind.Text } picked)
            {
                return false;
            }

            if (!editing.Pages.TryGetValue(picked.Page, out var objects))
            {
                return editing.BeginTextEdit();
            }

            var lines = ParagraphFinder.Find(objects, picked.Object);
            if (lines.Length < 2)
            {
                return editing.BeginTextEdit();
            }

            var words = JoinLines(objects, lines);
            editing.Paragraph = new(lines, words);
            editing.EditingText = words;
            editing.TextEdit = picked;
            editing.MarksVersion++;
            return true;
        }

        /// <summary>Writes the retyped paragraph to the page, when its words changed.</summary>
        /// <param name="edit">The picked line the retyping began from.</param>
        /// <param name="paragraph">The paragraph.</param>
        /// <param name="text">The new words.</param>
        internal void CommitParagraph(PageObjectPick edit, ParagraphRetype paragraph, string text)
        {
            if (text != paragraph.Words)
            {
                editing.Track(editing.Edit(edit, _ => Required.Value(editing.Editor).ReflowParagraph(edit.Page, paragraph.Lines, text), edit.Object.Bounds, UiText.Get("Changed the paragraph.")));
            }
        }
    }
}
