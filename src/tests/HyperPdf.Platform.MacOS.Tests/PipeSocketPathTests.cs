// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Platform;

namespace HyperPdf.Platform.MacOS.Tests;

/// <summary>Tests that <see cref="PipeSingleInstance"/> names fit the socket paths macOS allows.</summary>
public sealed class PipeSocketPathTests
{
    /// <summary>The length of a name too long to fit in a socket path as it is.</summary>
    private const int LongName = 200;

    /// <summary>The longest socket path macOS accepts.</summary>
    private const int MaxSocketPath = 104;

    /// <summary>A long name still makes a socket path macOS accepts.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task KeepsSocketPathsShort()
    {
        var name = new string('n', LongName);
        var pipe = PipeSingleInstance.PipeNameFor(name);

        await Assert.That(Path.GetTempPath().Length + "CoreFxPipe_".Length + pipe.Length).IsLessThanOrEqualTo(MaxSocketPath);
    }
}
