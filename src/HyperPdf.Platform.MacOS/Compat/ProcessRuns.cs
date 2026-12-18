// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.Platform.MacOS.Compat;

/// <summary>Runs a program and stops it if the wait is cancelled.</summary>
internal static class ProcessRuns
{
    /// <summary>Runs a program until it ends.</summary>
    /// <param name="start">The program and its arguments.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns><see langword="true"/> when the program started and ran to its end.</returns>
    internal static async Task<bool> RunAsync(ProcessStartInfo start, CancellationToken cancellationToken)
    {
        var status = await Process.RunAsync(start, cancellationToken).ConfigureAwait(false);
        if (status.Canceled)
        {
            cancellationToken.ThrowIfCancellationRequested();
        }

        return true;
    }
}
