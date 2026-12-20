// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Reflection;
using System.Text;
using HyperPdf.Core.Licences;

namespace HyperPdf.ViewModels.Preferences;

/// <summary>Lists the licence notices and words their details.</summary>
internal static class LicenceLists
{
    /// <summary>Reads this application's informational version without the commit hash suffix.</summary>
    /// <returns>The version string.</returns>
    internal static string ReadAppVersion()
    {
        var assembly = typeof(LicencesViewModel).Assembly;
        var informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrEmpty(informational))
        {
            var plus = informational.IndexOf('+', StringComparison.Ordinal);
            return plus >= 0 ? informational[..plus] : informational;
        }

        return assembly.GetName().Version?.ToString() ?? string.Empty;
    }

    /// <summary>Builds the tree of rows for a search.</summary>
    /// <param name="document">The notices.</param>
    /// <param name="search">The words to match; empty matches everything.</param>
    /// <param name="appVersion">The application version used for this application's own entry.</param>
    /// <returns>The licence rows that have at least one matching component.</returns>
    internal static List<LicenceNode> Build(NoticeDocument document, string search, string appVersion)
    {
        var words = search.Split([' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var nodes = new List<LicenceNode>();
        foreach (var group in document.Groups)
        {
            var children = new List<LicenceNode>();
            foreach (var entry in group.Entries)
            {
                if (Matches(entry, words, appVersion))
                {
                    children.Add(new(Describe(entry, appVersion), entry, []));
                }
            }

            if (children.Count > 0)
            {
                nodes.Add(new($"{group.Licence} ({children.Count})", null, [..children]));
            }
        }

        return nodes;
    }

    /// <summary>Counts the components under the licence rows in words.</summary>
    /// <param name="nodes">The licence rows.</param>
    /// <returns>For example "12 components", or a note that nothing matches.</returns>
    internal static string CountText(ReadOnlySpan<LicenceNode> nodes)
    {
        var count = 0;
        foreach (var node in nodes)
        {
            count += node.Children.Length;
        }

        if (count == 0)
        {
            return LicencesViewModel.NothingFound;
        }

        return $"{count} {(count == 1 ? UiText.Get("component") : UiText.Get("components"))}";
    }

    /// <summary>Names a component with its version, such as "Avalonia 12.0.0".</summary>
    /// <param name="entry">The component.</param>
    /// <param name="appVersion">The application version.</param>
    /// <returns>The name.</returns>
    internal static string Describe(NoticeEntry entry, string appVersion)
    {
        var version = EffectiveVersion(entry, appVersion);
        return version.Length == 0 ? entry.Name : $"{entry.Name} {version}";
    }

    /// <summary>Determines whether a component contains every search word in its name, version, licence, origin or copyright.</summary>
    /// <param name="entry">The component.</param>
    /// <param name="words">The search words.</param>
    /// <param name="appVersion">The application version.</param>
    /// <returns><see langword="true"/> when every word is found.</returns>
    internal static bool Matches(NoticeEntry entry, string[] words, string appVersion)
    {
        var version = EffectiveVersion(entry, appVersion);
        foreach (var word in words)
        {
            var found = entry.Name.Contains(
                word,
                StringComparison.OrdinalIgnoreCase)
                || version.Contains(
                word,
                StringComparison.OrdinalIgnoreCase)
                || entry.Licence.Contains(
                word,
                StringComparison.OrdinalIgnoreCase)
                || entry.Origin.Contains(
                word,
                StringComparison.OrdinalIgnoreCase)
                || entry.Copyright.Contains(word, StringComparison.OrdinalIgnoreCase);
            if (!found)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Finds the first component row.</summary>
    /// <param name="nodes">The licence rows.</param>
    /// <returns>The row, or <see langword="null"/> when there are none.</returns>
    internal static LicenceNode? FirstEntry(ReadOnlySpan<LicenceNode> nodes) => !nodes.IsEmpty && nodes[0].Children.Length > 0 ? nodes[0].Children[0] : null;

    /// <summary>Finds the row of a component, so a chosen component stays chosen when the search changes.</summary>
    /// <param name="nodes">The licence rows.</param>
    /// <param name="entry">The component.</param>
    /// <returns>The row, or <see langword="null"/> when the search hides it.</returns>
    internal static LicenceNode? Find(ReadOnlySpan<LicenceNode> nodes, NoticeEntry entry)
    {
        foreach (var group in nodes)
        {
            foreach (var child in group.Children)
            {
                if (ReferenceEquals(child.Entry, entry))
                {
                    return child;
                }
            }
        }

        return null;
    }

    /// <summary>Gets the heading for the chosen row.</summary>
    /// <param name="node">The row.</param>
    /// <returns>The heading.</returns>
    internal static string TitleOf(LicenceNode? node) => node?.Entry?.Name ?? node?.Title ?? string.Empty;

    /// <summary>Lists the facts about the chosen row, one per line.</summary>
    /// <param name="node">The row.</param>
    /// <param name="appVersion">The application version.</param>
    /// <returns>The lines.</returns>
    internal static string DetailsOf(LicenceNode? node, string appVersion)
    {
        if (node?.Entry is not { } entry)
        {
            return node is null ? string.Empty : UiText.Format("{0} components use this licence.", node.Children.Length);
        }

        var text = new StringBuilder();
        _ = text.Append(UiText.Get("Licence: ")).Append(entry.Licence);
        Append(text, UiText.Get("Version"), EffectiveVersion(entry, appVersion));
        Append(text, UiText.Get("Comes from"), entry.Origin);
        Append(text, UiText.Get("Copyright"), entry.Copyright);
        Append(text, UiText.Get("Link"), entry.Link);
        return text.ToString();
    }

    /// <summary>Adds a labelled line when it has a value.</summary>
    /// <param name="text">The text so far.</param>
    /// <param name="label">The label.</param>
    /// <param name="value">The value.</param>
    internal static void Append(StringBuilder text, string label, string value)
    {
        if (value.Length > 0)
        {
            _ = text.Append('\n').Append(label).Append(": ").Append(value);
        }
    }

    /// <summary>Gets a component's version, using the application version for this application's own entry.</summary>
    /// <param name="entry">The component.</param>
    /// <param name="appVersion">The application version.</param>
    /// <returns>The version, or empty.</returns>
    private static string EffectiveVersion(NoticeEntry entry, string appVersion) =>
        entry.Version.Length == 0 && string.Equals(entry.Origin, LicencesViewModel.ThisApplication, StringComparison.Ordinal) ? appVersion : entry.Version;
}
