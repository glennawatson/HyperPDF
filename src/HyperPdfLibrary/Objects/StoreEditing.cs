// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.
using System.Runtime.CompilerServices;
using HyperPdfLibrary.Editing;
using HyperPdfLibrary.Structure;

namespace HyperPdfLibrary.Objects;

/// <summary>Updates the store's edit layer and object generations.</summary>
public static class StoreEditing
{
    /// <summary>The highest generation; an object that reaches it is never reused.</summary>
    internal const int MaxGeneration = 65_535;

    /// <summary>Gets a value indicating whether any object was changed, added or deleted.</summary>
    /// <param name = "self">The owned object-store state.</param>
    /// <returns>True when the store contains edits.</returns>
    public static bool HasEdits(PdfObjectStore self)
    {
        lock (self.Gate)
        {
            return self.EditsIfCreated is { Count: > 0 } || self.DeletedIfCreated is { Count: > 0 };
        }
    }

    /// <summary>Adds a new indirect object.</summary>
    /// <param name = "self">The owned object-store state.</param>
    /// <param name = "value">The value.</param>
    /// <returns>The new object's id.</returns>
    /// <exception cref = "ArgumentOutOfRangeException">The document has no object numbers left.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static PdfObjectId Add(PdfObjectStore self, PdfValue value) => Add(self, value, PdfCacheScopes.All);

    /// <summary>Replaces an indirect object, reusing the number of a deleted one.</summary>
    /// <param name = "self">The owned object-store state.</param>
    /// <param name = "id">The object id.</param>
    /// <param name = "value">The new value.</param>
    /// <exception cref = "ArgumentOutOfRangeException">The object number is zero, negative or above the limit.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Replace(PdfObjectStore self, PdfObjectId id, PdfValue value) => Replace(self, id, value, PdfCacheScopes.All);

    /// <summary>
    /// Deletes an indirect object. Saving incrementally records a free entry whose generation is one higher, so the number
    /// can be reused.
    /// </summary>
    /// <param name = "self">The owned object-store state.</param>
    /// <param name = "id">The object id; the generation is ignored.</param>
    /// <exception cref = "ArgumentOutOfRangeException">The object number is zero, negative or above the limit.</exception>
    public static void Delete(PdfObjectStore self, PdfObjectId id)
    {
        var number = id.Number;
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(number);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(number, PdfLimits.MaxObjectNumber);
        bool notify;
        lock (self.Gate)
        {
            var existed = self.XrefState.GetType(number) != XrefEntryType.Free || self.FreedGenerationsIfCreated?.ContainsKey(number) == true;
            var generation = StoreEditing.GetGenerationLocked(self, number);
            StoreTransactions.RecordEdit(self, number);
            _ = self.EditsIfCreated?.Remove(number);
            if ((uint)number < (uint)self.CacheState.Length)
            {
                Volatile.Write(ref self.CacheState[number], null);
            }

            // An object that never reached a file, or is already free, has nothing to record.
            if (existed && self.DeletedIfCreated?.Contains(number) != true)
            {
                self.FreedGenerationsState[number] = Math.Min(generation + 1, StoreEditing.MaxGeneration);
                _ = self.DeletedState.Add(number);
            }

            notify = self.TransactionState is null;
        }

        if (notify)
        {
            StoreTransactions.NotifyChanged(self, PdfCacheScopes.All);
        }
    }

    /// <summary>Gets the numbers of the changed, added and deleted objects, in ascending order.</summary>
    /// <param name = "self">The owned object-store state.</param>
    /// <returns>The object numbers.</returns>
    public static int[] GetEditedNumbers(PdfObjectStore self)
    {
        lock (self.Gate)
        {
            var edits = self.EditsIfCreated;
            var deleted = self.DeletedIfCreated;
            var editCount = edits?.Count ?? 0;
            var total = editCount + (deleted?.Count ?? 0);
            if (total == 0)
            {
                return [];
            }

            var numbers = new int[total];
            edits?.Keys.CopyTo(numbers, 0);
            deleted?.CopyTo(numbers, editCount);
            Array.Sort(numbers);
            return numbers;
        }
    }

    /// <summary>
    /// Takes the changed, added and deleted objects with their generations in one step, so an edit made while a save runs
    /// cannot leave the saved update inconsistent.
    /// </summary>
    /// <param name = "self">The owned object-store state.</param>
    /// <param name = "size">One more than the highest object number at that moment.</param>
    /// <returns>The objects, in ascending number order.</returns>
    public static PdfEditedObject[] GetEditedObjects(PdfObjectStore self, out int size)
    {
        lock (self.Gate)
        {
            var edits = self.EditsIfCreated;
            var deleted = self.DeletedIfCreated;
            var total = (edits?.Count ?? 0) + (deleted?.Count ?? 0);
            size = self.Size;
            if (total == 0)
            {
                return [];
            }

            var objects = new PdfEditedObject[total];
            var count = 0;
            if (edits is not null)
            {
                foreach (var (number, value) in edits)
                {
                    objects[count] = new(number, value, false, StoreEditing.GetGenerationLocked(self, number));
                    count++;
                }
            }

            if (deleted is not null)
            {
                foreach (var number in deleted)
                {
                    objects[count] = new(number, default, true, StoreEditing.GetGenerationLocked(self, number));
                    count++;
                }
            }

            // Object numbers are unique, so an unstable sort on them gives the one order.
            objects.AsSpan().Sort(static (left, right) => left.Number.CompareTo(right.Number));
            return objects;
        }
    }

    /// <summary>
    /// Gets the generation an object was read with, for writing it back under the same id. A deleted number that is
    /// reused takes the generation of its free entry.
    /// </summary>
    /// <param name = "self">The owned object-store state.</param>
    /// <param name = "number">The object number.</param>
    /// <returns>The generation, or zero for new objects.</returns>
    public static int GetGeneration(PdfObjectStore self, int number)
    {
        lock (self.Gate)
        {
            return StoreEditing.GetGenerationLocked(self, number);
        }
    }

    /// <summary>Adds an object while naming the document caches its caller changed.</summary>
    /// <param name="self">The document's objects.</param>
    /// <param name="value">The object value.</param>
    /// <param name="scopes">The affected caches.</param>
    /// <returns>The new object's id.</returns>
    internal static PdfObjectId Add(PdfObjectStore self, PdfValue value, PdfCacheScopes scopes)
    {
        PdfObjectId id;
        bool notify;
        lock (self.Gate)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan(self.NextNumberState, PdfLimits.MaxObjectNumber);
            id = new(self.NextNumberState, 0);
            self.NextNumberState++;
            StoreTransactions.RecordEdit(self, id.Number);
            self.EditsState[id.Number] = value;
            if ((uint)id.Number < (uint)self.CacheState.Length)
            {
                Volatile.Write(ref self.CacheState[id.Number], null);
            }

            notify = self.TransactionState is null;
        }

        if (notify)
        {
            StoreTransactions.NotifyChanged(self, scopes);
        }

        return id;
    }

    /// <summary>Replaces an object while naming the document caches its caller changed.</summary>
    /// <param name="self">The document's objects.</param>
    /// <param name="id">The object id.</param>
    /// <param name="value">The replacement.</param>
    /// <param name="scopes">The affected caches.</param>
    internal static void Replace(PdfObjectStore self, PdfObjectId id, PdfValue value, PdfCacheScopes scopes)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(id.Number);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(id.Number, PdfLimits.MaxObjectNumber);
        bool notify;
        lock (self.Gate)
        {
            StoreTransactions.RecordEdit(self, id.Number);
            self.EditsState[id.Number] = value;
            _ = self.DeletedIfCreated?.Remove(id.Number);
            self.NextNumberState = Math.Max(self.NextNumberState, id.Number + 1);

            // A cached copy would be answered before the edit; drop it.
            if ((uint)id.Number < (uint)self.CacheState.Length)
            {
                Volatile.Write(ref self.CacheState[id.Number], null);
            }

            notify = self.TransactionState is null;
        }

        if (notify)
        {
            StoreTransactions.NotifyChanged(self, scopes);
        }
    }

    /// <summary>Determines whether a save has anything to write: an object or trailer entry was changed, added or deleted.</summary>
    /// <param name = "self">The owned object-store state.</param>
    /// <returns>True when the store differs from its file.</returns>
    internal static bool HasChanges(PdfObjectStore self)
    {
        lock (self.Gate)
        {
            return self.EditsIfCreated is { Count: > 0 } || self.DeletedIfCreated is { Count: > 0 } || self.TrailerEditedState;
        }
    }

    /// <summary>Forgets every change, after the document has been saved and reopened.</summary>
    /// <param name = "self">The owned object-store state.</param>
    internal static void ClearEdits(PdfObjectStore self)
    {
        lock (self.Gate)
        {
            self.EditsIfCreated?.Clear();
            self.DeletedIfCreated?.Clear();
            self.FreedGenerationsIfCreated?.Clear();
            self.TrailerEditedState = false;
        }
    }

    /// <summary>Gets a changed object, while holding the lock.</summary>
    /// <param name = "self">The owned object-store state.</param>
    /// <param name = "number">The object number.</param>
    /// <param name = "value">The changed value.</param>
    /// <returns><see langword="true"/> when the object was changed or deleted.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool TryGetEdited(PdfObjectStore self, int number, out PdfValue value)
    {
        if (self.EditsIfCreated is { } edits && edits.TryGetValue(number, out value))
        {
            return true;
        }

        value = default;
        return self.DeletedIfCreated?.Contains(number) == true;
    }

    /// <summary>Gets an object's generation while holding the lock.</summary>
    /// <param name = "self">The owned object-store state.</param>
    /// <param name = "number">The object number.</param>
    /// <returns>The generation.</returns>
    internal static int GetGenerationLocked(PdfObjectStore self, int number)
    {
        if (self.FreedGenerationsIfCreated is { } generations && generations.TryGetValue(number, out var freed))
        {
            return freed;
        }

        return self.XrefState.GetType(number) == XrefEntryType.InFile ? self.XrefState.GetDetail(number) : self.XrefState.GetFreeGeneration(number);
    }
}
