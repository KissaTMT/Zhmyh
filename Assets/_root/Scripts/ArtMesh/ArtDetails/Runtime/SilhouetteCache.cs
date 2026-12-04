using System.Collections.Generic;
using _Project._root.Scripts.ArtMesh.ArtForms.Runtime;
using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtDetails.Runtime
{
    /// <summary>
    /// Кэш силуэта на кадр: несколько деталей на одном ArtForms считают его один раз. В редакторе кэша нет
    /// (кадры редактора и изменения данных не совпадают), силуэт считается при каждом запросе.
    /// </summary>
    public static class SilhouetteCache
    {
        private const int MAX_CACHED_TARGETS = 256;

        private static readonly SilhouetteCalculator _calculator = new SilhouetteCalculator();
        private static readonly Dictionary<int, Entry> _entries = new Dictionary<int, Entry>();
        private static readonly Entry _scratch = new Entry();

        /// <summary>Возвращает число точек силуэта; массив points общий, его нужно использовать сразу.</summary>
        public static int Get(ArtFormsRenderer target, out Vector2[] points)
        {
            points = null;

            if (target == null)
                return 0;

            Entry entry;

            if (Application.isPlaying)
            {
                int id = target.GetInstanceID();

                if (_entries.TryGetValue(id, out entry) == false)
                {
                    if (_entries.Count > MAX_CACHED_TARGETS)
                        _entries.Clear();

                    entry = new Entry();
                    _entries[id] = entry;
                }

                if (entry.Frame == Time.frameCount)
                {
                    points = entry.Points;
                    return entry.Count;
                }

                entry.Frame = Time.frameCount;
            }
            else
                entry = _scratch;

            entry.Count = _calculator.Compute(target.Asset, target.State, entry.Points, target);
            points = entry.Points;
            return entry.Count;
        }

        private sealed class Entry
        {
            public int Frame = -1;
            public int Count;
            public readonly Vector2[] Points = new Vector2[SilhouetteCalculator.MAX_POINTS];
        }
    }
}
