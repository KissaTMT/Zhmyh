using System.Collections.Generic;

using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Proxies
{
    /// <summary>
    /// Какие Transform сейчас являются прокси-точками и какому индексу соответствуют (нужно рисовщику гизмо,
    /// чтобы не вешать компоненты-маркеры). Одновременно существует одна сессия.
    /// </summary>
    public static class ProxyRegistry
    {
        private static readonly Dictionary<int, int> _indexById = new Dictionary<int, int>();

        private static ProxySession _current;

        public static void Register(ProxySession session)
        {
            _indexById.Clear();
            _current = session;

            for (int i = 0; i < session.Points.Length; i++)
            {
                if (session.Points[i] != null)
                    _indexById[session.Points[i].GetInstanceID()] = i;
            }
        }

        public static void Unregister(ProxySession session)
        {
            if (_current != session)
                return;

            _indexById.Clear();
            _current = null;
        }

        public static bool TryGet(Transform transform, out ProxySession session, out int index)
        {
            session = _current;
            index = -1;
            return _current != null && _indexById.Count > 0 && _indexById.TryGetValue(transform.GetInstanceID(), out index);
        }

        public static bool Contains(Transform transform)
        {
            return _indexById.Count > 0 && _indexById.ContainsKey(transform.GetInstanceID());
        }
    }
}
