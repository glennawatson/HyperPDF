// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Documents;

namespace HyperPdf.ViewModels.Preferences;

/// <summary>The sample pages drawn with some settings.</summary>
/// <param name="Text">Letters of several sizes.</param>
/// <param name="Lines">Thin lines, curves and shapes.</param>
/// <param name="Pictures">A picture made smaller and one made bigger.</param>
/// <param name="Page">A page with text and a form field, in the chosen paper and ink.</param>
[DebuggerDisplay("SettingsPictures: {Page}")]
internal sealed record SettingsPictures(SamplePair Text, SamplePair Lines, SamplePair Pictures, PageImageSource Page)
{
    /// <summary>Gets the two pictures of a sharpness sample.</summary>
    /// <param name="sample">The sample.</param>
    /// <returns>The pictures.</returns>
    internal SamplePair Of(SharpnessDemonstration sample) => sample switch
    {
        SharpnessDemonstration.Text => Text,
        SharpnessDemonstration.Lines => Lines,
        _ => Pictures,
    };
}
