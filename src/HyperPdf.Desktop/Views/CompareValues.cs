// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;

namespace HyperPdf.Desktop.Views;

/// <summary>Values the comparison layout shows from what a comparison found.</summary>
public static class CompareValues
{
    /// <summary>Gets whether any document property differs, so the list of them is shown only then.</summary>
    /// <param name="differences">The properties that differ.</param>
    /// <returns><see langword="true"/> when there is at least one.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool HasProperties(DocumentMetadataDifference[] differences) => differences is { Length: > 0 };
}
