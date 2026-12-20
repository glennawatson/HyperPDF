// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.ViewModels.Services;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Keeps a tab to one task at a time, so the tool bar shown is always that of what the reader is doing.</summary>
internal static class TabTasks
{
    /// <summary>Ends the tab's other tasks each time one starts.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="task">The task.</param>
    /// <param name="running">Whether the task is running, now and after each change.</param>
    /// <returns>The watch.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IDisposable Follow(DocumentTabViewModel tab, TabTask task, IObservable<bool> running) =>
        running.DistinctUntilChanged().SubscribeSafe(
            started =>
            {
                if (!started)
                {
                    return;
                }

                EndMarking(tab, task);
                EndPageWork(tab, task);
                EndReading(tab, task);
            },
            ErrorTrace.Write);

    /// <summary>Ends the tasks that put marks on the pages, but for one, keeping what each has done. A tool no one has used is not made to find that out.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="kept">The task to keep.</param>
    private static void EndMarking(DocumentTabViewModel tab, TabTask kept)
    {
        if (kept != TabTask.Annotate)
        {
            tab.AnnotationsInUse?.EndAnnotating();
        }

        if (kept != TabTask.FillAndSign)
        {
            tab.FillAndSignIfMade?.EndFilling();
        }
    }

    /// <summary>Stops reading aloud and leaves Focus Mode, unless one of them is the task started: each goes with the other.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="kept">The task to keep.</param>
    private static void EndReading(DocumentTabViewModel tab, TabTask kept)
    {
        if (kept is TabTask.ReadAloud or TabTask.Focus)
        {
            return;
        }

        tab.ReadAloudIfMade?.EndReading();
        tab.FocusModeIfMade?.EndFocus();
    }

    /// <summary>Ends the tasks that work on the pages themselves, but for one, keeping what each has done.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="kept">The task to keep.</param>
    private static void EndPageWork(DocumentTabViewModel tab, TabTask kept)
    {
        if (kept != TabTask.Edit)
        {
            tab.ContentEditIfMade?.EndEditing();
        }

        if (kept != TabTask.Organise)
        {
            tab.PagesInUse?.EndOrganising();
        }

        if (kept != TabTask.Measure)
        {
            tab.MeasureIfMade?.EndMeasuring();
        }
    }
}
