// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Core.Updates;

/// <summary>How the day's look for new versions went, as the file every window shares keeps it.</summary>
internal enum UpdateLookState
{
    /// <summary>The look was made, or is being made; nothing more is due that day.</summary>
    Made = 0,

    /// <summary>The look failed, so one more is due an hour later.</summary>
    Failed = 1,

    /// <summary>The look failed and the one more look was made; nothing more is due that day.</summary>
    Retried = 2,
}
