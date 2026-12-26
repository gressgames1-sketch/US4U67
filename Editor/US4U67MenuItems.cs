using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace US4U67.Editor
{
    public static class US4U67MenuItems
    {
        private const string MenuRoot = "Assets/Create/Scripting/";

        [MenuItem(MenuRoot + "Empty UnityScript", priority = 81)]
        public static void CreateEmptyUnityScript()
        {
            string template =
@"// US4U67 Empty UnityScript (.us)
#pragma strict

function Run() : void {
}
";
            CreateAssetFromTemplate("NewUnityScript.us", template);
        }

        [MenuItem(MenuRoot + "UnityScript Behaviour", priority = 82)]
        public static void CreateUnityScriptBehaviour()
        {
            string template =
@"// US4U67 MonoBehaviour (.us)
#pragma strict

var speed : float = 5.0;

function Start() : void {
}

function Update() : void {
}
";
            CreateAssetFromTemplate("NewUnityScriptBehaviour.us", template);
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