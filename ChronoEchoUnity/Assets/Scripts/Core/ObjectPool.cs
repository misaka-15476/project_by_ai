#nullable enable
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace ChronoEcho.Core
{
    /// <summary>
    /// Pre-allocated object pool with O(1) swap-remove release and zero hot-loop allocations.
    /// Exact C# port of TypeScript src/core/pool.ts.
    /// </summary>
    public sealed class ObjectPool<T> where T : class
    {
        private sealed class ReferenceComparer : IEqualityComparer<T>
        {
            public static readonly ReferenceComparer Instance = new ReferenceComparer();

            public bool Equals(T? x, T? y)
            {
                return ReferenceEquals(x, y);
            }

            public int GetHashCode(T obj)
            {
                return RuntimeHelpers.GetHashCode(obj);
            }
        }

        private readonly int _capacity;
        private readonly Action<T> _resetFn;
        private readonly List<T> _activeList;
        private readonly Stack<T> _freeList;
        private readonly Dictionary<T, int> _indexMap;
        private int _peakActive;

        public ObjectPool(Func<T> factory, Action<T> reset, int capacity)
        {
            if (factory == null)
            {
                throw new ArgumentNullException(nameof(factory));
            }
            if (reset == null)
            {
                throw new ArgumentNullException(nameof(reset));
            }

            int cap = capacity > 0 ? capacity : 0;
            _capacity = cap;
            _resetFn = reset;
            _activeList = new List<T>(cap);
            _freeList = new Stack<T>(cap);
            _indexMap = new Dictionary<T, int>(cap, ReferenceComparer.Instance);
            _peakActive = 0;

            T[] initial = new T[cap];
            for (int i = 0; i < cap; i++)
            {
                T item = factory();
                initial[i] = item;
                _indexMap[item] = -1;
            }

            // Push in reverse so Acquire() pops items in deterministic creation order.
            for (int i = cap - 1; i >= 0; i--)
            {
                _freeList.Push(initial[i]);
            }
        }

        public int Capacity => _capacity;

        public int ActiveCount => _activeList.Count;

        public int PeakActive => _peakActive;

        public T? Acquire()
        {
            if (_freeList.Count == 0)
            {
                return null;
            }

            T item = _freeList.Pop();
            _resetFn(item);
            int idx = _activeList.Count;
            _activeList.Add(item);
            _indexMap[item] = idx;
            if (_activeList.Count > _peakActive)
            {
                _peakActive = _activeList.Count;
            }
            return item;
        }

        public void Release(T item)
        {
            if (item == null)
            {
                return;
            }

            if (!_indexMap.TryGetValue(item, out int idx) || idx < 0)
            {
                return;
            }

            int lastIdx = _activeList.Count - 1;
            T lastItem = _activeList[lastIdx];
            if (idx != lastIdx)
            {
                _activeList[idx] = lastItem;
                _indexMap[lastItem] = idx;
            }

            _activeList.RemoveAt(lastIdx);
            _indexMap[item] = -1;
            _resetFn(item);
            _freeList.Push(item);
        }

        public void ReleaseAll()
        {
            for (int i = _activeList.Count - 1; i >= 0; i--)
            {
                T item = _activeList[i];
                _indexMap[item] = -1;
                _resetFn(item);
                _freeList.Push(item);
            }
            _activeList.Clear();
        }

        /// <summary>
        /// Iterates over all active items in reverse order so callbacks may safely call Release(item).
        /// </summary>
        public void ForEachActive(Action<T> cb)
        {
            if (cb == null)
            {
                return;
            }

            for (int i = _activeList.Count - 1; i >= 0; i--)
            {
                if (i < _activeList.Count)
                {
                    cb(_activeList[i]);
                }
            }
        }

        public IReadOnlyList<T> GetActiveItems()
        {
            return _activeList;
        }

        public void ResetPeak()
        {
            _peakActive = _activeList.Count;
        }
    }
}
