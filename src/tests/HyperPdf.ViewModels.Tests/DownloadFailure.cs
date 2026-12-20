// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.ViewModels.Tests;

/// <summary>The ways a language download fails.</summary>
public enum DownloadFailure
{
    /// <summary>It was stopped.</summary>
    Stopped = 0,

    /// <summary>There is no connection.</summary>
    Offline = 1,

    /// <summary>What arrived is not what was asked for.</summary>
    Damaged = 2,

    /// <summary>There is no room to save it.</summary>
    NoRoom = 3,
}
