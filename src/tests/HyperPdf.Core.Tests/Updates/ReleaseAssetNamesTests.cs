// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;
using HyperPdf.Core.Updates;

namespace HyperPdf.Core.Tests.Updates;

/// <summary>Checks that each copy updates from the file the release workflow names for it.</summary>
public sealed class ReleaseAssetNamesTests
{
    /// <summary>The version used in the names.</summary>
    private const string Version = "1.4.0";

    /// <summary>Verifies the file of each install and processor, as <c>.github/workflows/release.yml</c> names it.</summary>
    /// <param name="kind">The install.</param>
    /// <param name="route">Its route.</param>
    /// <param name="architecture">The processor.</param>
    /// <param name="name">The file expected.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(InstallKind.AppImage, UpdateRoute.ReplaceInPlace, Architecture.X64, "HyperPDF-1.4.0-x86_64.AppImage")]
    [Arguments(InstallKind.AppImage, UpdateRoute.ReplaceInPlace, Architecture.Arm64, "HyperPDF-1.4.0-aarch64.AppImage")]
    [Arguments(InstallKind.DebianPackage, UpdateRoute.SystemInstaller, Architecture.X64, "hyperpdf_1.4.0_amd64.deb")]
    [Arguments(InstallKind.DebianPackage, UpdateRoute.SystemInstaller, Architecture.Arm64, "hyperpdf_1.4.0_arm64.deb")]
    [Arguments(InstallKind.RpmPackage, UpdateRoute.SystemInstaller, Architecture.X64, "hyperpdf-1.4.0-1.x86_64.rpm")]
    [Arguments(InstallKind.RpmPackage, UpdateRoute.SystemInstaller, Architecture.Arm64, "hyperpdf-1.4.0-1.aarch64.rpm")]
    [Arguments(InstallKind.WindowsInstaller, UpdateRoute.SystemInstaller, Architecture.X64, "hyperpdf-1.4.0-win-x64.msi")]
    [Arguments(InstallKind.WindowsInstaller, UpdateRoute.SystemInstaller, Architecture.Arm64, "hyperpdf-1.4.0-win-arm64.msi")]
    [Arguments(InstallKind.WindowsPackage, UpdateRoute.SystemInstaller, Architecture.X64, "hyperpdf-1.4.0-win-x64.msix")]
    [Arguments(InstallKind.WindowsPackage, UpdateRoute.SystemInstaller, Architecture.Arm64, "hyperpdf-1.4.0-win-arm64.msix")]
    [Arguments(InstallKind.MacAppBundle, UpdateRoute.ReplaceInPlace, Architecture.Arm64, "hyperpdf-1.4.0-osx-arm64.app.zip")]
    [Arguments(InstallKind.MacAppBundle, UpdateRoute.SystemInstaller, Architecture.Arm64, "hyperpdf-1.4.0-osx-arm64.dmg")]
    public async Task For_NamesTheReleaseFile(InstallKind kind, UpdateRoute route, Architecture architecture, string name) =>
        await Assert.That(ReleaseAssetNames.For(new(kind, route, architecture, string.Empty), Version)).IsEqualTo(name);

    /// <summary>Verifies that nothing is named where the route downloads nothing or no release file suits the processor.</summary>
    /// <param name="kind">The install.</param>
    /// <param name="route">Its route.</param>
    /// <param name="architecture">The processor.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(InstallKind.Portable, UpdateRoute.DownloadPage, Architecture.X64)]
    [Arguments(InstallKind.ArchPackage, UpdateRoute.PackageManager, Architecture.X64)]
    [Arguments(InstallKind.AppImage, UpdateRoute.DownloadPage, Architecture.X64)]
    [Arguments(InstallKind.MacAppBundle, UpdateRoute.ReplaceInPlace, Architecture.X64)]
    [Arguments(InstallKind.WindowsInstaller, UpdateRoute.SystemInstaller, Architecture.X86)]
    public async Task For_NamesNothingWhenThereIsNoFile(InstallKind kind, UpdateRoute route, Architecture architecture) =>
        await Assert.That(ReleaseAssetNames.For(new(kind, route, architecture, string.Empty), Version)).IsNull();
}
