// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Forms;

namespace HyperPdf.Engine;

/// <summary>The arguments of a change.</summary>
/// <param name="Name">The field.</param>
/// <param name="Changes">The changes.</param>
/// <param name="CancellationToken">Cancels the edit.</param>
internal readonly record struct ChangeStep(string Name, FormFieldChanges Changes, CancellationToken CancellationToken);
