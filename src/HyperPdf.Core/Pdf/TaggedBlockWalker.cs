// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Reading;
using HyperPdfLibrary.Structure.Tagged;

namespace HyperPdf.Engine;

/// <summary>
/// Turns a page's tagged reading nodes into <see cref="TaggedBlock"/> values: grouping
/// elements are walked into, every other element becomes one block of the characters of its content and its
/// descendants', and an element with no characters and no replacement text is dropped.
/// </summary>
[DebuggerDisplay("TaggedBlockWalker: {Blocks.Count} blocks")]
internal sealed class TaggedBlockWalker
{
    /// <summary>The code of a grouping type.</summary>
    internal const byte Grouping = 0xFF;

    /// <summary>The code of a type with no reading kind of its own, read as a paragraph unless it has child elements.</summary>
    internal const byte Unlisted = 0xFE;

    /// <summary>The blocks list a walker holds between walks; nothing is ever added to it.</summary>
    private static readonly List<TaggedBlock> NoBlocks = [];

    /// <summary>The glyph indices of the block being built.</summary>
    private readonly List<int> _glyphs = [];

    /// <summary>The character indices of the block being built.</summary>
    private readonly List<int> _characters = [];

    /// <summary>Each glyph's characters.</summary>
    private GlyphCharacters[] _map = [];

    /// <summary>The document's language, which a block reports only when its own differs.</summary>
    private string? _documentLanguage;

    /// <summary>Gets the blocks, in logical order.</summary>
    internal List<TaggedBlock> Blocks { get; private set; } = NoBlocks;

    /// <summary>Gets how many characters the blocks cover.</summary>
    internal int Covered { get; private set; }

    /// <summary>Starts a walk, so one walker and its index buffers serve every page a thread reads.</summary>
    /// <param name="map">Each glyph's characters.</param>
    /// <param name="blocks">Receives the blocks, in logical order.</param>
    /// <param name="documentLanguage">The document's language, or <see langword="null"/>, which a block only reports when it differs.</param>
    internal void Begin(GlyphCharacters[] map, List<TaggedBlock> blocks, string? documentLanguage)
    {
        _map = map;
        Blocks = blocks;
        _documentLanguage = documentLanguage;
        Covered = 0;
    }

    /// <summary>Ends a walk, letting go of the page's map and the output list.</summary>
    internal void End()
    {
        _map = [];
        _documentLanguage = null;
        Blocks = NoBlocks;
        _glyphs.Clear();
        _characters.Clear();
    }

    /// <summary>Visits a node: a grouping one is walked into, any other becomes a block.</summary>
    /// <param name="node">The node.</param>
    internal void Visit(PdfSemanticNode node)
    {
        if (node.Role == PdfSemanticRole.Content)
        {
            return;
        }

        var code = TaggedBlocks.CodeOf((int)(node.Element?.Type ?? PdfStructureType.Unknown));
        if (code == Grouping || (code == Unlisted && TaggedBlocks.HasElementChildren(node)))
        {
            // An indexed walk reads the children without making an enumerator for each node.
            var children = node.Children;
            for (var i = 0; i < children.Count; i++)
            {
                Visit(children[i]);
            }

            return;
        }

        var kind = code == Unlisted ? ReadingBlockKind.Paragraph : (ReadingBlockKind)code;
        AddBlock(node, kind);
    }

    /// <summary>Makes a block from a node and everything inside it.</summary>
    /// <param name="node">The node.</param>
    /// <param name="kind">What it reads as.</param>
    private void AddBlock(PdfSemanticNode node, ReadingBlockKind kind)
    {
        _glyphs.Clear();
        node.CollectItems(_glyphs);
        var characters = _characters;
        characters.Clear();
        foreach (var glyph in _glyphs)
        {
            TaggedCharacterMap.Append(_map, glyph, characters);
        }

        var replacement = node.ActualText ?? (kind == ReadingBlockKind.Figure ? node.AlternateText : null);
        if (characters.Count == 0 && replacement is null)
        {
            return;
        }

        Covered += characters.Count;
        Blocks.Add(new(kind, node.Element?.HeadingLevel ?? 0, [.. characters], replacement)
        {
            Row = TaggedBlocks.Place(kind, node.Row),
            Column = TaggedBlocks.Place(kind, node.Column),
            Language = LanguageChange(node),
        });
    }

    /// <summary>Gets the language a node asks for when it differs from the one it sits in.</summary>
    /// <param name="node">The node.</param>
    /// <returns>The language, or <see langword="null"/> when it keeps the surrounding language.</returns>
    private string? LanguageChange(PdfSemanticNode node)
    {
        var own = node.Language;
        var around = node.Parent?.Language ?? _documentLanguage;
        return own is not null && !string.Equals(own, around, StringComparison.OrdinalIgnoreCase) ? own : null;
    }
}
