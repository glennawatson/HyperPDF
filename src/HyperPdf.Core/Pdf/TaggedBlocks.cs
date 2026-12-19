// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Reading;
using HyperPdfLibrary.Structure.Tagged;

namespace HyperPdf.Engine;

/// <summary>Reads the blocks of a tagged page.</summary>
internal static class TaggedBlocks
{
    /// <summary>The number of structure types.</summary>
    private const int TypeCount = (int)PdfStructureType.Artifact + 1;

    /// <summary>
    /// How each structure type reads (ISO 32000-2, 14.8.4), indexed by <see cref="PdfStructureType"/>: grouping elements
    /// (document parts, sections, lists, tables, forms) are walked into, <see cref="TaggedBlockWalker.Unlisted"/> elements have no
    /// reading kind of their own, and every other element is a block of one <see cref="ReadingBlockKind"/>.
    /// </summary>
    private static readonly byte[] Codes = BuildCodes();

    /// <summary>Gets how a structure type reads.</summary>
    /// <param name="type">The type's number.</param>
    /// <returns>Its code.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    internal static byte CodeOf(int type) => (uint)type < (uint)Codes.Length ? Codes[type] : TaggedBlockWalker.Unlisted;

    /// <summary>Determines whether the reading order visits the node's children individually.</summary>
    /// <param name="node">The tagged content node.</param>
    /// <returns>Whether the node is a group.</returns>
    internal static bool IsGroup(PdfSemanticNode node)
    {
        var code = CodeOf((int)(node.Element?.Type ?? PdfStructureType.Unknown));
        return code == TaggedBlockWalker.Grouping || (code == TaggedBlockWalker.Unlisted && HasElementChildren(node));
    }

    /// <summary>Determines whether a node has child elements rather than only content.</summary>
    /// <param name="node">The node.</param>
    /// <returns><see langword="true"/> when it has.</returns>
    internal static bool HasElementChildren(PdfSemanticNode node)
    {
        var children = node.Children;
        for (var i = 0; i < children.Count; i++)
        {
            if (children[i].Role != PdfSemanticRole.Content)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets a table cell's row or column as a position counted from 1.</summary>
    /// <param name="kind">What the block reads as.</param>
    /// <param name="index">The node's row or column, from zero, or -1 when it has none.</param>
    /// <returns>The position; zero for a block that is not a table cell.</returns>
    internal static int Place(ReadingBlockKind kind, int index) => kind == ReadingBlockKind.TableCell && index >= 0 ? index + 1 : 0;

    /// <summary>Builds the reading code of every structure type.</summary>
    /// <returns>The codes.</returns>
    private static byte[] BuildCodes()
    {
        var codes = new byte[TypeCount];
        Array.Fill(codes, TaggedBlockWalker.Unlisted);
        Assign(codes, TaggedBlockWalker.Grouping, PdfStructureType.Document, PdfStructureType.DocumentFragment, PdfStructureType.Part, PdfStructureType.Article, PdfStructureType.Section);
        Assign(codes, TaggedBlockWalker.Grouping, PdfStructureType.Division, PdfStructureType.Aside, PdfStructureType.NonStructural, PdfStructureType.Private, PdfStructureType.Form);
        Assign(codes, TaggedBlockWalker.Grouping, PdfStructureType.TableOfContents, PdfStructureType.Index, PdfStructureType.List, PdfStructureType.Table);
        Assign(codes, TaggedBlockWalker.Grouping, PdfStructureType.TableRow, PdfStructureType.TableHead, PdfStructureType.TableBody, PdfStructureType.TableFoot);
        Assign(codes, (byte)ReadingBlockKind.Heading, PdfStructureType.Heading, PdfStructureType.Heading1, PdfStructureType.Heading2, PdfStructureType.Heading3);
        Assign(codes, (byte)ReadingBlockKind.Heading, PdfStructureType.Heading4, PdfStructureType.Heading5, PdfStructureType.Heading6, PdfStructureType.Title);
        Assign(codes, (byte)ReadingBlockKind.ListItem, PdfStructureType.ListItem, PdfStructureType.Label, PdfStructureType.ListBody);
        Assign(codes, (byte)ReadingBlockKind.Caption, PdfStructureType.Caption);
        Assign(codes, (byte)ReadingBlockKind.TableCell, PdfStructureType.TableHeaderCell, PdfStructureType.TableDataCell);
        Assign(codes, (byte)ReadingBlockKind.Footnote, PdfStructureType.Note, PdfStructureType.FootnoteOrEndnote);
        Assign(codes, (byte)ReadingBlockKind.Figure, PdfStructureType.Figure, PdfStructureType.Formula);
        Assign(codes, (byte)ReadingBlockKind.Paragraph, PdfStructureType.BlockQuote, PdfStructureType.TableOfContentsItem, PdfStructureType.Paragraph);
        Assign(codes, (byte)ReadingBlockKind.Paragraph, PdfStructureType.Span, PdfStructureType.Quote, PdfStructureType.Reference, PdfStructureType.Code);
        Assign(codes, (byte)ReadingBlockKind.Paragraph, PdfStructureType.Link, PdfStructureType.Annotation, PdfStructureType.Emphasis, PdfStructureType.Strong);
        Assign(codes, (byte)ReadingBlockKind.Paragraph, PdfStructureType.Subdivision);
        return codes;
    }

    /// <summary>Gives several structure types one code.</summary>
    /// <param name="codes">The codes.</param>
    /// <param name="code">The code.</param>
    /// <param name="types">The structure types.</param>
    private static void Assign(byte[] codes, byte code, params ReadOnlySpan<PdfStructureType> types)
    {
        foreach (var type in types)
        {
            codes[(int)type] = code;
        }
    }
}
