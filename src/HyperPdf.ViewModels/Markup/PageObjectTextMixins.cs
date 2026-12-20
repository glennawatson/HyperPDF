// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core;
using HyperPdf.Core.Documents;

namespace HyperPdf.ViewModels.Markup;

/// <summary>Changes the size and font of the picked text.</summary>
internal static class PageObjectTextMixins
{
    /// <summary>Changes the size and font of the picked text.</summary>
    /// <param name="editing">The editing of the page's own text, pictures and shapes.</param>
    extension(PageContentEditViewModel editing)
    {
        /// <summary>Sets the picked text in the font chosen for text, at the size it has.</summary>
        /// <returns><see langword="true"/> when text is picked.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal bool RestyleSelectedText() => editing.RestyleSelectedText(0F);

        /// <summary>Sets the picked text in the font chosen for text, at a size.</summary>
        /// <param name="points">The size in points, or zero or less to keep the size the text has.</param>
        /// <returns><see langword="true"/> when text is picked.</returns>
        internal bool RestyleSelectedText(float points)
        {
            if (!editing.CanShape(out var picked) || picked.Object.Kind != PageObjectKind.Text)
            {
                return false;
            }

            var style = new PageTextStyle(editing.NewTextFamily, editing.NewTextBold, editing.NewTextItalic, points);
            editing.Track(editing.Edit(picked, _ => Required.Value(editing.Editor).RestyleText(picked.Page, picked.Object.Index, style), picked.Object.Bounds, UiText.Get("Changed the font.")));
            return true;
        }
    }
}
