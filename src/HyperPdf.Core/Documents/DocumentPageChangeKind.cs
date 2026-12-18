// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Core.Documents;

/// <summary>How a page differs between two compared documents.</summary>
public enum DocumentPageChangeKind
{
    /// <summary>The page is in both documents and its words, rotation or pixels differ.</summary>
    Changed = 0,

    /// <summary>The page is only in the second document.</summary>
    Inserted = 1,

    /// <summary>The page is only in the first document.</summary>
    Deleted = 2,

    /// <summary>The page is in both documents at a different position relative to surrounding pages.</summary>
    Moved = 3,
}
