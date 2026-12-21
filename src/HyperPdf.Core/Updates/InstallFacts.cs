// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.Core.Updates;

/// <summary>What the computer says about where this copy of the viewer came from. <see cref="InstallKinds"/> reads them and works out the kind.</summary>
/// <param name="ProgramPath">The running program's full path.</param>
/// <param name="ProgramFolder">The folder holding the program.</param>
/// <param name="AppImagePath">The AppImage file the program runs from, or empty when it does not.</param>
/// <param name="InstalledByMsi">Whether the Windows Installer marker file is beside the program.</param>
/// <param name="HasPackageManifest">Whether an MSIX package manifest is beside the program.</param>
/// <param name="InDebianDatabase">Whether dpkg lists the <c>hyperpdf</c> package.</param>
/// <param name="InArchDatabase">Whether pacman lists the <c>hyperpdf-bin</c> package.</param>
/// <param name="HasRpmDatabase">Whether the computer keeps an RPM package database.</param>
[DebuggerDisplay("InstallFacts: {ProgramPath}")]
public sealed record InstallFacts(
    string ProgramPath,
    string ProgramFolder,
    string AppImagePath,
    bool InstalledByMsi,
    bool HasPackageManifest,
    bool InDebianDatabase,
    bool InArchDatabase,
    bool HasRpmDatabase);
