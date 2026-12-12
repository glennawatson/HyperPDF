// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Settings;
using HyperPresentation.Windowing.Rendering;

namespace HyperPdf.Viewer.Services;

/// <summary>Turns the render backend chosen in the viewer's settings into the preference a window opens with.</summary>
public static class RenderBackendSettings
{
    /// <summary>Turns a choice of the settings into a preference.</summary>
    /// <param name="setting">The choice.</param>
    /// <returns>The preference.</returns>
    public static RenderBackendPreference ToPreference(RenderBackendSetting setting) => setting switch
    {
        RenderBackendSetting.Direct3D11 => RenderBackendPreference.Direct3D11,
        RenderBackendSetting.Direct3D12 => RenderBackendPreference.Direct3D12,
        RenderBackendSetting.Vulkan => RenderBackendPreference.Vulkan,
        RenderBackendSetting.Processor => RenderBackendPreference.Cpu,
        _ => RenderBackendPreference.Gpu,
    };
}
