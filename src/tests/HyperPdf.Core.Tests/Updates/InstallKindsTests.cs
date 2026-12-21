// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;
using HyperPdf.Core.Updates;

namespace HyperPdf.Core.Tests.Updates;

/// <summary>Checks that each way of installing the viewer is recognised and given the route its system allows.</summary>
public sealed class InstallKindsTests
{
    /// <summary>The program of an unpacked zip or tar.gz.</summary>
    private static readonly InstallFacts Unpacked = new("/home/reader/hyperpdf/hyperpdf", "/home/reader/hyperpdf", string.Empty, false, false, false, false, false);

    /// <summary>The program the Linux packages install.</summary>
    private static readonly InstallFacts Packaged = Unpacked with { ProgramPath = "/usr/lib/hyperpdf/hyperpdf", ProgramFolder = "/usr/lib/hyperpdf" };

    /// <summary>The bundle of a macOS install, with this system's separators, as the path functions give it.</summary>
    private static readonly string Bundle = Native("/Applications/Hyper PDF Viewer.app");

    /// <summary>The program inside a macOS bundle.</summary>
    private static readonly InstallFacts Bundled = Unpacked with
    {
        ProgramPath = Native("/Applications/Hyper PDF Viewer.app/Contents/MacOS/hyperpdf"),
        ProgramFolder = Native("/Applications/Hyper PDF Viewer.app/Contents/MacOS"),
    };

    /// <summary>Verifies that each install is recognised from what the computer says.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Detect_RecognisesEachInstall()
    {
        await Assert.That(InstallKinds.Detect(Unpacked)).IsEqualTo(InstallKind.Portable);
        await Assert.That(InstallKinds.Detect(Unpacked with { HasPackageManifest = true, InstalledByMsi = true })).IsEqualTo(InstallKind.WindowsPackage);
        await Assert.That(InstallKinds.Detect(Unpacked with { InstalledByMsi = true })).IsEqualTo(InstallKind.WindowsInstaller);
        await Assert.That(InstallKinds.Detect(Unpacked with { AppImagePath = "/home/reader/HyperPDF.AppImage" })).IsEqualTo(InstallKind.AppImage);
        await Assert.That(InstallKinds.Detect(Bundled)).IsEqualTo(InstallKind.MacAppBundle);
        await Assert.That(InstallKinds.Detect(Packaged with { InDebianDatabase = true })).IsEqualTo(InstallKind.DebianPackage);
        await Assert.That(InstallKinds.Detect(Packaged with { HasRpmDatabase = true })).IsEqualTo(InstallKind.RpmPackage);
        await Assert.That(InstallKinds.Detect(Packaged with { InArchDatabase = true, InDebianDatabase = true })).IsEqualTo(InstallKind.ArchPackage);
        await Assert.That(InstallKinds.Detect(Packaged)).IsEqualTo(InstallKind.Portable);
    }

    /// <summary>Verifies that a package database alone does not make an unpacked copy a package.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Detect_NeedsThePackageFolder() =>
        await Assert.That(InstallKinds.Detect(Unpacked with { InDebianDatabase = true, HasRpmDatabase = true })).IsEqualTo(InstallKind.Portable);

    /// <summary>Verifies the route each install gets, and that only a copy that can be replaced is replaced.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task TargetOf_GivesEachInstallItsRoute()
    {
        var appImage = Unpacked with { AppImagePath = "/home/reader/HyperPDF.AppImage" };

        await Assert.That(Route(Unpacked, true)).IsEqualTo(UpdateRoute.DownloadPage);
        await Assert.That(Route(Unpacked with { InstalledByMsi = true }, true)).IsEqualTo(UpdateRoute.SystemInstaller);
        await Assert.That(Route(Unpacked with { HasPackageManifest = true }, true)).IsEqualTo(UpdateRoute.SystemInstaller);
        await Assert.That(Route(Packaged with { InDebianDatabase = true }, true)).IsEqualTo(UpdateRoute.SystemInstaller);
        await Assert.That(Route(Packaged with { HasRpmDatabase = true }, true)).IsEqualTo(UpdateRoute.SystemInstaller);
        await Assert.That(Route(Packaged with { InArchDatabase = true }, true)).IsEqualTo(UpdateRoute.PackageManager);
        await Assert.That(Route(appImage, true)).IsEqualTo(UpdateRoute.ReplaceInPlace);
        await Assert.That(Route(appImage, false)).IsEqualTo(UpdateRoute.DownloadPage);
        await Assert.That(Route(Bundled, true)).IsEqualTo(UpdateRoute.ReplaceInPlace);
        await Assert.That(Route(Bundled, false)).IsEqualTo(UpdateRoute.SystemInstaller);
    }

    /// <summary>Verifies that a copy replaced in place names what is replaced, and the others name nothing.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task TargetOf_NamesWhatIsReplaced()
    {
        var asked = new List<string>();
        var bundle = InstallKinds.TargetOf(Bundled, Architecture.Arm64, path =>
        {
            asked.Add(path);
            return true;
        });
        var refused = InstallKinds.TargetOf(Bundled, Architecture.Arm64, static _ => false);

        await Assert.That(bundle.ReplacedPath).IsEqualTo(Bundle);
        await Assert.That(asked).IsEquivalentTo([Bundle]);
        await Assert.That(refused.ReplacedPath).IsEmpty();
        await Assert.That(InstallKinds.TargetOf(Unpacked, Architecture.X64, static _ => true).ReplacedPath).IsEmpty();
    }

    /// <summary>Verifies that only a program in a bundle's <c>Contents/MacOS</c> folder is taken for a bundle.</summary>
    /// <param name="program">The program's path, written with forward slashes and run with this system's separators.</param>
    /// <param name="bundle">The bundle expected, or empty, written the same way.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments("/Applications/Hyper PDF Viewer.app/Contents/MacOS/hyperpdf", "/Applications/Hyper PDF Viewer.app")]
    [Arguments("/Applications/Hyper PDF Viewer/Contents/MacOS/hyperpdf", "")]
    [Arguments("/Applications/Hyper PDF Viewer.app/Contents/hyperpdf", "")]
    [Arguments("/usr/lib/hyperpdf/hyperpdf", "")]
    [Arguments("", "")]
    public async Task BundleOf_FindsOnlyBundles(string program, string bundle) =>
        await Assert.That(InstallKinds.BundleOf(Native(program))).IsEqualTo(Native(bundle));

    /// <summary>Writes a path with this system's separators, as the path functions give it back.</summary>
    /// <param name="path">The path, with forward slashes.</param>
    /// <returns>The path.</returns>
    private static string Native(string path) => path.Replace('/', Path.DirectorySeparatorChar);

    /// <summary>Gets the route of a copy.</summary>
    /// <param name="facts">What the computer says.</param>
    /// <param name="canReplace">Whether the copy may be replaced.</param>
    /// <returns>The route.</returns>
    private static UpdateRoute Route(InstallFacts facts, bool canReplace) => InstallKinds.TargetOf(facts, Architecture.X64, _ => canReplace).Route;
}
