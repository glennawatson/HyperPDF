// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Forms;
using HyperPdf.ViewModels.FormFilling;
using HyperPdfLibrary.Forms.Scripting;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Tests the order the Tab key goes through a form in, and what is said about an answer a field refuses.</summary>
public sealed class FormFieldRulesTests
{
    /// <summary>A refused answer is explained by the kind of answer the field takes.</summary>
    /// <param name="script">The field's keystroke script.</param>
    /// <param name="typed">What was typed.</param>
    /// <param name="problem">How the explanation starts.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments("AFNumber_Keystroke(2, 0, 0, 0, \"\", true);", "abc", "Type a number.")]
    [Arguments("AFDate_KeystrokeEx(\"yyyy-mm-dd\");", "abc", "Type a date like 2026-03-07.")]
    [Arguments("AFTime_Keystroke(0);", "abc", "Type a time like 13:45.")]
    [Arguments("AFSpecial_Keystroke(0);", "abc", "Type the number with the right count of digits.")]
    public async Task RefusedAnswerIsExplained(string script, string typed, string problem) =>
        await Assert.That(FormFieldRules.Problem(Scripts(script, null), typed, FormFieldRules.AsHost(null))).IsEqualTo(problem);

    /// <summary>An answer that fits is accepted, and one outside the field's range is refused with the range.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task AnswerMustBeInRange()
    {
        var scripts = Scripts("AFNumber_Keystroke(0, 0, 0, 0, \"\", true);", "AFRange_Validate(true, 1, true, 10);");

        await Assert.That(FormFieldRules.Problem(scripts, "5", FormFieldRules.AsHost(null))).IsNull();
        await Assert.That(FormFieldRules.Problem(scripts, "50", FormFieldRules.AsHost(null))).Contains("10");
    }

    /// <summary>The page's own order comes first, each field once, and fields that cannot be filled in are passed over.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task TabOrderFollowsThePage()
    {
        const int Locked = 2;
        const int Signature = 3;
        const int Last = 4;
        const int Missing = 9;
        List<FormField> fields =
        [
            Field(0, FormFieldKind.Text, false),
            Field(1, FormFieldKind.CheckBox, false),
            Field(Locked, FormFieldKind.Text, true),
            Field(Signature, FormFieldKind.Signature, false),
            Field(Last, FormFieldKind.ComboBox, false),
        ];
        var order = new List<FormField>();

        FormFieldRules.AddInTabOrder(order, fields, [Last, Locked, Missing, Last, Signature]);

        await Assert.That(string.Join(' ', order.Select(static field => field.Index))).IsEqualTo("4 0 1");
    }

    /// <summary>Actions that end because the document closed do nothing; any other failure is passed on.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task ClosingEndsActionsQuietly(CancellationToken token)
    {
        await Assert.That(await FormFieldRules.Closed(new OperationCanceledException()).ToTask(token)).IsEqualTo(FormActionResult.None);
        await Assert.That(() => FormFieldRules.Closed(new IOException()).ToTask(token)).Throws<IOException>();
    }

    /// <summary>Makes the scripts of a field.</summary>
    /// <param name="keystroke">The script run as the answer is typed.</param>
    /// <param name="validate">The script that checks the answer.</param>
    /// <returns>The scripts.</returns>
    private static FieldScripts Scripts(string keystroke, string? validate) =>
        new(0, 0, "Answer", FormScript.Parse(keystroke), FormScript.None, FormScript.Parse(validate), FormScript.None);

    /// <summary>Makes a field.</summary>
    /// <param name="index">Its place on the page.</param>
    /// <param name="kind">Its kind.</param>
    /// <param name="isReadOnly">Whether it cannot be changed.</param>
    /// <returns>The field.</returns>
    private static FormField Field(int index, FormFieldKind kind, bool isReadOnly) =>
        new(0, index, $"Field {index}", kind, default, string.Empty, false, [], -1, isReadOnly, false, false);
}
