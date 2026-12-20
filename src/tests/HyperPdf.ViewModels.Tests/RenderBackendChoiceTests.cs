// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Settings;
using HyperPdf.ViewModels.Preferences;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Tests for the ways of drawing the window that the preferences offer.</summary>
public sealed class RenderBackendChoiceTests
{
    /// <summary>Verifies each system is offered only what it has, with the automatic choice first and the processor last.</summary>
    /// <param name="isWindows">Whether the system is Windows.</param>
    /// <param name="isLinux">Whether the system is Linux.</param>
    /// <param name="names">The names offered.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(true, false, "Automatic, Direct3D 11, Direct3D 12, Vulkan, Processor")]
    [Arguments(false, true, "Automatic, Vulkan, Processor")]
    [Arguments(false, false, "Automatic, Processor")]
    public async Task System_IsOfferedWhatItHas(bool isWindows, bool isLinux, string names)
    {
        var offered = PreferenceChoices.RenderBackendsFor(isWindows, isLinux);

        await Assert.That(string.Join(", ", offered.Select(PreferenceChoices.NameOf))).IsEqualTo(names);
    }

    /// <summary>Verifies the choice picked is the one saved, whatever its place in the list, and is the one shown next time.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Choice_IsSavedByWhatItIs()
    {
        using var test = new TestServices();
        using var preferences = new PreferencesViewModel(test.Services);
        var last = PreferencesViewModel.RenderBackendOptions.Count - 1;

        preferences.RenderBackend = last;
        _ = await preferences.ApplyCommand.Execute().ToTask();
        using var again = new PreferencesViewModel(test.Services);

        await Assert.That(test.Services.Settings.RenderBackend).IsEqualTo(RenderBackendSetting.Processor);
        await Assert.That(again.RenderBackend).IsEqualTo(last);
    }
}
