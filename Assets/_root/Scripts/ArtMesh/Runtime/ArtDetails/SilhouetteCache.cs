using System.Collections.Generic;
using _root.Scripts.ArtMesh.Runtime.ArtForms;
using UnityEngine;

namespace _root.Scripts.ArtMesh.Runtime.ArtDetails
{
    /// <summary>
    /// Кэш силуэта на поколение состояния формы. Пока поколение то же, контур не считается заново.
    /// В редакторе кэша нет: силуэт считается при каждом запросе.
    /// </summary>
    public static class SilhouetteCache
    {
        private static readonly SilhouetteCalculator _calculator = new SilhouetteCalculator();
        private static readonly Dictionary<int, Entry> _entries = new Dictionary<int, Entry>();
        private static readonly Entry _scratch = new Entry();

        /// <summary>Возвращает число точек силуэта; массив points общий, его нужно использовать сразу.</summary>
        public static int Get(ArtForm target, out Vector2[] points)
        {
            points = null;

            if (target == null)
                return 0;

            Entry entry;

            if (Application.isPlaying)
            {
                int id = target.Id;

                if (_entries.TryGetValue(id, out entry) == false)
                {
                    entry = new Entry();
                    _entries[id] = entry;
                }

                if (entry.Generation == target.StateGeneration)
                {
                    points = entry.Points;
                    return entry.Count;
                }

                entry.Generation = target.StateGeneration;
            }
            else
                entry = _scratch;

            entry.Count = _calculator.Compute(target.Asset, target.State, entry.Points, target);
            points = entry.Points;
            return entry.Count;
        }

        public static void Release(int id)
        {
            _entries.Remove(id);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            _entries.Clear();
        }

        private sealed class Entry
        {
            public int Generation = -1;
            public int Count;
            public readonly Vector2[] Points = new Vector2[SilhouetteCalculator.MAX_POINTS];
        }
    }
}
