// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.ViewModels.Output;

/// <summary>The current preview choices.</summary>
/// <param name="Angle">The requested angle.</param>
/// <param name="CleanPaper">Whether paper cleanup is on.</param>
internal readonly record struct ScanPreviewOptions(string Angle, bool CleanPaper);
