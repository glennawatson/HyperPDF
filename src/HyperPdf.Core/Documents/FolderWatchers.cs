// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI.Primitives;
using ReactiveUI.Primitives.ObservableEvents;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.Core.Documents;

/// <summary>Makes the watchers behind folder watches.</summary>
internal static class FolderWatchers
{
    /// <summary>Bridges a watcher's notifications into the names of the entries that changed, and starts raising them.</summary>
    /// <param name="watcher">The watcher.</param>
    /// <returns>The names.</returns>
    internal static IObservable<string?> Observe(FileSystemWatcher watcher)
    {
        var changed = watcher.Events().Changed.Select(static change => change.Name);
        var created = watcher.Events().Created.Select(static change => change.Name);
        var renamed = watcher.Events().Renamed.Select(static change => change.Name);
        watcher.EnableRaisingEvents = true;
        return Signal.Merge(changed, created, renamed);
    }

    /// <summary>Creates the watcher of a folder.</summary>
    /// <param name="folder">The folder.</param>
    /// <returns>The watcher.</returns>
    internal static FileSystemWatcher CreateWatcher(string folder) =>
        new(folder) { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size };
}
