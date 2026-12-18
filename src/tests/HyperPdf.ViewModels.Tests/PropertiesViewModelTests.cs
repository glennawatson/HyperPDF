// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.TestAssets;
using HyperPdf.ViewModels.Preferences;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks the document properties dialog lists what the document holds.</summary>
public sealed class PropertiesViewModelTests
{
    /// <summary>Every property of the XMP packet is listed with its schema prefix, and an array's items share a row.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ListsEveryXmpProperty()
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("properties-xmp.pdf", AccessibleTestPdf.CreateRich())]);

        var entries = new PropertiesViewModel(main.SelectedTab!).Entries.ToDictionary(static entry => entry.Name, static entry => entry.Value);

        await Assert.That(entries["XMP dc:title"]).IsEqualTo("Quarterly Report");
        await Assert.That(entries["XMP dc:creator"]).IsEqualTo("Ann; Bob");
        await Assert.That(entries["XMP pdfuaid:part"]).IsEqualTo("1");
        await Assert.That(entries["XMP xmp:CreatorTool"]).IsEqualTo("Tester");
        await Assert.That(entries["XMP {http://example.com/ns/custom/}Department"]).IsEqualTo("Finance");
    }

    /// <summary>A document with no XMP packet adds no XMP rows.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ListsNoXmpWhenThereIsNone()
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("properties-plain.pdf", TestPdf.Create(1))]);

        var entries = new PropertiesViewModel(main.SelectedTab!).Entries;

        await Assert.That(Array.Exists(entries, static entry => entry.Name.StartsWith("XMP ", StringComparison.Ordinal))).IsFalse();
    }
}
