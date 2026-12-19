// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Windows.Input;

namespace HyperPdf.ViewModels.Markup;

/// <summary>A button offered for a misspelled word: a correction, or keeping the word.</summary>
/// <param name="Text">What the button says.</param>
/// <param name="Fix">What it does to the word.</param>
/// <param name="Runs">The command that does it.</param>
[DebuggerDisplay("SpellingChoice: {Text}")]
public sealed record SpellingChoice(string Text, SpellingFix Fix, ICommand Runs);
