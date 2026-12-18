// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using ReactiveUI;
using ReactiveUI.Primitives.Signals;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Markup;

/// <summary>Asks which kind of file a summary of the comments is saved as: a PDF to read or print, or plain text to paste elsewhere.</summary>
[DebuggerDisplay("CommentSummaryFormatViewModel: {Result}")]
public sealed partial class CommentSummaryFormatViewModel : ReactiveObject
{
    /// <summary>Initializes a new instance of the <see cref="CommentSummaryFormatViewModel"/> class.</summary>
    public CommentSummaryFormatViewModel() =>
        Answered = Signal.Merge(SavePdfCommand, SaveTextCommand, CancelCommand);

    /// <summary>Gets the choice: <see langword="true"/> for a PDF, <see langword="false"/> for plain text, or <see langword="null"/> before one or when cancelled.</summary>
    public bool? Result { get; private set; }

    /// <summary>Gets the answer, which closes the dialog: <see langword="true"/> once a kind of file is chosen.</summary>
    public IObservable<bool> Answered { get; }

    /// <summary>Chooses a PDF.</summary>
    /// <returns>Always <see langword="true"/>.</returns>
    [ReactiveCommand]
    private bool SavePdf()
    {
        Result = true;
        return true;
    }

    /// <summary>Chooses plain text.</summary>
    /// <returns>Always <see langword="true"/>.</returns>
    [ReactiveCommand]
    private bool SaveText()
    {
        Result = false;
        return true;
    }

    /// <summary>Saves nothing.</summary>
    /// <returns>Always <see langword="false"/>.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool Cancel()
    {
        Result = null;
        return false;
    }
}
