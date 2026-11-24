using System.Collections;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace Misaki.HighPerformance.Collections;

internal sealed class SlotMapDebugView<T>
{
    private readonly SlotMap<T> _slotMap;

    public SlotMapDebugView(SlotMap<T> slotMap)
    {
        _slotMap = slotMap;
    }

    [DebuggerBrowsable(DebuggerBrowsableState.RootHidden)]
    public T[] Items
    {
        get
        {
            var items = new T[_slotMap.Count];
            var i = 0;
            foreach (var item in _slotMap)
            {
                items[i++] = item;
            }
            return items;
        }
    }
}

/// <summary>
/// A slot-based collection that stores values in reusable positions and validates access by generation.
/// </summary>
/// <typeparam name="T">Represents a type that can be stored in the slot map.</typeparam>
[DebuggerDisplay("Count = {Count}, Capacity = {Capacity}")]
[DebuggerTypeProxy(typeof(SlotMapDebugView<>))]
public class SlotMap<T> : IEnumerable<T>
{
    private struct Slot
    {
        public T Value;
        public int Generation; // Odd = active, Even = free (starts at 0)
        public int NextFree;   // Free list pointer when vacant (-1 when active or end of list)
    }

    public struct Enumerator : IEnumerator<T>
    {
        private readonly SlotMap<T> _slotMap;
        private int _currentIndex;

        public Enumerator(SlotMap<T> slotMap)
        {
            _slotMap = slotMap;
            _currentIndex = -1;
        }

        public readonly T Current => _slotMap._slots[_currentIndex].Value;
        readonly object? IEnumerator.Current => Current;

        public bool MoveNext()
        {
            var limit = _slotMap._nextSlotIndex;
            while (++_currentIndex < limit)
            {
                if ((_slotMap._slots[_currentIndex].Generation & 1) != 0)
                {
                    return true;
                }
            }

            return false;
        }

        public void Reset() => _currentIndex = -1;

        public readonly void Dispose()
        {
        }
    }

    private Slot[] _slots;
    private int _freeListHead = -1;
    private int _nextSlotIndex;
    private int _count;
    private int _capacity;

    public int Count => _count;
    public int Capacity => _capacity;

    /// <summary>
    /// Gets an enumerator that iterates over the occupied slots in the collection.
    /// </summary>
    /// <returns>An enumerator for the collection.</returns>
    public IEnumerator<T> GetEnumerator() => new Enumerator(this);

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>
    /// Initializes a new instance of <see cref="SlotMap{T}"/> with the specified initial capacity.
    /// </summary>
    /// <param name="initialCapacity">The initial number of slots to allocate.</param>
    public SlotMap(int initialCapacity = 16)
    {
        _capacity = initialCapacity;
        _slots = new Slot[initialCapacity];
        _freeListHead = -1;
        _nextSlotIndex = 0;
        _count = 0;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Resize()
    {
        var newCapacity = _capacity * 2;
        Array.Resize(ref _slots, newCapacity);
        _capacity = newCapacity;
    }

    /// <summary>
    /// Adds an item to the slot map and returns the slot index used to store it.
    /// </summary>
    /// <param name="item">The item to add.</param>
    /// <param name="generation">Outputs the generation value associated with the stored item.</param>
    /// <returns>The slot index assigned to the item.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int Add(T item, out int generation)
    {
        int slotIndex;
        if (_freeListHead != -1)
        {
            slotIndex = _freeListHead;
            _freeListHead = _slots[slotIndex].NextFree;
        }
        else
        {
            if (_nextSlotIndex >= _capacity)
            {
                Resize();
            }
            slotIndex = _nextSlotIndex++;
        }

        ref var slot = ref _slots[slotIndex];
        slot.Generation++; // Even -> Odd
        slot.Value = item;
        slot.NextFree = -1;

        _count++;
        generation = slot.Generation;
        return slotIndex;
    }

    /// <summary>
    /// Determines whether the specified slot index and generation refer to a valid item.
    /// </summary>
    /// <param name="slotIndex">The slot index to check.</param>
    /// <param name="generation">The generation to validate.</param>
    /// <returns>True if the slot contains a valid item; otherwise, false.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Contains(int slotIndex, int generation)
    {
        if ((uint)slotIndex >= (uint)_nextSlotIndex)
        {
            return false;
        }

        ref var slot = ref _slots[slotIndex];
        return slot.Generation == generation && (generation & 1) != 0;
    }

    /// <summary>
    /// Removes the item at the specified slot index when the generation matches.
    /// </summary>
    /// <param name="slotIndex">The slot index to remove.</param>
    /// <param name="generation">The generation to validate.</param>
    /// <returns>True if the item was removed; otherwise, false.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Remove(int slotIndex, int generation)
    {
        if (!Contains(slotIndex, generation))
        {
            return false;
        }

        ref var slot = ref _slots[slotIndex];
        slot.Generation++; // Odd -> Even
        slot.Value = default!;
        slot.NextFree = _freeListHead;
        _freeListHead = slotIndex;

        _count--;
        return true;
    }

    /// <summary>
    /// Tries to get the item at the specified slot index and generation.
    /// </summary>
    /// <param name="slotIndex">The slot index to retrieve.</param>
    /// <param name="generation">The generation to validate.</param>
    /// <param name="value">When this method returns, contains the stored item if found.</param>
    /// <returns>True if the item was found; otherwise, false.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryGetElement(int slotIndex, int generation, [MaybeNullWhen(false)] out T value)
    {
        if (!Contains(slotIndex, generation))
        {
            value = default;
            return false;
        }

        value = _slots[slotIndex].Value;
        return true;
    }

    /// <summary>
    /// Gets the item at the specified slot index and generation.
    /// </summary>
    /// <param name="slotIndex">The slot index to retrieve.</param>
    /// <param name="generation">The generation to validate.</param>
    /// <returns>The item stored at the slot.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the slot is not occupied or the generation does not match.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public T GetElementAt(int slotIndex, int generation)
    {
        if (!Contains(slotIndex, generation))
        {
            throw new InvalidOperationException($"Slot {slotIndex} is not occupied or generation mismatch.");
        }

        return _slots[slotIndex].Value;
    }

    /// <summary>
    /// Gets a reference to the item at the specified slot index and generation.
    /// </summary>
    /// <param name="slotIndex">The slot index to retrieve.</param>
    /// <param name="generation">The generation to validate.</param>
    /// <param name="exist">When this method returns, indicates whether the slot was found.</param>
    /// <returns>A reference to the stored item when found; otherwise, a null reference.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ref T GetElementReferenceAt(int slotIndex, int generation, out bool exist)
    {
        if (!Contains(slotIndex, generation))
        {
            exist = false;
            return ref Unsafe.NullRef<T>();
        }

        exist = true;
        return ref _slots[slotIndex].Value;
    }

    /// <summary>
    /// Updates the item at the specified slot index when the generation matches.
    /// </summary>
    /// <param name="slotIndex">The slot index to update.</param>
    /// <param name="generation">The generation to validate.</param>
    /// <param name="newValue">The replacement value.</param>
    /// <returns>True if the item was updated; otherwise, false.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool UpdateElement(int slotIndex, int generation, T newValue)
    {
        if (!Contains(slotIndex, generation))
        {
            return false;
        }

        _slots[slotIndex].Value = newValue;
        return true;
    }

    /// <summary>
    /// Removes all items from the collection.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Clear()
    {
        for (var i = 0; i < _nextSlotIndex; i++)
        {
            ref var slot = ref _slots[i];
            if ((slot.Generation & 1) != 0)
            {
                slot.Generation++; // Odd -> Even
            }
            slot.Value = default!;
            slot.NextFree = -1;
        }

        _freeListHead = -1;
        _nextSlotIndex = 0;
        _count = 0;
    }
}
