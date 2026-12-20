// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Engine;

/// <summary>Added and removed word counts for a compared page.</summary>
/// <param name="Added">Words added.</param>
/// <param name="Removed">Words removed.</param>
internal readonly record struct WordDelta(int Added, int Removed);
