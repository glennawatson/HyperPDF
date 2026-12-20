// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text.Json;
using HyperPdf.Core;

namespace HyperPdf.Speech.English;

/// <summary>Reads the pronunciation dictionary.</summary>
internal static class LexiconReading
{
    /// <summary>The key holding a word's default pronunciation when it has several.</summary>
    private const string DefaultKey = "DEFAULT";

    /// <summary>Reads one dictionary: an object of words to a pronunciation, or to pronunciations by part of speech.</summary>
    /// <param name="json">The UTF-8 JSON.</param>
    /// <param name="words">The words so far; existing entries are kept.</param>
    internal static void Read(byte[] json, Dictionary<string, string> words)
    {
        var reader = new Utf8JsonReader(json, new() { CommentHandling = JsonCommentHandling.Skip });
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
        {
            return;
        }

        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            var word = Required.Value(reader.GetString());
            _ = reader.Read();
            var phonemes = reader.TokenType switch
            {
                JsonTokenType.String => reader.GetString(),
                JsonTokenType.StartObject => ReadDefault(ref reader),
                _ => Skip(ref reader),
            };
            if (!string.IsNullOrEmpty(phonemes))
            {
                _ = words.TryAdd(word, phonemes);
            }
        }
    }

    /// <summary>Skips a value of an unexpected kind.</summary>
    /// <param name="reader">The reader.</param>
    /// <returns><see langword="null"/>.</returns>
    internal static string? Skip(ref Utf8JsonReader reader)
    {
        reader.Skip();
        return null;
    }

    /// <summary>Adds capitalised forms of lower case words and lower case forms of capitalised ones, as misaki does.</summary>
    /// <param name="words">The words.</param>
    internal static void Grow(Dictionary<string, string> words)
    {
        var extra = new List<KeyValuePair<string, string>>();
        foreach (var (word, phonemes) in words)
        {
            if (word.Length < 2)
            {
                continue;
            }

            var lower = word.ToLowerInvariant();
            var capitalised = string.Concat(char.ToUpperInvariant(lower[0]).ToString(), lower.AsSpan(1));
            if (word == lower && word != capitalised)
            {
                extra.Add(new(capitalised, phonemes));
            }
            else if (word == capitalised)
            {
                extra.Add(new(lower, phonemes));
            }
        }

        foreach (var (word, phonemes) in extra)
        {
            _ = words.TryAdd(word, phonemes);
        }
    }

    /// <summary>Reads the default pronunciation from a by-part-of-speech object.</summary>
    /// <param name="reader">The reader, on the object's start.</param>
    /// <returns>The default pronunciation, or <see langword="null"/>.</returns>
    private static string? ReadDefault(ref Utf8JsonReader reader)
    {
        string? result = null;
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            var isDefault = reader.ValueTextEquals(DefaultKey);
            _ = reader.Read();
            if (isDefault && reader.TokenType == JsonTokenType.String)
            {
                result = reader.GetString();
            }
        }

        return result;
    }
}
