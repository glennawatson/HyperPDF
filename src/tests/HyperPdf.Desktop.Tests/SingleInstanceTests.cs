// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Diagnostics;
using HyperPdf.Desktop;
using HyperPdf.ViewModels.Services;
using ReactiveUI.Primitives;

namespace HyperPdf.Desktop.Tests;

/// <summary>A second launch hands its files to the first launch and ends, and a launch while no viewer runs becomes the viewer.</summary>
[NotInParallel]
public sealed class SingleInstanceTests
{
    /// <summary>The longest the test waits for the files to arrive, in seconds.</summary>
    private const double TimeoutSeconds = 10;

    /// <summary>The wait between looks for the files, in milliseconds.</summary>
    private const int LookMilliseconds = 10;

    /// <summary>The characters of a new GUID that make a test pipe name unique.</summary>
    private const int GuidCharacters = 12;

    /// <summary>The length of a user name that is too long to go into a pipe name.</summary>
    private const int LongUserNameLength = 80;

    /// <summary>The longest pipe name the tests allow, so the path stays under the macOS limit.</summary>
    private const int MaxPipeNameLength = 40;

    /// <summary>The token the second launch was given.</summary>
    private const string Token = "a-token";

    /// <summary>The file the second launch names.</summary>
    private const string SecondFile = "second.pdf";

    /// <summary>The first launch keeps the pipe, the second hands over its file and ends, and the first gets the file.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task SecondLaunchHandsItsFileToTheFirst()
    {
        var name = TestPipeName();
        var received = new ConcurrentQueue<LaunchRequest>();
        using var first = SingleInstance.Start([], NoToken, name);
        using var follow = first!.Requests.SubscribeSafe(received.Enqueue, ErrorTrace.Write);
        var second = SingleInstance.Start([SecondFile], static () => Token, name);
        var started = Stopwatch.GetTimestamp();
        while (received.IsEmpty && Stopwatch.GetElapsedTime(started).TotalSeconds < TimeoutSeconds)
        {
            await Task.Delay(LookMilliseconds);
        }

        await Assert.That(first).IsNotNull();
        await Assert.That(second).IsNull();
        var request = received.Single();
        var file = request.Paths.Single();
        await Assert.That(request.ActivationToken).IsEqualTo(Token);
        await Assert.That(Path.GetFileName(file)).IsEqualTo(SecondFile);
        await Assert.That(Path.IsPathRooted(file)).IsTrue();
    }

    /// <summary>A second launch with no files ends too, and asks the first for its window.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task SecondLaunchWithNoFilesAsksForTheWindow()
    {
        var name = TestPipeName();
        var received = new ConcurrentQueue<LaunchRequest>();
        using var first = SingleInstance.Start([], NoToken, name);
        using var follow = first!.Requests.SubscribeSafe(received.Enqueue, ErrorTrace.Write);
        var started = Stopwatch.GetTimestamp();

        // It looks for the first once, which may still be making its pipe.
        while (received.IsEmpty && Stopwatch.GetElapsedTime(started).TotalSeconds < TimeoutSeconds)
        {
            SingleInstance.Start([], static () => Token, name)?.Dispose();
            await Task.Delay(LookMilliseconds);
        }

        await Assert.That(received.First().Paths).IsEmpty();
        await Assert.That(received.First().ActivationToken).IsEqualTo(Token);
    }

    /// <summary>A launch with files, while no viewer runs, becomes the viewer.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task LaunchWithFilesBecomesTheViewerWhenNoneRuns()
    {
        using var only = SingleInstance.Start([SecondFile], NoToken, TestPipeName());
        await Assert.That(only).IsNotNull();
    }

    /// <summary>A new window launch keeps its files while a viewer runs, leaves the session to the first window, and hands over nothing.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task NewWindowLaunchKeepsItsFiles()
    {
        var name = TestPipeName();
        var received = new ConcurrentQueue<LaunchRequest>();
        using var first = SingleInstance.Start([], NoToken, name);
        using var follow = first!.Requests.SubscribeSafe(received.Enqueue, ErrorTrace.Write);
        using var window = SingleInstance.Start([SingleInstance.NewWindowOption, SecondFile], NoToken, name);

        await Assert.That(window).IsNotNull();
        await Assert.That(window!.IsNewWindow).IsTrue();
        await Assert.That(window.Paths).IsEquivalentTo([SecondFile]);
        await Assert.That(first.IsNewWindow).IsFalse();
        await Assert.That(first.Paths).IsEmpty();
        await Assert.That(received).IsEmpty();
    }

    /// <summary>A long user name is shortened so the pipe path fits a macOS socket, and the same name always gives the same pipe.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task LongUserNamesGiveShortStablePipeNames()
    {
        var longName = new string('a', LongUserNameLength);

        await Assert.That(InstanceRequests.NameFor("glenn")).EndsWith("glenn");
        await Assert.That(InstanceRequests.NameFor(longName).Length).IsLessThanOrEqualTo(MaxPipeNameLength);
        await Assert.That(InstanceRequests.NameFor(longName)).IsEqualTo(InstanceRequests.NameFor(longName));
        await Assert.That(InstanceRequests.NameFor(longName)).IsNotEqualTo(InstanceRequests.NameFor($"{longName}b"));
    }

    /// <summary>Gives no token, as a system that needs none does.</summary>
    /// <returns>Empty.</returns>
    private static string NoToken() => string.Empty;

    /// <summary>Makes a pipe name for one test, short enough for a macOS socket path.</summary>
    /// <returns>The name.</returns>
    private static string TestPipeName() => $"HyperPdfTest-{Guid.NewGuid().ToString("N")[..GuidCharacters]}";
}
