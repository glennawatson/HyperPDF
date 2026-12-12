// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.Viewer.Text;

/// <summary>How a piece of window text looks.</summary>
/// <param name="Size">The text size in device pixels.</param>
/// <param name="Bold">Whether the text is bold.</param>
/// <param name="Color">The colour as ARGB.</param>
[DebuggerDisplay("TextStyle: {Size} px, bold {Bold}")]
public readonly record struct TextStyle(int Size, bool Bold, uint Color)
{
    /// <summary>Gets a value indicating whether the text is set in the bundled serif font instead of the sans serif one the window uses.</summary>
    public bool Serif { get; init; }

    /// <summary>Gets the font used by the presentation text renderer.</summary>
    internal HyperPresentation.Text.TextStyle Font => new(Size, Bold ? HyperPresentation.Text.TextWeight.Strong : HyperPresentation.Text.TextWeight.Normal)
    {
        Family = Serif ? HyperPresentation.Text.TextFamily.Serif : HyperPresentation.Text.TextFamily.Sans,
    };
}
