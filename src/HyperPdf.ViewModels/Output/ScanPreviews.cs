// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using HyperPdf.Core.Documents;

namespace HyperPdf.ViewModels.Output;

/// <summary>Makes the preview of a cleaned page.</summary>
internal static class ScanPreviews
{
    /// <summary>The maximum adjustment allowed in either direction.</summary>
    private const float MaximumDegrees = 5F;

    /// <summary>Reads a small clockwise or anticlockwise rotation.</summary>
    /// <param name="text">The input in the current language.</param>
    /// <param name="degrees">Receives the angle when valid.</param>
    /// <returns>Whether the value describes a small angle.</returns>
    internal static bool TryAngle(string text, out float degrees) =>
        float.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out degrees) && MathF.Abs(degrees) <= MaximumDegrees;

    /// <summary>Applies the currently edited settings to the preview.</summary>
    /// <param name="original">The original preview.</param>
    /// <param name="options">The edited settings.</param>
    /// <param name="token">Stops the preview render.</param>
    /// <returns>The rendered preview.</returns>
    internal static PageImageSource Preview(PageImageSource original, ScanPreviewOptions options, CancellationToken token) =>
        TryAngle(options.Angle, out var degrees) ? ScanImageCleanup.Apply(original, degrees, options.CleanPaper, token) : original;
}
