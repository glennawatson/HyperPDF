// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.Core.Speech;

/// <summary>A sound output for desktops with no way to play sound; Read Aloud explains that sound is unavailable.</summary>
[DebuggerDisplay("NullAudioOutput: No sound output")]
public sealed class NullAudioOutput : IAudioOutput
{
    /// <inheritdoc/>
    public bool IsAvailable => false;

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<RxVoid> Play(SpeechAudio audio) => Signal.Return(RxVoid.Default);

    /// <inheritdoc/>
    public void Dispose()
    {
        // Nothing to release.
    }
}
