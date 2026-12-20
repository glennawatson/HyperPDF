// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using BenchmarkDotNet.Attributes;
using HyperPdf.Core.Reading;
using HyperPdf.ViewModels;
using HyperPdf.ViewModels.Dialogs;
using HyperPdf.ViewModels.Finding;
using HyperPdf.ViewModels.FormFilling;
using HyperPdf.ViewModels.Markup;
using HyperPdf.ViewModels.Tests;

namespace HyperPdf.Benchmarks;

/// <summary>Measures what each letter costs while the reader types: checking a comment's spelling, and finding an open document by name.</summary>
public class TypingHelpBenchmarks
{
    /// <summary>The documents open.</summary>
    private const int Tabs = 100;

    /// <summary>A comment with one word misspelled.</summary>
    private const string Comment = "please recieve the signed form";

    /// <summary>The comment with a letter more.</summary>
    private const string CommentWithALetterMore = "please recieve the signed form a";

    /// <summary>The misspelled words found, kept between letters as the view model keeps them.</summary>
    private readonly List<TextRange> _found = [];

    /// <summary>The services.</summary>
    private TestServices _services = null!;

    /// <summary>The viewer.</summary>
    private MainViewModel _main = null!;

    /// <summary>The form of the document shown, which knows the spell checker.</summary>
    private FormsViewModel _forms = null!;

    /// <summary>The check of the comment before the letter.</summary>
    private SpellingCheck _checked = null!;

    /// <summary>The finder of open documents.</summary>
    private TabFinderViewModel _finder = null!;

    /// <summary>Whether the longer words are typed.</summary>
    private bool _isLonger;

    /// <summary>Opens the documents.</summary>
    /// <returns>A task.</returns>
    [GlobalSetup]
    public async Task SetupAsync()
    {
        _services = new();
        _main = new(_services.Services);
        var paths = new string[Tabs];
        for (var i = 0; i < Tabs; i++)
        {
            paths[i] = _services.CreateDocument($"report-{i}.pdf", 1);
        }

        await TestServices.OpenAndWaitAsync(_main, paths);
        _forms = _main.SelectedTab!.Forms;
        _checked = SpellingChecks.Of(_forms, Comment, SpellingCheck.None, _found);
        _finder = new(_main.Tabs, _main.SelectedTab);
    }

    /// <summary>Closes the documents.</summary>
    [GlobalCleanup]
    public void Cleanup()
    {
        _finder.Dispose();
        _main.Dispose();
        _services.Dispose();
    }

    /// <summary>Checks a comment after one letter more, with the misspelled word as it was.</summary>
    /// <returns>The words misspelled.</returns>
    [Benchmark]
    public int CheckSpellingAfterALetter() => SpellingChecks.Of(_forms, CommentWithALetterMore, _checked, _found).Misspelled.Length;

    /// <summary>Finds an open document after one letter more.</summary>
    /// <returns>The documents found.</returns>
    [Benchmark]
    public int FindOpenDocumentAfterALetter()
    {
        _isLonger = !_isLonger;
        _finder.Query = _isLonger ? "report-9" : "report-";
        return _finder.Found.Count;
    }

    /// <summary>Makes the menu of a document's tab, as a right click does.</summary>
    /// <returns>The entries.</returns>
    [Benchmark]
    public int MakeTabMenu() => TabContextMenus.ForTab(_main, _main.Tabs[0]).Length;
}
