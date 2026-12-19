// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;

namespace HyperPdf.ViewModels.Markup;

/// <summary>Puts what was removed from a document into words.</summary>
internal static class SanitizeText
{
    /// <summary>Says what was taken out.</summary>
    /// <param name="summary">What was taken out.</param>
    /// <returns>The words.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static string Describe(SanitizeSummary summary) =>
        UiText.Format(
            "Removed {0} scripts, {1} attachments and {2} comments. The details were cleared: {3}. Undo is in the Pages menu.",
            summary.Scripts,
            summary.Attachments,
            summary.Comments,
            summary.MetadataCleared ? UiText.Get("yes") : UiText.Get("no"));
}
