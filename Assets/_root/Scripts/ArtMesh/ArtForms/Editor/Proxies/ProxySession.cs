using System.Collections.Generic;

using UnityEngine;

using _Project._root.Scripts.ArtMesh.ArtForms.Runtime;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Proxies
{
    public enum ProxyKind { Lattice, Vertices }

    /// <summary>Состояние одной сессии редактирования через GameObject-прокси. Только данные и доступ к ним.</summary>
    public sealed class ProxySession
    {
        public ArtFormsRenderer Renderer;
        public int ViewIndex;
        public ProxyKind Kind;
        public GameObject Root;           // корень = трансформ вида (Position → offset, Scale → scale)
        public Transform[] Points;        // по одному объекту на узел сетки или вершину
        public int Cols, Rows;            // разрешение сетки на момент создания
        public ProxyOptions Options;
        public Vector3[] Lattice;         // сессия решётки, в вид не пишется до закрытия прокси

        /// <summary>Заблокированные вершины внешнего кольца (индексы вершин). Не двигаются при прокрутке по контуру.</summary>
        public readonly HashSet<int> LockedVertices = new HashSet<int>();

        public ArtFormsAsset Asset => Renderer != null ? Renderer.Asset : null;

        public ArtFormsView View
        {
            get
            {
                ArtFormsAsset asset = Asset;
                return (asset != null && ViewIndex >= 0 && ViewIndex < asset.Views.Count) ? asset.Views[ViewIndex] : null;
            }
        }

        public Vector3[] Deltas
        {
            get
            {
                ArtFormsView view = View;

                if (view == null)
                    return null;

                return Kind == ProxyKind.Lattice ? Lattice : view.VertexDelta;
            }
        }

        public bool IsAlive
        {
            get
            {
                if (Root == null || Points == null || Renderer == null)
                    return false;

                Vector3[] deltas = Deltas;
                return deltas != null && deltas.Length == Points.Length;
            }
        }
    }
}
