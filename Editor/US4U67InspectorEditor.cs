using System.IO;
using UnityEditor;
using UnityEngine;

namespace US4U67.Editor
{
    [CustomEditor(typeof(TextAsset))]
    public class US4U67InspectorEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            string path = AssetDatabase.GetAssetPath(target);
            if (string.IsNullOrEmpty(path) || !path.EndsWith(".js", System.StringComparison.OrdinalIgnoreCase))
            {
                var other = target as TextAsset;
                if (other != null)
                {
                    string text = other.text.Length > 7000 ? other.text.Substring(0, 7000) + "..." : other.text;
                    EditorGUILayout.TextArea(text);
                }
                return;
            }

            Texture2D icon = US4U67AssetLifecycle.GetOrCreatePaperIcon(64);
            string generatedPath = US4U67Transpiler.GetGeneratedCsPath(path);
            bool hasGenerated = File.Exists(generatedPath);

            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
            GUILayout.Label(icon, GUILayout.Width(40), GUILayout.Height(40));
            EditorGUILayout.BeginVertical();
            EditorGUILayout.LabelField(Path.GetFileName(path), EditorStyles.boldLabel);
            EditorGUILayout.LabelField("US4U67 UnityScript Source", EditorStyles.miniLabel);
            EditorGUILayout.LabelField(
                hasGenerated ? $"Bridge: {generatedPath}" : "Bridge: Skipped / Pending",
                EditorStyles.miniLabel
            );
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(4);
            GUI.enabled = false;
            EditorGUILayout.TextArea(((TextAsset)target).text, GUILayout.MinHeight(140));
            GUI.enabled = true;
        }
    }
}