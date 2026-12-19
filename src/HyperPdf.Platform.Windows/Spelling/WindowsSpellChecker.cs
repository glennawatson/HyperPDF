// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using HyperPdf.Core.Spelling;

namespace HyperPdf.Platform.Windows.Spelling;

/// <summary>Checks spelling with Windows' own spell checker (ISpellChecker), in the reader's language or US English.</summary>
[DebuggerDisplay("WindowsSpellChecker: {Language}")]
public sealed unsafe class WindowsSpellChecker : ISpellChecker, IDisposable
{
    /// <summary>The IEnumSpellingError::Next and IEnumString::Next slot.</summary>
    internal const int NextSlot = 3;

    /// <summary>S_OK, which Next returns when it found something.</summary>
    internal const int Found = 0;

    /// <summary>The ISpellCheckerFactory::CreateSpellChecker slot.</summary>
    private const int CreateSpellCheckerSlot = 5;

    /// <summary>The ISpellChecker::Check slot.</summary>
    private const int CheckSlot = 4;

    /// <summary>The ISpellChecker::Suggest slot.</summary>
    private const int SuggestSlot = 5;

    /// <summary>The in-process server context, CLSCTX_INPROC_SERVER.</summary>
    private const uint InProcess = 1;

    /// <summary>The longest word checked; longer runs of letters are not words to check.</summary>
    private const int MaxStackWord = 128;

    /// <summary>The major version of Windows 8, which brought the spell checker.</summary>
    private const int WindowsEightMajor = 6;

    /// <summary>The minor version of Windows 8.</summary>
    private const int WindowsEightMinor = 2;

    /// <summary>The language used when the reader's own has no dictionary.</summary>
    private const string FallbackLanguage = "en-US";

    /// <summary>The spell checker factory's class, CLSID_SpellCheckerFactory.</summary>
    private static readonly Guid FactoryClass = new("7AB36653-1796-484B-BDFA-E74F1DB7C1DC");

    /// <summary>The spell checker factory's interface, IID_ISpellCheckerFactory.</summary>
    private static readonly Guid FactoryInterface = new("8E018A9D-2415-4677-BF08-794EA61F94BB");

    /// <summary>The ISpellChecker, or null when Windows has none for the language.</summary>
    private void* _checker;

    /// <summary>Initializes a new instance of the <see cref="WindowsSpellChecker"/> class for the reader's language.</summary>
    public WindowsSpellChecker()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(WindowsEightMajor, WindowsEightMinor))
        {
            return;
        }

        var factoryClass = FactoryClass;
        var factoryInterface = FactoryInterface;
        nint created = 0;
        if (NativeMethods.CoCreateInstance(&factoryClass, null, InProcess, &factoryInterface, (void**)&created) < 0)
        {
            return;
        }

        var factory = (void*)SpellCheckerCalls.Read(&created);
        if (factory is null)
        {
            return;
        }

        try
        {
            Language = SpellCheckerCalls.Supported(factory, CultureInfo.CurrentUICulture.Name) ? CultureInfo.CurrentUICulture.Name : FallbackLanguage;
            _checker = SpellCheckerCalls.Invoke(factory, CreateSpellCheckerSlot, Language);
        }
        finally
        {
            SpellCheckerCalls.Release(factory);
        }
    }

    /// <summary>Finalizes an instance of the <see cref="WindowsSpellChecker"/> class, releasing the checker if Dispose was not called.</summary>
    ~WindowsSpellChecker() => ReleaseChecker();

    /// <summary>Gets the dictionary's language, such as en-GB.</summary>
    public string Language { get; } = string.Empty;

    /// <inheritdoc/>
    public bool IsAvailable => _checker is not null;

    /// <inheritdoc/>
    public bool IsCorrect(ReadOnlySpan<char> word)
    {
        if (_checker is null || word.Length > MaxStackWord)
        {
            return true;
        }

        // Windows wants the word ending in a null character.
        Span<char> text = stackalloc char[MaxStackWord + 1];
        word.CopyTo(text);
        text[word.Length] = '\0';
        void* errors;
        fixed (char* value = text)
        {
            errors = SpellCheckerCalls.Invoke(_checker, CheckSlot, value);
        }

        if (errors is null)
        {
            return true;
        }

        try
        {
            void* error = null;
            var found = ((delegate* unmanaged[Stdcall]<void*, void**, int>)SpellCheckerCalls.Slot(errors, NextSlot))(errors, &error) == Found;
            SpellCheckerCalls.Release(error);
            return !found;
        }
        finally
        {
            SpellCheckerCalls.Release(errors);
        }
    }

    /// <inheritdoc/>
    public void Suggest(string word, List<string> suggestions)
    {
        ArgumentNullException.ThrowIfNull(word);
        ArgumentNullException.ThrowIfNull(suggestions);
        if (_checker is null)
        {
            return;
        }

        var strings = SpellCheckerCalls.Invoke(_checker, SuggestSlot, word);
        if (strings is null)
        {
            return;
        }

        try
        {
            SpellCheckerCalls.ReadStrings(strings, suggestions);
        }
        finally
        {
            SpellCheckerCalls.Release(strings);
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        ReleaseChecker();
        GC.SuppressFinalize(this);
    }

    /// <summary>Releases the checker once.</summary>
    private void ReleaseChecker()
    {
        SpellCheckerCalls.Release(_checker);
        _checker = null;
    }
}
