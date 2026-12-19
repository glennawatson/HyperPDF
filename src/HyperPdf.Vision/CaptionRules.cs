// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text.Json;

namespace HyperPdf.Vision;

/// <summary>Applies the rules of which word may come next in a caption.</summary>
internal static class CaptionRules
{
    /// <summary>Records a word to avoid, as one blocked token or a blocked sequence.</summary>
    /// <param name="entry">The JSON array of token ids that spell the word.</param>
    /// <param name="blocked">Receives single blocked tokens.</param>
    /// <param name="sequences">Receives blocked sequences.</param>
    internal static void AddBlocked(JsonElement entry, bool[] blocked, List<int[]> sequences)
    {
        var ids = new int[entry.GetArrayLength()];
        var index = 0;
        foreach (var id in entry.EnumerateArray())
        {
            ids[index] = id.GetInt32();
            index++;
        }

        if (ids.Length == 1 && (uint)ids[0] < (uint)blocked.Length)
        {
            blocked[ids[0]] = true;
        }
        else if (ids.Length > 1)
        {
            sequences.Add(ids);
        }
    }

    /// <summary>Determines whether the tokens so far end with all but the last token of a blocked sequence.</summary>
    /// <param name="ids">The tokens so far.</param>
    /// <param name="sequence">The blocked sequence.</param>
    /// <returns><see langword="true"/> when the prefix of the sequence is at the end of the tokens.</returns>
    internal static bool EndsWith(long[] ids, int[] sequence)
    {
        var prefix = sequence.Length - 1;
        if (prefix > ids.Length)
        {
            return false;
        }

        for (var i = 0; i < prefix; i++)
        {
            if (ids[ids.Length - prefix + i] != sequence[i])
            {
                return false;
            }
        }

        return true;
    }
}
