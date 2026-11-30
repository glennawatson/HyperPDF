// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Platform.Windows.Accessibility.Uia;

/// <summary>The states of a toggle.</summary>
internal enum ToggleState
{
    /// <summary>Switched off.</summary>
    Off = 0,

    /// <summary>Switched on.</summary>
    On = 1,

    /// <summary>Neither on nor off.</summary>
    Indeterminate = 2,
}
