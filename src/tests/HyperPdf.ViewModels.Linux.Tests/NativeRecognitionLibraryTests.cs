// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.ViewModels.Tests;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Linux.Tests;

/// <summary>Checks which native libraries text recognition loads, from the process's own memory map.</summary>
public sealed class NativeRecognitionLibraryTests
{
    /// <summary>Verifies recognising with the shipped English data loads no native text recognition library.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task RecognisingLoadsNoNativeRecognitionLibrary()
    {
        using var test = new TestServices();
        RecognitionSamples.RequireEngine(test);
        var path = Path.Combine(test.Directory, "native.pdf");
        await File.WriteAllBytesAsync(path, RecognitionSamples.CreateScan(test.CreateDocument("native-source.pdf", 1)));
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [path]);

        _ = await main.SelectedTab!.TextRecognition.RecognizeCommand.Execute().ToTask();
        var lines = await File.ReadAllLinesAsync("/proc/self/maps");

        await Assert.That(main.SelectedTab!.TryGetDocument()!.GetCharacterCount(0)).IsGreaterThan(0);
        await Assert.That(lines.Where(static line => line.Contains("libtesseract", StringComparison.Ordinal))).IsEmpty();
    }
}
