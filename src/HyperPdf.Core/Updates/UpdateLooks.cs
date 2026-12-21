// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using System.Buffers.Text;
using Microsoft.Win32.SafeHandles;

namespace HyperPdf.Core.Updates;

/// <summary>
/// Keeps the viewer's own looks for new versions to one a day for the whole computer, with one more an hour after a look that failed.
/// Every window is its own process, so the time of the day's look and how it went are kept in a file they all read, and a window
/// claims a look by holding that file while it writes.
/// </summary>
public static class UpdateLooks
{
    /// <summary>The longest the file's content can be, in UTF-8 bytes.</summary>
    private const int RecordBytes = 64;

    /// <summary>The round-trip format the time is written in.</summary>
    private static readonly StandardFormat RoundTrip = new('O');

    /// <summary>Gets how long after the day's look the viewer may look by itself again.</summary>
    public static TimeSpan Period { get; } = TimeSpan.FromDays(1);

    /// <summary>Gets how long after a failed look the one more look of the day waits.</summary>
    public static TimeSpan RetryDelay { get; } = TimeSpan.FromHours(1);

    /// <summary>Gets the words after the time that mark a failed look.</summary>
    private static ReadOnlySpan<byte> FailedMark => " failed"u8;

    /// <summary>Gets the words after the time that mark a failed look already looked again.</summary>
    private static ReadOnlySpan<byte> RetriedMark => " retried"u8;

    /// <summary>
    /// Claims a look: the day's look when none was made in the last <see cref="Period"/>, or the one more look when the day's look failed
    /// at least <see cref="RetryDelay"/> ago. A time later than now, as after the clock was put back, counts as no look, so the viewer is
    /// never kept from looking for long.
    /// </summary>
    /// <param name="file">The file of the day's look.</param>
    /// <param name="now">The time now.</param>
    /// <returns><see langword="true"/> when this window should look; <see langword="false"/> when no look is due, or another window is claiming it now.</returns>
    public static bool TryClaim(string file, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrEmpty(file);
        try
        {
            using var handle = Open(file);
            if (ReadRecord(handle, out var state) is not { } last || last > now || now - last >= Period)
            {
                WriteRecord(handle, now, UpdateLookState.Made);
                return true;
            }

            if (state != UpdateLookState.Failed || now - last < RetryDelay)
            {
                return false;
            }

            // The day still runs from the first look, so the one more look does not move the next day's look later.
            WriteRecord(handle, last, UpdateLookState.Retried);
            return true;
        }
        catch (IOException)
        {
            // Another window holds the file while it claims the look, or the folder cannot be written; either way this one waits.
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Records a look the reader asked for, so the viewer does not look again by itself for a day.</summary>
    /// <param name="file">The file of the day's look.</param>
    /// <param name="now">The time now.</param>
    public static void Record(string file, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrEmpty(file);
        try
        {
            using var handle = Open(file);
            WriteRecord(handle, now, UpdateLookState.Made);
        }
        catch (IOException)
        {
            // Another window is writing its own look now, which records the time as well.
        }
        catch (UnauthorizedAccessException)
        {
            // The record is a courtesy to GitHub; the look the reader asked for still goes ahead.
        }
    }

    /// <summary>Records that the day's look failed, so one more look is due an hour after it; a failed one more look leaves the rest of the day.</summary>
    /// <param name="file">The file of the day's look.</param>
    public static void RecordFailure(string file)
    {
        ArgumentException.ThrowIfNullOrEmpty(file);
        try
        {
            using var handle = Open(file);
            if (ReadRecord(handle, out var state) is { } last && state == UpdateLookState.Made)
            {
                WriteRecord(handle, last, UpdateLookState.Failed);
            }
        }
        catch (IOException)
        {
            // Another window is claiming a look now; this failure then costs the one more look, which is the safe side for GitHub.
        }
        catch (UnauthorizedAccessException)
        {
            // As above.
        }
    }

    /// <summary>Opens the file for this window alone, making its folder the first time.</summary>
    /// <param name="file">The file.</param>
    /// <returns>The file's handle.</returns>
    private static SafeFileHandle Open(string file)
    {
        try
        {
            return File.OpenHandle(file, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (DirectoryNotFoundException)
        {
            _ = Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
            return File.OpenHandle(file, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
    }

    /// <summary>Reads the time of the day's look and how it went.</summary>
    /// <param name="handle">The file.</param>
    /// <param name="state">How the look went.</param>
    /// <returns>The time, or <see langword="null"/> when the file is empty or does not hold one.</returns>
    private static DateTimeOffset? ReadRecord(SafeFileHandle handle, out UpdateLookState state)
    {
        state = UpdateLookState.Made;
        Span<byte> text = stackalloc byte[RecordBytes];
        var read = RandomAccess.Read(handle, text, 0);
        if (!Utf8Parser.TryParse(text[..read], out DateTimeOffset time, out var used, RoundTrip.Symbol))
        {
            return null;
        }

        var mark = text[used..read];
        if (mark.SequenceEqual(FailedMark))
        {
            state = UpdateLookState.Failed;
        }
        else if (mark.SequenceEqual(RetriedMark))
        {
            state = UpdateLookState.Retried;
        }
        else if (!mark.IsEmpty)
        {
            return null;
        }

        return time;
    }

    /// <summary>Writes the time of the day's look and how it went in place of the file's content.</summary>
    /// <param name="handle">The file.</param>
    /// <param name="time">The time.</param>
    /// <param name="state">How the look went.</param>
    private static void WriteRecord(SafeFileHandle handle, DateTimeOffset time, UpdateLookState state)
    {
        Span<byte> text = stackalloc byte[RecordBytes];
        _ = Utf8Formatter.TryFormat(time, text, out var written, RoundTrip);
        var mark = state switch
        {
            UpdateLookState.Failed => FailedMark,
            UpdateLookState.Retried => RetriedMark,
            _ => [],
        };
        mark.CopyTo(text[written..]);
        written += mark.Length;
        RandomAccess.SetLength(handle, written);
        RandomAccess.Write(handle, text[..written], 0);
    }
}
