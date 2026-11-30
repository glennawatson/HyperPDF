// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdfLibrary.Drawing;

namespace HyperPdfLibrary.Rendering;

/// <summary>
/// Keeps the clip path of recently recorded page sizes. Every page recording clips to its page rectangle, and most pages of
/// a document share a size, so one host's documents share immutable paths across pages and threads.
/// </summary>
internal sealed class PageClips
{
    /// <summary>The page sizes kept; sizes that hash to the same slot replace each other.</summary>
    private const int Slots = 8;

    /// <summary>The most recent clip in each slot.</summary>
    private readonly PageClip?[] _recent = new PageClip?[Slots];

    /// <summary>Gets the path of a page rectangle.</summary>
    /// <param name="bounds">The page rectangle.</param>
    /// <returns>The shared path, which is never changed.</returns>
    internal PdfPath Get(PdfRect bounds)
    {
        var slot = (int)((uint)HashCode.Combine(bounds.Right, bounds.Bottom) % Slots);
        if (Volatile.Read(ref _recent[slot]) is { } kept && kept.Bounds == bounds)
        {
            return kept.Path;
        }

        var builder = new PdfPathBuilder();
        builder.AddRect(bounds);
        var created = new PageClip(bounds, builder.Detach());
        Volatile.Write(ref _recent[slot], created);
        return created.Path;
    }

    /// <summary>A page rectangle and its clip path.</summary>
    /// <param name="Bounds">The page rectangle.</param>
    /// <param name="Path">The path that outlines it.</param>
    private sealed record PageClip(PdfRect Bounds, PdfPath Path);
}
