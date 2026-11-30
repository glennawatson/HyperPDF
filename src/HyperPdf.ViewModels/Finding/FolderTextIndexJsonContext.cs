// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace HyperPdf.ViewModels.Finding;

/// <summary>Serialises locally indexed PDF text without reflection.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(IndexedPdfText))]
internal sealed partial class FolderTextIndexJsonContext : JsonSerializerContext
{
    /// <summary>Gets the schema for index files, which are read as UTF-8 JSON from disk.</summary>
    internal static JsonTypeInfo<IndexedPdfText> FileSchema { get; } = new FolderTextIndexJsonContext(
        new(JsonSerializerDefaults.Web) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }).IndexedPdfText;
}
