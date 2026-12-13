// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.ViewModels.Output;

namespace HyperPdf.Desktop.Views;

/// <summary>Values the export pages layout shows from the choices made in it.</summary>
public static class ExportPageValues
{
    /// <summary>Gets whether the chosen pages are the ones typed in the pages box, so the box is shown only then.</summary>
    /// <param name="kind">The chosen pages.</param>
    /// <returns><see langword="true"/> for typed pages.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsTypedPages(ExportPagesScopeKind kind) => kind == ExportPagesScopeKind.Range;
}
