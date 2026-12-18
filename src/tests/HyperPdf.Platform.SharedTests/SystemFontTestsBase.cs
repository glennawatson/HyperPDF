// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Text;
using HyperPdf.Core.Text.Fonts;

namespace HyperPdf.Platform.Tests;

/// <summary>Tests the fonts installed on the machine running the tests, so each operating system's own folders, collections and font formats are read.</summary>
public abstract class SystemFontTestsBase
{
    /// <summary>The installed font folders are found and give embeddable faces with their families.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task FindsInstalledFonts()
    {
        var catalog = Require(FontCatalog.Scan(FontCatalog.SystemDirectories()));

        await Assert.That(FontCatalog.SystemDirectories().Count).IsGreaterThan(0);
        await Assert.That(catalog.Faces.Length).IsGreaterThan(0);
        await Assert.That(catalog.Families.Length).IsGreaterThan(StandardFontFamilies.All.Length);
        await Assert.That(catalog.Faces.Select(static face => face.Family).All(catalog.Contains)).IsTrue();
    }

    /// <summary>Decides whether the operating system's installed fonts can be tested.</summary>
    /// <param name="installed">The fonts found.</param>
    /// <returns>The catalog to check.</returns>
    protected abstract FontCatalog Require(FontCatalog installed);
}
