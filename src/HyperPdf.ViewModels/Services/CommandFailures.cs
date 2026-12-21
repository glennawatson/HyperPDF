// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.ViewModels.Services;

/// <summary>Words the exceptions a command throws that nobody observed.</summary>
public static class CommandFailures
{
    /// <summary>Describes a failure in plain words.</summary>
    /// <param name="error">The failure.</param>
    /// <returns>The text to show.</returns>
    public static string Describe(Exception error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return CopyFailure.IsDocumentClosed(error)
            ? UiText.Get("That action stopped because the document was closed or reloaded.")
            : UiText.Format("That action did not finish: {0}", error.Message);
    }
}
