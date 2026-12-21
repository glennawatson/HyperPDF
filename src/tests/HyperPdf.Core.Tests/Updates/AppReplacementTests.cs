// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.IO.Compression;
using System.Runtime.InteropServices;
using HyperPdf.Core.Updates;

namespace HyperPdf.Core.Tests.Updates;

/// <summary>Checks that a downloaded version takes the place of the old one whole, and that nothing is left beside it.</summary>
public sealed class AppReplacementTests : IDisposable
{
    /// <summary>The name of the bundle in these tests.</summary>
    private const string BundleName = "Hyper PDF Viewer.app";

    /// <summary>The name of the AppImage in these tests.</summary>
    private const string AppImageName = "HyperPDF.AppImage";

    /// <summary>The folder of each test, deleted afterwards.</summary>
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"hyperpdf-replace-{Guid.NewGuid():N}");

    /// <summary>The folder downloads are in, apart from the copy they replace.</summary>
    private readonly string _downloads;

    /// <summary>Initializes a new instance of the <see cref="AppReplacementTests"/> class.</summary>
    public AppReplacementTests()
    {
        _downloads = $"{_folder}-downloads";
        _ = Directory.CreateDirectory(_folder);
        _ = Directory.CreateDirectory(_downloads);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        Directory.Delete(_folder, true);
        Directory.Delete(_downloads, true);
    }

    /// <summary>Verifies that a new AppImage takes the old one's place and can still be run.</summary>
    /// <param name="cancellationToken">Stops the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ReplaceFileAsync_PutsTheNewFileInPlace(CancellationToken cancellationToken)
    {
        var old = Path.Combine(_folder, AppImageName);
        var downloaded = Path.Combine(_downloads, "downloaded");
        await File.WriteAllTextAsync(old, "old", cancellationToken);
        await File.WriteAllTextAsync(downloaded, "new", cancellationToken);

        await AppReplacement.ReplaceFileAsync(downloaded, old, cancellationToken);

        await Assert.That(await File.ReadAllTextAsync(old, cancellationToken)).IsEqualTo("new");
        await Assert.That(File.Exists(downloaded)).IsTrue();
        await Assert.That(Directory.GetFiles(_folder, ".hyperpdf-*")).IsEmpty();
        if (!OperatingSystem.IsWindows())
        {
            await Assert.That((File.GetUnixFileMode(old) & UnixFileMode.UserExecute) != 0).IsTrue();
        }
    }

    /// <summary>Verifies that the bundle in a downloaded zip takes the old bundle's place.</summary>
    /// <param name="cancellationToken">Stops the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ReplaceBundleAsync_PutsTheNewBundleInPlace(CancellationToken cancellationToken)
    {
        var bundle = await MakeBundleAsync(Path.Combine(_folder, BundleName), "old", cancellationToken);
        var zip = await ZipBundleAsync("new", cancellationToken);

        await AppReplacement.ReplaceBundleAsync(zip, bundle, cancellationToken);

        await Assert.That(await File.ReadAllTextAsync(ProgramIn(bundle), cancellationToken)).IsEqualTo("new");
        await Assert.That(Directory.GetDirectories(_folder)).IsEquivalentTo([bundle]);
    }

    /// <summary>Verifies that a zip with no bundle in it leaves the old bundle as it was.</summary>
    /// <param name="cancellationToken">Stops the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ReplaceBundleAsync_KeepsTheOldBundleWhenTheZipHasNone(CancellationToken cancellationToken)
    {
        var bundle = await MakeBundleAsync(Path.Combine(_folder, BundleName), "old", cancellationToken);
        var zip = Path.Combine(_downloads, "empty.zip");
        var empty = Directory.CreateDirectory(Path.Combine(_downloads, "nothing"));
        await ZipFile.CreateFromDirectoryAsync(empty.FullName, zip, cancellationToken);

        await Assert.That(() => AppReplacement.ReplaceBundleAsync(zip, bundle, cancellationToken)).Throws<InvalidDataException>();
        await Assert.That(await File.ReadAllTextAsync(ProgramIn(bundle), cancellationToken)).IsEqualTo("old");
        await Assert.That(Directory.GetDirectories(_folder)).IsEquivalentTo([bundle]);
    }

    /// <summary>Verifies that a folder that exists can be written to, and one that does not cannot.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task CanReplace_ChecksTheFolder()
    {
        await Assert.That(AppReplacement.CanReplace(Path.Combine(_folder, AppImageName))).IsTrue();
        await Assert.That(AppReplacement.CanReplace(Path.Combine(_folder, "missing", AppImageName))).IsFalse();
        await Assert.That(Directory.GetFiles(_folder)).IsEmpty();
    }

    /// <summary>Verifies that a copy that is not replaced in place is refused.</summary>
    /// <param name="cancellationToken">Stops the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ReplaceAsync_RefusesOtherRoutes(CancellationToken cancellationToken) =>
        await Assert.That(() => AppReplacement.ReplaceAsync(new(InstallKind.WindowsInstaller, UpdateRoute.SystemInstaller, Architecture.X64, string.Empty), "x", cancellationToken))
            .Throws<InvalidOperationException>();

    /// <summary>Gets the program inside a bundle.</summary>
    /// <param name="bundle">The bundle.</param>
    /// <returns>The program's path.</returns>
    private static string ProgramIn(string bundle) => Path.Combine(bundle, "Contents", "MacOS", "hyperpdf");

    /// <summary>Makes a bundle whose program holds some text.</summary>
    /// <param name="bundle">The bundle's folder.</param>
    /// <param name="text">The program's text.</param>
    /// <param name="cancellationToken">Stops the test.</param>
    /// <returns>The same folder, now holding the bundle.</returns>
    private static async Task<string> MakeBundleAsync(string bundle, string text, CancellationToken cancellationToken)
    {
        _ = Directory.CreateDirectory(Path.GetDirectoryName(ProgramIn(bundle))!);
        await File.WriteAllTextAsync(ProgramIn(bundle), text, cancellationToken);
        return bundle;
    }

    /// <summary>Zips a bundle as the release's app zip holds it.</summary>
    /// <param name="text">The program's text.</param>
    /// <param name="cancellationToken">Stops the test.</param>
    /// <returns>The zip's path.</returns>
    private async Task<string> ZipBundleAsync(string text, CancellationToken cancellationToken)
    {
        var source = Path.Combine(_downloads, "source");
        _ = await MakeBundleAsync(Path.Combine(source, BundleName), text, cancellationToken);
        var zip = Path.Combine(_downloads, "app.zip");
        await ZipFile.CreateFromDirectoryAsync(source, zip, cancellationToken);
        return zip;
    }
}
