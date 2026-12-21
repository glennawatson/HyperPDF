// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Desktop.Views;
using HyperPdf.ViewModels;
using HyperPresentation.Controls.Elements;
using Microsoft.Extensions.Logging.Abstractions;
using TUnit.Assertions.Enums;

namespace HyperPdf.Desktop.Tests;

/// <summary>Checks which entries of the menu bar can be chosen, so that an entry that would do nothing never looks as if it would.</summary>
public sealed class MenuAvailabilityTests
{
    /// <summary>Verifies only what needs no document can be chosen while none is open.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task WithNoDocument_OnlyWhatNeedsNoneCanBeChosen(CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithMainAsync(
            static async (main, _) =>
            {
                main.CloseTabWithoutAsking(main.SelectedTab);

                await Assert.That(Entries(main, true)).IsEquivalentTo(
                    [
                        "Open…",
                        "Reopen Closed Tab",
                        "Convert Pictures to a PDF…",
                        "Create PDF from Clipboard Text…",
                        "Local Batch Actions…",
                        "Search a Folder of Documents…",
                        "Preferences…",
                        "Page Tone",
                        "Full Screen",
                        "New Window",
                        "Check for Updates…",
                        "About and Licences…",
                    ],
                    CollectionOrdering.Matching);
            },
            cancellationToken);

    /// <summary>Verifies only what has nothing to act on is faded while a document is open.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task WithADocument_OnlyWhatHasNothingToActOnIsFaded(CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithMainAsync(
            static async (main, _) => await Assert.That(Entries(main, false)).IsEquivalentTo(
                [
                    "Open Recent",
                    "Reopen Closed Tab",
                    "Remove Protection…",
                    "Leave the Full View",
                    "Back",
                    "Forward",
                    "Stop Recognising",
                    "Write the Tag Changes to the Document",
                    "Next Tab",
                    "Previous Tab",
                    "Close Other Tabs",
                ],
                CollectionOrdering.Matching),
            cancellationToken);

    /// <summary>Verifies every entry has words, whether or not a document is open.</summary>
    /// <param name="isOpen">Whether a document is open.</param>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public Task EveryEntry_HasWords(bool isOpen, CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithMainAsync(
            async (main, _) =>
            {
                if (!isOpen)
                {
                    main.CloseTabWithoutAsking(main.SelectedTab);
                }

                await Assert.That(Entries(main, true)).DoesNotContain(string.Empty);
                await Assert.That(Entries(main, false)).DoesNotContain(string.Empty);
            },
            cancellationToken);

    /// <summary>Gets the words of the menu bar's entries that can, or cannot, be chosen.</summary>
    /// <param name="main">The window's view model.</param>
    /// <param name="enabled">Whether to get those that can.</param>
    /// <returns>The words, in order, without the marks of their access keys.</returns>
    private static string[] Entries(MainViewModel main, bool enabled)
    {
        var view = new MainView();
        using var bindings = view.Bind(main, NullLogger.Instance);
        return [.. Entries(view.Menus).Where(entry => entry.IsEnabled == enabled).Select(static entry => entry.Access.Shown)];
    }

    /// <summary>Gets every entry under a menu that runs something.</summary>
    /// <param name="menu">The menu.</param>
    /// <returns>The entries, in order.</returns>
    private static IEnumerable<MenuItem> Entries(IPanel menu)
    {
        foreach (var entry in menu.Children.OfType<MenuItem>())
        {
            if (!entry.HasSubmenu)
            {
                yield return entry;
                continue;
            }

            foreach (var inner in Entries(entry))
            {
                yield return inner;
            }
        }
    }
}
