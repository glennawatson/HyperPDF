// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using HyperCodecs.Playback;

namespace HyperPdf.ViewModels.Sidebar;

/// <summary>Puts times and playing problems into words.</summary>
internal static class MediaPlayerText
{
    /// <summary>The seconds in a minute, for showing the time.</summary>
    private const int SecondsPerMinute = 60;

    /// <summary>Shows a time as minutes and seconds.</summary>
    /// <param name="time">The time.</param>
    /// <returns>The time, such as <c>1:05</c>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static string Format(TimeSpan time) =>
        string.Create(CultureInfo.InvariantCulture, $"{(int)time.TotalMinutes}:{(int)time.TotalSeconds % SecondsPerMinute:00}");

    /// <summary>Describes why the player could not play the media.</summary>
    /// <param name="player">The player, when available.</param>
    /// <returns>The retained problem message.</returns>
    internal static LocalizedMessage PlayerProblem(IMediaPlayback? player) => player switch
    {
        MediaPlayerBase { Problem: { } problem } => LocalizedMessage.Get(UiText, problem),
        { Problem: { } problem } => LocalizedMessage.Literal(problem),
        _ => LocalizedMessage.Get(UiText, "This media could not be played."),
    };
}
