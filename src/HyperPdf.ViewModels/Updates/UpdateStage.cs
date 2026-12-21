// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.ViewModels.Updates;

/// <summary>Where the viewer is in learning of and putting in place a new version.</summary>
public enum UpdateStage
{
    /// <summary>Nothing has been asked yet.</summary>
    Idle = 0,

    /// <summary>GitHub is being asked for a newer release.</summary>
    Checking = 1,

    /// <summary>The running version is the newest.</summary>
    Newest = 2,

    /// <summary>A newer release is out.</summary>
    Available = 3,

    /// <summary>The new version is downloading.</summary>
    Downloading = 4,

    /// <summary>The new installer was handed to the system's installer, which finishes the update.</summary>
    InstallerOpened = 5,

    /// <summary>The new version is in place of this copy and runs from the next start.</summary>
    Replaced = 6,

    /// <summary>The last check or download did not finish.</summary>
    Failed = 7,
}
