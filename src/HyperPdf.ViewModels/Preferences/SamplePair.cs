// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Documents;

namespace HyperPdf.ViewModels.Preferences;

/// <summary>The same sample drawn twice, to compare.</summary>
/// <param name="Now">The sample with the settings in use.</param>
/// <param name="Chosen">The sample with the settings being tried.</param>
[DebuggerDisplay("SamplePair: {Now} and {Chosen}")]
public readonly record struct SamplePair(PageImageSource Now, PageImageSource Chosen);
