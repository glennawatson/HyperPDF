// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Annotations;

namespace HyperPdf.ViewModels.Markup;

/// <summary>Prepares the picture of a signature.</summary>
internal static class SignaturePictures
{
    /// <summary>Prepares a picture: removes white paper when asked and trims empty margins.</summary>
    /// <param name="image">The picture.</param>
    /// <param name="removePaper">Whether white paper becomes transparent.</param>
    /// <returns>The mark, or <see langword="null"/> when there is no picture or nothing visible in it.</returns>
    internal static SignatureMark? PrepareImage(DecodedImage? image, bool removePaper) =>
        image is not null && SignatureImage.Create(image.Pixels.Span, image.Width, image.Height, removePaper) is { } prepared
            ? SignatureMark.FromImage(
        SignatureMarkKind.Signature,
        prepared)
            : null;

    /// <summary>Picks the mark for the chosen style.</summary>
    /// <param name="style">The style.</param>
    /// <param name="text">The typed text.</param>
    /// <param name="drawing">The drawn mark.</param>
    /// <param name="image">The picture mark.</param>
    /// <returns>The mark, or <see langword="null"/>.</returns>
    internal static SignatureMark? Choose(SignatureMarkStyle style, string text, SignatureMark? drawing, SignatureMark? image) => style switch
    {
        SignatureMarkStyle.Typed => SignatureMark.Typed(SignatureMarkKind.Signature, text),
        SignatureMarkStyle.Drawn => drawing,
        SignatureMarkStyle.Image => image,
        _ => null,
    };
}
