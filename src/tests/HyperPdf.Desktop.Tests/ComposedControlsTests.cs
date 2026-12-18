// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Desktop.Controls;
using HyperPresentation.Controls.Elements;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Concurrency;

namespace HyperPdf.Desktop.Tests;

/// <summary>Checks the viewer's composed controls: what they show, what they report and what a screen reader can name.</summary>
public sealed class ComposedControlsTests
{
    /// <summary>The fields of a certificate prompt.</summary>
    private const int CertificateFields = 2;

    /// <summary>The buttons of the page navigator.</summary>
    private const int NavigatorButtons = 5;

    /// <summary>A notice takes no room until it has a message, and shows again for a new one after it was closed.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task NoticeBar_ClosedThenGivenAMessage_ShowsAgain()
    {
        using var notice = new NoticeBar();
        var dismissed = 0;
        using var heard = notice.Dismissed.SubscribeSafe(_ => dismissed++, static _ => { });
        var before = notice.IsVisible;
        notice.Message = "The file was repaired.";
        var shown = notice.IsVisible;
        Find<InfoBar>(notice).Close();
        var closed = notice.IsVisible;
        notice.Message = "The file was repaired again.";

        await Assert.That(before).IsFalse();
        await Assert.That(shown).IsTrue();
        await Assert.That(closed).IsFalse();
        await Assert.That(dismissed).IsEqualTo(1);
        await Assert.That(notice.IsVisible).IsTrue();
    }

    /// <summary>The button that shows more is there only when it has a label, and reports its presses.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task NoticeBar_WithAToggleLabel_ReportsPresses()
    {
        using var notice = new NoticeBar { Message = "Needs a newer reader." };
        var button = Find<Button>(notice);
        var hidden = button.IsVisible;
        var presses = 0;
        using var heard = notice.Toggled.SubscribeSafe(_ => presses++, static _ => { });
        notice.ToggleText = "Show or hide details";
        button.Click();

        await Assert.That(hidden).IsFalse();
        await Assert.That(button.IsVisible).IsTrue();
        await Assert.That(presses).IsEqualTo(1);
    }

    /// <summary>A password prompt has no certificate file parts.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task UnlockBar_WithoutAFileHint_AsksOnlyForThePassword()
    {
        using var unlock = new UnlockBar { Prompt = "Locked.", OpenText = "Open" };
        var submitted = 0;
        using var heard = unlock.Submitted.SubscribeSafe(_ => submitted++, static _ => { });
        var fields = Elements(unlock).OfType<TextField>().ToArray();
        Elements(unlock).OfType<Button>().Single(static button => button.Text == "Open").Click();

        await Assert.That(fields.Count(static field => field.IsVisible)).IsEqualTo(1);
        await Assert.That(submitted).IsEqualTo(1);
    }

    /// <summary>A certificate prompt shows its file field, its browse button and why the last try failed.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task UnlockBar_WithAFileHint_ShowsTheFilePartsAndTheFailure()
    {
        using var unlock = new UnlockBar { Prompt = "Locked.", OpenText = "Open", FilePlaceholder = "Certificate file", BrowseText = "Browse…", Error = "Wrong password." };
        var fields = Elements(unlock).OfType<TextField>().ToArray();

        await Assert.That(fields.Count(static field => field.IsVisible)).IsEqualTo(CertificateFields);
        await Assert.That(Elements(unlock).OfType<Label>().Any(static label => label is { IsVisible: true, Text: "Wrong password." })).IsTrue();
        await Assert.That(Elements(unlock).OfType<Button>().All(static button => button.IsVisible && button.Text.Length > 0)).IsTrue();
    }

    /// <summary>The page navigator names every button, runs a command it is given and waits for one it is not.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task PageNavigator_GivenACommand_RunsItFromItsButton()
    {
        var runs = 0;
        using var command = ReactiveCommand.Create(() => runs++, outputScheduler: Sequencer.Immediate);
        using var navigator = new PageNavigator { First = command };
        var buttons = Elements(navigator).OfType<Button>().ToArray();
        buttons[0].Click();

        await Assert.That(buttons.Length).IsEqualTo(NavigatorButtons);
        await Assert.That(Array.TrueForAll(buttons, static button => button.Text.Length > 0)).IsTrue();
        await Assert.That(buttons[1].IsEnabled).IsFalse();
        await Assert.That(runs).IsEqualTo(1);
    }

    /// <summary>Gets the one part of a kind.</summary>
    /// <typeparam name="T">The kind of part.</typeparam>
    /// <param name="control">The control.</param>
    /// <returns>The part.</returns>
    private static T Find<T>(IPanel control)
        where T : IElement => Elements(control).OfType<T>().Single();

    /// <summary>Gets every element under a panel.</summary>
    /// <param name="panel">The panel.</param>
    /// <returns>The elements, a panel before its children.</returns>
    private static IEnumerable<IElement> Elements(IPanel panel)
    {
        foreach (var child in panel.Children)
        {
            yield return child;
            if (child is not IPanel inner)
            {
                continue;
            }

            foreach (var nested in Elements(inner))
            {
                yield return nested;
            }
        }
    }
}
