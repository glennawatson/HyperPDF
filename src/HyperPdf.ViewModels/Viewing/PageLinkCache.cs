// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Documents;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>The links of the page under the pointer, kept while it stays there, as asking the document for them makes a new list each time.</summary>
[DebuggerDisplay("PageLinkCache: page {_page}, {_links.Length} links")]
internal sealed class PageLinkCache
{
    /// <summary>The document the links are of.</summary>
    private IDocument? _document;

    /// <summary>The page they are on.</summary>
    private int _page = -1;

    /// <summary>The links.</summary>
    private PageLink[] _links = [];

    /// <summary>Gets the links of a page.</summary>
    /// <param name="document">The document.</param>
    /// <param name="page">The page.</param>
    /// <returns>The links.</returns>
    internal PageLink[] Of(IDocument document, int page)
    {
        if (ReferenceEquals(document, _document) && page == _page)
        {
            return _links;
        }

        _document = document;
        _page = page;
        _links = document.GetLinks(page);
        return _links;
    }

    /// <summary>Forgets the links, after the document's pages changed.</summary>
    internal void Forget()
    {
        _document = null;
        _links = [];
    }
}
