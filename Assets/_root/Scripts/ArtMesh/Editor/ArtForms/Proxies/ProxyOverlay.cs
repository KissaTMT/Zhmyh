using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

using ArtContour = _root.Scripts.ArtMesh.Editor.ArtForms.Contour.Contour;
using _root.Scripts.ArtMesh.Editor.ArtForms.Contour;
using _root.Scripts.ArtMesh.Runtime.ArtForms;
using _root.Scripts.ArtMesh.Authoring.ArtForms;

namespace _root.Scripts.ArtMesh.Editor.ArtForms.Proxies
{
    /// <summary>Линии поверх Scene View: сетка деформации и контур спрайта-образца. Только отрисовка.</summary>
    public static class ProxyOverlay
    {
        private const float CONTOUR_Z_BIAS = 0.01f;
        private const float CONTOUR_LINE_WIDTH = 2f;

        private static readonly Color _latticeColor = new Color(1f, .9f, .2f, .9f);
        private static readonly Color _contourColor = new Color(.2f, 1f, 1f, .95f);

        public static void DrawLattice(ProxySession session)
        {
            if (session == null || session.IsAlive == false || session.Kind != ProxyKind.Lattice || session.Cols * session.Rows != session.Points.Length)
                return;

            CompareFunction previousZTest = Handles.zTest;
            Handles.zTest = UnityEngine.Rendering.CompareFunction.Always;
            Handles.color = _latticeColor;

            for (int row = 0; row < session.Rows; row++)
            {
                for (int column = 0; column < session.Cols; column++)
                {
                    Transform point = session.Points[row * session.Cols + column];

                    if (point == null)
                        return;

                    if (column < session.Cols - 1 && session.Points[row * session.Cols + column + 1] != null)
                        Handles.DrawLine(point.position, session.Points[row * session.Cols + column + 1].position);

                    if (row < session.Rows - 1 && session.Points[(row + 1) * session.Cols + column] != null)
                        Handles.DrawLine(point.position, session.Points[(row + 1) * session.Cols + column].position);
                }
            }

            Handles.zTest = previousZTest;
        }

        /// <summary>Контур не зависит от сессии прокси: виден при редактировании вида в любом режиме (сетка или вершины).</summary>
        public static void DrawContour(ArtFormsRenderer renderer, ArtFormsView view, ArtContour contour)
        {
            if (renderer == null || view == null || contour == null)
                return;

            Matrix4x4 previousMatrix = Handles.matrix;
            CompareFunction previousZTest = Handles.zTest;
            Handles.matrix = renderer.transform.localToWorldMatrix;
            Handles.zTest = UnityEngine.Rendering.CompareFunction.Always;
            Handles.color = _contourColor;

            float z = view.Offset.z + CONTOUR_Z_BIAS;
            Vector3[] points = new Vector3[contour.Pts.Length + 1];

            for (int i = 0; i < contour.Pts.Length; i++)
                points[i] = new Vector3(contour.Pts[i].x, contour.Pts[i].y, z);

            points[points.Length - 1] = points[0];
            Handles.DrawAAPolyLine(CONTOUR_LINE_WIDTH, points);

            Handles.zTest = previousZTest;
            Handles.matrix = previousMatrix;
        }
    }
}
