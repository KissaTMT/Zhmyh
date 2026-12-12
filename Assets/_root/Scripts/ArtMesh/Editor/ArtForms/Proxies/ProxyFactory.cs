using UnityEditor;
using UnityEngine;

using _root.Scripts.ArtMesh.Runtime.ArtForms;
using _root.Scripts.ArtMesh.Authoring.ArtForms;

namespace _root.Scripts.ArtMesh.Editor.ArtForms.Proxies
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
                error = "The renderer has no asset with a built mesh (Mesh tab → Build).";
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
                    error = "The mesh has no ArtForms data. Build again.";
                    return null;
                }

                count = asset.VertexCount;

                if (view.VertexDelta == null || view.VertexDelta.Length != count)
                {
                    Undo.RecordObject(asset, "Create vertex edits");
                    view.VertexDelta = new Vector3[count];
                    asset.MarkDataChanged();
                    EditorUtility.SetDirty(asset);
                }
            }

            renderer.Refresh();

            if (kind == ProxyKind.Lattice)
            {
                LatticeGesture.ResetTracking();

                if (view.LatticeDelta == null || view.LatticeDelta.Length != count)
                    view.LatticeDelta = new Vector3[count];
            }

            ProxySession session = new ProxySession
            {
                Renderer = renderer,
                ViewIndex = viewIndex,
                Kind = kind,
                Options = options,
                Cols = asset.LatticeCols,
                Rows = asset.LatticeRows,
                Lattice = kind == ProxyKind.Lattice ? view.LatticeDelta : null
            };
            renderer.LatticePreview = session.Lattice;

            if (kind == ProxyKind.Lattice)
                renderer.Refresh();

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

        public static ProxySession CreateShape(ArtFormsRenderer renderer, ProxyOptions options, out string error)
        {
            error = null;
            ArtFormsAsset asset = renderer != null ? renderer.Asset : null;

            if (asset == null || asset.Mesh == null)
            {
                error = "The renderer has no asset with a baked mesh.";
                return null;
            }

            CleanupOrphans(renderer);
            int count = asset.VertexCount;
            ProxySession session = new ProxySession
            {
                Renderer = renderer,
                ViewIndex = -1,
                Kind = ProxyKind.Shape,
                Options = options
            };
            session.Root = new GameObject(ROOT_NAME) { hideFlags = FLAGS };
            session.Root.transform.SetParent(renderer.transform, false);
            ProxyGeometry.PlaceRoot(session);
            session.Points = new Transform[count];

            for (int i = 0; i < count; i++)
            {
                string indexText = i.ToString();
                GameObject point = new GameObject("v " + indexText) { hideFlags = FLAGS };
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

            if (session.Kind == ProxyKind.Lattice)
            {
                LatticeGesture.ClearTransformHistory(session);
                LatticeGesture.ResetTracking();
            }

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
