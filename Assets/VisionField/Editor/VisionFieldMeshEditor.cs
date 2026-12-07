using SinlessDevil.Vision;
using UnityEditor;
using UnityEngine;

namespace SinlessDevil.Vision.EditorTools
{
    /// <summary>The default inspector plus a <b>Rebuild</b> button for editor-time preview.</summary>
    [CustomEditor(typeof(VisionFieldMesh))]
    [CanEditMultipleObjects]
    public class VisionFieldMeshEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space();

            if (!GUILayout.Button("Rebuild", GUILayout.Height(28f)))
                return;

            foreach (Object meshTarget in targets)
                ((VisionFieldMesh)meshTarget).Rebuild();

            SceneView.RepaintAll();
        }
    }
}
