// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Windows.Input;
using HyperPdf.Core.Documents;
using HyperPdf.ViewModels.Markup;

namespace HyperPdf.ViewModels.Tests;

/// <summary>A menu command on a picked object, and what it should do.</summary>
/// <param name="Name">What the case is called in the test results.</param>
/// <param name="Kind">The kind of object that is picked.</param>
/// <param name="Command">Gets the command.</param>
/// <param name="Parameter">What the menu entry passes, or <see langword="null"/>.</param>
/// <param name="Status">What the status line says once it is done.</param>
/// <param name="Holds">Tells from the object before and after whether the change was made.</param>
public sealed record PageObjectMenuCase(
    string Name,
    PageObjectKind Kind,
    Func<PageContentEditViewModel, ICommand> Command,
    string? Parameter,
    string Status,
    Func<PageObjectInfo, PageObjectInfo, bool> Holds)
{
    /// <inheritdoc/>
    public override string ToString() => Name;
}
