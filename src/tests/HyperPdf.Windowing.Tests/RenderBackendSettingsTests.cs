// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Settings;
using HyperPdf.Viewer.Services;
using HyperPresentation.Windowing.Rendering;

namespace HyperPdf.Windowing.Tests;

/// <summary>Checks how a choice in the settings becomes the preference a window opens with.</summary>
public sealed class RenderBackendSettingsTests
{
    /// <summary>Every setting maps to its own preference.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task EverySettingMapsToItsPreference()
    {
        await Assert.That(RenderBackendSettings.ToPreference(RenderBackendSetting.Automatic)).IsEqualTo(RenderBackendPreference.Gpu);
        await Assert.That(RenderBackendSettings.ToPreference(RenderBackendSetting.Direct3D11)).IsEqualTo(RenderBackendPreference.Direct3D11);
        await Assert.That(RenderBackendSettings.ToPreference(RenderBackendSetting.Direct3D12)).IsEqualTo(RenderBackendPreference.Direct3D12);
        await Assert.That(RenderBackendSettings.ToPreference(RenderBackendSetting.Vulkan)).IsEqualTo(RenderBackendPreference.Vulkan);
        await Assert.That(RenderBackendSettings.ToPreference(RenderBackendSetting.Processor)).IsEqualTo(RenderBackendPreference.Cpu);
    }
}
