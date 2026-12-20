// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.Core.Documents;

/// <summary>A part of a PDF the app cannot show or run, in words.</summary>
/// <param name="Part">The part.</param>
/// <param name="Words">Its name.</param>
[DebuggerDisplay("UnsupportedPart: {Part}, {Words}")]
internal readonly record struct UnsupportedPart(UnsupportedContent Part, string Words);
