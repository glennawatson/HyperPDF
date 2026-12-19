// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Engine;

/// <summary>Publishes an annotation change to the pages that show it.</summary>
internal static class AnnotationPublishing
{
    /// <summary>Stores a value made on first use, keeping another thread's copy if it won.</summary>
    /// <typeparam name="T">The value's type.</typeparam>
    /// <param name="slot">Where the value is kept.</param>
    /// <param name="created">The value just made.</param>
    /// <returns>The value that is kept.</returns>
    internal static T Publish<T>(ref T? slot, T created)
        where T : class => Interlocked.CompareExchange(ref slot, created, null) ?? created;
}
