// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;

namespace HyperPdf.ViewModels.Sidebar;

/// <summary>A text in the form that differs from the tag's.</summary>
/// <param name="Field">The text.</param>
/// <param name="Text">The new text; empty clears it.</param>
internal readonly record struct TagTextChange(DocumentTagField Field, string Text);
