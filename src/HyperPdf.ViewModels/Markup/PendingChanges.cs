// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Annotations;

namespace HyperPdf.ViewModels.Markup;

/// <summary>The changes made so far by an action that is still going on, to be undone as one step when it ends.</summary>
/// <param name="Changes">The changes in the order they were made.</param>
[DebuggerDisplay("PendingChanges: {Changes.Length}")]
internal sealed record PendingChanges(AnnotationChange[] Changes);
