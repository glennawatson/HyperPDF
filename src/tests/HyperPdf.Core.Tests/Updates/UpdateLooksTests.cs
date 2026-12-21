// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Updates;

namespace HyperPdf.Core.Tests.Updates;

/// <summary>Checks the viewer's own looks for new versions stay at one a day for every window on the computer.</summary>
public sealed class UpdateLooksTests : IDisposable
{
    /// <summary>The time of the first look in these tests.</summary>
    private static readonly DateTimeOffset Morning = new(2026, 12, 21, 9, 0, 0, TimeSpan.Zero);

    /// <summary>The folder of each test, deleted afterwards.</summary>
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"hyperpdf-looks-{Guid.NewGuid():N}");

    /// <summary>Gets the file of the last look, in a folder that does not exist yet.</summary>
    private string Record => Path.Combine(_folder, "check", "last-look");

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, true);
        }
    }

    /// <summary>Verifies that the first look is claimed, and that no window claims another until a day has passed.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task TryClaim_AllowsOneLookADay()
    {
        var first = UpdateLooks.TryClaim(Record, Morning);
        var sameDay = UpdateLooks.TryClaim(Record, Morning + UpdateLooks.Period - TimeSpan.FromMinutes(1));
        var nextDay = UpdateLooks.TryClaim(Record, Morning.AddDays(1));
        var afterThat = UpdateLooks.TryClaim(Record, Morning.AddDays(1).AddMinutes(1));

        await Assert.That(first).IsTrue();
        await Assert.That(sameDay).IsFalse();
        await Assert.That(nextDay).IsTrue();
        await Assert.That(afterThat).IsFalse();
    }

    /// <summary>Verifies that a failed look allows one more look an hour later, and that the next day still runs from the first look.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task TryClaim_AllowsOneMoreLookAfterAFailure()
    {
        _ = UpdateLooks.TryClaim(Record, Morning);
        UpdateLooks.RecordFailure(Record);

        var tooSoon = UpdateLooks.TryClaim(Record, Morning + UpdateLooks.RetryDelay - TimeSpan.FromMinutes(1));
        var retry = UpdateLooks.TryClaim(Record, Morning + UpdateLooks.RetryDelay);
        UpdateLooks.RecordFailure(Record);
        var afterSecondFailure = UpdateLooks.TryClaim(Record, Morning + UpdateLooks.RetryDelay + UpdateLooks.RetryDelay);
        var nextDay = UpdateLooks.TryClaim(Record, Morning + UpdateLooks.Period);

        await Assert.That(tooSoon).IsFalse();
        await Assert.That(retry).IsTrue();
        await Assert.That(afterSecondFailure).IsFalse();
        await Assert.That(nextDay).IsTrue();
    }

    /// <summary>Verifies that a look that went well allows no more looks that day.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task TryClaim_AllowsNoMoreLooksAfterASuccess()
    {
        _ = UpdateLooks.TryClaim(Record, Morning);

        await Assert.That(UpdateLooks.TryClaim(Record, Morning + UpdateLooks.RetryDelay)).IsFalse();
    }

    /// <summary>Verifies that a look the reader asked for counts as the day's look.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Record_CountsAsTheDaysLook()
    {
        UpdateLooks.Record(Record, Morning);

        await Assert.That(UpdateLooks.TryClaim(Record, Morning.AddHours(1))).IsFalse();
    }

    /// <summary>Verifies that a last look in the future, as after the clock was put back, does not stop the viewer looking.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task TryClaim_LooksWhenTheClockWentBack()
    {
        UpdateLooks.Record(Record, Morning.AddYears(1));

        await Assert.That(UpdateLooks.TryClaim(Record, Morning)).IsTrue();
    }

    /// <summary>Verifies that a damaged record counts as no look.</summary>
    /// <param name="cancellationToken">Stops the write.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task TryClaim_LooksWhenTheRecordIsDamaged(CancellationToken cancellationToken)
    {
        _ = Directory.CreateDirectory(Path.GetDirectoryName(Record)!);
        await File.WriteAllTextAsync(Record, "not a time", cancellationToken);

        await Assert.That(UpdateLooks.TryClaim(Record, Morning)).IsTrue();
        await Assert.That(UpdateLooks.TryClaim(Record, Morning.AddHours(1))).IsFalse();
    }

    /// <summary>Verifies that a window does not look while another holds the record to claim the look.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task TryClaim_WaitsWhileAnotherWindowClaims()
    {
        _ = Directory.CreateDirectory(Path.GetDirectoryName(Record)!);
        bool claimed;
        await using (new FileStream(Record, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
        {
            claimed = UpdateLooks.TryClaim(Record, Morning);
        }

        await Assert.That(claimed).IsFalse();
        await Assert.That(UpdateLooks.TryClaim(Record, Morning)).IsTrue();
    }
}
