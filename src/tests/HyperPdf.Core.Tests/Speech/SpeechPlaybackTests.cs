// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperCodecs.Platform.Audio;
using HyperPdf.Core.Speech;
using ReactiveUI.Primitives;

namespace HyperPdf.Core.Tests.Speech;

/// <summary>Checks that a spoken sentence is written to the streaming sound output, heard, and the stream closed.</summary>
public sealed class SpeechPlaybackTests
{
    /// <summary>The sample rate of the test clip.</summary>
    private const int Hertz = 24_000;

    /// <summary>The samples in the test clip.</summary>
    private const int ClipSamples = 240;

    /// <summary>A clip is played as one channel.</summary>
    private const int Mono = 1;

    /// <summary>How long a test waits for the playing thread before it gives up.</summary>
    private static readonly TimeSpan GiveUp = TimeSpan.FromSeconds(10);

    /// <summary>A clip is written in full, and the stream is opened for one channel at the clip's rate and closed afterwards.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Play_WritesTheClipAndClosesTheStream()
    {
        using var output = new RecordingOutput(true, false);

        await SpeechPlayback.Play(output, new(new float[ClipSamples], Hertz)).ToTask();

        await Assert.That(output.StartedRate).IsEqualTo(Hertz);
        await Assert.That(output.StartedChannels).IsEqualTo(Mono);
        await Assert.That(output.SamplesWritten).IsEqualTo(ClipSamples);
        await Assert.That(output.Flushed).IsFalse();
        await Assert.That(output.IsClosed).IsTrue();
    }

    /// <summary>A stream that cannot be opened writes nothing and the clip still ends.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Play_WhenTheStreamCannotOpen_WritesNothing()
    {
        using var output = new RecordingOutput(false, false);

        await SpeechPlayback.Play(output, new(new float[ClipSamples], Hertz)).ToTask();

        await Assert.That(output.SamplesWritten).IsEqualTo(0);
        await Assert.That(output.IsClosed).IsFalse();
    }

    /// <summary>Stopping a clip that is still being written throws away the unheard sound and closes the stream.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Play_WhenStopped_FlushesAndCloses()
    {
        using var output = new RecordingOutput(true, true);
        using var stop = new CancellationTokenSource();

        var playing = SpeechPlayback.Play(output, new(new float[ClipSamples], Hertz)).ToTask(stop.Token);
        await Assert.That(output.WriteStarted.Wait(GiveUp)).IsTrue();
        await stop.CancelAsync();
        _ = await Assert.That(async () => await playing).Throws<OperationCanceledException>();

        await Assert.That(output.WaitForClose()).IsTrue();
        await Assert.That(output.Flushed).IsTrue();
    }

    /// <summary>A streaming output that records what it is asked to do.</summary>
    /// <param name="opens">Whether the stream opens.</param>
    /// <param name="holdWrites">Whether a write waits until the clip is stopped.</param>
    [DebuggerDisplay("RecordingOutput: Written={SamplesWritten}, Closed={IsClosed}")]
    private sealed class RecordingOutput(bool opens, bool holdWrites) : IStreamingAudioOutput
    {
        /// <summary>Set when a write begins.</summary>
        private readonly ManualResetEventSlim _writeStarted = new();

        /// <summary>Set when the stream is closed.</summary>
        private readonly ManualResetEventSlim _closed = new();

        /// <summary>The samples written.</summary>
        private int _samplesWritten;

        /// <summary>Whether the sound not yet heard was thrown away.</summary>
        private bool _flushed;

        /// <inheritdoc/>
        public bool IsAvailable => true;

        /// <inheritdoc/>
        public TimeSpan Latency => TimeSpan.Zero;

        /// <summary>Gets the rate the stream was opened at.</summary>
        internal int StartedRate { get; private set; }

        /// <summary>Gets the channels the stream was opened with.</summary>
        internal int StartedChannels { get; private set; }

        /// <summary>Gets the samples written.</summary>
        internal int SamplesWritten => Volatile.Read(ref _samplesWritten);

        /// <summary>Gets a value indicating whether the sound not yet heard was thrown away.</summary>
        internal bool Flushed => Volatile.Read(ref _flushed);

        /// <summary>Gets the signal set when a write begins.</summary>
        internal ManualResetEventSlim WriteStarted => _writeStarted;

        /// <summary>Gets a value indicating whether the stream was closed.</summary>
        internal bool IsClosed => _closed.IsSet;

        /// <inheritdoc/>
        public bool Start(int sampleRate, int channels)
        {
            StartedRate = sampleRate;
            StartedChannels = channels;
            return opens;
        }

        /// <inheritdoc/>
        public bool Write(ReadOnlySpan<float> samples, CancellationToken cancellationToken)
        {
            _writeStarted.Set();
            if (holdWrites && cancellationToken.WaitHandle.WaitOne(GiveUp))
            {
                return false;
            }

            _ = Interlocked.Add(ref _samplesWritten, samples.Length);
            return true;
        }

        /// <inheritdoc/>
        public void Flush() => Volatile.Write(ref _flushed, true);

        /// <inheritdoc/>
        public void Close() => _closed.Set();

        /// <inheritdoc/>
        public void Dispose()
        {
            _writeStarted.Dispose();
            _closed.Dispose();
        }

        /// <summary>Waits for the stream to be closed.</summary>
        /// <returns><see langword="true"/> when it was closed in time.</returns>
        internal bool WaitForClose() => _closed.Wait(GiveUp);
    }
}
