// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>A shared signal kept for the tab.</summary>
/// <param name="Signal">The shared signal, as the followers see it.</param>
/// <param name="Connection">What keeps the shared signal following the tab.</param>
[DebuggerDisplay("KeptSignal: {Signal}")]
internal sealed record KeptSignal(object Signal, IDisposable Connection);
