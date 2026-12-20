// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.ViewModels.Preferences;

/// <summary>The sample that shows what a sharpness choice changes. The values are the places of the samples' tabs.</summary>
internal enum SharpnessDemonstration
{
    /// <summary>Letters of several sizes.</summary>
    Text = 0,

    /// <summary>Thin lines, curves and shapes.</summary>
    Lines = 1,

    /// <summary>A picture made smaller and one made bigger.</summary>
    Pictures = 2,

    /// <summary>Every sample, so the one on screen stays.</summary>
    Any = 3,
}
