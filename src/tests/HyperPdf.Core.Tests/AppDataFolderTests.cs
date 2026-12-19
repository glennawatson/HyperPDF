// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Core.Tests;

/// <summary>Tests for finding the folder holding the files that ship with the app.</summary>
public sealed class AppDataFolderTests
{
    /// <summary>A program in a macOS bundle finds its data in the bundle's <c>Resources</c> folder.</summary>
    /// <param name="programDirectory">The folder holding the program.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments("/Applications/Hyper PDF Viewer.app/Contents/MacOS")]
    [Arguments("/Applications/Hyper PDF Viewer.app/Contents/MacOS/")]
    public async Task Resolve_ProgramInABundle_IsTheResourcesFolder(string programDirectory)
    {
        // Path separators differ between systems, so the result is checked by its last two folders.
        var resolved = AppDataFolder.Resolve(programDirectory);

        await Assert.That(resolved).EndsWith(Path.Combine("Contents", "Resources"));
        await Assert.That(resolved).DoesNotContain("MacOS");
    }

    /// <summary>A program anywhere else finds its data beside it.</summary>
    /// <param name="programDirectory">The folder holding the program.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments("/opt/hyperpdf")]
    [Arguments("/opt/hyperpdf/MacOS")]
    [Arguments("/MacOS")]
    [Arguments("C:/Program Files/HyperPDF/")]
    public async Task Resolve_ProgramOutsideABundle_IsItsOwnFolder(string programDirectory) =>
        await Assert.That(AppDataFolder.Resolve(programDirectory)).IsEqualTo(programDirectory);

    /// <summary>The running app's folder is the folder its program was started from when it is not in a bundle.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Folder_RunningFromTheBuild_IsTheProgramFolder() =>
        await Assert.That(AppDataFolder.Folder).IsEqualTo(AppContext.BaseDirectory);

    /// <summary>A missing folder is refused.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Resolve_Null_Throws() =>
        await Assert.That(static () => AppDataFolder.Resolve(null!)).Throws<ArgumentNullException>();
}
