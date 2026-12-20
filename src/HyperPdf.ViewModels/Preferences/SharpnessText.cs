// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Rendering;

namespace HyperPdf.ViewModels.Preferences;

/// <summary>Puts the sharpness choices into words.</summary>
internal static class SharpnessText
{
    /// <summary>Describes a named set.</summary>
    /// <param name="index">The set index.</param>
    /// <returns>What the set does, or an empty text for an index that is no set.</returns>
    internal static string DescribePreset(int index) => (SharpnessPreset)index switch
    {
        SharpnessPreset.Smooth => UiText.Get("Text, lines and pictures are drawn with soft edges that blend into the page."),
        SharpnessPreset.Sharp => UiText.Get("Text is drawn with hard edges, where each pixel is fully dark or fully clear. Lines and pictures keep soft edges."),
        SharpnessPreset.Crisp => UiText.Get("Text, lines and pictures are drawn with hard edges, and lines are fitted to whole screen pixels."),
        SharpnessPreset.Custom => UiText.Get("The choices under Advanced match none of the other three."),
        _ => string.Empty,
    };
}
