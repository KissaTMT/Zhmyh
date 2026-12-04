using UnityEngine;

using _Project._root.Scripts.ArtMesh.ArtForms.Runtime;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Proxies
{
    /// <summary>Где должна стоять каждая прокси-точка: база (без смещения вида) + смещение. База считается в пространстве формы.</summary>
    public static class ProxyGeometry
    {
        /// <summary>База точки: узел решётки или вершина с уже сохранённой решёткой вида, до правок вершин.</summary>
        public static Vector3 Base(ProxySession session, int index)
        {
            ArtFormsAsset asset = session.Asset;

            if (session.Kind == ProxyKind.Shape)
                return asset.Mesh.vertices[index];

            if (session.Kind == ProxyKind.Lattice)
            {
                int columns = session.Cols;
                int rows = session.Rows;
                return new Vector3(asset.LatticeMin.x + (index % columns) / (float)(columns - 1) * asset.LatticeSize.x,
                                   asset.LatticeMin.y + (index / columns) / (float)(rows - 1) * asset.LatticeSize.y, 0f);
            }

            ArtFormsGeometry geometry = asset.Geometry;

            if (geometry == null || geometry.IsValid == false)
                return Vector3.zero;

            Vector3 mesh = ArtFormsEvaluator.ShapeBase(asset, geometry, session.Renderer.State, index);
            return mesh + LatticeOffset(asset, session.View, mesh);
        }

        public static void Place(ProxySession session, int index)
        {
            if (session.Kind == ProxyKind.Shape)
            {
                session.Points[index].localPosition = Base(session, index);
                return;
            }

            session.Points[index].localPosition = Base(session, index) + session.Deltas[index];
        }

        public static void PlaceRoot(ProxySession session)
        {
            Transform transform = session.Root.transform;

            if (session.Kind == ProxyKind.Shape)
            {
                transform.localPosition = Vector3.zero;
                transform.localRotation = Quaternion.identity;
                transform.localScale = Vector3.one;
                return;
            }

            ArtFormsView view = session.View;
            transform.localPosition = view.Offset;
            transform.localRotation = Quaternion.identity;
            transform.localScale = view.Scale;
        }

        private static Vector3 LatticeOffset(ArtFormsAsset asset, ArtFormsView view, Vector3 point)
        {
            if (view == null)
                return Vector3.zero;

            return ArtFormsLatticeBake.At(asset, view.LatticeDelta, new Vector2(point.x, point.y));
        }
    }
}
