// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.ViewModels.Viewing;

/// <summary>A cleaned copy to save from the approved page.</summary>
/// <param name="Page">The page to clean.</param>
/// <param name="Degrees">The adjustment in degrees.</param>
/// <param name="CleanPaper">Whether to reduce paper noise.</param>
/// <param name="KeepTextSharp">Whether to save a high-resolution lossless image.</param>
/// <param name="SourceId">The source PDF's identifier.</param>
/// <param name="ContentVersion">The version of the reviewed image.</param>
internal readonly record struct ScanSave(int Page, float Degrees, bool CleanPaper, bool KeepTextSharp, int SourceId, int ContentVersion);
