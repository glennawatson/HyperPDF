// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Text.Fonts;
using HyperPdf.Platform.Tests;

namespace HyperPdf.Platform.Windows.Tests;

/// <summary>Reads the fonts installed on Windows.</summary>
[InheritsTests]
public sealed class SystemFontTests : SystemFontTestsBase
{
    /// <inheritdoc/>
    protected override FontCatalog Require(FontCatalog installed) => installed;
}
