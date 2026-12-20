// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.ViewModels;
using HyperPdf.ViewModels.Dialogs;
using HyperPdf.WindowThreadTests;
using HyperPresentation.Controls.Hosting;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.Desktop.Tests;

/// <summary>Asks the window to close with and without unsaved work.</summary>
public sealed class WindowClosingTests
{
    /// <summary>A place on the first page to write at.</summary>
    private const int TextAt = 100;

    /// <summary>Verifies that a window with nothing unsaved closes without a question.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task ACloseWithNothingUnsaved_GoesAhead(CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithMainAsync(
            static async (main, _) =>
            {
                using var requests = new Signal<QuitRequest>();
                var asked = 0;
                using var answering = main.ConfirmInteraction.RegisterHandler(question =>
                {
                    asked++;
                    question.SetOutput(true);
                });
                using var watch = WindowClosing.AskFirst(requests, main, static () => { });
                var request = new QuitRequest();

                requests.OnNext(request);

                await Assert.That(request.Cancel).IsFalse();
                await Assert.That(asked).IsEqualTo(0);
            },
            cancellationToken);

    /// <summary>Verifies that unsaved work holds the window open until the reader answers, and only a yes closes it.</summary>
    /// <param name="answer">Whether the reader chooses to close without saving.</param>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public Task ACloseOverUnsavedWork_WaitsForTheAnswer(bool answer, CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithMainAsync(
            async (main, token) =>
            {
                Write(main);
                using var requests = new Signal<QuitRequest>();
                using var answers = new Signal<bool>();
                ConfirmRequest? asked = null;
                using var answering = main.ConfirmInteraction.RegisterHandler(question =>
                {
                    asked = question.Input;
                    return answers.Take(1).Do(question.SetOutput).Select(static _ => RxVoid.Default);
                });
                var closed = 0;
                using var watch = WindowClosing.AskFirst(requests, main, () => closed++);
                var first = new QuitRequest();
                var again = new QuitRequest();

                requests.OnNext(first);
                requests.OnNext(again);

                await Assert.That(first.Cancel).IsTrue();
                await Assert.That(again.Cancel).IsTrue();
                await Assert.That(asked?.Title).IsEqualTo("Close without saving?");
                await Assert.That(closed).IsEqualTo(0);

                answers.OnNext(answer);
                await TwoTabs.WaitAsync(() => !main.IsConfirmingDiscard && (!answer || closed > 0), token);

                // The close is queued on the window thread, so a close that should not happen would have run by the end of this.
                await WindowThread.SettleAsync();

                await Assert.That(closed).IsEqualTo(answer ? 1 : 0);
            },
            cancellationToken);

    /// <summary>Writes text on the first page, which is not saved.</summary>
    /// <param name="main">The window's view model.</param>
    private static void Write(MainViewModel main)
    {
        var marks = main.SelectedTab!.Annotations;
        marks.TypeTextHereCommand.Execute(new(0, new(TextAt, TextAt))).Subscribe(static _ => { }).Dispose();
        marks.EditingText = "Not saved";
        marks.FinishTextCommand.Execute().Subscribe(static _ => { }).Dispose();
    }
}
