using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LazyCoder.Core
{
    [Flags]
    internal enum MonoTickPhase
    {
        None = 0,
        Update = 1 << 0,
        LateUpdate = 1 << 1,
        FixedUpdate = 1 << 2,
    }

    /// <summary>
    /// What MonoCallback calls every frame: MonoBase and MonoBaseGizmos. Each keeps its own index in every phase's
    /// list, so leaving a list costs nothing however long it is.
    /// </summary>
    internal interface IMonoTick
    {
        void InvokeTick(MonoTickPhase phase);

        int GetTickSlot(MonoTickPhase phase);

        void SetTickSlot(MonoTickPhase phase, int slot);
    }

    internal static class MonoTick
    {
        private const BindingFlags MethodFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static readonly Dictionary<Type, MonoTickPhase> s_phasesByType = new();

        /// <summary>
        /// The phases <paramref name="type"/> overrides below <paramref name="root"/>, the class declaring the empty
        /// Tick / LateTick / FixedTick. Read once per type: most components override none or one of them.
        /// </summary>
        public static MonoTickPhase GetPhases(Type type, Type root)
        {
            if (s_phasesByType.TryGetValue(type, out MonoTickPhase phases))
                return phases;

            phases = MonoTickPhase.None;

            if (IsOverridden(type, root, "Tick"))
                phases |= MonoTickPhase.Update;

            if (IsOverridden(type, root, "LateTick"))
                phases |= MonoTickPhase.LateUpdate;

            if (IsOverridden(type, root, "FixedTick"))
                phases |= MonoTickPhase.FixedUpdate;

            s_phasesByType.Add(type, phases);

            return phases;
        }

        private static bool IsOverridden(Type type, Type root, string name)
        {
            MethodInfo method = type.GetMethod(name, MethodFlags, null, Type.EmptyTypes, null);

            // Unreadable (stripped, ambiguous): tick it, as every component did before
            return method == null || method.DeclaringType != root;
        }
    }

    /// <summary>
    /// One phase's components, called in the order they registered. Leaving only clears the slot, the list is
    /// compacted after the next run, so enabling and disabling pooled objects allocates nothing.
    /// </summary>
    internal sealed class MonoTickList
    {
        private readonly MonoTickPhase _phase;

        private readonly List<IMonoTick> _items = new(256);

        private int _emptyCount;

        public MonoTickList(MonoTickPhase phase)
        {
            _phase = phase;
        }

        public void Add(IMonoTick item)
        {
            if (item.GetTickSlot(_phase) >= 0)
                return;

            item.SetTickSlot(_phase, _items.Count);

            _items.Add(item);
        }

        public void Remove(IMonoTick item)
        {
            int slot = item.GetTickSlot(_phase);

            if (slot < 0 || slot >= _items.Count || _items[slot] != item)
                return;

            _items[slot] = null;
            _emptyCount++;

            item.SetTickSlot(_phase, -1);
        }

        public void Run()
        {
            // Joining mid-run waits for the next frame, like a delegate added while its event is invoked
            int count = _items.Count;

            for (int i = 0; i < count; i++)
            {
                // Left mid-run (disabled by an earlier component): skipped, as Unity skips a disabled Update
                IMonoTick item = _items[i];

                if (item == null)
                    continue;

                // One throwing component must not take every component after it down for the frame
                try
                {
                    item.InvokeTick(_phase);
                }
                catch (Exception e)
                {
                    Debug.LogException(e, item as Object);
                }
            }

            if (_emptyCount > 0)
                Compact();
        }

        private void Compact()
        {
            int write = 0;

            for (int read = 0; read < _items.Count; read++)
            {
                IMonoTick item = _items[read];

                if (item == null)
                    continue;

                if (write != read)
                {
                    _items[write] = item;
                    item.SetTickSlot(_phase, write);
                }

                write++;
            }

            _items.RemoveRange(write, _items.Count - write);

            _emptyCount = 0;
        }
    }
}
