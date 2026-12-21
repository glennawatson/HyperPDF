// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.ViewModels.Tests;

/// <summary>A clock a test moves by hand.</summary>
internal sealed class FakeClock : TimeProvider
{
    /// <summary>Gets or sets the time now.</summary>
    internal DateTimeOffset Now { get; set; } = new(2026, 12, 21, 9, 0, 0, TimeSpan.Zero);

    /// <inheritdoc/>
    public override DateTimeOffset GetUtcNow() => Now;
}
