// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Reading;

namespace HyperPdf.Engine;

/// <summary>What one read of a page's tagged blocks fills and empties, kept by the document so the next page needs no new lists.</summary>
/// <param name="Characters">The characters of the page.</param>
/// <param name="Walker">Turns the page's nodes into blocks.</param>
internal sealed record TaggedBuffers(List<PageCharacter> Characters, TaggedBlockWalker Walker);
