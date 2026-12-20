// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.ViewModels.Viewing;

namespace HyperPdf.Desktop.Views;

/// <summary>Makes the rows of the signature list.</summary>
internal static class SignatureLists
{
    /// <summary>Makes a signed document's signature state.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="count">The number of signatures.</param>
    internal static void MakeSignatures(DocumentTabViewModel tab, int count)
    {
        if (count == 0)
        {
            return;
        }

        _ = tab.Signatures;
    }
}
