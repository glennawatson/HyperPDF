// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;
using HyperPdfLibrary.Document;
using HyperPdfLibrary.Structure.Tagged;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.Engine;

/// <summary>Lists and edits the tags of an open document through the library.</summary>
internal sealed class HyperPdfTagEditorService : ITagEditor
{
    /// <summary>The document owning this feature's resources.</summary>
    private readonly HyperPdfDocument _owner;

    /// <summary>Initializes a new instance of the <see cref="HyperPdfTagEditorService"/> class.</summary>
    /// <param name="owner">The owning document.</param>
    internal HyperPdfTagEditorService(HyperPdfDocument owner) => _owner = owner;

    /// <inheritdoc/>
    public IDocument Document => _owner;

    /// <inheritdoc/>
    public bool IsTagged
    {
        get
        {
            ObjectDisposedException.ThrowIf(_owner.IsDisposed, _owner);
            return PdfDocumentTagged.GetStructureTree(_owner.Document) is not null;
        }
    }

    /// <inheritdoc/>
    public List<DocumentTag> GetTags()
    {
        ObjectDisposedException.ThrowIf(_owner.IsDisposed, _owner);
        if (PdfDocumentTagged.GetStructureTree(_owner.Document) is not { } tree)
        {
            return [];
        }

        var tags = new List<DocumentTag>(tree.ElementCount);
        var pending = new Stack<PdfStructureElement>(tree.Roots.Count);
        for (var i = tree.Roots.Count - 1; i >= 0; i--)
        {
            pending.Push(tree.Roots[i]);
        }

        while (pending.TryPop(out var element))
        {
            tags.Add(TagEdits.ToTag(element));
            var kids = element.Kids;
            for (var i = kids.Count - 1; i >= 0; i--)
            {
                if (kids[i].Element is { } child)
                {
                    pending.Push(child);
                }
            }
        }

        return tags;
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<TagReadingRegion[]> ReadRegions(int pageIndex) => Signal.FromAsync(token => HyperPdfVisualReadingOrder.ReadAsync(_owner, pageIndex, token));

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<DocumentTagText[]> ReadTexts(int[] pages) => Signal.FromAsync(token => HyperPdfTagTexts.ReadAsync(_owner, pages, token));

    /// <inheritdoc/>
    public DocumentRoleMapping[] GetRoleMap()
    {
        ObjectDisposedException.ThrowIf(_owner.IsDisposed, _owner);
        var map = PdfDocumentStructureEditing.GetRoleMap(_owner.Document);
        var result = new DocumentRoleMapping[map.Length];
        for (var i = 0; i < result.Length; i++)
        {
            result[i] = new(map[i].Type, map[i].MapsTo);
        }

        return result;
    }

    /// <inheritdoc/>
    public string[] GetStandardTypes()
    {
        ObjectDisposedException.ThrowIf(_owner.IsDisposed, _owner);
        var is20 = _owner.Document.Objects.Version.StartsWith('2');
        return PdfStructureTypes.GetStandardNames(is20 ? PdfStructureTypes.Pdf20Namespace : PdfStructureTypes.Pdf17Namespace).ToArray();
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<DocumentEditResult> SetRoleMapping(string type, string mapsTo) =>
        Signal.FromAsync(token => HyperPdfDocumentEdits.RunAsync(
            _owner,
            new RoleStep(type, mapsTo),
            HyperPdfEditPrefetch.TagsAsync,
            static (document, step) => PdfDocumentStructureEditing.SetRoleMapping(document, step.Type, step.MapsTo),
            token).AsTask());

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<DocumentEditResult> RemoveRoleMapping(string type) =>
        Signal.FromAsync(token => HyperPdfDocumentEdits.RunAsync(
            _owner,
            new RoleStep(type, string.Empty),
            HyperPdfEditPrefetch.TagsAsync,
            static (document, step) => PdfDocumentStructureEditing.RemoveRoleMapping(document, step.Type),
            token).AsTask());

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public List<DocumentTagProblem> GetProblems(CancellationToken cancellationToken) =>
        HyperPdfAccessibility.GetTagProblems(_owner, cancellationToken);

    /// <inheritdoc/>
    public string[] GetTypeChoices(int id)
    {
        ObjectDisposedException.ThrowIf(_owner.IsDisposed, _owner);
        return TagEdits.Find(_owner.Document, id) is { } element ? PdfDocumentStructureEditing.GetTypeChoices(_owner.Document, element) : [];
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<DocumentEditResult> SetType(int id, string type) =>
        Signal.FromAsync(token => HyperPdfDocumentEdits.RunAsync(
            _owner,
            new TypeStep(id, type),
            HyperPdfEditPrefetch.TagsAsync,
            static (document, step) => PdfDocumentStructureEditing.SetType(document, TagEdits.Require(document, step.Id), step.Type),
            token).AsTask());

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<DocumentEditResult> SetText(int id, DocumentTagField field, string? text) =>
        Signal.FromAsync(token => HyperPdfDocumentEdits.RunAsync(
            _owner,
            new TextStep(id, field, text),
            HyperPdfEditPrefetch.TagsAsync,
            static (document, step) => PdfDocumentStructureEditing.SetText(document, TagEdits.Require(document, step.Id), TagEdits.Map(step.Field), step.Text),
            token).AsTask());

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<DocumentEditResult> SetTableScope(int id, DocumentTableScope scope) =>
        Signal.FromAsync(token => HyperPdfDocumentEdits.RunAsync(
            _owner,
            new ScopeStep(id, scope),
            HyperPdfEditPrefetch.TagsAsync,
            static (document, step) => PdfDocumentStructureEditing.SetTableScope(document, TagEdits.Require(document, step.Id), (PdfTableScope)step.Scope),
            token).AsTask());

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<DocumentEditResult> Move(int id, int offset) =>
        Signal.FromAsync(token => HyperPdfDocumentEdits.RunAsync(
            _owner,
            new MoveStep(id, offset),
            HyperPdfEditPrefetch.TagsAsync,
            static (document, step) =>
            {
                if (!PdfDocumentStructureEditing.Move(document, TagEdits.Require(document, step.Id), step.Offset))
                {
                    throw new InvalidOperationException("The tag is already at the end of its group.");
                }
            },
            token).AsTask());

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<DocumentEditResult> Nest(int id) =>
        Signal.FromAsync(token => HyperPdfDocumentEdits.RunAsync(
            _owner,
            new IdStep(id),
            HyperPdfEditPrefetch.TagsAsync,
            static (document, step) => PdfDocumentStructureEditing.Nest(document, TagEdits.Require(document, step.Id)),
            token).AsTask());

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<DocumentEditResult> SetCellSpans(int id, int rows, int columns) =>
        Signal.FromAsync(token => HyperPdfDocumentEdits.RunAsync(
            _owner,
            new SpanStep(id, rows, columns),
            HyperPdfEditPrefetch.TagsAsync,
            static (document, step) => PdfDocumentStructureEditing.SetCellSpans(document, TagEdits.Require(document, step.Id), step.Rows, step.Columns),
            token).AsTask());

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<DocumentEditResult> SetListNumbering(int id, string? numbering) =>
        Signal.FromAsync(token => HyperPdfDocumentEdits.RunAsync(
            _owner,
            new NumberingStep(id, numbering),
            HyperPdfEditPrefetch.TagsAsync,
            static (document, step) => PdfDocumentStructureEditing.SetListNumbering(document, TagEdits.Require(document, step.Id), step.Numbering),
            token).AsTask());

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<DocumentEditResult> SetPlacement(int id, string? placement) =>
        Signal.FromAsync(token => HyperPdfDocumentEdits.RunAsync(
            _owner,
            new PlacementStep(id, placement),
            HyperPdfEditPrefetch.TagsAsync,
            static (document, step) => PdfDocumentStructureEditing.SetPlacement(document, TagEdits.Require(document, step.Id), step.Placement),
            token).AsTask());

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<DocumentEditResult> MoveInto(int id, int newParentId) =>
        Signal.FromAsync(token => HyperPdfDocumentEdits.RunAsync(
            _owner,
            new MoveIntoStep(id, newParentId),
            HyperPdfEditPrefetch.TagsAsync,
            static (document, step) => PdfDocumentStructureEditing.MoveInto(document, TagEdits.Require(document, step.Id), TagEdits.Require(document, step.NewParentId)),
            token).AsTask());

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<DocumentEditResult> Unnest(int id) =>
        Signal.FromAsync(token => HyperPdfDocumentEdits.RunAsync(
            _owner,
            new IdStep(id),
            HyperPdfEditPrefetch.TagsAsync,
            static (document, step) => PdfDocumentStructureEditing.Unnest(document, TagEdits.Require(document, step.Id)),
            token).AsTask());

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<DocumentEditResult> Remove(int id) =>
        Signal.FromAsync(token => HyperPdfDocumentEdits.RunAsync(
            _owner,
            new IdStep(id),
            HyperPdfEditPrefetch.TagsAsync,
            static (document, step) => PdfDocumentStructureEditing.Remove(document, TagEdits.Require(document, step.Id)),
            token).AsTask());

    /// <summary>The arguments of an edit that names one tag.</summary>
    /// <param name="Id">The tag.</param>
    private readonly record struct IdStep(int Id);

    /// <summary>The arguments of a type change.</summary>
    /// <param name="Id">The tag.</param>
    /// <param name="Type">The new type.</param>
    private readonly record struct TypeStep(int Id, string Type);

    /// <summary>The arguments of a text change.</summary>
    /// <param name="Id">The tag.</param>
    /// <param name="Field">The text.</param>
    /// <param name="Text">The new text.</param>
    private readonly record struct TextStep(int Id, DocumentTagField Field, string? Text);

    /// <summary>The arguments of a role map change.</summary>
    /// <param name="Type">The custom type.</param>
    /// <param name="MapsTo">The standard type; empty for a removal.</param>
    private readonly record struct RoleStep(string Type, string MapsTo);

    /// <summary>The arguments of a span change.</summary>
    /// <param name="Id">The tag.</param>
    /// <param name="Rows">The rows it covers.</param>
    /// <param name="Columns">The columns it covers.</param>
    private readonly record struct SpanStep(int Id, int Rows, int Columns);

    /// <summary>The arguments of a list numbering change.</summary>
    /// <param name="Id">The tag.</param>
    /// <param name="Numbering">The new numbering.</param>
    private readonly record struct NumberingStep(int Id, string? Numbering);

    /// <summary>The arguments of a placement change.</summary>
    /// <param name="Id">The tag.</param>
    /// <param name="Placement">The new placement.</param>
    private readonly record struct PlacementStep(int Id, string? Placement);

    /// <summary>The arguments of a move into another tag.</summary>
    /// <param name="Id">The tag to move.</param>
    /// <param name="NewParentId">The tag that takes it in.</param>
    private readonly record struct MoveIntoStep(int Id, int NewParentId);

    /// <summary>The arguments of a scope change.</summary>
    /// <param name="Id">The tag.</param>
    /// <param name="Scope">The new scope.</param>
    private readonly record struct ScopeStep(int Id, DocumentTableScope Scope);

    /// <summary>The arguments of a move.</summary>
    /// <param name="Id">The tag.</param>
    /// <param name="Offset">The distance.</param>
    private readonly record struct MoveStep(int Id, int Offset);
}
