// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Platform;

namespace HyperPdf.ViewModels.Services;

/// <summary>A recent document store for platforms without a shared list.</summary>
public sealed class NullRecentDocumentStore : IRecentDocumentStore
{
    /// <inheritdoc/>
    public List<RecentDocument> GetRecent(int maxCount) => [];

    /// <inheritdoc/>
    public void Add(string filePath)
    {
    }

    /// <inheritdoc/>
    public void Remove(string filePath)
    {
    }

    /// <inheritdoc/>
    public void Clear()
    {
    }
}
