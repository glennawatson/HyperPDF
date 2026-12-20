// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.ViewModels.Reading;

/// <summary>A page's text in the order it is read.</summary>
/// <param name="Text">The text.</param>
/// <param name="Map">The page character each character of the text came from, or -1 for one that is not on the page.</param>
[DebuggerDisplay("ReadingText: {Text}, {Map}")]
internal sealed record ReadingText(string Text, int[] Map);
