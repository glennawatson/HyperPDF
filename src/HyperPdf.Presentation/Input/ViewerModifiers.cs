// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Presentation.Input;

/// <summary>The modifier keys held with a key, named the same whichever toolkit reports them.</summary>
[Flags]
public enum ViewerModifiers
{
    /// <summary>No modifier is held.</summary>
    None = 0,

    /// <summary>Shift is held.</summary>
    Shift = 1 << 0,

    /// <summary>Control is held.</summary>
    Control = 1 << 1,

    /// <summary>Alt is held.</summary>
    Alt = 1 << 2,

    /// <summary>The Windows key, Command or Meta is held.</summary>
    Meta = 1 << 3,
}
