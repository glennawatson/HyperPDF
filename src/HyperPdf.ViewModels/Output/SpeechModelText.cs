// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.ViewModels.Output;

/// <summary>Puts the model used to read pictures into words.</summary>
internal static class SpeechModelText
{
    /// <summary>Bytes in a megabyte.</summary>
    private const long BytesPerMegabyte = 1_000_000;

    /// <summary>Half a megabyte, added before dividing so the size rounds to the nearest megabyte.</summary>
    private const long HalfMegabyte = BytesPerMegabyte / 2;

    /// <summary>Tells people what describing pictures costs: a one-off download, and that it runs on this computer.</summary>
    /// <param name="setup">How pictures are described, or <see langword="null"/>.</param>
    /// <returns>The note, or empty when pictures cannot be described.</returns>
    internal static string DescribeModel(PictureDescriptionSetup? setup)
    {
        if (setup is null)
        {
            return string.Empty;
        }

        var missing = setup.MissingBytes();
        var megabytes = (missing + HalfMegabyte) / BytesPerMegabyte;
        return missing > 0
            ? UiText.Format("Runs on this computer. The first time, it downloads about {0} MB from this project's release.", megabytes)
            : UiText.Get("Runs on this computer. Nothing is sent anywhere.");
    }
}
