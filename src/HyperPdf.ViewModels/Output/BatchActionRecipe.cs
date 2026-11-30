// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.ViewModels.Output;

/// <summary>A local batch action's saved choices.</summary>
/// <param name="Version">The recipe file version.</param>
/// <param name="Metadata">Whether to remove saved document details.</param>
/// <param name="Scripts">Whether to remove scripts and the actions that run them.</param>
/// <param name="Attachments">Whether to remove embedded files.</param>
/// <param name="Optimize">Whether to optimise each output after cleanup.</param>
[DebuggerDisplay("BatchActionRecipe: metadata {Metadata}, scripts {Scripts}, attachments {Attachments}, optimise {Optimize}")]
internal sealed record BatchActionRecipe(int Version, bool Metadata, bool Scripts, bool Attachments, bool Optimize)
{
    /// <summary>The version of saved batch actions.</summary>
    internal const int CurrentVersion = 1;

    /// <summary>Gets whether at least one operation was selected.</summary>
    internal bool HasActions => Metadata || Scripts || Attachments || Optimize;
}
