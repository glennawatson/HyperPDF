// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.ViewModels.Output;
using HyperPdf.Viewer.Icons;

namespace HyperPdf.Viewer.Chrome.Forms;

/// <summary>Lets the reader open or save a batch recipe and run it on local PDFs.</summary>
internal static class BatchActionsForm
{
    /// <summary>The batch action controls in their usual order.</summary>
    private static readonly FormSetting<BatchActionsViewModel>[] Rows =
    [
        FormSettings.Action<BatchActionsViewModel>("Open Saved Action…", static m => m.LoadActionCommand).With(ChromeIcon.Open).EnabledWhen(static m => !m.IsRunning),
        FormSettings.Heading<BatchActionsViewModel>("Operations"),
        FormSettings.Toggle<BatchActionsViewModel>("Remove document details", static m => m.RemoveMetadata, static (m, on) => m.RemoveMetadata = on),
        FormSettings.Toggle<BatchActionsViewModel>("Remove scripts", static m => m.RemoveScripts, static (m, on) => m.RemoveScripts = on),
        FormSettings.Toggle<BatchActionsViewModel>("Remove attached files", static m => m.RemoveAttachments, static (m, on) => m.RemoveAttachments = on),
        FormSettings.Toggle<BatchActionsViewModel>("Optimise the resulting PDFs without changing image quality", static m => m.Optimize, static (m, on) => m.Optimize = on),
        FormSettings.Action<BatchActionsViewModel>("Save Action for Later…", static m => m.SaveActionCommand).With(ChromeIcon.Save).EnabledWhen(static m => m.HasActions && !m.IsRunning),
        FormSettings.Heading<BatchActionsViewModel>("Files and destination"),
        FormSettings.Action<BatchActionsViewModel>("Choose PDF Files…", static m => m.ChooseInputsCommand).With(ChromeIcon.Open).EnabledWhen(static m => !m.IsRunning),
        FormSettings.Action<BatchActionsViewModel>("Choose a Folder of PDFs…", static m => m.ChooseInputFolderCommand).With(ChromeIcon.Open).EnabledWhen(static m => !m.IsRunning),
        FormSettings.Text<BatchActionsViewModel>(static m => UiText.Format("{0} files selected", m.InputCount)),
        FormSettings.Action<BatchActionsViewModel>("Choose Output Folder…", static m => m.ChooseOutputFolderCommand).With(ChromeIcon.Open).EnabledWhen(static m => !m.IsRunning),
        FormSettings.Text<BatchActionsViewModel>(static m => m.OutputFolder),
        FormSettings.Action<BatchActionsViewModel>("Run Action", static m => m.RunCommand).EnabledWhen(static m => !m.IsRunning && m.HasActions && m.InputCount > 0 && m.OutputFolder.Length > 0),
        FormSettings.Action<BatchActionsViewModel>("Stop and Keep Saved Copies", static m => m.StopCommand).With(ChromeIcon.Stop).EnabledWhen(static m => m.IsRunning),
        FormSettings.Text<BatchActionsViewModel>(static m => m.Status),
        FormSettings.List<BatchActionsViewModel, string>(static m => m.Results, static result => result, null),
    ];

    /// <summary>Makes the batch actions window.</summary>
    /// <param name="model">The local action's state.</param>
    /// <returns>The window request.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static FormRequest For(BatchActionsViewModel model) => FormSettings.Window(UiText.Get("Local Batch Actions"), model, Rows);
}
