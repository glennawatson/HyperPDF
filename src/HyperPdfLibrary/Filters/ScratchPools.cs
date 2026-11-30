// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdfLibrary.Filters;

/// <summary>
/// Owns reusable scratch arrays and cleared working objects for one document or an explicitly shared drawing service.
/// A document closes its own pools without releasing storage kept by another document or a shared service.
/// </summary>
[DebuggerDisplay("Scratch pools: {RetainedBytes} of {Budget} bytes")]
public sealed class ScratchPools
{
    /// <summary>The default retention limit: 48 MiB, about one decoded 600 dpi page.</summary>
    private const long DefaultBytes = 48L * 1024 * 1024;

    /// <summary>Guards pool registration, the budget and retained-byte count, and the arrays every pool of this owner keeps.</summary>
    private readonly Lock _gate = new();

    /// <summary>The most recently created pool of an uncommon element type; each pool links to the one before.</summary>
    private ScratchPoolBase? _head;

    /// <summary>The byte pool used most often by image decoders.</summary>
    private ScratchPool<byte>? _bytes;

    /// <summary>The integer pool used by image decoders.</summary>
    private ScratchPool<int>? _ints;

    /// <summary>The short pool used by image decoders.</summary>
    private ScratchPool<short>? _shorts;

    /// <summary>The Boolean pool used by image decoders.</summary>
    private ScratchPool<bool>? _bools;

    /// <summary>The most bytes this owner may retain.</summary>
    private long _budget = DefaultBytes;

    /// <summary>The bytes this owner retains.</summary>
    private long _retained;

    /// <summary>Whether document close has ended this owner's retention.</summary>
    private bool _closed;

    /// <summary>Gets the default retention limit.</summary>
    public static long DefaultBudget => DefaultBytes;

    /// <summary>Gets the bytes this owner currently keeps for reuse.</summary>
    public long RetainedBytes
    {
        get
        {
            lock (_gate)
            {
                return _retained;
            }
        }
    }

    /// <summary>Gets or sets the most bytes this owner keeps for reuse; lowering it trims its pools at once.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public long Budget
    {
        get
        {
            lock (_gate)
            {
                return _budget;
            }
        }

        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            bool trim;
            lock (_gate)
            {
                _budget = value;
                trim = _retained > value;
            }

            if (trim)
            {
                Trim();
            }
        }
    }

    /// <summary>Gets this owner's byte array pool.</summary>
    internal ScratchPool<byte> Bytes => Volatile.Read(ref _bytes) ?? Get<byte>();

    /// <summary>Gets this owner's integer array pool.</summary>
    internal ScratchPool<int> Ints => Volatile.Read(ref _ints) ?? Get<int>();

    /// <summary>Gets the lock that guards this owner's budget and the arrays all of its pools keep.</summary>
    internal Lock Gate => _gate;

    /// <summary>Gets a value indicating whether document close has ended this owner's retention.</summary>
    internal bool IsClosed
    {
        get
        {
            lock (_gate)
            {
                return _closed;
            }
        }
    }

    /// <summary>Releases every buffer this owner keeps. Arrays in use are unaffected.</summary>
    public void Trim()
    {
        // Pools are only added at the head and never unlinked, so the chain from this snapshot stays valid without the lock.
        for (var pool = Volatile.Read(ref _head); pool is not null; pool = pool.Next)
        {
            pool.Trim();
        }
    }

    /// <summary>Gets this owner's pool for one element type.</summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <returns>The owned pool.</returns>
    internal ScratchPool<T> Get<T>()
    {
        if (GetCommon<T>() is { } common)
        {
            return common;
        }

        lock (_gate)
        {
            for (var pool = _head; pool is not null; pool = pool.Next)
            {
                if (pool is ScratchPool<T> existing)
                {
                    return existing;
                }
            }

            var created = new ScratchPool<T>(this) { Next = _head };
            Volatile.Write(ref _head, created);
            PublishCommon(created);
            return created;
        }
    }

    /// <summary>Gets this owner's idle working objects of one kind.</summary>
    /// <typeparam name="T">The kind of object.</typeparam>
    /// <returns>The owned slots.</returns>
    internal ScratchObjects<T> Objects<T>()
        where T : class, IDisposable
    {
        // Pools are only added at the head and never unlinked, so the chain from this snapshot stays valid without the lock.
        for (var pool = Volatile.Read(ref _head); pool is not null; pool = pool.Next)
        {
            if (pool is ScratchObjects<T> existing)
            {
                return existing;
            }
        }

        lock (_gate)
        {
            for (var pool = _head; pool is not null; pool = pool.Next)
            {
                if (pool is ScratchObjects<T> existing)
                {
                    return existing;
                }
            }

            var created = new ScratchObjects<T>(this) { Next = _head };
            Volatile.Write(ref _head, created);
            return created;
        }
    }

    /// <summary>Gets cleared working objects owned by this document or shared service.</summary>
    /// <typeparam name="T">The working object type.</typeparam>
    /// <returns>The owned slots.</returns>
    internal ScratchSlots<T> Slots<T>()
        where T : class
    {
        for (var pool = Volatile.Read(ref _head); pool is not null; pool = pool.Next)
        {
            if (pool is ScratchSlots<T> existing)
            {
                return existing;
            }
        }

        lock (_gate)
        {
            for (var pool = _head; pool is not null; pool = pool.Next)
            {
                if (pool is ScratchSlots<T> existing)
                {
                    return existing;
                }
            }

            var created = new ScratchSlots<T>(this) { Next = _head };
            Volatile.Write(ref _head, created);
            return created;
        }
    }

    /// <summary>Ends retention and releases idle arrays. Later returns are dropped.</summary>
    internal void Close()
    {
        lock (_gate)
        {
            _closed = true;
        }

        Trim();
    }

    /// <summary>Reserves room for one returned large array.</summary>
    /// <param name="bytes">The array's size.</param>
    /// <returns>Whether it fits this owner's budget.</returns>
    internal bool TryReserve(long bytes)
    {
        lock (_gate)
        {
            if (_closed || bytes > _budget - _retained)
            {
                return false;
            }

            _retained += bytes;
            return true;
        }
    }

    /// <summary>Releases room when a retained array is rented or dropped.</summary>
    /// <param name="bytes">The array's size.</param>
    internal void Release(long bytes)
    {
        lock (_gate)
        {
            _retained -= bytes;
        }
    }

    /// <summary>Reads a common element pool without taking the registration lock.</summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <returns>The pool when it has been created.</returns>
    private ScratchPool<T>? GetCommon<T>()
    {
        if (typeof(T) == typeof(byte) && Volatile.Read(ref _bytes) is { } bytes)
        {
            return (ScratchPool<T>)(object)bytes;
        }

        if (typeof(T) == typeof(int) && Volatile.Read(ref _ints) is { } ints)
        {
            return (ScratchPool<T>)(object)ints;
        }

        if (typeof(T) == typeof(short) && Volatile.Read(ref _shorts) is { } shorts)
        {
            return (ScratchPool<T>)(object)shorts;
        }

        return typeof(T) == typeof(bool) && Volatile.Read(ref _bools) is { } bools
            ? (ScratchPool<T>)(object)bools
            : null;
    }

    /// <summary>Makes a new common element pool available for later reads.</summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="created">The pool registered under the lock.</param>
    private void PublishCommon<T>(ScratchPool<T> created)
    {
        if (typeof(T) == typeof(byte))
        {
            Volatile.Write(ref _bytes, (ScratchPool<byte>)(object)created);
        }
        else if (typeof(T) == typeof(int))
        {
            Volatile.Write(ref _ints, (ScratchPool<int>)(object)created);
        }
        else if (typeof(T) == typeof(short))
        {
            Volatile.Write(ref _shorts, (ScratchPool<short>)(object)created);
        }
        else if (typeof(T) == typeof(bool))
        {
            Volatile.Write(ref _bools, (ScratchPool<bool>)(object)created);
        }
    }
}
