// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using HyperPresentation.Core.Platform;

namespace HyperPdf.Platform.Cups;

/// <summary>
/// Entry points of libcups (<c>cups/cups.h</c>), Apache-2.0. The library goes by a different file name on Linux and macOS,
/// which one import name cannot cover, so it is loaded once from the first name that loads and called through its exports.
/// </summary>
internal static unsafe class NativeMethods
{
    /// <summary>The file names libcups goes by: the macOS system copy, or the Linux library and its development link.</summary>
    private static readonly string[] Candidates = OperatingSystem.IsMacOS() ? ["/usr/lib/libcups.2.dylib", "libcups.2.dylib"] : ["libcups.so.2", "libcups.so"];

    /// <summary>The loaded library, kept for the life of the process, or 0 when none of the names loads.</summary>
    private static readonly nint Handle = NativeLibraries.TryLoad(Candidates, out var handle) ? handle : 0;

    /// <summary>The address of <c>cupsGetDests2</c>, or 0.</summary>
    private static readonly nint GetDests2 = Export("cupsGetDests2");

    /// <summary>The address of <c>cupsFreeDests</c>, or 0.</summary>
    private static readonly nint FreeDests = Export("cupsFreeDests");

    /// <summary>The address of <c>cupsPrintFile2</c>, or 0.</summary>
    private static readonly nint PrintFile2 = Export("cupsPrintFile2");

    /// <summary>The address of <c>cupsLastErrorString</c>, or 0.</summary>
    private static readonly nint LastErrorString = Export("cupsLastErrorString");

    /// <summary>Gets a value indicating whether libcups loaded with every entry point used here.</summary>
    internal static bool IsLoaded => GetDests2 != 0 && FreeDests != 0 && PrintFile2 != 0 && LastErrorString != 0;

    /// <summary>Native <c>cupsGetDests2</c>.</summary>
    /// <param name="http">The connection, or 0 for the default server.</param>
    /// <param name="destinations">Receives the destinations, freed with <see cref="CupsFreeDests"/>.</param>
    /// <returns>The number of destinations.</returns>
    internal static int CupsGetDests2(nint http, out nint destinations)
    {
        nint found = 0;
        var count = ((delegate* unmanaged<nint, nint*, int>)GetDests2)(http, &found);
        destinations = found;
        return count;
    }

    /// <summary>Native <c>cupsFreeDests</c>.</summary>
    /// <param name="count">The number of destinations.</param>
    /// <param name="destinations">The destinations.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void CupsFreeDests(int count, nint destinations) => ((delegate* unmanaged<int, nint, void>)FreeDests)(count, destinations);

    /// <summary>Native <c>cupsPrintFile2</c>.</summary>
    /// <param name="http">The connection, or 0 for the default server.</param>
    /// <param name="name">The UTF-8 queue name.</param>
    /// <param name="fileName">The UTF-8 file path.</param>
    /// <param name="title">The UTF-8 job title.</param>
    /// <param name="optionCount">The number of options.</param>
    /// <param name="options">The options.</param>
    /// <returns>The job id, or 0 on failure.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int CupsPrintFile2(nint http, byte* name, byte* fileName, byte* title, int optionCount, CupsOption* options) =>
        ((delegate* unmanaged<nint, byte*, byte*, byte*, int, CupsOption*, int>)PrintFile2)(http, name, fileName, title, optionCount, options);

    /// <summary>Native <c>cupsLastErrorString</c>.</summary>
    /// <returns>The UTF-8 message of the last error.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static nint CupsLastErrorString() => ((delegate* unmanaged<nint>)LastErrorString)();

    /// <summary>Finds an entry point of the loaded library.</summary>
    /// <param name="name">The entry point's name.</param>
    /// <returns>Its address, or 0 when the library did not load or lacks it.</returns>
    private static nint Export(string name) => Handle != 0 && NativeLibrary.TryGetExport(Handle, name, out var address) ? address : 0;
}
