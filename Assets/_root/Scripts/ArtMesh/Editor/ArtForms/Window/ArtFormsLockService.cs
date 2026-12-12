using UnityEditor;
using UnityEngine;

using _root.Scripts.ArtMesh.Editor.ArtForms.Proxies;

namespace _root.Scripts.ArtMesh.Editor.ArtForms.Window
{
    /// <summary>Блокировка вершин внешнего кольца. Контекст только вызывает.</summary>
    public static class ArtFormsLockService
    {
        public static string Lock(ArtFormsEditorContext context, bool lockIt)
        {
            if (context.HasVertexSession == false)
                return "Vertex proxies are required.";

            ProxySession session = context.Session;
            int rings = ProxySelectionTools.Rings(session);

            if (rings == 0)
                return "The mesh topology is not radial.";

            int rayCount = ProxySelectionTools.Rays(session);
            int first = 1 + (rings - 1) * rayCount;
            int count = 0;

            foreach (int index in ProxySelectionTools.SelectedIndices(session))
            {
                if (index < first || index >= first + rayCount)
                    continue;

                if (lockIt)
                    session.LockedVertices.Add(index);
                else
                    session.LockedVertices.Remove(index);

                count++;
            }

            SceneView.RepaintAll();

            if (count == 0)
                return "Select outer-ring vertices.";

            string countText = count.ToString();
            string totalText = session.LockedVertices.Count.ToString();
            string action;

            if (lockIt)
                action = "Locked: ";
            else
                action = "Unlocked: ";

            return action + countText + ". Total locked: " + totalText + ".";
        }

        public static string Clear(ArtFormsEditorContext context)
        {
            if (context.Session == null)
                return "";

            context.Session.LockedVertices.Clear();
            SceneView.RepaintAll();
            return "Locks cleared.";
        }
    }
}
