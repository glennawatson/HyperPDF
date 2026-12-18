// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Desktop.Tests;

/// <summary>Checks which addresses and files the viewer hands to the desktop, without starting anything.</summary>
public sealed class ShellLauncherTests
{
    /// <summary>A document could name any program, so only web and mail addresses are passed on.</summary>
    /// <param name="address">An address the viewer must not open.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments("file:///etc/passwd")]
    [Arguments("ftp://example.com/file")]
    [Arguments("javascript:alert(1)")]
    public async Task OpenLink_OtherKindsOfAddress_AreNotOpened(string address) =>
        await Assert.That(ShellLauncher.OpenLink(new(address))).IsFalse();

    /// <summary>An address with no scheme names nothing the desktop could open.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task OpenLink_RelativeAddress_IsNotOpened() =>
        await Assert.That(ShellLauncher.OpenLink(new("pages/next.html", UriKind.Relative))).IsFalse();

    /// <summary>A missing address is a mistake in the caller.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task OpenLink_NoAddress_Throws() =>
        await Assert.That(static () => ShellLauncher.OpenLink(null!)).Throws<ArgumentNullException>();

    /// <summary>A file that is not there is not handed to the desktop.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task OpenFile_MissingFile_IsNotOpened() =>
        await Assert.That(ShellLauncher.OpenFile(Path.Combine(Path.GetTempPath(), $"hyperpdf-missing-{Guid.NewGuid():N}.pdf"))).IsFalse();

    /// <summary>An empty path is a mistake in the caller.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task OpenFile_EmptyPath_Throws() =>
        await Assert.That(static () => ShellLauncher.OpenFile(string.Empty)).Throws<ArgumentException>();

    /// <summary>A missing request is a mistake in the caller.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task OpenWindow_NoRequest_Throws() =>
        await Assert.That(static () => ShellLauncher.OpenWindow(null!)).Throws<ArgumentNullException>();
}
