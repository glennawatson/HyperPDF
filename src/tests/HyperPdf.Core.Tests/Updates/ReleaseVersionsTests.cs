// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Updates;

namespace HyperPdf.Core.Tests.Updates;

/// <summary>Checks that release versions are read, ordered and written by the Semantic Versioning rules.</summary>
public sealed class ReleaseVersionsTests
{
    /// <summary>Verifies that tags and informational versions are read, with a leading v and build metadata left out.</summary>
    /// <param name="text">The text read.</param>
    /// <param name="written">The version written back.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments("1.2.3", "1.2.3")]
    [Arguments("v1.2.3", "1.2.3")]
    [Arguments(" 10.0.42 ", "10.0.42")]
    [Arguments("2.0.0-beta.1", "2.0.0-beta.1")]
    [Arguments("0.1.0-alpha.0.12+3f2a9c1", "0.1.0-alpha.0.12")]
    [Arguments("1.2.3+commit", "1.2.3")]
    public async Task TryParse_ReadsVersions(string text, string written)
    {
        await Assert.That(ReleaseVersions.TryParse(text, out var version)).IsTrue();
        await Assert.That(ReleaseVersions.ToText(version)).IsEqualTo(written);
    }

    /// <summary>Verifies that tags that are not versions, such as the voice model releases, are refused.</summary>
    /// <param name="text">The text read.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments("voices-2")]
    [Arguments("")]
    [Arguments("1.2")]
    [Arguments("1.2.3.4")]
    [Arguments("1.2.x")]
    [Arguments("1.2.3-")]
    [Arguments("1.2.3-beta..1")]
    [Arguments("1.2.3-beta_1")]
    [Arguments("-1.2.3")]
    public async Task TryParse_RefusesWhatIsNotAVersion(string text) =>
        await Assert.That(ReleaseVersions.TryParse(text, out _)).IsFalse();

    /// <summary>Verifies the order the Semantic Versioning specification gives, each version older than the next.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Compare_FollowsTheSpecificationOrder()
    {
        string[] ordered = ["1.0.0-alpha", "1.0.0-alpha.1", "1.0.0-alpha.beta", "1.0.0-beta", "1.0.0-beta.2", "1.0.0-beta.11", "1.0.0-rc.1", "1.0.0", "1.0.1", "1.1.0", "2.0.0", "10.0.0"];
        for (var i = 1; i < ordered.Length; i++)
        {
            _ = ReleaseVersions.TryParse(ordered[i - 1], out var older);
            _ = ReleaseVersions.TryParse(ordered[i], out var newer);
            await Assert.That(ReleaseVersions.Compare(older, newer)).IsLessThan(0).Because($"{ordered[i - 1]} comes before {ordered[i]}");
            await Assert.That(ReleaseVersions.Compare(newer, older)).IsGreaterThan(0);
        }
    }

    /// <summary>Verifies that build metadata does not make two versions differ.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Compare_IgnoresBuildMetadata()
    {
        _ = ReleaseVersions.TryParse("1.2.3+one", out var left);
        _ = ReleaseVersions.TryParse("1.2.3+two", out var right);

        await Assert.That(ReleaseVersions.Compare(left, right)).IsEqualTo(0);
    }

    /// <summary>Verifies that a build of a commit with no release tag is told apart from releases and pre-releases.</summary>
    /// <param name="text">The version.</param>
    /// <param name="local">Whether it is a local build.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments("0.1.0-alpha.0.12", true)]
    [Arguments("1.4.1-alpha.0", true)]
    [Arguments("1.4.0-alpha.01", false)]
    [Arguments("1.4.0-alpha.1", false)]
    [Arguments("1.4.0-beta.0", false)]
    [Arguments("1.4.0", false)]
    public async Task IsLocalBuild_FindsUntaggedBuilds(string text, bool local)
    {
        _ = ReleaseVersions.TryParse(text, out var version);

        await Assert.That(ReleaseVersions.IsLocalBuild(version)).IsEqualTo(local);
    }
}
