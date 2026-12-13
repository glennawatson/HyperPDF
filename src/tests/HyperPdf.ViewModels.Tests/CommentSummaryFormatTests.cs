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
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task EachButton_AnswersWithItsChoice()
    {
        var pdf = new CommentSummaryFormatViewModel();
        var text = new CommentSummaryFormatViewModel();
        var cancelled = new CommentSummaryFormatViewModel();
        var answers = new List<bool>();
        using var pdfAnswers = pdf.Answered.SubscribeSafe(answers.Add);
        using var textAnswers = text.Answered.SubscribeSafe(answers.Add);
        using var cancelledAnswers = cancelled.Answered.SubscribeSafe(answers.Add);
        var before = pdf.Result;

        _ = await pdf.SavePdfCommand.Execute().ToTask(CancellationToken.None);
        _ = await text.SaveTextCommand.Execute().ToTask(CancellationToken.None);
        _ = await cancelled.CancelCommand.Execute().ToTask(CancellationToken.None);

        await Assert.That(before).IsNull();
        await Assert.That(pdf.Result).IsTrue();
        await Assert.That(text.Result).IsFalse();
        await Assert.That(cancelled.Result).IsNull();
        await Assert.That(answers).IsEquivalentTo([true, true, false]);
    }
}
