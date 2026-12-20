// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Engine;

/// <summary>The arguments of a rename.</summary>
/// <param name="Name">The field.</param>
/// <param name="NewName">The new name.</param>
/// <param name="CancellationToken">Cancels the edit.</param>
internal readonly record struct RenameStep(string Name, string NewName, CancellationToken CancellationToken);
