using UnityEditor;
using UnityEngine;

namespace _Project._root.Scripts.ArtMesh.ArtForms.Editor.Scene
{
    /// <summary>Ставит Scene-камеру на ось −Z детали (лицевая сторона при отсечении), чтобы инструменты двигали точки в плоскости детали.</summary>
    public static class SceneViewAligner
    {
        public static void AlignToFront(Transform part)
        {
            SceneView sceneView = SceneView.lastActiveSceneView;

            if (sceneView == null || part == null)
                return;

            sceneView.LookAt(part.position, Quaternion.LookRotation(part.forward, part.up), sceneView.size);
            sceneView.Repaint();
        }
    }
}
