// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Localisation;
using ReactiveUI.Primitives;

namespace HyperPdf.Desktop.Views;

/// <summary>Gives the layouts' text in the reader's language, which every layout uses through the project's HyperPresentationTranslate.</summary>
public static class LayoutText
{
    /// <summary>Gets a layout's text in the current language, and again each time the language changes.</summary>
    /// <param name="text">The text as the layout writes it, which is its key in the string table.</param>
    /// <returns>The translations; text the table does not have stays as written.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static IObservable<string> Watch(string text) => ResourceCatalog.UiText.CultureChanges.Select(_ => ResourceCatalog.UiText.Get(text));
}
