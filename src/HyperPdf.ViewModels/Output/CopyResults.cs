// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;

namespace HyperPdf.ViewModels.Output;

/// <summary>Saves one copy at a time and puts the result into words.</summary>
internal static class CopyResults
{
    /// <summary>Describes what the editor wrote.</summary>
    /// <param name="serialized">Whether the editor wrote a complete snapshot.</param>
    /// <param name="report">What the save found.</param>
    /// <returns>The save outcome.</returns>
    internal static DocumentSaveOutcome Serialized(bool serialized, DocumentSaveReport report) =>
        serialized
            ? new(true, null, report.ClaimRemoved)
            {
                ClaimRepaired = report.ClaimRepaired,
                TrapNetworkWarnings = [..report.TrapNetworkWarnings],
                RequirementWarnings = [..report.RequirementWarnings],
                RemovedRequirements = [..report.RemovedRequirements],
            }
            : new(false, report.Failure ?? UiText.Get("The document could not be written."));

    /// <summary>Builds the plain-words summary for a finished standard PDF copy.</summary>
    /// <param name="path">Where the copy was saved.</param>
    /// <param name="outcome">The save report outcome.</param>
    /// <returns>The summary text.</returns>
    internal static string BuildStandardResult(string path, in DocumentSaveOutcome outcome)
    {
        var summary = UiText.Format("Saved a standard PDF copy to {0}.", path);
        return SaveText.Notice(outcome) is { } notice ? $"{summary}\n{notice}" : summary;
    }
}
