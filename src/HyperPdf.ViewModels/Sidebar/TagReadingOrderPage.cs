// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;

namespace HyperPdf.ViewModels.Sidebar;

/// <summary>Numbered tagged regions for one page.</summary>
[DebuggerDisplay("TagReadingOrderPage: page {PageIndex}, {Regions.Count} regions")]
public sealed class TagReadingOrderPage
{
    /// <summary>Labels prepared outside drawing.</summary>
    private readonly string[] _numbers;

    /// <summary>Initializes a new instance of the <see cref="TagReadingOrderPage"/> class.</summary>
    /// <param name="pageIndex">The zero-based page.</param>
    /// <param name="regions">The regions in logical order.</param>
    internal TagReadingOrderPage(int pageIndex, TagReadingRegion[] regions)
    {
        PageIndex = pageIndex;
        Regions = regions;
        _numbers = new string[regions.Length];
        for (var i = 0; i < _numbers.Length; i++)
        {
            _numbers[i] = (i + 1).ToString(CultureInfo.CurrentCulture);
        }
    }

    /// <summary>Gets the zero-based page.</summary>
    public int PageIndex { get; }

    /// <summary>Gets the tagged regions in order.</summary>
    public IReadOnlyList<TagReadingRegion> Regions { get; }

    /// <summary>Gets the number to display over a region.</summary>
    /// <param name="index">The region's zero-based position.</param>
    /// <returns>The number in the current language.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public string Number(int index) => _numbers[index];
}
