using UnityEngine;

using _Project._root.Scripts.ArtMesh.ArtForms.Runtime;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Proxies
{
    /// <summary>Где должна стоять каждая прокси-точка: база (без смещения вида) + смещение. База считается в пространстве формы.</summary>
    public static class ProxyGeometry
    {
        /// <summary>База точки: узел сетки в регулярной решётке или вершина после зеркала вида и сетки (до правок вершин).</summary>
        public static Vector3 Base(ProxySession session, int index)
        {
            ArtFormsAsset asset = session.Asset;

            if (session.Kind == ProxyKind.Lattice)
            {
                int columns = session.Cols;
                int rows = session.Rows;
                return new Vector3(asset.LatticeMin.x + (index % columns) / (float)(columns - 1) * asset.LatticeSize.x,
                                   asset.LatticeMin.y + (index / columns) / (float)(rows - 1) * asset.LatticeSize.y, 0f);
            }

            return ArtFormsEvaluator.ShapeBase(asset, asset.Geometry, session.Renderer.State, index);
        }

        public static void Place(ProxySession session, int index)
        {
            session.Points[index].localPosition = Base(session, index) + session.Deltas[index];
        }

        public static void PlaceRoot(ProxySession session)
        {
            ArtFormsView view = session.View;
            Transform transform = session.Root.transform;
            transform.localPosition = view.Offset;
            transform.localRotation = Quaternion.identity;
            transform.localScale = view.Scale;
        }
    }
}
