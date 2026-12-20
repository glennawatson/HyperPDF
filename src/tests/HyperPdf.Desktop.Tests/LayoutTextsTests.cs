// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using CP.Localisation;
using HyperPdf.Localisation;

namespace HyperPdf.Desktop.Tests;

/// <summary>Every text the layouts show is in the string table, which src/tools/GenerateLocalisation.cs keeps complete in every language.</summary>
public sealed class LayoutTextsTests
{
    /// <summary>The members of a layout whose text is shown or spoken.</summary>
    private static readonly HashSet<string> Shown =
        [with(StringComparer.Ordinal), "text", "toolTip", "placeholder", "title", "header", "description", "accessibleName", "accessibleDescription", "accessibleHint"];

    /// <summary>Verifies the table has every text, so none is shown in English to a reader of another language.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Texts_AreInTheStringTable()
    {
        // The table registers itself when its assembly first runs, which no other test is waited for to bring about.
        RuntimeHelpers.RunModuleConstructor(typeof(ResourceCatalog).Module.ModuleHandle);
        var assembly = typeof(LayoutTextsTests).Assembly;
        SortedSet<string> texts = new(StringComparer.Ordinal);
        foreach (var name in assembly.GetManifestResourceNames().Where(static name => name.EndsWith(".ui.json", StringComparison.Ordinal)))
        {
            await using var file = assembly.GetManifestResourceStream(name)!;
            using var layout = await JsonDocument.ParseAsync(file);
            Collect(layout.RootElement, texts);
        }

        await Assert.That(texts).IsNotEmpty();
        await Assert.That(texts.Where(static text => !IsKnown(text))).IsEmpty();
        await Assert.That(IsKnown("Not a text of the app")).IsFalse();
    }

    /// <summary>Gets whether the string table has a text.</summary>
    /// <param name="text">The text.</param>
    /// <returns><see langword="true"/> when it has.</returns>
    private static bool IsKnown(string text) =>
        LocalisationResourceRegistry.TryGetResource("HyperPdf.Localisation", "HyperPdf.Localisation.Strings", text, CultureInfo.InvariantCulture, out _);

    /// <summary>Collects the texts of a part of a layout. A bound value names members of the view model, so it is passed over.</summary>
    /// <param name="part">The part.</param>
    /// <param name="texts">Receives the texts.</param>
    private static void Collect(JsonElement part, SortedSet<string> texts)
    {
        if (part.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in part.EnumerateArray())
            {
                Collect(item, texts);
            }
        }

        if (part.ValueKind != JsonValueKind.Object || part.TryGetProperty("bind", out _))
        {
            return;
        }

        foreach (var member in part.EnumerateObject())
        {
            if (member.Value.ValueKind == JsonValueKind.String && Shown.Contains(member.Name) && member.Value.GetString() is { } text && text.Any(char.IsLetter))
            {
                _ = texts.Add(text);
            }

            Collect(member.Value, texts);
        }
    }
}
