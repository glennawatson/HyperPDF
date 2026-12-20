// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using HyperPdf.Core.Signatures;
using HyperPdf.Desktop.Views;
using HyperPdf.ViewModels.Markup;
using HyperPdf.ViewModels.Preferences;
using HyperPresentation.Controls.Elements;
using HyperPresentation.Rendering.Cpu;
using Microsoft.Extensions.Logging.Abstractions;

namespace HyperPdf.Desktop.Tests;

/// <summary>Opens the dialogs and bars that hold long text or many choices, draws each, and works their controls.</summary>
public sealed class DialogPicturesTests
{
    /// <summary>A text size that none of the bar's steps gives by itself.</summary>
    private const double Points = 17.5;

    /// <summary>A signature of a person, with everything known about it.</summary>
    private static readonly DocumentSignature Person =
        new(0, "Ada Reader", "Example Authority", DateTimeOffset.UnixEpoch, "I approve this", SignatureIntegrity.Intact, true, string.Empty) { PadesLevel = SignaturePadesLevel.BaselineT };

    /// <summary>A timestamp of the document about which little is known.</summary>
    private static readonly DocumentSignature Stamp =
        new(1, string.Empty, string.Empty, null, string.Empty, SignatureIntegrity.Intact, false, "The certificate has expired.") { IsDocumentTimestamp = true };

    /// <summary>Verifies that a long question shows every word, on more than one line.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ALongQuestion_IsShownInFull(CancellationToken cancellationToken)
    {
        using var backend = new CpuRenderBackend(static (_, _, _) => { });
        backend.Resize(new(ViewPictures.Width, ViewPictures.Height));
        var view = new ConfirmView();
        using var bindings = view.Bind(
            new(
                "Close without saving?",
                "“Annual report.pdf” has changes that are not saved, and so do 3 other documents. Closing the window loses the changes you made since you opened them.",
                "Close without saving"),
            NullLogger.Instance);

        await ViewPictures.DrawAsync(
            backend,
            view.Content,
            "confirm.png",
            static _ => { },
            static async host =>
            {
                var message = Find<Label>(host.Content, static label => label.Wraps);

                await Assert.That(message).IsNotNull();
                await Assert.That(message!.Bounds.Height).IsGreaterThan(host.Look.Text.LineHeight(host.Look.Body) + 1);
            },
            cancellationToken);
    }

    /// <summary>Verifies that the Preferences window offers to apply only a change, and that putting every setting back waits to be applied.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task Preferences_KeepWhatIsApplied(CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithMainAsync(
            static async (main, token) =>
            {
                using var backend = new CpuRenderBackend(static (_, _, _) => { });
                backend.Resize(new(ViewPictures.Width, ViewPictures.Height));
                var settings = main.SelectedTab!.Services.Settings;
                using var preferences = new PreferencesViewModel(main.SelectedTab!.Services);
                var spelling = preferences.CheckSpelling;
                var view = new PreferencesView();
                using var bindings = view.Bind(preferences, NullLogger.Instance);
                var offeredFirst = view.Apply.IsEnabled;
                preferences.CheckSpelling = !spelling;
                var offeredThen = view.Apply.IsEnabled;
                var waiting = settings.CheckSpelling;
                view.Apply.Click();
                var applied = settings.CheckSpelling;

                view.ResetAll.Click();
                var afterReset = preferences.CheckSpelling;
                await ViewPictures.DrawAsync(backend, view.Content, "preferences.png", token);

                await Assert.That(offeredFirst).IsFalse();
                await Assert.That(offeredThen).IsTrue();
                await Assert.That(waiting).IsEqualTo(spelling);
                await Assert.That(applied).IsEqualTo(!spelling);
                await Assert.That(afterReset).IsEqualTo(spelling);
                await Assert.That(settings.CheckSpelling).IsEqualTo(!spelling);
            },
            cancellationToken);

    /// <summary>Verifies that the signatures window says who signed each signature, when, why and what the check found.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task Signatures_ShowWhatIsKnownAboutEach(CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithTabAsync(
            static async (tab, token) =>
            {
                using var backend = new CpuRenderBackend(static (_, _, _) => { });
                backend.Resize(new(ViewPictures.Width, ViewPictures.Height));
                tab.Signatures.Signatures.Add(Person);
                tab.Signatures.Signatures.Add(Stamp);
                var view = new SignaturesView();
                using var bindings = view.Bind(tab.Signatures, NullLogger.Instance);

                await ViewPictures.DrawAsync(
                    backend,
                    view.Content,
                    "signatures.png",
                    static _ => { },
                    static async host =>
                    {
                        await Assert.That(Find<Label>(host.Content, static label => label.Text == "Ada Reader")).IsNotNull();
                        await Assert.That(Find<Label>(host.Content, static label => label.Text.Contains("Reason: I approve this\nCertificate issued by Example Authority\nPAdES B-T"))).IsNotNull();
                        await Assert.That(Find<Label>(host.Content, static label => label.Text == "Document timestamp by Unknown signer")).IsNotNull();
                        await Assert.That(Find<Label>(host.Content, static label => label.Text == "The certificate has expired.")).IsNotNull();
                    },
                    token);
            },
            cancellationToken);

    /// <summary>Verifies that the text bar chooses the font and any size of the text to type.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task TheTextBar_ChoosesTheFontAndTheSize(CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithTabAsync(
            static async (tab, token) =>
            {
                using var backend = new CpuRenderBackend(static (_, _, _) => { });
                backend.Resize(new(ViewPictures.Width, ViewPictures.Height));
                var comments = tab.Annotations;
                comments.IsAnnotating = true;
                comments.Tool = AnnotationTool.Text;
                var view = new TextFormatBarView();
                using var bindings = view.Bind(tab, NullLogger.Instance);

                view.FontFamily.Choose(1);
                view.TextSize.Editor.Text = Points.ToString(CultureInfo.CurrentCulture);
                view.TextSize.ReadTyped();
                await ViewPictures.DrawAsync(backend, view.Content, "text-bar.png", token);

                await Assert.That(view.Content.IsVisible).IsTrue();
                await Assert.That(comments.FontFamily).IsEqualTo(comments.FontFamilies[1]);
                await Assert.That(comments.TextPoints).IsEqualTo(Points);
            },
            cancellationToken);

    /// <summary>Finds the first element of a kind that fits.</summary>
    /// <typeparam name="T">The kind.</typeparam>
    /// <param name="root">The tree.</param>
    /// <param name="fits">Whether an element fits.</param>
    /// <returns>The element, or <see langword="null"/>.</returns>
    private static T? Find<T>(IElement root, Predicate<T> fits)
        where T : class, IElement
    {
        if (root is T found && fits(found))
        {
            return found;
        }

        if (root is not IPanel parent)
        {
            return null;
        }

        foreach (var child in parent.Children)
        {
            if (Find(child, fits) is { } inside)
            {
                return inside;
            }
        }

        return null;
    }
}
