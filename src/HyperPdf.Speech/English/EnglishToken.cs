// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Speech.English;

/// <summary>A word or a pause mark.</summary>
/// <param name="Text">The text the characters are in, or <see langword="null"/> for the text being read.</param>
/// <param name="Start">Where the characters start.</param>
/// <param name="Length">The number of characters.</param>
/// <param name="IsPause">Whether it is a pause mark.</param>
internal readonly record struct EnglishToken(string? Text, int Start, int Length, bool IsPause);
