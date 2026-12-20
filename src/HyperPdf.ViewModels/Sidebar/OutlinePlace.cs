// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.ViewModels.Sidebar;

/// <summary>Where a bookmark sits in the tree.</summary>
/// <param name="ParentId">The parent's object number; 0 for the top level.</param>
/// <param name="GrandParentId">The parent's parent's object number.</param>
/// <param name="ParentIndex">The parent's position among its siblings.</param>
/// <param name="Index">The bookmark's position among its siblings.</param>
/// <param name="Count">The number of siblings, counting the bookmark.</param>
/// <param name="PreviousId">The previous sibling's object number; 0 when first.</param>
internal readonly record struct OutlinePlace(int ParentId, int GrandParentId, int ParentIndex, int Index, int Count, int PreviousId);
