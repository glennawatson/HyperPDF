// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.Platform.Windows.Theme;

/// <summary>A registry key that is watched for changes.</summary>
/// <param name="Path">The key, under HKEY_CURRENT_USER.</param>
/// <param name="Subtree">Whether the keys below it are watched too.</param>
[DebuggerDisplay("WatchedKey: {Path}, {Subtree}")]
internal readonly record struct WatchedKey(string Path, bool Subtree);
