// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Platform.Windows.Shell;
using ReactiveUI.Primitives;

namespace HyperPdf.Platform.Windows.Tests;

/// <summary>Tests showing a file in File Explorer.</summary>
public sealed class ExplorerFileManagerLauncherTests
{
    /// <summary>A file that does not exist cannot be shown, so the answer is no and no window opens.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task MissingFileIsNotShown(CancellationToken token)
    {
        var missing = Path.Combine(Path.GetTempPath(), $"hyperpdf-missing-{Guid.NewGuid():N}.pdf");

        var shown = await new ExplorerFileManagerLauncher().ShowItem(missing).ToTask(token);

        await Assert.That(shown).IsFalse();
    }

    /// <summary>An empty path is refused before anything runs.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task EmptyPathIsRefused() =>
        await Assert.That(static () => new ExplorerFileManagerLauncher().ShowItem(string.Empty)).Throws<ArgumentException>();
}
