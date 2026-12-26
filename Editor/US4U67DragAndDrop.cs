using System;
using UnityEditor;
using UnityEngine;

namespace US4U67.Editor
{
    // Uses editor drop handlers instead of the per-row Hierarchy IMGUI callback.
    [InitializeOnLoad]
    public static class US4U67DragAndDrop
    {
        static US4U67DragAndDrop()
        {
            DragAndDrop.RemoveDropHandlerV2(OnHierarchyDrop);
            DragAndDrop.RemoveDropHandlerV2(OnInspectorDrop);
            DragAndDrop.AddDropHandlerV2(OnHierarchyDrop);
            DragAndDrop.AddDropHandlerV2(OnInspectorDrop);
        }

        private static DragAndDropVisualMode OnHierarchyDrop(
            EntityId targetId, HierarchyDropFlags dropMode, Transform parent, bool perform)
        {
            string usPath = FindDraggedUsAsset();
            if (usPath == null || (dropMode & HierarchyDropFlags.DropUpon) == 0)
                return DragAndDropVisualMode.None;

            GameObject target = EditorUtility.EntityIdToObject(targetId) as GameObject;
            if (target == null)
                return DragAndDropVisualMode.None;

            if (perform)
                Attach(usPath, target);
            return DragAndDropVisualMode.Copy;
        }

        private static DragAndDropVisualMode OnInspectorDrop(UnityEngine.Object[] targets, bool perform)
        {
            string usPath = FindDraggedUsAsset();
            if (usPath == null || targets == null || targets.Length == 0 || !(targets[0] is GameObject))
                return DragAndDropVisualMode.None;

            if (perform)
                foreach (UnityEngine.Object target in targets)
                    if (target is GameObject)
                        Attach(usPath, (GameObject)target);

            return DragAndDropVisualMode.Copy;
        }

        private static void Attach(string usPath, GameObject target)
        {
            string generatedPath = US4U67Transpiler.GetGeneratedCsPath(usPath);
            MonoScript script = AssetDatabase.LoadAssetAtPath<MonoScript>(generatedPath);
            Type type = script != null ? script.GetClass() : null;

            if (type != null && typeof(Component).IsAssignableFrom(type))
            {
                Undo.AddComponent(target, type);
                return;
            }

            string message, help;
            if (script == null)
            {
                message = "The generated C# does not exist yet: " + generatedPath;
                help = "Check the Console for USxxxx errors and reimport the .us file.";
            }
            else if (type == null)
            {
                message = "The generated C# has not been compiled yet.";
                help = "Fix all compile errors in the Console and try again.";
            }
            else
            {
                message = "Class '" + type.Name + "' is not a MonoBehaviour.";
                help = "Add Start(), Update() or another Unity method to the .us file.";
            }

            US4U67Diagnostics.LogWarning(usPath, 1, 1, "US0201", message, help);
        }

        private static string FindDraggedUsAsset()
        {
            if (DragAndDrop.paths == null)
                return null;

            foreach (string path in DragAndDrop.paths)
                if (!string.IsNullOrEmpty(path) && path.EndsWith(".us", StringComparison.OrdinalIgnoreCase))
                    return path;

            return null;
        }
    }
}
