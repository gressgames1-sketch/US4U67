using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using Unity.Scripting.LifecycleManagement;

namespace US4U67.Editor
{
    [ScriptedImporter(3, "js")]
    [NoAutoStaticsCleanup]
    public class US4U67Importer : ScriptedImporter
    {
        private static readonly HashSet<string> PendingImports = new HashSet<string>();
        private static bool _scheduled;

        public override void OnImportAsset(AssetImportContext ctx)
        {
            string source = File.ReadAllText(ctx.assetPath, Encoding.UTF8);
            var textAsset = new TextAsset(source);

            Texture2D icon = US4U67AssetLifecycle.GetOrCreatePaperIcon(64);
            ctx.AddObjectToAsset("main", textAsset, icon);
            ctx.SetMainObject(textAsset);

            if (!US4U67Transpiler.ShouldTranspile(ctx.assetPath))
                return;

            string generatedPath = US4U67Transpiler.GetGeneratedCsPath(ctx.assetPath);
            string generatedDir = Path.GetDirectoryName(generatedPath);
            if (!string.IsNullOrEmpty(generatedDir) && !Directory.Exists(generatedDir))
                Directory.CreateDirectory(generatedDir);

            if (US4U67Transpiler.TryTranspileToCSharp(ctx.assetPath, source, out string csCode))
            {
                bool shouldWrite = true;
                if (File.Exists(generatedPath))
                {
                    string existing = File.ReadAllText(generatedPath, Encoding.UTF8);
                    shouldWrite = existing != csCode;
                }

                if (shouldWrite)
                {
                    File.WriteAllText(generatedPath, csCode, new UTF8Encoding(false));
                    ScheduleImport(generatedPath, ctx.assetPath);
                }
            }
            else if (File.Exists(generatedPath))
            {
                US4U67Diagnostics.LogWarning(ctx.assetPath, 1, 1, "US0202",
                    "Transpilation failed; the previously generated C# is still active.",
                    "Fix the USxxxx errors and save again.");
            }
        }

        private static void ScheduleImport(string generatedPath, string sourceUsPath)
        {
            PendingImports.Add(generatedPath);
            US4U67Diagnostics.LogInfo(
                sourceUsPath,
                "Saved and queued generated C# bridge for compilation."
            );

            if (_scheduled)
                return;

            _scheduled = true;
            EditorApplication.delayCall += FlushPendingImports;
        }

        private static void FlushPendingImports()
        {
            _scheduled = false;
            if (PendingImports.Count == 0)
                return;

            var paths = new List<string>(PendingImports);
            PendingImports.Clear();

            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string path in paths)
                {
                    if (File.Exists(path))
                        AssetDatabase.ImportAsset(path);
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
        }
    }
}