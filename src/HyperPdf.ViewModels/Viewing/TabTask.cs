// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.ViewModels.Viewing;

/// <summary>What the reader is doing with a document. Each task has a tool bar of its own, and a tab does one task at a time.</summary>
internal enum TabTask
{
    /// <summary>Marking the pages.</summary>
    Annotate = 0,

    /// <summary>Filling in a form or signing.</summary>
    FillAndSign = 1,

    /// <summary>Changing the pages' own content.</summary>
    Edit = 2,

    /// <summary>Moving, turning, adding and removing pages.</summary>
    Organise = 3,

    /// <summary>Measuring on the pages.</summary>
    Measure = 4,

    /// <summary>Listening to the document.</summary>
    ReadAloud = 5,

    /// <summary>Reading the text on its own in Focus Mode, which can be listened to as well.</summary>
    Focus = 6,
}
