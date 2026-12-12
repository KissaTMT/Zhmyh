using UnityEditor;

using ArtContour = _root.Scripts.ArtMesh.Editor.ArtForms.Contour.Contour;
using _root.Scripts.ArtMesh.Editor.ArtForms.Contour;
using _root.Scripts.ArtMesh.Editor.ArtForms.Core;

namespace _root.Scripts.ArtMesh.Editor.ArtForms.Window
{
    /// <summary>Прокрутка кольца по контуру. Контекст только вызывает.</summary>
    public static class ArtFormsSpinService
    {
        public static string Begin(ArtFormsEditorContext context)
        {
            if (context.HasVertexSession == false)
                return "Vertex proxies are required.";

            ArtFormsAuthoring authoring = context.Authoring(true);

            if (authoring == null)
                return "No authoring data.";

            string error;
            ArtContour contour = context.Contours.Get(authoring.ContourSprite, context.ContourOptions.MirrorContour, authoring.Build.AlphaThreshold, true, out error);

            if (contour == null)
                return error;

            context.Spin = RimSpinSession.Begin(context.Session, contour, context.ContourOptions, out error);
            context.SpinValue = 0f;
            return context.Spin == null ? error : "";
        }

        public static void Apply(ArtFormsEditorContext context, float value)
        {
            if (context.Spin == null)
                return;

            context.SpinValue = value;
            context.Spin.Apply(value);
            SceneView.RepaintAll();
        }

        public static void End(ArtFormsEditorContext context, bool keep)
        {
            if (context.Spin == null)
                return;

            if (keep == false)
                context.Spin.Cancel();

            context.Spin = null;
            context.SpinValue = 0f;
            SceneView.RepaintAll();
        }
    }
}
