// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;
using BenchmarkDotNet.Attributes;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using HyperPdf.Core.Reading;
using HyperPdf.TestAssets;

namespace HyperPdf.Benchmarks;

/// <summary>
/// Measures working out reading order on a two-column article page: reading its characters, ordering them,
/// and flattening the result for Read Aloud. Allocations come from the EventPipe trace.
/// </summary>
public class ReadingOrderBenchmarks
{
    /// <summary>The article's pages.</summary>
    private const int Pages = 2;

    /// <summary>The characters, reused so only the library's allocations are measured.</summary>
    private readonly List<PageCharacter> _characters = [];

    /// <summary>The repeated margins.</summary>
    private readonly HashSet<string> _repeated = [with(StringComparer.Ordinal)];

    /// <summary>The page analysis buffers retained for the benchmark's document.</summary>
    private readonly ReadingOrderWorkspace _workspace = new();

    /// <summary>The tagged document's characters.</summary>
    private readonly List<PageCharacter> _taggedCharacters = [];

    /// <summary>The tagged document's blocks, reused.</summary>
    private readonly List<TaggedBlock> _taggedBlocks = [];

    /// <summary>The document.</summary>
    private BenchmarkPdfDocument _document = null!;

    /// <summary>The document as a character source.</summary>
    private ITextLayoutSource _source = null!;

    /// <summary>The first page's size.</summary>
    private PageSize _size;

    /// <summary>The first page in reading order.</summary>
    private ReadingPage _page = null!;

    /// <summary>A tagged document, read through its structure tree.</summary>
    private BenchmarkPdfDocument _tagged = null!;

    /// <summary>Opens a two-page article and reads its first page's characters.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _document = new(TestPdf.CreateArticle(Pages));
        _source = HyperPdf.Core.Documents.DocumentFeature<ITextLayoutSource>.Cast(_document.Document)!;
        _size = _document.Document.GetPageSizes()[0];
        _source.GetCharacters(0, _characters);
        _page = ReadingOrder.Analyze(0, _size, CollectionsMarshal.AsSpan(_characters), _repeated, _workspace);
        _tagged = new(TestPdf.CreateTagged());
        HyperPdf.Core.Documents.DocumentFeature<ITextLayoutSource>.Cast(_tagged.Document)!.GetCharacters(0, _taggedCharacters);
        _ = HyperPdf.Core.Documents.DocumentFeature<ITaggedStructureSource>.Cast(_tagged.Document)!.GetTaggedBlocks(0, _taggedBlocks);
    }

    /// <summary>Closes the document.</summary>
    [GlobalCleanup]
    public void Cleanup()
    {
        _document.Dispose();
        _tagged.Dispose();
    }

    /// <summary>Reads a page's characters and their positions.</summary>
    /// <returns>The character count.</returns>
    [Benchmark]
    public int ReadCharacters()
    {
        _characters.Clear();
        _source.GetCharacters(0, _characters);
        return _characters.Count;
    }

    /// <summary>Works out the page's reading order.</summary>
    /// <returns>The block count.</returns>
    [Benchmark]
    public int Analyze() => ReadingOrder.Analyze(0, _size, CollectionsMarshal.AsSpan(_characters), _repeated, _workspace).Blocks.Length;

    /// <summary>Skips line analysis when a page has no text.</summary>
    /// <returns>The block count.</returns>
    [Benchmark]
    public int AnalyzeEmpty() => ReadingOrder.Analyze(0, _size, [], _repeated, _workspace).Blocks.Length;

    /// <summary>Joins the page's blocks into text for Read Aloud.</summary>
    /// <returns>The text length.</returns>
    [Benchmark]
    public int Flatten() => ReadingDocument.Flatten(_page, out _).Length;

    /// <summary>Reads a tagged page's structure tree into blocks.</summary>
    /// <returns>The number of blocks.</returns>
    [Benchmark]
    public int ReadTags()
    {
        _taggedBlocks.Clear();
        _ = HyperPdf.Core.Documents.DocumentFeature<ITaggedStructureSource>.Cast(_tagged.Document)!.GetTaggedBlocks(0, _taggedBlocks);
        return _taggedBlocks.Count;
    }

    /// <summary>Builds a tagged page's reading blocks from its structure.</summary>
    /// <returns>The number of blocks.</returns>
    [Benchmark]
    public int FromStructure() => ReadingOrder.FromStructure(0, CollectionsMarshal.AsSpan(_taggedCharacters), CollectionsMarshal.AsSpan(_taggedBlocks), _workspace).Blocks.Length;

    /// <summary>Skips tagged block work when a page has no text.</summary>
    /// <returns>The block count.</returns>
    [Benchmark]
    public int FromEmptyStructure() => ReadingOrder.FromStructure(0, [], CollectionsMarshal.AsSpan(_taggedBlocks), _workspace).Blocks.Length;
}
