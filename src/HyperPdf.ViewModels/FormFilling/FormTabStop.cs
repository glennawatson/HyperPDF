// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Geometry;

namespace HyperPdf.ViewModels.FormFilling;

/// <summary>One form field the Tab key can reach.</summary>
/// <param name="WidgetIndex">The widget's annotation index.</param>
/// <param name="Name">The field's displayed name.</param>
/// <param name="Bounds">The field's rectangle on the page.</param>
[DebuggerDisplay("FormTabStop: {Name} ({WidgetIndex})")]
public sealed record FormTabStop(int WidgetIndex, string Name, PageRect Bounds);
