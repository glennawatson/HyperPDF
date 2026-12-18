// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using HyperPresentation.Controls.Elements;

namespace HyperPdf.ViewModels.Sidebar;

/// <summary>
/// The tiles of the side panel's page list. Reading a tile that has no picture yet asks for one, so only the pages in view are
/// rendered. A new list is made when pictures change, which is how the view learns to draw them.
/// </summary>
/// <param name="tiles">One tile per page, shared by the lists made for the same pages.</param>
/// <param name="missing">Asks for the picture of a page.</param>
[DebuggerDisplay("PageTiles: {Count} pages")]
public sealed class PageTiles(Tile[] tiles, Action<int> missing) : IReadOnlyList<Tile>
{
    /// <inheritdoc/>
    public int Count => tiles.Length;

    /// <inheritdoc/>
    public Tile this[int index]
    {
        get
        {
            var tile = tiles[index];
            if (tile.Image is null)
            {
                missing(index);
            }

            return tile;
        }
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IEnumerator<Tile> GetEnumerator() => ((IEnumerable<Tile>)tiles).GetEnumerator();

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
