using _root.Scripts.ArtMesh.Authoring.ArtConnections;
using UnityEditor;
using UnityEngine;

namespace _root.Scripts.ArtMesh.Editor.ArtConnections
{
    /// <summary>Пункт GameObject/ArtMesh/ArtConnection: оболочка трубки с материалом по умолчанию.</summary>
    public static class ArtConnectionObjectCreator
    {
        private const int CREATE_MENU_PRIORITY = 102;

        [MenuItem("GameObject/ArtMesh/ArtConnection", false, CREATE_MENU_PRIORITY)]
        private static void CreateConnection(MenuCommand command)
        {
            GameObject connection = new GameObject("Art Connection");
            GameObjectUtility.SetParentAndAlign(connection, command.context as GameObject);
            Undo.RegisterCreatedObjectUndo(connection, "Create Art Connection");
            ArtConnectionPreview preview = connection.AddComponent<ArtConnectionPreview>();
            Material material = ArtConnectionSetupTab.DefaultMaterial();

            using (SerializedObject serializedObject = new SerializedObject(preview))
            {
                serializedObject.FindProperty("_character").objectReferenceValue = connection.transform;

                if (material != null)
                    serializedObject.FindProperty("_material").objectReferenceValue = material;

                serializedObject.ApplyModifiedPropertiesWithoutUndo();
            }

            Selection.activeGameObject = connection;
            ArtConnectionEditorWindow.OpenFor(preview);
        }
    }
}
