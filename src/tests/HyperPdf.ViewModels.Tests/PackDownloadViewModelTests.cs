// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Windows.Input;
using HyperPdf.ViewModels.Preferences;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks what the downloads of voices and languages say when they finish, stop and fail.</summary>
public sealed class PackDownloadViewModelTests
{
    /// <summary>What went wrong in these tests.</summary>
    private const string Reason = "The cable came out.";

    /// <summary>The name of what is downloaded.</summary>
    private const string Language = "German";

    /// <summary>Verifies that a failed download says why, gives the controls back and brings the list up to date.</summary>
    /// <param name="kind">The kind of failure.</param>
    /// <param name="said">What the message holds.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(nameof(HttpRequestException), $"The download did not finish: {Reason}")]
    [Arguments(nameof(InvalidDataException), Reason)]
    [Arguments(nameof(IOException), $"The download could not be saved: {Reason}")]
    [Arguments(nameof(UnauthorizedAccessException), $"The download could not be saved: {Reason}")]
    [Arguments(nameof(OperationCanceledException), "The download stopped.")]
    public async Task FailedDownload_SaysWhy(string kind, string said)
    {
        var refreshed = 0;
        using var downloads = new PackDownloadViewModel(() => refreshed++);

        _ = await downloads.Run(Language, _ => Signal.Throw<RxVoid>(FailureOf(kind))).ToTask();

        await Assert.That(downloads.StatusText).StartsWith(said);
        await Assert.That(downloads.IsDownloading).IsFalse();
        await Assert.That(refreshed).IsEqualTo(1 + 1);
    }

    /// <summary>Verifies that a failure nobody planned for is passed on, so it is not taken for a download that went well.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task UnexpectedFailure_IsPassedOn()
    {
        using var downloads = new PackDownloadViewModel(static () => { });

        await Assert.That(() => downloads.Run(Language, static _ => Signal.Throw<RxVoid>(new InvalidOperationException(Reason))).ToTask()).Throws<InvalidOperationException>();
        await Assert.That(downloads.IsDownloading).IsFalse();
    }

    /// <summary>Verifies that a second download waits for the first, and that Stop ends the one running.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task SecondDownload_IsNotStarted_AndStopEndsTheFirst()
    {
        var started = 0;
        using var downloads = new PackDownloadViewModel(static () => { });
        var first = downloads.Run(Language, _ => Begin()).ToTask();

        _ = await downloads.Run("French", _ => Begin()).ToTask();
        var running = downloads.IsDownloading;
        var told = downloads.StatusText;
        ((ICommand)downloads.StopCommand).Execute(null);
        _ = await first;

        await Assert.That(started).IsEqualTo(1);
        await Assert.That(running).IsTrue();
        await Assert.That(told).IsEqualTo("Downloading German…");
        await Assert.That(downloads.IsDownloading).IsFalse();
        await Assert.That(downloads.StatusText).StartsWith("The download stopped.");

        IObservable<RxVoid> Begin()
        {
            started++;
            return Signal.Never<RxVoid>();
        }
    }

    /// <summary>Verifies that a file in use says why it is still there, and one deleted says so.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Remove_SaysHowItWent()
    {
        using var downloads = new PackDownloadViewModel(static () => { });

        downloads.Remove(Language, static () => throw new IOException(Reason));
        var inUse = downloads.StatusText;
        downloads.Remove(Language, static () => throw new UnauthorizedAccessException(Reason));
        var forbidden = downloads.StatusText;
        downloads.Remove(Language, static () => { });

        await Assert.That(inUse).IsEqualTo($"German could not be removed: {Reason}");
        await Assert.That(forbidden).IsEqualTo(inUse);
        await Assert.That(downloads.StatusText).IsEqualTo("German removed.");
    }

    /// <summary>Makes a failure.</summary>
    /// <param name="kind">Its type's name.</param>
    /// <returns>The failure.</returns>
    private static Exception FailureOf(string kind) => kind switch
    {
        nameof(HttpRequestException) => new HttpRequestException(Reason),
        nameof(InvalidDataException) => new InvalidDataException(Reason),
        nameof(IOException) => new IOException(Reason),
        nameof(UnauthorizedAccessException) => new UnauthorizedAccessException(Reason),
        _ => new OperationCanceledException(Reason),
    };
}
