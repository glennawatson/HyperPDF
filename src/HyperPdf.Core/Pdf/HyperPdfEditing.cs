// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdfLibrary.Editing;

namespace HyperPdf.Engine;

/// <summary>Drops what the viewer read from a document when the library tells it the document changed.</summary>
internal static class HyperPdfEditing
{
    /// <summary>
    /// Drops this document's links (except after a form fill), outline, attachments and page pictures after the library changed its objects, and moves the
    /// edit version on, which marks the document unsaved. The library dropped its own caches before it told us.
    /// </summary>
    /// <param name="self">The owning document.</param>
    /// <param name="change">What the library changed.</param>
    internal static void DocumentChanged(HyperPdfDocument self, PdfDocumentChangedEventArgs change)
    {
        // A snapshot takes removed annotations off their pages and puts them back, which changes the library's objects and nets
        // out to nothing, so it is neither an edit nor a reason to draw the pages again.
        if (Volatile.Read(ref self.AnnotationState) is { } annotations && Volatile.Read(ref annotations.SnapshotDepth) > 0)
        {
            return;
        }

        HyperPdfRendering.ResetRenderer(self);

        // The version moves on and the caches drop together, so a read that started before the change cannot publish after it.
        lock (self.CacheGate)
        {
            _ = Interlocked.Increment(ref self.EditVersion);

            // A field value and its appearance are widget and field objects: no page content, structure tree, Link annotation,
            // bookmark or attached file changes.
            if (change.Record?.Kinds == PdfChangeKinds.FormFill)
            {
                return;
            }

            Volatile.Write(ref self.Links, null);
            Volatile.Write(ref self.Outline, null);
            Volatile.Write(ref self.Attachments, null);
        }
    }

    /// <summary>Publishes a value read from the document, unless a change ran since the edit version was read.</summary>
    /// <typeparam name="T">The type of the cached value.</typeparam>
    /// <param name="self">The owning document.</param>
    /// <param name="slot">The cache slot.</param>
    /// <param name="value">The value read.</param>
    /// <param name="version">The edit version read before the value was.</param>
    /// <returns><paramref name="value"/>, whether or not it stayed in the slot.</returns>
    internal static T Publish<T>(HyperPdfDocument self, ref T? slot, T value, long version)
        where T : class
    {
        lock (self.CacheGate)
        {
            if (Volatile.Read(ref self.EditVersion) == version)
            {
                Volatile.Write(ref slot, value);
            }
        }

        return value;
    }
}
