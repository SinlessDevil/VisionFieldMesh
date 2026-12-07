using UnityEditor;
using UnityEngine;

namespace Code.Editors
{
    public class LevelPathHotkeyEditorWindow : EditorWindow
    {
        private const string InsertKeyPrefsKey = "ColliderMesh_InsertKey";
        private const string DeleteKeyPrefsKey = "ColliderMesh_DeleteKey";

        [MenuItem("Tools/Level Path Hotkeys Settings")]
        private static void OpenWindow() => GetWindow<LevelPathHotkeyEditorWindow>("Level Path Hotkeys").Show();

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Level Path Hotkey Settings", EditorStyles.boldLabel);
            DrawKey("Add Point Key", InsertKeyPrefsKey, KeyCode.Q);
            DrawKey("Delete Point Key", DeleteKeyPrefsKey, KeyCode.E);
        }

        private static void DrawKey(string label, string prefsKey, KeyCode defaultKey)
        {
            KeyCode current = (KeyCode)EditorPrefs.GetInt(prefsKey, (int)defaultKey);
            KeyCode selected = (KeyCode)EditorGUILayout.EnumPopup(label, current);
            if (selected != current)
                EditorPrefs.SetInt(prefsKey, (int)selected);
        }
    }
}
