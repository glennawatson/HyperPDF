// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace HyperPdf.ViewModels.Output;

/// <summary>Reads and writes the local batch recipe without reflection.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, WriteIndented = true)]
[JsonSerializable(typeof(BatchActionRecipe))]
internal sealed partial class BatchActionJsonContext : JsonSerializerContext;
