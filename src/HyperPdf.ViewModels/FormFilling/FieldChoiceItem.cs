// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.ViewModels.FormFilling;

/// <summary>A row of the choices of a combo or list box.</summary>
/// <param name="Index">The option index.</param>
/// <param name="Text">The option's text.</param>
[DebuggerDisplay("FieldChoiceItem: {Index} {Text}")]
public sealed record FieldChoiceItem(int Index, string Text);
