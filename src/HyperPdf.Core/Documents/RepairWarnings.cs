// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text;
using HyperPdf.Engine;
using HyperPdfLibrary.Document;

namespace HyperPdf.Core.Documents;

/// <summary>Puts the repairs made to a damaged document into plain words.</summary>
public static class RepairWarnings
{
    /// <summary>The most repairs listed in the details; the rest are counted.</summary>
    private const int MaxListed = 20;

    /// <summary>Gets the calm summary shown when a document was repaired on open.</summary>
    public static string Summary => UiText.Get("This file was damaged. We repaired it to show it. Saving a copy will fix it.");

    /// <summary>Describes the repairs, one per line.</summary>
    /// <param name="repairs">The repairs.</param>
    /// <returns>The details, or <see langword="null"/> when nothing was repaired.</returns>
    public static string? Describe(ReadOnlySpan<PdfDiagnostic> repairs)
    {
        if (repairs.IsEmpty)
        {
            return null;
        }

        var builder = new StringBuilder();
        var listed = Math.Min(repairs.Length, MaxListed);
        for (var i = 0; i < listed; i++)
        {
            AppendLine(builder, repairs[i]);
        }

        if (repairs.Length > listed)
        {
            _ = builder.Append(UiText.Format("And {0} more.", repairs.Length - listed));
        }

        return builder.ToString().TrimEnd();
    }

    /// <summary>Appends one repair and its object number.</summary>
    /// <param name="builder">The builder.</param>
    /// <param name="repair">The repair.</param>
    private static void AppendLine(StringBuilder builder, in PdfDiagnostic repair)
    {
        _ = builder.Append(UiText.Get(HyperPdfRepairs.Describe(repair.Code)));
        if (repair.ObjectNumber > 0)
        {
            _ = builder.Append(UiText.Format(" (object {0})", repair.ObjectNumber));
        }

        _ = builder.AppendLine();
    }
}
