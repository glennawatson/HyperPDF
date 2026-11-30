// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;
using HyperPdfLibrary.Document;
using HyperPdfLibrary.Filters;
using HyperPdfLibrary.Objects;

namespace HyperPdfLibrary.Editing;

/// <summary>
/// Rewrites a document's page tree with the pages in a new order: one root node whose /Kids list the pages, or, above
/// <see cref="FanOut"/> pages, a balanced tree of nodes with at most that many kids each. Old intermediate nodes are
/// deleted, so attributes a page inherited from them (/Resources, /MediaBox, /CropBox, /Rotate) are pushed down onto the
/// page first; when the root itself carries such attributes they are pushed down to every page and removed from it.
/// Pages that already sit under their new parent with nothing to push down are left untouched, so reordering a flat tree
/// only rewrites the root.
/// </summary>
internal static class PdfPageTreeWriter
{
    /// <summary>The most kids a node holds, which keeps the tree shallow while each node stays small.</summary>
    internal const int FanOut = 64;

    /// <summary>Gets the attributes a page inherits from the page tree.</summary>
    internal static ReadOnlySpan<KnownName> InheritableKeys => [KnownName.Resources, KnownName.MediaBox, KnownName.CropBox, KnownName.Rotate];

    /// <summary>Writes the page tree.</summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="store">The document's objects.</param>
    /// <param name="slots">The pages in their new order.</param>
    /// <returns>
    /// The entries of the pages as the written tree holds them, none inheriting anything, so the tree need not be read again;
    /// <see langword="null"/> when a kid is not a page dictionary, which leaves the reading to the page tree reader.
    /// </returns>
    internal static PdfPageEntry[]? Write(PdfEditTransaction transaction, PdfObjectStore store, ReadOnlySpan<PdfPageSlot> slots)
    {
        var entries = new PdfPageEntry[slots.Length];
        var rootValue = store.Catalog.GetRaw(KnownName.Pages);
        var rootId = rootValue.AsReference();
        var oldRoot = StoreReading.Resolve(store, rootValue).AsDictionary();
        using var walk = NodeWalk.Rent(store);
        CollectNodes(store, oldRoot, rootId, walk);
        if (!rootId.IsValid)
        {
            // A direct root cannot be named by /Parent; it becomes an object of its own.
            rootId = transaction.Add(default);
            var catalog = store.Catalog.Clone();
            catalog.Set(KnownName.Pages, PdfValue.FromReference(rootId));
            ReplaceCatalog(transaction, store, catalog);
        }

        var root = oldRoot?.Clone() ?? new PdfDictionary(store);
        var pushFromRoot = HasInheritable(root);

        // Old nodes that pass nothing down can be taken by new nodes, so the pages under them keep their /Parent.
        var kids = WriteKids(transaction, store, slots, new(rootId, pushFromRoot, walk.CarryAttributes ? null : walk), entries);
        root.Set(KnownName.Type, PdfValue.FromName(KnownName.Pages));
        root.Set(KnownName.Kids, PdfValue.FromArray(kids));
        root.Set(KnownName.Count, PdfValue.FromInteger(slots.Length));
        _ = root.Remove(KnownName.Parent);
        if (pushFromRoot)
        {
            foreach (var key in InheritableKeys)
            {
                _ = root.Remove(key);
            }
        }

        transaction.Replace(rootId, PdfValue.FromDictionary(root));
        DeleteUntaken(transaction, walk);
        return AllPages(entries) ? entries : null;
    }

    /// <summary>
    /// Writes the /Kids of a node: the pages themselves when they fit in <see cref="FanOut"/>, otherwise intermediate nodes
    /// that each hold a run of pages, nested until every node has at most <see cref="FanOut"/> kids.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="store">The document's objects.</param>
    /// <param name="slots">The pages below the node, in order.</param>
    /// <param name="level">The node whose kids these are, whether the root's attributes are pushed down, and the old nodes that may be taken.</param>
    /// <param name="entries">Receives the entry of each page, in the order of <paramref name="slots"/>; a kid that is not a page dictionary is left empty.</param>
    /// <returns>The kids.</returns>
    internal static PdfArray WriteKids(PdfEditTransaction transaction, PdfObjectStore store, ReadOnlySpan<PdfPageSlot> slots, in TreeLevel level, Span<PdfPageEntry> entries)
    {
        var kids = new PdfArray(store, Math.Min(slots.Length, FanOut));
        if (slots.Length <= FanOut)
        {
            WritePages(transaction, store, slots, level, entries, kids);
            return kids;
        }

        var capacity = ChildCapacity(slots.Length);
        for (var start = 0; start < slots.Length; start += capacity)
        {
            var part = slots.Slice(start, Math.Min(capacity, slots.Length - start));
            kids.Add(PdfValue.FromReference(WriteNode(transaction, store, part, level, entries.Slice(start, part.Length))));
        }

        return kids;
    }

    /// <summary>Gets how many pages each child of a node holds: the smallest power of the fan-out whose full node covers the pages.</summary>
    /// <param name="pageCount">The pages below the node.</param>
    /// <returns>The pages per child.</returns>
    internal static int ChildCapacity(int pageCount)
    {
        long capacity = FanOut;
        while (capacity * FanOut < pageCount)
        {
            capacity *= FanOut;
        }

        return (int)capacity;
    }

    /// <summary>Replaces the catalog object and makes the store read it again.</summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="store">The document's objects.</param>
    /// <param name="catalog">The new catalog.</param>
    internal static void ReplaceCatalog(PdfEditTransaction transaction, PdfObjectStore store, PdfDictionary catalog)
    {
        var id = store.Trailer.GetRaw(KnownName.Root).AsReference();
        if (id.IsValid)
        {
            transaction.Replace(id, PdfValue.FromDictionary(catalog));
        }
        else
        {
            transaction.SetTrailerEntry(KnownName.Root, PdfValue.FromReference(transaction.Add(PdfValue.FromDictionary(catalog))));
        }

        lock (store.Gate)
        {
            StoreTransactions.RefreshCatalogLocked(store);
        }
    }

    /// <summary>Determines whether a node carries any inheritable attribute.</summary>
    /// <param name="node">The node.</param>
    /// <returns><see langword="true"/> when it does.</returns>
    internal static bool HasInheritable(PdfDictionary node)
    {
        foreach (var key in InheritableKeys)
        {
            if (node.ContainsKey(key))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Points a page at the root, pushing down what it inherited, when needed.</summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="store">The document's objects.</param>
    /// <param name="kid">The page's /Kids entry.</param>
    /// <param name="rootId">The root node.</param>
    /// <param name="pushFromRoot">Whether the root's own attributes are being pushed down.</param>
    /// <param name="isPage">Set when the kid is a page dictionary.</param>
    /// <returns>The page's new /Kids entry.</returns>
    private static PdfValue WritePage(PdfEditTransaction transaction, PdfObjectStore store, PdfValue kid, PdfObjectId rootId, bool pushFromRoot, out bool isPage)
    {
        var page = StoreReading.Resolve(store, kid).AsDictionary();
        isPage = page is not null;
        if (page is null)
        {
            return kid;
        }

        var parent = page.GetRaw(KnownName.Parent).AsReference();
        if (parent.IsValid && parent.Number == rootId.Number && !pushFromRoot)
        {
            return kid;
        }

        var copy = page.Clone();
        foreach (var key in InheritableKeys)
        {
            if (!copy.ContainsKey(key) && FindInherited(page, key) is { IsNull: false } inherited)
            {
                copy.Set(key, inherited);
            }
        }

        copy.Set(KnownName.Parent, PdfValue.FromReference(rootId));
        var id = kid.AsReference();
        if (!id.IsValid)
        {
            return PdfValue.FromDictionary(copy);
        }

        transaction.Replace(id, PdfValue.FromDictionary(copy));
        return kid;
    }

    /// <summary>Finds an attribute on the nearest ancestor that has it.</summary>
    /// <param name="page">The page.</param>
    /// <param name="key">The key.</param>
    /// <returns>The raw value, or null when no ancestor has it.</returns>
    private static PdfValue FindInherited(PdfDictionary page, KnownName key)
    {
        // The depth limit ends a /Parent chain that loops, so no set of the nodes passed is needed; a loop only repeats nodes
        // already asked, which gives the same answer.
        var node = page.GetDictionary(KnownName.Parent);
        for (var depth = 0; node is not null && depth < PdfLimits.MaxPageTreeDepth && !ReferenceEquals(node, page); depth++)
        {
            var value = node.GetRaw(key);
            if (!value.IsNull)
            {
                return value;
            }

            node = node.GetDictionary(KnownName.Parent);
        }

        return default;
    }

    /// <summary>Collects the intermediate page tree nodes below the root, which the flat tree no longer needs.</summary>
    /// <param name="store">The document's objects.</param>
    /// <param name="root">The root node.</param>
    /// <param name="rootId">The root's id.</param>
    /// <param name="walk">The temporary collections, including the ids of indirect intermediate nodes.</param>
    private static void CollectNodes(PdfObjectStore store, PdfDictionary? root, PdfObjectId rootId, NodeWalk walk)
    {
        if (root is null)
        {
            return;
        }

        var visited = walk.Visited;
        _ = visited.Add(rootId.Number);
        var pending = walk.Pending;
        pending.Push(new(root, 0));
        while (pending.TryPop(out var visit))
        {
            var kids = visit.Node.GetArray(KnownName.Kids);
            for (var i = 0; kids is not null && i < kids.Count && visit.Depth < PdfLimits.MaxPageTreeDepth; i++)
            {
                var raw = kids.GetRaw(i);
                if (ReadNode(store, raw, visited) is not { } node)
                {
                    continue;
                }

                AddNode(walk.Nodes, raw.AsReference());
                walk.CarryAttributes |= HasInheritable(node);
                pending.Push(new(node, visit.Depth + 1));
            }
        }
    }

    /// <summary>Reads an intermediate node reached for the first time.</summary>
    /// <param name="store">The document's objects.</param>
    /// <param name="raw">The /Kids entry.</param>
    /// <param name="visited">The indirect nodes already reached.</param>
    /// <returns>The node, or <see langword="null"/> for a page, a non-node or a node already reached.</returns>
    private static PdfDictionary? ReadNode(PdfObjectStore store, PdfValue raw, HashSet<int> visited)
    {
        if (StoreReading.Resolve(store, raw).AsDictionary() is not { } node || node.IsName(KnownName.Type, KnownName.Page) || node.GetArray(KnownName.Kids) is null)
        {
            return null;
        }

        var id = raw.AsReference();
        return !id.IsValid || visited.Add(id.Number) ? node : null;
    }

    /// <summary>Adds an indirect node to the list of nodes to delete.</summary>
    /// <param name="output">The list.</param>
    /// <param name="id">The node's id; invalid for a direct node, which needs no deleting.</param>
    private static void AddNode(List<PdfObjectId> output, PdfObjectId id)
    {
        if (id.IsValid)
        {
            output.Add(id);
        }
    }

    /// <summary>Writes the pages of a node that holds pages.</summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="store">The document's objects.</param>
    /// <param name="slots">The pages, in order.</param>
    /// <param name="level">The node they go under and whether the root's attributes are pushed down.</param>
    /// <param name="entries">Receives the entry of each page.</param>
    /// <param name="kids">Receives the pages' /Kids entries.</param>
    private static void WritePages(PdfEditTransaction transaction, PdfObjectStore store, ReadOnlySpan<PdfPageSlot> slots, in TreeLevel level, Span<PdfPageEntry> entries, PdfArray kids)
    {
        for (var i = 0; i < slots.Length; i++)
        {
            var kid = WritePage(transaction, store, slots[i].Kid, level.ParentId, level.PushFromRoot, out var isPage);
            kids.Add(kid);
            if (isPage)
            {
                // Every attribute the page inherited is now on the page, and the new nodes carry none.
                entries[i] = kid.IsReference ? new(kid.AsReference(), null, 0) : new(default, kid.AsDictionary(), 0);
            }
        }
    }

    /// <summary>Writes one intermediate node and what is below it.</summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="store">The document's objects.</param>
    /// <param name="part">The pages below the node, in order.</param>
    /// <param name="level">The node's parent, whether the root's attributes are pushed down, and the old nodes that may be taken.</param>
    /// <param name="entries">Receives the entry of each page.</param>
    /// <returns>The node's id.</returns>
    private static PdfObjectId WriteNode(PdfEditTransaction transaction, PdfObjectStore store, ReadOnlySpan<PdfPageSlot> part, in TreeLevel level, Span<PdfPageEntry> entries)
    {
        // A node that holds pages takes the old node most of them sit under, so those pages need not change.
        var id = part.Length <= FanOut && level.Reuse is { } reuse ? TakeNode(store, part, reuse) : default;
        id = id.IsValid ? id : transaction.Add(default);
        var node = new PdfDictionary(store);
        node.Set(KnownName.Type, PdfValue.FromName(KnownName.Pages));
        node.Set(KnownName.Parent, PdfValue.FromReference(level.ParentId));
        node.Set(KnownName.Kids, PdfValue.FromArray(WriteKids(transaction, store, part, level with { ParentId = id }, entries)));
        node.Set(KnownName.Count, PdfValue.FromInteger(part.Length));
        transaction.Replace(id, PdfValue.FromDictionary(node));
        return id;
    }

    /// <summary>Deletes the old nodes no new node took.</summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="walk">The old nodes and those taken.</param>
    private static void DeleteUntaken(PdfEditTransaction transaction, NodeWalk walk)
    {
        foreach (var node in walk.Nodes)
        {
            if (!walk.Taken.Contains(node.Number))
            {
                transaction.Delete(node);
            }
        }
    }

    /// <summary>Tells whether every kid written was a page dictionary.</summary>
    /// <param name="entries">The entries.</param>
    /// <returns><see langword="true"/> when each entry names a page.</returns>
    private static bool AllPages(ReadOnlySpan<PdfPageEntry> entries)
    {
        foreach (var entry in entries)
        {
            if (!entry.Id.IsValid && entry.Direct is null)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Takes the old node that is the /Parent of most of a run of pages, when no new node has taken it yet.</summary>
    /// <param name="store">The document's objects.</param>
    /// <param name="pages">The pages the new node will hold.</param>
    /// <param name="walk">The old nodes and those already taken.</param>
    /// <returns>The old node's id, or an invalid id when none of the pages sits under an old node free to take.</returns>
    private static PdfObjectId TakeNode(PdfObjectStore store, ReadOnlySpan<PdfPageSlot> pages, NodeWalk walk)
    {
        var counts = walk.Counts;
        counts.Clear();
        var best = default(PdfObjectId);
        var bestCount = 0;
        foreach (var slot in pages)
        {
            var parent = StoreReading.Resolve(store, slot.Kid).AsDictionary()?.GetRaw(KnownName.Parent).AsReference() ?? default;
            if (!parent.IsValid || walk.Taken.Contains(parent.Number) || !walk.Nodes.Contains(parent))
            {
                continue;
            }

            ref var count = ref CollectionsMarshal.GetValueRefOrAddDefault(counts, parent.Number, out _);
            count++;
            if (count <= bestCount)
            {
                continue;
            }

            best = parent;
            bestCount = count;
        }

        if (best.IsValid)
        {
            _ = walk.Taken.Add(best.Number);
        }

        return best;
    }

    /// <summary>Where a run of kids is written.</summary>
    /// <param name="ParentId">The node whose kids they are.</param>
    /// <param name="PushFromRoot">Whether the root's own attributes are being pushed down.</param>
    /// <param name="Reuse">The old nodes new nodes may take, or <see langword="null"/> when an old node passes attributes down.</param>
    internal readonly record struct TreeLevel(PdfObjectId ParentId, bool PushFromRoot, NodeWalk? Reuse);

    /// <summary>A page tree node waiting to be visited.</summary>
    /// <param name="Node">The node.</param>
    /// <param name="Depth">Its depth.</param>
    internal readonly record struct NodeVisit(PdfDictionary Node, int Depth);

    /// <summary>Temporary traversal collections, returned after clearing every document reference.</summary>
    internal sealed class NodeWalk : IDisposable
    {
        /// <summary>The largest temporary collection retained between rewrites.</summary>
        private const int MaxKeptNodes = 4096;

        /// <summary>The owner while this walk is leased.</summary>
        private ScratchSlots<NodeWalk>? _slots;

        /// <summary>Gets the intermediate nodes to delete.</summary>
        internal List<PdfObjectId> Nodes { get; } = [];

        /// <summary>Gets the indirect nodes already visited.</summary>
        internal HashSet<int> Visited { get; } = [];

        /// <summary>Gets the nodes awaiting traversal.</summary>
        internal Stack<NodeVisit> Pending { get; } = new();

        /// <summary>Gets the numbers of the old nodes new nodes have taken, which are kept rather than deleted.</summary>
        internal HashSet<int> Taken { get; } = [];

        /// <summary>Gets how many pages of a run sit under each old node.</summary>
        internal Dictionary<int, int> Counts { get; } = [];

        /// <summary>Gets or sets a value indicating whether any old node passes attributes down to its kids.</summary>
        internal bool CarryAttributes { get; set; }

        /// <summary>Clears and returns bounded scratch storage.</summary>
        public void Dispose()
        {
            var slots = _slots;
            _slots = null;
            var keep = Nodes.Capacity <= MaxKeptNodes && Visited.EnsureCapacity(0) <= MaxKeptNodes && Pending.EnsureCapacity(0) <= MaxKeptNodes;
            Nodes.Clear();
            Visited.Clear();
            Pending.Clear();
            Taken.Clear();
            Counts.Clear();
            CarryAttributes = false;
            if (keep)
            {
                _ = slots?.Offer(this);
            }
        }

        /// <summary>Leases cleared traversal storage from this store's owner.</summary>
        /// <param name="store">The document's objects.</param>
        /// <returns>The exclusively owned walk.</returns>
        internal static NodeWalk Rent(PdfObjectStore store)
        {
            var slots = store.ScratchPools.Slots<NodeWalk>();
            var walk = slots.Take() ?? new();
            walk._slots = slots;
            return walk;
        }
    }
}
