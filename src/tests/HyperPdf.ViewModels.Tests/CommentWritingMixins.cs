// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Annotations;
using HyperPdf.Core.Geometry;
using HyperPdf.ViewModels.Markup;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Writes comments the way a reader does: a note in its bubble, and text in the editor on the page.</summary>
internal static class CommentWritingMixins
{
    /// <summary>Adds the comments a test asks for.</summary>
    /// <param name="comments">The comments.</param>
    extension(AnnotationsViewModel comments)
    {
        /// <summary>Writes a note with the words the test's prompt answers.</summary>
        /// <param name="page">The page.</param>
        /// <param name="location">Where the note goes.</param>
        /// <returns>A signal that ends once the note is added.</returns>
        internal IObservable<RxVoid> AddNote(int page, PagePoint location) => comments.Words().Select(words =>
        {
            _ = comments.BeginNoteBubble(page, location);
            comments.BubbleNoteText = words;
            _ = comments.SaveBubble();
            comments.CloseBubble();
            return RxVoid.Default;
        });

        /// <summary>Types text on the page with the words the test's prompt answers.</summary>
        /// <param name="page">The page.</param>
        /// <param name="location">Where the text goes.</param>
        /// <returns>A signal that ends once the text is added.</returns>
        internal IObservable<RxVoid> AddText(int page, PagePoint location) => comments.Words().SwitchMap(words =>
            comments.TypeTextHereCommand.Execute(new(page, location)).SwitchMap(_ =>
            {
                comments.EditingText = words;
                return comments.FinishTextCommand.Execute();
            }));

        /// <summary>Changes a note's words to the ones the test's prompt answers.</summary>
        /// <param name="annotation">The note.</param>
        /// <returns>A signal that ends once the note is changed.</returns>
        internal IObservable<RxVoid> EditNote(PageAnnotation annotation) => comments.Words().Select(words =>
        {
            _ = comments.OpenBubble(annotation);
            comments.BubbleNoteText = words;
            _ = comments.SaveBubble();
            return RxVoid.Default;
        });

        /// <summary>Asks the test's prompt for words.</summary>
        /// <returns>The words.</returns>
        private IObservable<string> Words() =>
            comments.PromptInteraction.Handle(new("Write", "Words", string.Empty, "Write", true)).ToSignal().Select(static words => words ?? string.Empty);
    }
}
