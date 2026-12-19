// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Platform.MacOS.Spelling;

/// <summary>Reads lists of text from macOS.</summary>
internal static class MacStringLists
{
    /// <summary>The most suggestions offered.</summary>
    private const int MaxSuggestions = 5;

    /// <summary>Reads up to the most suggestions offered from an NSArray of NSString.</summary>
    /// <param name="array">The array.</param>
    /// <param name="output">The list the strings are added to.</param>
    internal static void ReadStrings(nint array, List<string> output)
    {
        var count = (int)Math.Min(NativeMethods.SendCount(array, NativeMethods.Selector("count")), (nuint)MaxSuggestions);
        var objectAt = NativeMethods.Selector("objectAtIndex:");
        for (var i = 0; i < count; i++)
        {
            output.Add(Foundation.ReadString(NativeMethods.SendIndex(array, objectAt, (nuint)i)));
        }
    }
}
