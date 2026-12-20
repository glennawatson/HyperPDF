// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Settings;

namespace HyperPdf.ViewModels.Preferences;

/// <summary>Finds the choice nearest to a saved setting.</summary>
internal static class PreferenceChoices
{
    /// <summary>The bits in a colour channel.</summary>
    private const int ChannelBits = 8;

    /// <summary>The bits in a 0xRRGGBB colour.</summary>
    private const int ColorBits = 24;

    /// <summary>The mask of one colour channel.</summary>
    private const uint ChannelMask = 0xFF;

    /// <summary>Gets the persisted culture code for a language selector index.</summary>
    /// <param name="index">The selected language index.</param>
    /// <returns>The culture code, or an empty string to follow the desktop.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static string GetInterfaceLanguageCode(int index) => PreferencesViewModel.InterfaceLanguageCodes[Math.Clamp(index, 0, PreferencesViewModel.InterfaceLanguageCodes.Length - 1)];

    /// <summary>
    /// Gets the ways a system can draw the window, the automatic one first. Direct3D is only on Windows, and Vulkan is on Windows and
    /// Linux. macOS draws with Metal, which is its automatic choice.
    /// </summary>
    /// <param name="isWindows">Whether the system is Windows.</param>
    /// <param name="isLinux">Whether the system is Linux.</param>
    /// <returns>The ways, in the order they are offered.</returns>
    internal static RenderBackendSetting[] RenderBackendsFor(bool isWindows, bool isLinux)
    {
        if (isWindows)
        {
            return [RenderBackendSetting.Automatic, RenderBackendSetting.Direct3D11, RenderBackendSetting.Direct3D12, RenderBackendSetting.Vulkan, RenderBackendSetting.Processor];
        }

        return isLinux
            ? [RenderBackendSetting.Automatic, RenderBackendSetting.Vulkan, RenderBackendSetting.Processor]
            : [RenderBackendSetting.Automatic, RenderBackendSetting.Processor];
    }

    /// <summary>Gets the name of a way to draw the window.</summary>
    /// <param name="backend">The way.</param>
    /// <returns>The name, before it is translated.</returns>
    internal static string NameOf(RenderBackendSetting backend) => backend switch
    {
        RenderBackendSetting.Direct3D11 => "Direct3D 11",
        RenderBackendSetting.Direct3D12 => "Direct3D 12",
        RenderBackendSetting.Vulkan => "Vulkan",
        RenderBackendSetting.Processor => "Processor",
        _ => "Automatic",
    };

    /// <summary>Gets the language selector index of a persisted culture code.</summary>
    /// <param name="code">The culture code, or an empty string for the desktop language.</param>
    /// <returns>The index, or 0 (follow the desktop) when the code is not offered.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int GetInterfaceLanguageIndex(string code) => Math.Max(0, PreferencesViewModel.InterfaceLanguageCodes.IndexOf(code));

    /// <summary>Finds the offered colour closest to a saved one, so a value from an older settings file still shows a choice.</summary>
    /// <param name="color">The saved colour as 0xRRGGBB.</param>
    /// <returns>The index of the closest offered colour.</returns>
    internal static int NearestColor(uint color)
    {
        var best = 0;
        var bestDistance = long.MaxValue;
        for (var i = 0; i < PreferencesViewModel.HighlightColors.Length; i++)
        {
            var distance = ColorDistance(color, PreferencesViewModel.HighlightColors[i]);
            if (distance >= bestDistance)
            {
                continue;
            }

            best = i;
            bestDistance = distance;
        }

        return best;
    }

    /// <summary>Finds the offered opacity closest to a saved one.</summary>
    /// <param name="alpha">The saved opacity, 0 to 255.</param>
    /// <returns>The index of the closest offered opacity.</returns>
    internal static int NearestOpacity(int alpha)
    {
        var best = 0;
        for (var i = 1; i < PreferencesViewModel.HighlightOpacities.Length; i++)
        {
            best = Math.Abs(PreferencesViewModel.HighlightOpacities[i] - alpha) < Math.Abs(PreferencesViewModel.HighlightOpacities[best] - alpha) ? i : best;
        }

        return best;
    }

    /// <summary>Measures how far apart two colours are: the sum of the squared differences of their channels.</summary>
    /// <param name="first">The first colour as 0xRRGGBB.</param>
    /// <param name="second">The second colour as 0xRRGGBB.</param>
    /// <returns>The distance.</returns>
    private static long ColorDistance(uint first, uint second)
    {
        long total = 0;
        for (var shift = 0; shift < ColorBits; shift += ChannelBits)
        {
            var difference = (long)((first >> shift) & ChannelMask) - (long)((second >> shift) & ChannelMask);
            total += difference * difference;
        }

        return total;
    }
}
