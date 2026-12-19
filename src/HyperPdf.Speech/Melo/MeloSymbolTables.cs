// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text.Json;
using HyperPdf.Core;

namespace HyperPdf.Speech.Melo;

/// <summary>Reads the symbols and speakers of a voice.</summary>
internal static class MeloSymbolTables
{
    /// <summary>Packs a symbol id and a tone into one value.</summary>
    /// <param name="id">The symbol id.</param>
    /// <param name="tone">The tone, 0 to 3.</param>
    /// <returns>The packed phone.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int Pack(int id, int tone) => (tone << 16) | id;

    /// <summary>Gets a packed phone's symbol id.</summary>
    /// <param name="phone">The packed phone.</param>
    /// <returns>The symbol id.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int IdOf(int phone) => phone & 0xFFFF;

    /// <summary>Gets a packed phone's tone.</summary>
    /// <param name="phone">The packed phone.</param>
    /// <returns>The tone.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int ToneOf(int phone) => phone >> 16;

    /// <summary>Reads the symbol list.</summary>
    /// <param name="reader">The reader, at the list's start.</param>
    /// <param name="symbols">Receives the symbols.</param>
    internal static void ReadSymbols(ref Utf8JsonReader reader, List<string> symbols)
    {
        while (reader.Read() && reader.TokenType == JsonTokenType.String)
        {
            symbols.Add(Required.Value(reader.GetString()));
        }
    }

    /// <summary>Reads the speakers.</summary>
    /// <param name="reader">The reader, at the object's start.</param>
    /// <param name="speakers">Receives the speaker ids by name.</param>
    internal static void ReadSpeakers(ref Utf8JsonReader reader, Dictionary<string, int> speakers)
    {
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            var speaker = Required.Value(reader.GetString());
            _ = reader.Read();
            speakers[speaker] = reader.GetInt32();
        }
    }
}
