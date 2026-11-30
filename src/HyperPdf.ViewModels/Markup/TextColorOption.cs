// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.ViewModels.Markup;

/// <summary>A named text colour offered by the text tool.</summary>
/// <param name="NameKey">The display name.</param>
/// <param name="Color">The colour value.</param>
[DebuggerDisplay("{Name}: {Color}")]
public readonly record struct TextColorOption(string NameKey, uint Color)
{
    /// <summary>Gets the localized display text.</summary>
    public string Name => UiText.Get(NameKey);
}
