// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;

namespace HyperPdf.Core.Updates;

/// <summary>Reads, orders and writes release versions by the Semantic Versioning 2.0 rules.</summary>
public static class ReleaseVersions
{
    /// <summary>The pre-release MinVer gives a commit no release tag points at (<c>MinVerDefaultPreReleaseIdentifiers</c>).</summary>
    private const string LocalBuildPreRelease = "alpha.0";

    /// <summary>Reads a version such as <c>1.2.3</c>, <c>v1.2.3-beta.1</c> or <c>1.2.3+commit</c>; build metadata after the plus is left out.</summary>
    /// <param name="text">The text.</param>
    /// <param name="version">The version read.</param>
    /// <returns><see langword="true"/> when the text is a version.</returns>
    public static bool TryParse(ReadOnlySpan<char> text, out ReleaseVersion version)
    {
        version = default;
        text = WithoutDecoration(text);
        var dash = text.IndexOf('-');
        var numbers = dash >= 0 ? text[..dash] : text;
        var preRelease = dash >= 0 ? text[(dash + 1)..] : [];
        if ((dash >= 0 && !IsPreRelease(preRelease))
            || !TakeNumber(ref numbers, out var major)
            || !TakeNumber(ref numbers, out var minor)
            || !IsNumber(numbers, out var patch))
        {
            return false;
        }

        version = new(major, minor, patch, preRelease.ToString());
        return true;
    }

    /// <summary>Determines whether a version's text names a pre-release, without reading the rest of it.</summary>
    /// <param name="text">The text, such as a tag.</param>
    /// <returns><see langword="true"/> when it has identifiers after a dash, before any build metadata.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool HasPreRelease(ReadOnlySpan<char> text) => WithoutDecoration(text).Contains('-');

    /// <summary>Orders two versions: a pre-release comes before its full release, and numbers in pre-releases compare as numbers.</summary>
    /// <param name="left">The first version.</param>
    /// <param name="right">The second version.</param>
    /// <returns>Less than zero when <paramref name="left"/> is older, zero when they are the same, more than zero when it is newer.</returns>
    public static int Compare(in ReleaseVersion left, in ReleaseVersion right)
    {
        var order = left.Major.CompareTo(right.Major);
        if (order == 0)
        {
            order = left.Minor.CompareTo(right.Minor);
        }

        if (order == 0)
        {
            order = left.Patch.CompareTo(right.Patch);
        }

        return order != 0 ? order : ComparePreRelease(left.PreRelease, right.PreRelease);
    }

    /// <summary>Determines whether a version came from a commit no release tag points at, such as a developer's own build.</summary>
    /// <param name="version">The version.</param>
    /// <returns><see langword="true"/> for a local build, which never looks for updates by itself.</returns>
    public static bool IsLocalBuild(in ReleaseVersion version) =>
        version.PreRelease is { } pre && pre.StartsWith(LocalBuildPreRelease, StringComparison.Ordinal)
        && (pre.Length == LocalBuildPreRelease.Length || pre[LocalBuildPreRelease.Length] == '.');

    /// <summary>Writes a version as release tags and file names spell it, such as <c>1.2.3</c> or <c>1.2.3-beta.1</c>.</summary>
    /// <param name="version">The version.</param>
    /// <returns>The text.</returns>
    public static string ToText(in ReleaseVersion version) =>
        string.IsNullOrEmpty(version.PreRelease)
            ? string.Create(CultureInfo.InvariantCulture, $"{version.Major}.{version.Minor}.{version.Patch}")
            : string.Create(CultureInfo.InvariantCulture, $"{version.Major}.{version.Minor}.{version.Patch}-{version.PreRelease}");

    /// <summary>Takes off the spaces, a leading <c>v</c> and the build metadata after a plus.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The version itself.</returns>
    private static ReadOnlySpan<char> WithoutDecoration(ReadOnlySpan<char> text)
    {
        text = text.Trim();
        if (!text.IsEmpty && text[0] is 'v' or 'V')
        {
            text = text[1..];
        }

        var plus = text.IndexOf('+');
        return plus >= 0 ? text[..plus] : text;
    }

    /// <summary>Reads the number before the next dot and moves past the dot.</summary>
    /// <param name="text">The rest of the numbers.</param>
    /// <param name="value">The number.</param>
    /// <returns><see langword="true"/> when a number and a dot were there.</returns>
    private static bool TakeNumber(ref ReadOnlySpan<char> text, out int value)
    {
        var dot = text.IndexOf('.');
        if (dot < 0 || !IsNumber(text[..dot], out value))
        {
            value = 0;
            return false;
        }

        text = text[(dot + 1)..];
        return true;
    }

    /// <summary>Reads a number made only of digits.</summary>
    /// <param name="text">The text.</param>
    /// <param name="value">The number.</param>
    /// <returns><see langword="true"/> when the text is a number.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsNumber(ReadOnlySpan<char> text, out int value) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);

    /// <summary>Determines whether text is a list of pre-release identifiers: letters, digits and dashes between dots, none empty.</summary>
    /// <param name="text">The text after the dash.</param>
    /// <returns><see langword="true"/> when it is.</returns>
    private static bool IsPreRelease(ReadOnlySpan<char> text)
    {
        if (text.IsEmpty)
        {
            return false;
        }

        foreach (var range in text.Split('.'))
        {
            var identifier = text[range];
            if (identifier.IsEmpty)
            {
                return false;
            }

            foreach (var c in identifier)
            {
                if (!char.IsAsciiLetterOrDigit(c) && c != '-')
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>Orders pre-release identifier lists; a full release, with none, comes after any pre-release.</summary>
    /// <param name="left">The first list.</param>
    /// <param name="right">The second list.</param>
    /// <returns>The order.</returns>
    private static int ComparePreRelease(ReadOnlySpan<char> left, ReadOnlySpan<char> right)
    {
        if (left.IsEmpty || right.IsEmpty)
        {
            return left.IsEmpty.CompareTo(right.IsEmpty);
        }

        var lefts = left.Split('.');
        var rights = right.Split('.');
        while (true)
        {
            var hasLeft = lefts.MoveNext();
            var hasRight = rights.MoveNext();
            if (!hasLeft || !hasRight)
            {
                return hasLeft.CompareTo(hasRight);
            }

            var order = CompareIdentifier(left[lefts.Current], right[rights.Current]);
            if (order != 0)
            {
                return order;
            }
        }
    }

    /// <summary>Orders two identifiers: numbers by value and before words, words by their characters.</summary>
    /// <param name="left">The first identifier.</param>
    /// <param name="right">The second identifier.</param>
    /// <returns>The order.</returns>
    private static int CompareIdentifier(ReadOnlySpan<char> left, ReadOnlySpan<char> right)
    {
        var leftNumber = IsDigits(left);
        var rightNumber = IsDigits(right);
        if (leftNumber != rightNumber)
        {
            return leftNumber ? -1 : 1;
        }

        // Numbers carry no leading zeros, so the longer one is larger and equal lengths order by their digits.
        var order = leftNumber ? left.Length.CompareTo(right.Length) : 0;
        return order != 0 ? order : Math.Sign(left.SequenceCompareTo(right));
    }

    /// <summary>Determines whether an identifier is all digits.</summary>
    /// <param name="text">The identifier.</param>
    /// <returns><see langword="true"/> when it is a number.</returns>
    private static bool IsDigits(ReadOnlySpan<char> text) => !text.IsEmpty && !text.ContainsAnyExceptInRange('0', '9');
}
