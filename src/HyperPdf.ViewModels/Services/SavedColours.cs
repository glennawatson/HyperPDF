// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Forms;

namespace HyperPdf.ViewModels.Services;

/// <summary>Reads colours from the settings.</summary>
internal static class SavedColours
{
    /// <summary>Reads the tint over fillable form fields from the settings.</summary>
    /// <param name="services">The services, or <see langword="null"/> before they exist.</param>
    /// <returns>The tint; the default one before the settings exist.</returns>
    internal static FormHighlight ReadHighlight(AppServices? services) => services is null
        ? FormHighlight.Default
        : new(services.Settings.FormHighlightColor, (byte)Math.Clamp(services.Settings.FormHighlightAlpha, 0, byte.MaxValue));
}
