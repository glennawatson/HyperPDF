// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace HyperPdf.Core.Updates;

/// <summary>Works out how this copy of the viewer was installed, and so how a new version reaches it.</summary>
public static class InstallKinds
{
    /// <summary>
    /// The file the release workflow puts beside the program in the MSI's payload only, as the MSI and the zip otherwise ship the
    /// same files (<c>packaging/windows/installed-by-msi</c>).
    /// </summary>
    private const string MsiMarker = "installed-by-msi";

    /// <summary>The manifest at the root of every MSIX package, which is the program's folder.</summary>
    private const string PackageManifest = "AppxManifest.xml";

    /// <summary>The folder the Linux packages install the program into.</summary>
    private const string PackageFolder = "/usr/lib/hyperpdf";

    /// <summary>The list of files dpkg keeps for the installed <c>hyperpdf</c> package.</summary>
    private const string DebianRecord = "/var/lib/dpkg/info/hyperpdf.list";

    /// <summary>The folder pacman keeps a folder in for each installed package, named with its version.</summary>
    private const string ArchDatabase = "/var/lib/pacman/local";

    /// <summary>The folders pacman's package folder names start with for the AUR package.</summary>
    private const string ArchRecordPattern = "hyperpdf-bin-*";

    /// <summary>The RPM database's folder on older systems.</summary>
    private const string RpmDatabase = "/var/lib/rpm";

    /// <summary>The RPM database's folder on newer systems, such as Fedora.</summary>
    private const string RpmSystemImageDatabase = "/usr/lib/sysimage/rpm";

    /// <summary>The variable the AppImage runtime sets to the AppImage file's path.</summary>
    private const string AppImageVariable = "APPIMAGE";

    /// <summary>The folder of a macOS bundle holding its program.</summary>
    private const string BundleProgramFolder = "MacOS";

    /// <summary>The folder of a macOS bundle holding its contents.</summary>
    private const string BundleContents = "Contents";

    /// <summary>The extension of a macOS app bundle.</summary>
    private const string BundleExtension = ".app";

    /// <summary>Reads what the running computer says about this copy of the viewer.</summary>
    /// <returns>The facts.</returns>
    public static InstallFacts ReadFacts()
    {
        var folder = Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
        var facts = new InstallFacts(Environment.ProcessPath ?? string.Empty, folder, string.Empty, false, false, false, false, false);
        if (OperatingSystem.IsWindows())
        {
            return facts with
            {
                InstalledByMsi = File.Exists(Path.Combine(folder, MsiMarker)),
                HasPackageManifest = File.Exists(Path.Combine(folder, PackageManifest)),
            };
        }

        return OperatingSystem.IsLinux() ? ReadLinuxFacts(facts) : facts;
    }

    /// <summary>Works out how this copy was installed.</summary>
    /// <param name="facts">What the computer says.</param>
    /// <returns>The kind of install.</returns>
    public static InstallKind Detect(InstallFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        if (facts.HasPackageManifest)
        {
            return InstallKind.WindowsPackage;
        }

        if (facts.InstalledByMsi)
        {
            return InstallKind.WindowsInstaller;
        }

        if (facts.AppImagePath.Length > 0)
        {
            return InstallKind.AppImage;
        }

        return BundleOf(facts.ProgramPath).Length > 0 ? InstallKind.MacAppBundle : LinuxPackageOf(facts);
    }

    /// <summary>Works out how a new version reaches this copy.</summary>
    /// <param name="facts">What the computer says.</param>
    /// <param name="architecture">The processor the viewer runs on.</param>
    /// <param name="canReplace">Determines whether the viewer may put a new file or folder in place of the one at a path.</param>
    /// <returns>The copy, as an update sees it.</returns>
    public static UpdateTarget TargetOf(InstallFacts facts, Architecture architecture, Func<string, bool> canReplace)
    {
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(canReplace);
        var kind = Detect(facts);
        var replaced = kind switch
        {
            InstallKind.AppImage => facts.AppImagePath,
            InstallKind.MacAppBundle => BundleOf(facts.ProgramPath),
            _ => string.Empty,
        };
        var replaceable = replaced.Length > 0 && canReplace(replaced);
        var route = kind switch
        {
            InstallKind.WindowsPackage or InstallKind.WindowsInstaller or InstallKind.DebianPackage or InstallKind.RpmPackage => UpdateRoute.SystemInstaller,
            InstallKind.ArchPackage => UpdateRoute.PackageManager,
            InstallKind.AppImage when replaceable => UpdateRoute.ReplaceInPlace,
            InstallKind.MacAppBundle => replaceable ? UpdateRoute.ReplaceInPlace : UpdateRoute.SystemInstaller,
            _ => UpdateRoute.DownloadPage,
        };
        return new(kind, route, architecture, route == UpdateRoute.ReplaceInPlace ? replaced : string.Empty);
    }

    /// <summary>Finds the app bundle a program runs from.</summary>
    /// <param name="programPath">The program's full path.</param>
    /// <returns>The bundle's folder, or empty when the program is not in <c>Name.app/Contents/MacOS</c>.</returns>
    public static string BundleOf(string programPath)
    {
        ArgumentNullException.ThrowIfNull(programPath);
        var program = Path.GetDirectoryName(programPath);
        var contents = Path.GetDirectoryName(program);
        var bundle = Path.GetDirectoryName(contents);
        return Path.GetFileName(program) == BundleProgramFolder
            && Path.GetFileName(contents) == BundleContents
            && bundle is { Length: > 0 } found
            && found.EndsWith(BundleExtension, StringComparison.OrdinalIgnoreCase)
            ? found
            : string.Empty;
    }

    /// <summary>Reads what a Linux computer says: the AppImage the program runs from, and the package databases that list it.</summary>
    /// <param name="facts">The facts every system has.</param>
    /// <returns>The facts with the Linux ones added.</returns>
    private static InstallFacts ReadLinuxFacts(InstallFacts facts)
    {
        var appImage = Environment.GetEnvironmentVariable(AppImageVariable) ?? string.Empty;
        if (appImage.Length > 0 && File.Exists(appImage))
        {
            return facts with { AppImagePath = appImage };
        }

        return IsPackageFolder(facts.ProgramFolder)
            ? facts with
            {
                InDebianDatabase = File.Exists(DebianRecord),
                InArchDatabase = HasArchRecord(),
                HasRpmDatabase = Directory.Exists(RpmDatabase) || Directory.Exists(RpmSystemImageDatabase),
            }
            : facts;
    }

    /// <summary>Works out which Linux package installed a program that is not an AppImage or an app bundle.</summary>
    /// <param name="facts">What the computer says.</param>
    /// <returns>The package, or <see cref="InstallKind.Portable"/> when no package did.</returns>
    private static InstallKind LinuxPackageOf(InstallFacts facts) =>
        !IsPackageFolder(facts.ProgramFolder)
            ? InstallKind.Portable
            : facts switch
            {
                // The AUR package is made from the .deb, so pacman is asked before dpkg.
                { InArchDatabase: true } => InstallKind.ArchPackage,
                { InDebianDatabase: true } => InstallKind.DebianPackage,
                { HasRpmDatabase: true } => InstallKind.RpmPackage,
                _ => InstallKind.Portable,
            };

    /// <summary>Determines whether a folder is the one the Linux packages install into.</summary>
    /// <param name="folder">The program's folder.</param>
    /// <returns><see langword="true"/> when it is.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsPackageFolder(string folder) => string.Equals(Path.TrimEndingDirectorySeparator(folder), PackageFolder, StringComparison.Ordinal);

    /// <summary>Determines whether pacman lists the AUR package.</summary>
    /// <returns><see langword="true"/> when it does.</returns>
    private static bool HasArchRecord()
    {
        if (!Directory.Exists(ArchDatabase))
        {
            return false;
        }

        try
        {
            using var found = Directory.EnumerateDirectories(ArchDatabase, ArchRecordPattern).GetEnumerator();
            return found.MoveNext();
        }
        catch (UnauthorizedAccessException)
        {
            // A database the reader cannot list says nothing about the package.
            return false;
        }
        catch (IOException)
        {
            // Nor does one that went away while it was listed.
            return false;
        }
    }
}
