// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPresentation.Core.Rendering;

namespace HyperPdf.Core.Rendering;

/// <summary>Decides what a render needs and draws it.</summary>
internal static class RenderWork
{
    /// <summary>Renders a request into a surface.</summary>
    /// <param name="target">The locked surface.</param>
    /// <param name="job">The request and the scheduler that tells whether its result is still wanted.</param>
    /// <returns><see langword="true"/> when rendered.</returns>
    internal static bool RenderInto(RenderTarget target, in RenderJob job)
    {
        var request = job.Request;
        request.CancellationToken.ThrowIfCancellationRequested();
        if (!request.Document.Render(request.Info, target))
        {
            return false;
        }

        request.CancellationToken.ThrowIfCancellationRequested();

        // A tile the client no longer wants is dropped when it is taken, so toning its pixels would be wasted work.
        if (!job.Scheduler.IsResultUnwanted(request.Key))
        {
            request.Tone.Apply(target);
        }

        return true;
    }

    /// <summary>Checks whether a request asks for exactly what the pending tile already holds.</summary>
    /// <param name="latest">The pending tile's latest request.</param>
    /// <param name="request">The new request.</param>
    /// <returns>Whether storing the new request would change nothing.</returns>
    internal static bool IsUnchanged(in RenderRequest latest, in RenderRequest request) =>
        latest.Generation == request.Generation
        && latest.Priority == request.Priority
        && latest.CancellationToken == request.CancellationToken
        && ReferenceEquals(latest.Client, request.Client)
        && ReferenceEquals(latest.Document, request.Document)
        && ReferenceEquals(latest.Tone, request.Tone)
        && latest.Width == request.Width
        && latest.Height == request.Height
        && latest.Info == request.Info;

    /// <summary>Checks whether a request for a pending tile needs a new queue entry rather than a merge into the pending one.</summary>
    /// <param name="pending">The pending tile.</param>
    /// <param name="request">The new request.</param>
    /// <returns>Whether a new entry is needed.</returns>
    internal static bool NeedsNewEntry(in PendingTile pending, in RenderRequest request)
    {
        // A queued tile asked for again at a different priority gets a fresh queue entry, so its rank follows the
        // latest request: a promotion does not wait behind prefetch work, and a demotion does not keep its old rank.
        // For a started tile, the key fixes the page, scale, rotation, tone and tile, so a running render for the same
        // client and document already makes the pixels a newer generation wants. Restarting it would discard every
        // tile that takes longer than a frame while the view keeps scrolling.
        return pending.Started
            ? !ReferenceEquals(request.Client, pending.Latest.Client) || !ReferenceEquals(request.Document, pending.Latest.Document)
            : request.Priority != pending.Latest.Priority;
    }

    /// <summary>Determines whether an exception from rendering one tile may be dropped with that tile.</summary>
    /// <param name="exception">The exception.</param>
    /// <returns><see langword="false"/> for exceptions that mean the process is failing.</returns>
    internal static bool IsRecoverable(Exception exception) =>
        exception is not (OutOfMemoryException or AccessViolationException);
}
