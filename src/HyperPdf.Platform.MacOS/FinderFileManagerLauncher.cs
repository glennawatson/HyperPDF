// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Platform;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.Platform.MacOS;

/// <summary>Reveals a file in the Finder, selected, through <c>NSWorkspace</c>.</summary>
[DebuggerDisplay("FinderFileManagerLauncher: Finder")]
public sealed class FinderFileManagerLauncher : IFileManagerLauncher
{
    /// <inheritdoc/>
    public IObservable<bool> ShowItem(string filePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(filePath);
        return Signal.Defer(() => Signal.Return(FinderCalls.Reveal(Path.GetFullPath(filePath))));
    }
}
