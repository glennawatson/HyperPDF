// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using System.Runtime.CompilerServices;

namespace HyperPdf.Core.Spelling;

/// <summary>Measures how far apart words are, and lists the words a few letters away.</summary>
internal static class WordEdits
{
    /// <summary>Flips a hash's sign bit so signed order becomes unsigned order.</summary>
    private const uint SignBit = 0x8000_0000;

    /// <summary>Counts the changes between two words: letters added, removed, replaced, or two neighbours swapped.</summary>
    /// <param name="first">The first word, no longer than <see cref="CorrectionIndex.MaxWordLength"/>.</param>
    /// <param name="second">The second word, no longer than <see cref="CorrectionIndex.MaxWordLength"/>.</param>
    /// <param name="limit">The most changes that matter.</param>
    /// <returns>The changes, or more than <paramref name="limit"/> once past it.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int Distance(ReadOnlySpan<char> first, ReadOnlySpan<char> second, int limit) =>
        new LetterMasks(first, stackalloc ulong[LetterMasks.AsciiLetters], stackalloc char[CorrectionIndex.MaxWordLength], stackalloc ulong[CorrectionIndex.MaxWordLength]).Distance(second, limit);

    /// <summary>Rents a zeroed array.</summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="length">The elements needed.</param>
    /// <returns>An array at least that long, with its first elements zero.</returns>
    internal static T[] Rent<T>(int length)
    {
        var array = ArrayPool<T>.Shared.Rent(Math.Max(length, 1));
        array.AsSpan(0, length).Clear();
        return array;
    }

    /// <summary>Gets the most delete hashes a word makes, before repeated ones are dropped.</summary>
    /// <param name="length">The word's length.</param>
    /// <returns>The hashes.</returns>
    internal static int DeletesOf(int length)
    {
        var prefix = Math.Min(length, CorrectionIndex.PrefixLength);
        return 1 + prefix + (prefix * (prefix - 1) / CorrectionIndex.PairDeleted);
    }

    /// <summary>Writes the distinct hashes of a word's first letters with none, one and two of them deleted.</summary>
    /// <param name="word">The word.</param>
    /// <param name="hashes">Receives the hashes; <see cref="CorrectionIndex.MaxDeletes"/> long.</param>
    /// <returns>How many were written.</returns>
    internal static int DeleteHashes(ReadOnlySpan<char> word, Span<int> hashes)
    {
        var prefix = word[..Math.Min(word.Length, CorrectionIndex.PrefixLength)];
        var count = 0;
        for (var level = 0; level < CorrectionIndex.Levels; level++)
        {
            count += LevelHashes(prefix, level, hashes[count..]);
        }

        return count;
    }

    /// <summary>Writes the distinct hashes of a prefix with a number of its letters deleted.</summary>
    /// <param name="prefix">The prefix, no longer than <see cref="CorrectionIndex.PrefixLength"/>.</param>
    /// <param name="level">The letters deleted: none, one or two.</param>
    /// <param name="hashes">Receives the hashes.</param>
    /// <returns>How many were written.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int LevelHashes(ReadOnlySpan<char> prefix, int level, Span<int> hashes) =>
        Distinct(hashes[..DeleteHasher.Write(prefix, level, hashes)]);

    /// <summary>Sorts hashes and moves the distinct ones to the front; repeated letters give repeated deletes.</summary>
    /// <param name="hashes">The hashes.</param>
    /// <returns>How many are distinct.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int Distinct(Span<int> hashes)
    {
        hashes.Sort();
        var distinct = 0;
        foreach (var hash in hashes)
        {
            if (distinct > 0 && hashes[distinct - 1] == hash)
            {
                continue;
            }

            hashes[distinct] = hash;
            distinct++;
        }

        return distinct;
    }

    /// <summary>Maps a hash to an unsigned number in the same order, so its top bits pick its bucket.</summary>
    /// <param name="hash">The hash.</param>
    /// <returns>The number.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static uint Ordered(int hash) => (uint)hash ^ SignBit;

    /// <summary>Finds the next entry in a bucket with the same hash.</summary>
    /// <param name="run">The bucket's hashes.</param>
    /// <param name="hash">The hash.</param>
    /// <param name="after">The position of the entry just handled.</param>
    /// <returns>The next position, or -1.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int NextEqual(ReadOnlySpan<int> run, int hash, int after)
    {
        var next = after + 1;
        var found = run[next..].IndexOf(hash);
        return found < 0 ? -1 : next + found;
    }
}
