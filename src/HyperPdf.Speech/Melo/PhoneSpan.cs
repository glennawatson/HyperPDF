// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.Speech.Melo;

/// <summary>Where a word's phones are.</summary>
/// <param name="Start">The first phone.</param>
/// <param name="Count">How many there are.</param>
[DebuggerDisplay("PhoneSpan: {Start}, {Count}")]
internal readonly record struct PhoneSpan(int Start, int Count);
