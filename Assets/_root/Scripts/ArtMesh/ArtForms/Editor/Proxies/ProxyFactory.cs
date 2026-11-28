using UnityEditor;
using UnityEngine;

using _Project._root.Scripts.ArtMesh.ArtForms.Runtime;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Proxies
{
    /// <summary>
    /// Создаёт и удаляет прокси-объекты. Обычные GameObject без собственных компонентов:
    /// не сохраняются в сцену и не попадают в билд (HideFlags.DontSaveInEditor | DontSaveInBuild).
    /// </summary>
    public static class ProxyFactory
    {
        public const string ROOT_NAME = "ArtForms Proxies";

        private const HideFlags FLAGS = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;

        public static ProxySession Create(ArtFormsRenderer renderer, int viewIndex, ProxyKind kind, ProxyOptions options, out string error)
        {
            error = null;
            ArtFormsAsset asset = renderer != null ? renderer.Asset : null;

            if (asset == null || asset.Mesh == null)
            {
                error = "The renderer has no asset with a baked mesh (Mesh tab → Bake).";
                return null;
            }

            if (viewIndex < 0 || viewIndex >= asset.Views.Count)
            {
                error = "No view is selected.";
                return null;
            }

            CleanupOrphans(renderer);
            asset.EnsureViewData();
            ArtFormsView view = asset.Views[viewIndex];

            int count;

            if (kind == ProxyKind.Lattice)
            {
                count = asset.LatticeCount;
            }
            else
            {
                ArtFormsGeometry geometry = asset.Geometry;

                if (geometry == null || geometry.IsValid == false)
                {
                    error = "The mesh has no ArtForms data. Bake again.";
                    return null;
                }

                count = asset.VertexCount;

                if (view.VertexDelta == null || view.VertexDelta.Length != count)
                {
                    Undo.RecordObject(asset, "Create vertex edits");
                    view.VertexDelta = new Vector3[count];
                    EditorUtility.SetDirty(asset);
                }
            }

            renderer.Refresh();

            ProxySession session = new ProxySession
            {
                Renderer = renderer,
                ViewIndex = viewIndex,
                Kind = kind,
                Options = options,
                Cols = asset.LatticeCols,
                Rows = asset.LatticeRows,
                Lattice = kind == ProxyKind.Lattice ? new Vector3[count] : null
            };
            renderer.LatticePreview = session.Lattice;
            session.Root = new GameObject(ROOT_NAME) { hideFlags = FLAGS };
            session.Root.transform.SetParent(renderer.transform, false);
            ProxyGeometry.PlaceRoot(session);

            session.Points = new Transform[count];

            for (int i = 0; i < count; i++)
            {
                string pointName;

                if (kind == ProxyKind.Lattice)
                {
                    string columnText = (i % session.Cols).ToString();
                    string rowText = (i / session.Cols).ToString();
                    pointName = "n " + columnText + "," + rowText;
                }
                else
                {
                    string indexText = i.ToString();
                    pointName = "v " + indexText;
                }

                GameObject point = new GameObject(pointName) { hideFlags = FLAGS };
                point.transform.SetParent(session.Root.transform, false);
                session.Points[i] = point.transform;
                ProxyGeometry.Place(session, i);
            }

            ProxyRegistry.Register(session);
            return session;
        }

        public static void Destroy(ProxySession session)
        {
            if (session == null)
                return;

            ProxyRegistry.Unregister(session);

            if (session.Root != null)
                UnityEngine.Object.DestroyImmediate(session.Root);

            session.Root = null;
        }

        /// <summary>Удаляет прокси, оставшиеся после перезагрузки скриптов.</summary>
        public static void CleanupOrphans(ArtFormsRenderer renderer)
        {
            if (renderer == null)
                return;

            for (int i = renderer.transform.childCount - 1; i >= 0; i--)
            {
                Transform child = renderer.transform.GetChild(i);

                if (child.name == ROOT_NAME)
                    UnityEngine.Object.DestroyImmediate(child.gameObject);
            }
        }
    }
}
