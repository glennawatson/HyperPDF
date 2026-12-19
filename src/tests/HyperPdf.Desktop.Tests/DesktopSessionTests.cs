// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Settings;
using HyperPdf.Engine;
using HyperPdf.ViewModels.Services;
using HyperPresentation.Rendering.Cpu;

namespace HyperPdf.Desktop.Tests;

/// <summary>Checks a window's session before it has started.</summary>
public sealed class DesktopSessionTests
{
    /// <summary>The width the window is left at.</summary>
    private const int Width = 900;

    /// <summary>The height it is left at.</summary>
    private const int Height = 700;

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

        using var window = new StillWindow();
        session.Save(window);
        session.Dispose();

        await Assert.That(session.Main).IsNull();
    }

    /// <summary>Verifies that the window's size is kept in the units it opens in, and that a maximised window keeps the size it had before.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Save_KeepsTheWindowsSize()
    {
        var folder = Directory.CreateTempSubdirectory("hyperpdf-window").FullName;
        try
        {
            var store = new SettingsStore(Path.Combine(folder, "settings.json"));
            using var window = new StillWindow { ClientSize = new(Width + Width, Height + Height), Scale = 1 + 1 };
            using var backend = new CpuRenderBackend(static (_, _, _) => { });
            using var session = new DesktopSession { Services = new(store, new HyperPdfEngine(), new FallbackPlatform(), new CpuRenderHead(backend)) };
            session.Main = new(session.Services);

            session.Save(window);
            var plain = store.Load();
            window.IsMaximized = true;
            window.ClientSize = new(1, 1);
            session.Save(window);
            var maximized = store.Load();

            await Assert.That(plain.WindowWidth).IsEqualTo(Width);
            await Assert.That(plain.WindowHeight).IsEqualTo(Height);
            await Assert.That(plain.WindowMaximized).IsFalse();
            await Assert.That(maximized.WindowWidth).IsEqualTo(Width);
            await Assert.That(maximized.WindowHeight).IsEqualTo(Height);
            await Assert.That(maximized.WindowMaximized).IsTrue();
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}
