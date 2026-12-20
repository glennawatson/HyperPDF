// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;

namespace HyperPdf.ViewModels.Sidebar;

/// <summary>Retains the target tag metadata while resolving its row in the current language.</summary>
/// <param name="Tag">The target tag snapshot.</param>
internal readonly record struct TagRowMessage(DocumentTag Tag)
{
    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public override string ToString() => TagText.Row(Tag, null).Trim();
}
