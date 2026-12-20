// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Windows.Input;
using HyperPdf.ViewModels.Viewing;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks that a tab is in one mode at a time, so choosing another leaves the one before.</summary>
public sealed class TabTasksTests
{
    /// <summary>Verifies that starting any other task ends the one that was running, and starting it again ends it too.</summary>
    /// <param name="name">The task started first.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(nameof(TabTask.Annotate))]
    [Arguments(nameof(TabTask.FillAndSign))]
    [Arguments(nameof(TabTask.Edit))]
    [Arguments(nameof(TabTask.Organise))]
    [Arguments(nameof(TabTask.Measure))]
    [Arguments(nameof(TabTask.ReadAloud))]
    [Arguments(nameof(TabTask.Focus))]
    public async Task StartingATask_EndsTheOneBefore(string name)
    {
        var first = Enum.Parse<TabTask>(name);
        using var open = await OpenPages.TextAsync(1);
        var tab = open.Tab;
        foreach (var second in Enum.GetValues<TabTask>().Where(second => !GoTogether(first, second)))
        {
            Switch(tab, first);
            var started = Running(tab);
            Switch(tab, second);
            var after = Running(tab);
            Array.ForEach(after, task => Switch(tab, task));

            await Assert.That(started).IsEquivalentTo([first]);
            await Assert.That(after).IsEquivalentTo(first == second ? Array.Empty<TabTask>() : [second]);
            await Assert.That(Running(tab)).IsEmpty();
        }
    }

    /// <summary>Verifies that Focus Mode and reading aloud go together, as listening while reading the plain text does.</summary>
    /// <param name="first">The task started first.</param>
    /// <param name="second">The task started with it.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(nameof(TabTask.Focus), nameof(TabTask.ReadAloud))]
    [Arguments(nameof(TabTask.ReadAloud), nameof(TabTask.Focus))]
    public async Task FocusModeAndReadingAloud_GoTogether(string first, string second)
    {
        using var open = await OpenPages.TextAsync(1);

        Switch(open.Tab, Enum.Parse<TabTask>(first));
        Switch(open.Tab, Enum.Parse<TabTask>(second));

        await Assert.That(Running(open.Tab)).IsEquivalentTo([TabTask.ReadAloud, TabTask.Focus]);
    }

    /// <summary>Tells whether two tasks may run at once: the plain text of Focus Mode can be listened to.</summary>
    /// <param name="first">A task.</param>
    /// <param name="second">Another task.</param>
    /// <returns><see langword="true"/> for Focus Mode and reading aloud.</returns>
    private static bool GoTogether(TabTask first, TabTask second) =>
        first != second && first is (TabTask.Focus or TabTask.ReadAloud) && second is (TabTask.Focus or TabTask.ReadAloud);

    /// <summary>Presses a task's button.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="task">The task.</param>
    private static void Switch(DocumentTabViewModel tab, TabTask task)
    {
        ICommand button = task switch
        {
            TabTask.Annotate => tab.ToggleAnnotatingCommand,
            TabTask.FillAndSign => tab.ToggleFillAndSignCommand,
            TabTask.Edit => tab.ToggleContentEditingCommand,
            TabTask.Organise => tab.ToggleOrganisePagesCommand,
            TabTask.Measure => tab.ToggleMeasuringCommand,
            TabTask.ReadAloud => tab.ToggleReadAloudCommand,
            _ => tab.ToggleFocusModeCommand,
        };
        button.Execute(null);
    }

    /// <summary>Gets the tasks running.</summary>
    /// <param name="tab">The tab.</param>
    /// <returns>The tasks.</returns>
    private static TabTask[] Running(DocumentTabViewModel tab)
    {
        KeyValuePair<TabTask, bool?>[] tasks =
        [
            new(TabTask.Annotate, tab.AnnotationsInUse?.IsAnnotating),
            new(TabTask.FillAndSign, tab.FillAndSignIfMade?.IsActive),
            new(TabTask.Edit, tab.ContentEditIfMade?.IsEditing),
            new(TabTask.Organise, tab.PagesInUse?.IsOrganising),
            new(TabTask.Measure, tab.MeasureIfMade?.IsOn),
            new(TabTask.ReadAloud, tab.ReadAloudIfMade?.IsOpen),
            new(TabTask.Focus, tab.FocusModeIfMade?.IsOn),
        ];
        return [.. tasks.Where(static task => task.Value == true).Select(static task => task.Key)];
    }
}
