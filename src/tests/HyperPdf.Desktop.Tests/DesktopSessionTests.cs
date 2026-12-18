// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Desktop.Tests;

/// <summary>Checks a window's session before it has started.</summary>
public sealed class DesktopSessionTests
{
    /// <summary>Verifies that a new session has its layout and key table, and nothing started yet.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task NewSession_HasItsLayoutAndKeys_ButNoViewModel()
    {
        using var session = new DesktopSession();

        await Assert.That(session.Content).IsNotNull();
        await Assert.That(session.Keys.Snapshot.TryGet(DesktopShortcuts.Redo, out _)).IsTrue();
        await Assert.That(session.Main).IsNull();
    }

    /// <summary>Verifies that saving and disposing a session that never started do nothing.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task SaveAndDispose_BeforeStart_DoNothing()
    {
        var session = new DesktopSession();

        session.Save();
        session.Dispose();

        await Assert.That(session.Main).IsNull();
    }
}
