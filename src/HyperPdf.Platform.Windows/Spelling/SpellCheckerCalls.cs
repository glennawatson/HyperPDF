// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;

namespace HyperPdf.Platform.Windows.Spelling;

/// <summary>Calls the system's spell checker and reads its answers.</summary>
internal static unsafe class SpellCheckerCalls
{
    /// <summary>The IUnknown::Release slot.</summary>
    private const int ReleaseSlot = 2;

    /// <summary>The ISpellCheckerFactory::IsSupported slot.</summary>
    private const int IsSupportedSlot = 4;

    /// <summary>The most suggestions offered.</summary>
    private const int MaxSuggestions = 5;

    /// <summary>The in-process server context, CLSCTX_INPROC_SERVER.</summary>
    private const uint InProcess = 1;

    /// <summary>The spell checker factory's class, CLSID_SpellCheckerFactory.</summary>
    private static readonly Guid FactoryClass = new("7AB36653-1796-484B-BDFA-E74F1DB7C1DC");

    /// <summary>The spell checker factory's interface, IID_ISpellCheckerFactory.</summary>
    private static readonly Guid FactoryInterface = new("8E018A9D-2415-4677-BF08-794EA61F94BB");

    /// <summary>Makes the system's spell checker factory.</summary>
    /// <returns>The factory, or null when Windows has none.</returns>
    internal static void* CreateFactory()
    {
        var factoryClass = FactoryClass;
        var factoryInterface = FactoryInterface;
        nint created = 0;
        return NativeMethods.CoCreateInstance(&factoryClass, null, InProcess, &factoryInterface, (void**)&created) < 0 ? null : (void*)Read(&created);
    }

    /// <summary>Gets a function from an object's interface table.</summary>
    /// <param name="instance">The object.</param>
    /// <param name="slot">The slot.</param>
    /// <returns>The function.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    internal static void* Slot(void* instance, int slot) => (*(void***)instance)[slot];

    /// <summary>Releases a COM object.</summary>
    /// <param name="instance">The object, or null.</param>
    internal static void Release(void* instance)
    {
        if (instance is not null)
        {
            _ = ((delegate* unmanaged[Stdcall]<void*, uint>)Slot(instance, ReleaseSlot))(instance);
        }
    }

    /// <summary>Calls a method that takes a string and hands back an object.</summary>
    /// <param name="instance">The object called.</param>
    /// <param name="slot">The method's slot.</param>
    /// <param name="text">The string.</param>
    /// <returns>The object handed back, or null on failure.</returns>
    internal static void* Invoke(void* instance, int slot, string text)
    {
        fixed (char* value = text)
        {
            return Invoke(instance, slot, value);
        }
    }

    /// <summary>Calls a method that takes a null-terminated string and hands back an object.</summary>
    /// <param name="instance">The object called.</param>
    /// <param name="slot">The method's slot.</param>
    /// <param name="text">The null-terminated string.</param>
    /// <returns>The object handed back, or null on failure.</returns>
    internal static void* Invoke(void* instance, int slot, char* text)
    {
        nint result = 0;
        return ((delegate* unmanaged[Stdcall]<void*, char*, nint*, int>)Slot(instance, slot))(instance, text, &result) < 0 ? null : (void*)Read(&result);
    }

    /// <summary>Reads a value a native call wrote.</summary>
    /// <typeparam name="T">The value's type.</typeparam>
    /// <param name="value">Where it was written.</param>
    /// <returns>The value.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    internal static T Read<T>(T* value)
        where T : unmanaged => *value;

    /// <summary>Determines whether Windows has a dictionary for a language.</summary>
    /// <param name="factory">The spell checker factory.</param>
    /// <param name="language">The language tag.</param>
    /// <returns><see langword="true"/> when supported.</returns>
    internal static bool Supported(void* factory, string language)
    {
        var supported = 0;
        fixed (char* tag = language)
        {
            return ((delegate* unmanaged[Stdcall]<void*, char*, int*, int>)Slot(factory, IsSupportedSlot))(factory, tag, &supported) >= 0 && Read(&supported) != 0;
        }
    }

    /// <summary>Reads up to the most suggestions offered from an IEnumString, freeing each string.</summary>
    /// <param name="strings">The enumeration.</param>
    /// <param name="output">The list the strings are added to.</param>
    internal static void ReadStrings(void* strings, List<string> output)
    {
        for (var read = 0; read < MaxSuggestions; read++)
        {
            char* value = null;
            uint fetched = 0;
            if (((delegate* unmanaged[Stdcall]<void*, uint, char**, uint*, int>)Slot(strings, WindowsSpellChecker.NextSlot))(strings, 1, &value, &fetched) != WindowsSpellChecker.Found
                || Read(&fetched) == 0)
            {
                break;
            }

            output.Add(new(value));
            Marshal.FreeCoTaskMem((nint)value);
        }
    }
}
