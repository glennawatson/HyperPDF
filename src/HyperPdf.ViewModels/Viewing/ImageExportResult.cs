// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Identifies the output written before the export stopped.</summary>
/// <param name="Saved">The number of completed files.</param>
/// <param name="Failed">Whether an error stopped the export.</param>
internal readonly record struct ImageExportResult(int Saved, bool Failed);
