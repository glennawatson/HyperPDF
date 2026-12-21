// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Updates;

namespace HyperPdf.ViewModels.Updates;

/// <summary>Words how a new version reaches this copy of the viewer, in the reader's language.</summary>
internal static class UpdateTexts
{
    /// <summary>Says how a copy is updated.</summary>
    /// <param name="target">The copy.</param>
    /// <returns>The explanation.</returns>
    internal static string HowItUpdates(UpdateTarget target) => target switch
    {
        { Route: UpdateRoute.ReplaceInPlace } =>
            UiText.Get("The viewer downloads the new version, checks it and puts it in place of this copy. It starts the next time you open the viewer."),
        { Route: UpdateRoute.SystemInstaller, Kind: InstallKind.WindowsInstaller or InstallKind.WindowsPackage } =>
            UiText.Get("The viewer downloads the new version, checks it and opens the Windows installer. The installer may ask you to close the viewer."),
        { Route: UpdateRoute.SystemInstaller, Kind: InstallKind.MacAppBundle } =>
            UiText.Get("The viewer downloads the new version, checks it and opens it. Drag the app into the folder this copy is in."),
        { Route: UpdateRoute.SystemInstaller } =>
            UiText.Get("The viewer downloads the new package, checks it and opens it in your software installer."),
        { Route: UpdateRoute.PackageManager } =>
            UiText.Get("Your package manager updates this copy. Update your system as you usually do."),
        _ => UiText.Get("Download the new version from its release page, then use it in place of this copy."),
    };

    /// <summary>Names the button that starts the update.</summary>
    /// <param name="target">The copy.</param>
    /// <returns>The button's text.</returns>
    internal static string InstallButton(UpdateTarget target) =>
        target.Route == UpdateRoute.ReplaceInPlace ? UiText.Get("Install the update") : UiText.Get("Download and open the installer");
}
