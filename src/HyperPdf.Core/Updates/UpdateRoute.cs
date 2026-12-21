// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Core.Updates;

/// <summary>How a new version reaches this copy of the viewer.</summary>
public enum UpdateRoute
{
    /// <summary>The reader downloads the new version from the release page and puts it in place themselves.</summary>
    DownloadPage = 0,

    /// <summary>The system's package manager updates the viewer with everything else; the viewer only says a version is out.</summary>
    PackageManager = 1,

    /// <summary>The viewer downloads and checks the new installer, then hands it to the system's installer.</summary>
    SystemInstaller = 2,

    /// <summary>The viewer downloads and checks the new version and puts it in place of this one; it runs from the next start.</summary>
    ReplaceInPlace = 3,
}
