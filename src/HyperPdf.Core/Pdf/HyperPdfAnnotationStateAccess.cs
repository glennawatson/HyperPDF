// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core;

namespace HyperPdf.Engine;

/// <summary>Implements AnnotationStateAccess over the document's owned state.</summary>
internal static class HyperPdfAnnotationStateAccess
{
    /// <summary>Gets Annotations.</summary>
    /// <param name="self">The owning document.</param>
    /// <returns>The current value.</returns>
    internal static HyperPdfAnnotations GetAnnotations(HyperPdfDocument self)
    {
        ObjectDisposedException.ThrowIf(self.IsDisposed, self);
        return Volatile.Read(ref self.AnnotationState)
            ?? Interlocked.CompareExchange(ref self.AnnotationState, new(self.Document, self.AnnotationClock, self.LazyFontState), null)
            ?? Required.Value(Volatile.Read(ref self.AnnotationState));
    }
}
