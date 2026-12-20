// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.ViewModels.Preferences;

/// <summary>How much room a voice takes and how much of it is still to download.</summary>
/// <param name="Bytes">The bytes the whole voice takes.</param>
/// <param name="Missing">The bytes not on this computer yet.</param>
[DebuggerDisplay("VoicePackSize: {Missing} of {Bytes} missing")]
internal readonly record struct VoicePackSize(long Bytes, long Missing)
{
    /// <summary>Gets a value indicating whether the whole voice is on this computer.</summary>
    internal bool IsDownloaded => Missing == 0;

    /// <summary>Gets a value indicating whether any of the voice is on this computer, so there is something to delete.</summary>
    internal bool IsStarted => IsDownloaded || Missing < Bytes;
}
