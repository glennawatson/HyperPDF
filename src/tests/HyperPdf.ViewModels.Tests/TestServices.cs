// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;
using HyperPdf.Core.Settings;
using HyperPdf.Engine;
using HyperPdf.TestAssets;
using HyperPdf.ViewModels;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Application services isolated in a temporary directory, with generated documents.</summary>
internal sealed class TestServices : IDisposable
{
    /// <summary>Initializes a new instance of the <see cref="TestServices"/> class.</summary>
    internal TestServices()
        : this(new FallbackPlatform())
    {
    }

    /// <summary>Initializes a new instance of the <see cref="TestServices"/> class with a desktop integration.</summary>
    /// <param name="platform">The desktop integration.</param>
    internal TestServices(HyperPdf.Core.Platform.IDesktopPlatform platform)
        : this(platform, new FakeSpeech(true, false))
    {
    }

    /// <summary>Initializes a new instance of the <see cref="TestServices"/> class with a desktop integration and a fake voice.</summary>
    /// <param name="platform">The desktop integration.</param>
    /// <param name="speech">The fake voice and sound output.</param>
    internal TestServices(HyperPdf.Core.Platform.IDesktopPlatform platform, FakeSpeech speech)
        : this(platform, speech, null)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="TestServices"/> class with a fake text recogniser.</summary>
    /// <param name="ocr">The fake recogniser and language packs.</param>
    internal TestServices(FakeOcr ocr)
        : this(new FallbackPlatform(), new FakeSpeech(true, false), ocr)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="TestServices"/> class that opens documents with an injected engine.</summary>
    /// <param name="engine">The engine every document opens with.</param>
    internal TestServices(IDocumentEngine engine)
        : this(new FallbackPlatform(), new FakeSpeech(true, false), null, engine)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="TestServices"/> class with a desktop integration that opens documents with an injected engine.</summary>
    /// <param name="platform">The desktop integration.</param>
    /// <param name="engine">The engine every document opens with.</param>
    internal TestServices(HyperPdf.Core.Platform.IDesktopPlatform platform, IDocumentEngine engine)
        : this(platform, new FakeSpeech(true, false), null, engine)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="TestServices"/> class that opens documents with an injected engine and reads with a fake voice.</summary>
    /// <param name="engine">The engine every document opens with.</param>
    /// <param name="speech">The fake voice and sound output.</param>
    internal TestServices(IDocumentEngine engine, FakeSpeech speech)
        : this(new FallbackPlatform(), speech, null, engine)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="TestServices"/> class.</summary>
    /// <param name="platform">The desktop integration.</param>
    /// <param name="speech">The fake voice and sound output.</param>
    /// <param name="ocr">
    /// The fake recogniser, or <see langword="null"/> for the Tesseract and English data shipped with the app, with an
    /// empty pack folder in the test folder and downloads never fetched from the network.
    /// </param>
    /// <remarks>
    /// Documents open with HyperPDF unless a test explicitly injects another engine.
    /// </remarks>
    private TestServices(HyperPdf.Core.Platform.IDesktopPlatform platform, FakeSpeech speech, FakeOcr? ocr)
        : this(platform, speech, ocr, new HyperPdfEngine())
    {
    }

    /// <summary>Initializes a new instance of the <see cref="TestServices"/> class.</summary>
    /// <param name="platform">The desktop integration.</param>
    /// <param name="speech">The fake voice and sound output.</param>
    /// <param name="ocr">The fake recogniser, or <see langword="null"/> for the shipped one.</param>
    /// <param name="engine">The engine documents open with.</param>
    private TestServices(HyperPdf.Core.Platform.IDesktopPlatform platform, FakeSpeech speech, FakeOcr? ocr, IDocumentEngine engine)
    {
        Speech = speech;
        Directory = Path.Combine(Path.GetTempPath(), $"hyperpdf-app-{Guid.NewGuid():N}");
        _ = System.IO.Directory.CreateDirectory(Directory);
        var packs = Path.Combine(Directory, "tessdata");
        Services = new(new SettingsStore(Path.Combine(Directory, "settings.json")), engine, platform, TestHeads.Create())
        {
            Speech = speech.CreateSetup(Directory),
            Ocr = ocr?.CreateSetup(packs) ?? OcrSetup.CreateDefault() with { LanguageDirectory = packs, DownloadPacks = new FakeOcr(true).Download },
            CreateSpellChecker = static () => FakeSpellChecker.Instance,
            Updates = FakeReleases.None(Path.Combine(Directory, "updates")),
        };
    }

    /// <summary>Gets the working directory.</summary>
    internal string Directory { get; }

    /// <summary>Gets the fake voice and sound output.</summary>
    internal FakeSpeech Speech { get; }

    /// <summary>Gets the services.</summary>
    internal AppServices Services { get; }

    /// <inheritdoc/>
    public void Dispose()
    {
        Services.Dispose();
        System.IO.Directory.Delete(Directory, true);
    }

    /// <summary>Opens the selected document and waits until its asynchronous load finishes.</summary>
    /// <param name="main">The viewer.</param>
    /// <param name="items">The documents to open.</param>
    /// <returns>A task that completes when the selected document is loaded.</returns>
    /// <exception cref="InvalidOperationException">Opening did not select a document.</exception>
    internal static async Task OpenAndWaitAsync(MainViewModel main, IEnumerable<string> items)
    {
        main.Open(items);
        var selected = main.SelectedTab ?? throw new InvalidOperationException("Opening did not select a document.");

        // A tab flags itself loaded before it bumps its layout version, and Edit mode drops its picks on that bump, so a test that picked in between would lose them.
        _ = await TestWait.UntilAsync(() => selected.IsLoaded && selected.LayoutVersion > 0, () => selected.ErrorMessage ?? "Document has not loaded.");
    }

    /// <summary>Writes a generated document.</summary>
    /// <param name="name">The file name.</param>
    /// <param name="pageCount">The page count.</param>
    /// <returns>The path.</returns>
    internal string CreateDocument(string name, int pageCount)
    {
        var path = Path.Combine(Directory, name);
        File.WriteAllBytes(path, TestPdf.Create(pageCount));
        return path;
    }

    /// <summary>Writes a document from its bytes.</summary>
    /// <param name="name">The file name.</param>
    /// <param name="bytes">The PDF.</param>
    /// <returns>The path.</returns>
    internal string CreateDocument(string name, byte[] bytes)
    {
        var path = Path.Combine(Directory, name);
        File.WriteAllBytes(path, bytes);
        return path;
    }
}
