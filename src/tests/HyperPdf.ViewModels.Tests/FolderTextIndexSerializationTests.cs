// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text.Json;
using HyperPdf.ViewModels.Finding;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Tests the local PDF text format.</summary>
public sealed class FolderTextIndexSerializationTests
{
    /// <summary>Keeps searchable characters intact in the UTF-8 cache file.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task StoresUnicodePageTextAsUtf8()
    {
        const string Text = "日本語 café";
        const long SourceLength = 2;
        const long SourceModified = 3;
        var entry = new IndexedPdfText(1, SourceLength, SourceModified, [Text]);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(entry, FolderTextIndexJsonContext.FileSchema);
        var loaded = JsonSerializer.Deserialize(bytes, FolderTextIndexJsonContext.FileSchema);

        await Assert.That(bytes.AsSpan().IndexOf("日本語 café"u8)).IsGreaterThanOrEqualTo(0);
        await Assert.That(loaded?.Pages.Single()).IsEqualTo(Text);
    }
}
