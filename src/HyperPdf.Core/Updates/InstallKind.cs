// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Core.Updates;

/// <summary>How this copy of the viewer was put on the computer, which decides how it can be updated.</summary>
public enum InstallKind
{
    /// <summary>Unpacked from a zip or tar.gz file, or run from a build folder.</summary>
    Portable = 0,

    /// <summary>An AppImage file on Linux.</summary>
    AppImage = 1,

    /// <summary>The <c>.deb</c> package, installed with dpkg or apt.</summary>
    DebianPackage = 2,

    /// <summary>The <c>.rpm</c> package, installed with dnf, zypper or rpm.</summary>
    RpmPackage = 3,

    /// <summary>The <c>hyperpdf-bin</c> package from the Arch User Repository, installed with pacman.</summary>
    ArchPackage = 4,

    /// <summary>The Windows Installer <c>.msi</c> file.</summary>
    WindowsInstaller = 5,

    /// <summary>The Windows <c>.msix</c> app package.</summary>
    WindowsPackage = 6,

    /// <summary>The app bundle on macOS, from the disk image or the app zip.</summary>
    MacAppBundle = 7,
}
