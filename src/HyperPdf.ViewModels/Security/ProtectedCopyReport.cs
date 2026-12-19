// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Protection;

namespace HyperPdf.ViewModels.Security;

/// <summary>What protecting or unlocking a copy found, and where the copy is.</summary>
/// <param name="Report">What the save found.</param>
/// <param name="Path">Where the copy was saved.</param>
/// <param name="Action">What was done to the copy, in words.</param>
[DebuggerDisplay("ProtectedCopyReport: {Report}, {Path}, {Action}")]
internal readonly record struct ProtectedCopyReport(ProtectionResult Report, string Path, LocalizedMessage Action);
