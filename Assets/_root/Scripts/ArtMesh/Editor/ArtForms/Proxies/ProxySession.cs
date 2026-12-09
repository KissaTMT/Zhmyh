using System.Collections.Generic;

using UnityEngine;

using _root.Scripts.ArtMesh.Runtime.ArtForms;
using _root.Scripts.ArtMesh.Authoring.ArtForms;

namespace _root.Scripts.ArtMesh.Editor.ArtForms.Proxies
{
    public enum ProxyKind { Lattice, Vertices, Shape }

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
        public Vector3[] Lattice;         // тот же массив, что ArtFormsView.LatticeDelta, пока открыты прокси решётки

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

                if (Kind == ProxyKind.Lattice)
                    return view.LatticeDelta != null ? view.LatticeDelta : Lattice;

                return view.VertexDelta;
            }
        }

        public bool IsAlive
        {
            get
            {
                if (Root == null || Points == null || Renderer == null)
                    return false;

                if (Kind == ProxyKind.Shape)
                {
                    Mesh mesh = Asset != null ? Asset.Mesh : null;
                    return mesh != null && mesh.vertexCount == Points.Length;
                }

                Vector3[] deltas = Deltas;
                return deltas != null && deltas.Length == Points.Length;
            }
        }
    }
}
