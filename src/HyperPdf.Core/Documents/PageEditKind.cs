// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Core.Documents;

/// <summary>An undoable change to a document's selected pages.</summary>
public enum PageEditKind
{
    /// <summary>Removes the selected pages, keeping at least one page.</summary>
    Delete = 0,

    /// <summary>Turns each selected page by a number of degrees clockwise.</summary>
    Rotate = 1,

    /// <summary>Moves the selected pages to an index in the resulting document.</summary>
    Move = 2,

    /// <summary>Copies the selected pages before an index in the current document.</summary>
    Duplicate = 3,

    /// <summary>Adds a page with nothing on it before an index. The one selected page gives the new page its size.</summary>
    InsertBlank = 4,

    /// <summary>Puts the selected pages in the opposite order, each in a place one of them had.</summary>
    Reverse = 5,
}
