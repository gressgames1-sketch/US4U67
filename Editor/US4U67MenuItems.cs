using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace US4U67.Editor
{
    public static class US4U67MenuItems
    {
        private const string MenuName = "JavaScript (UnityScript)";

        // Controls where the entry sits next to the C# options.
        private const int MenuPriority = 81;

        [MenuItem("Assets/Create/" + MenuName, priority = MenuPriority)]
        [MenuItem("Assets/Create/Scripting/" + MenuName, priority = MenuPriority)]
        public static void CreateUnityScript()
        {
            string template =
@"#pragma strict

function Start () {

}

function Update () {

}
";
            CreateAssetFromTemplate("NewBehaviourScript.js", template);
        }

        private static void CreateAssetFromTemplate(string defaultFileName, string content)
        {
            string folderPath = GetSelectedFolderPath();
            string tempPath = Path.Combine(Path.GetTempPath(), "us67_" + defaultFileName);

            File.WriteAllText(tempPath, content, new UTF8Encoding(false));

            string targetPath = Path.Combine(folderPath, defaultFileName).Replace("\\", "/");
            ProjectWindowUtil.CreateScriptAssetFromTemplateFile(tempPath, targetPath);
        }

        private static string GetSelectedFolderPath()
        {
            Object selected = Selection.activeObject;
            if (selected == null)
                return "Assets";

            string path = AssetDatabase.GetAssetPath(selected);
            if (string.IsNullOrEmpty(path))
                return "Assets";

            if (Directory.Exists(path))
                return path;

            return Path.GetDirectoryName(path)?.Replace("\\", "/") ?? "Assets";
        }
    }
}