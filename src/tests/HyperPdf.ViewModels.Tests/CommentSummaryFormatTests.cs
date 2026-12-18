// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.ViewModels.Markup;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks the choice of file a comment summary is saved as.</summary>
public sealed class CommentSummaryFormatTests
{
    /// <summary>Verifies that each button answers the dialog and leaves the choice its result says.</summary>
    /// <param name="cancellationToken">Ends the wait for an answer that never arrives.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Timeout(30_000)]
    public async Task EachButton_AnswersWithItsChoice(CancellationToken cancellationToken)
    {
        var pdf = new CommentSummaryFormatViewModel();
        var text = new CommentSummaryFormatViewModel();
        var cancelled = new CommentSummaryFormatViewModel();
        var before = pdf.Result;

        // An answer can arrive after its command finishes, so each one is waited for on its own.
        var pdfAnswer = pdf.Answered.Take(1).ToTask(cancellationToken);
        var textAnswer = text.Answered.Take(1).ToTask(cancellationToken);
        var cancelledAnswer = cancelled.Answered.Take(1).ToTask(cancellationToken);

        _ = await pdf.SavePdfCommand.Execute().ToTask(cancellationToken);
        _ = await text.SaveTextCommand.Execute().ToTask(cancellationToken);
        _ = await cancelled.CancelCommand.Execute().ToTask(cancellationToken);

        await Assert.That(await pdfAnswer).IsTrue();
        await Assert.That(await textAnswer).IsTrue();
        await Assert.That(await cancelledAnswer).IsFalse();
        await Assert.That(before).IsNull();
        await Assert.That(pdf.Result).IsTrue();
        await Assert.That(text.Result).IsFalse();
        await Assert.That(cancelled.Result).IsNull();
    }
}
