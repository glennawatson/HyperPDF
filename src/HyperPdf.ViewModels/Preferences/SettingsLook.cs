// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Forms;
using HyperPdf.Core.Rendering;

namespace HyperPdf.ViewModels.Preferences;

/// <summary>Everything the sample pages depend on. Two that are equal draw the same, so nothing is drawn again.</summary>
/// <param name="Now">The sharpness in use.</param>
/// <param name="Chosen">The sharpness being tried.</param>
/// <param name="Highlight">The form field tint being tried.</param>
/// <param name="Tone">The paper and ink being tried.</param>
[DebuggerDisplay("SettingsLook: {Tone}")]
internal sealed record SettingsLook(RenderSharpness Now, RenderSharpness Chosen, FormHighlight Highlight, PageTone Tone);
