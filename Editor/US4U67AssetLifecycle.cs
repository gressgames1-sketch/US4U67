using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEngine;
using Unity.Scripting.LifecycleManagement;

namespace US4U67.Editor
{
    [NoAutoStaticsCleanup]
    public class US4U67AssetLifecycle : AssetPostprocessor
    {
        private static readonly Dictionary<int, Texture2D> IconCache = new Dictionary<int, Texture2D>();

        private static readonly string[] GlyphJ =
        {
            "00111",
            "00010",
            "00010",
            "00010",
            "00010",
            "10010",
            "01100"
        };

        private static readonly string[] GlyphS =
        {
            "01111",
            "10000",
            "10000",
            "01110",
            "00001",
            "00001",
            "11110"
        };

        [InitializeOnLoadMethod]
        private static void HookProjectIcons()
        {
            EditorApplication.projectWindowItemOnGUI -= OnProjectWindowItemGUI;
            EditorApplication.projectWindowItemOnGUI += OnProjectWindowItemGUI;
        }

        [OnOpenAsset(1)]
        private static bool OnOpenUsAsset(EntityId entityId, int line)
        {
            string path = AssetDatabase.GetAssetPath(entityId);
            if (string.IsNullOrEmpty(path) || !path.EndsWith(".js", StringComparison.OrdinalIgnoreCase))
                return false;

            US4U67StudioWindow.OpenScript(path);
            return true;
        }

        private static void OnPostprocessAllAssets(
            string[] importedAssets,
            string[] deletedAssets,
            string[] movedAssets,
            string[] movedFromAssetPaths)
        {
            foreach (string deleted in deletedAssets)
            {
                if (deleted.EndsWith(".js", StringComparison.OrdinalIgnoreCase))
                    DeleteGeneratedCs(deleted);
            }

            for (int i = 0; i < movedAssets.Length; i++)
            {
                string oldPath = movedFromAssetPaths[i];
                string newPath = movedAssets[i];

                if (!oldPath.EndsWith(".js", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (newPath.EndsWith(".js", StringComparison.OrdinalIgnoreCase) && US4U67Transpiler.ShouldTranspile(newPath))
                {
                    string from = oldPath, to = newPath;
                    EditorApplication.delayCall += () => MoveGenerated(from, to);
                }
                else
                {
                    DeleteGeneratedCs(oldPath);
                }
            }
        }

        private static void MoveGenerated(string oldPath, string newPath)
        {
            string from = US4U67Transpiler.GetGeneratedCsPath(oldPath);
            string to = US4U67Transpiler.GetGeneratedCsPath(newPath);

            // Ignore case so a case-only rename never deletes the file on Windows.
            if (!string.Equals(from, to, StringComparison.OrdinalIgnoreCase) && File.Exists(from))
            {
                // On rename the importer may already have written a new file under the new name.
                // Nothing references it yet, so replace it with the old one to keep the GUID.
                if (File.Exists(to))
                    DeleteGeneratedCs(newPath);

                Directory.CreateDirectory(Path.GetDirectoryName(to));
                AssetDatabase.Refresh();
                string error = AssetDatabase.MoveAsset(from, to);
                if (!string.IsNullOrEmpty(error))
                    US4U67Diagnostics.LogWarning(newPath, 1, 1, "US0203", error, "Attach the script to the object again.");
            }

            AssetDatabase.ImportAsset(newPath, ImportAssetOptions.ForceUpdate);
        }

        private static void DeleteGeneratedCs(string usPath)
        {
            string generatedPath = US4U67Transpiler.GetGeneratedCsPath(usPath);
            if (AssetDatabase.LoadMainAssetAtPath(generatedPath) != null)
            {
                AssetDatabase.DeleteAsset(generatedPath);
                return;
            }

            if (File.Exists(generatedPath))
                File.Delete(generatedPath);

            string metaPath = generatedPath + ".meta";
            if (File.Exists(metaPath))
                File.Delete(metaPath);
        }

        private static void OnProjectWindowItemGUI(string guid, Rect selectionRect)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (string.IsNullOrEmpty(path) || !path.EndsWith(".js", StringComparison.OrdinalIgnoreCase))
                return;

            Rect iconRect;
            int bucket;

            if (selectionRect.height <= 20f)
            {
                bucket = 32;
                iconRect = new Rect(selectionRect.x + 2f, selectionRect.y + 1f, 16f, 16f);
            }
            else
            {
                float size = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(selectionRect.width, selectionRect.height - 18f)), 24, 128);
                bucket = size <= 64 ? 64 : 128;
                iconRect = new Rect(
                    selectionRect.x + (selectionRect.width - size) * 0.5f,
                    selectionRect.y + 2f,
                    size,
                    size
                );
            }

            Texture2D icon = GetOrCreatePaperIcon(bucket);
            GUI.DrawTexture(iconRect, icon, ScaleMode.ScaleToFit, true);
        }

        public static Texture2D GetOrCreatePaperIcon(int bucket)
        {
            if (IconCache.TryGetValue(bucket, out Texture2D cached) && cached != null)
                return cached;

            var tex = new Texture2D(bucket, bucket, TextureFormat.RGBA32, false)
            {
                name = $"US4U67_PaperIcon_{bucket}",
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear
            };

            Color transparent = new Color(0f, 0f, 0f, 0f);
            Color paper = new Color(1f, 1f, 1f, 1f);
            Color letters = new Color(0.22f, 0.62f, 0.86f, 1f);
            Color foldDark = new Color(0.80f, 0.82f, 0.85f, 1f);
            Color border = new Color(0.12f, 0.12f, 0.13f, 1f);

            int padX = Mathf.Max(2, bucket / 7);
            int padY = Mathf.Max(1, bucket / 16);
            int foldSize = Mathf.Max(5, bucket / 5);
            int borderThickness = Mathf.Max(1, bucket / 22);

            int left = padX;
            int right = bucket - 1 - padX;
            int bottom = padY;
            int top = bucket - 1 - padY;

            for (int y = 0; y < bucket; y++)
                for (int x = 0; x < bucket; x++)
                    tex.SetPixel(x, y, transparent);

            for (int y = bottom; y <= top; y++)
            {
                for (int x = left; x <= right; x++)
                {
                    int dxFromRight = right - x;
                    int dyFromTop = top - y;

                    if (dxFromRight + dyFromTop < foldSize)
                        continue;

                    bool isBorder =
                        x < left + borderThickness ||
                        x > right - borderThickness ||
                        y < bottom + borderThickness ||
                        y > top - borderThickness;

                    int distToFold = Mathf.Abs((dxFromRight + dyFromTop) - foldSize);
                    if (distToFold <= Mathf.Max(0, borderThickness - 1))
                        isBorder = true;

                    tex.SetPixel(x, y, isBorder ? border : paper);
                }
            }

            for (int dy = 0; dy < foldSize; dy++)
            {
                for (int dx = 0; dx < foldSize; dx++)
                {
                    if (dx + dy > foldSize)
                        continue;

                    int px = (right - foldSize) + dx;
                    int py = (top - foldSize) + dy;

                    if (px < left || px > right || py < bottom || py > top)
                        continue;

                    bool isEdge = dx == 0 || dy == 0 || (dx + dy == foldSize);
                    tex.SetPixel(px, py, isEdge ? border : foldDark);
                }
            }

            int glyphW = 5;
            int glyphH = 7;
            int spacing = 1;
            int totalGlyphCols = glyphW * 2 + spacing;

            int usableW = (right - left) - borderThickness * 3;
            int usableH = (top - bottom) - foldSize - borderThickness * 2;
            int scale = Mathf.Max(1, Mathf.Min(usableW / totalGlyphCols, usableH / glyphH));

            int textW = totalGlyphCols * scale;
            int textH = glyphH * scale;
            int startX = left + ((right - left) - textW) / 2;
            int startY = bottom + ((top - bottom - foldSize / 2) - textH) / 2;

            DrawGlyph(tex, GlyphJ, startX, startY, scale, letters);
            DrawGlyph(tex, GlyphS, startX + (glyphW + spacing) * scale, startY, scale, letters);

            tex.Apply();
            IconCache[bucket] = tex;
            return tex;
        }

        private static void DrawGlyph(Texture2D tex, string[] glyph, int startX, int startY, int scale, Color color)
        {
            int rows = glyph.Length;
            for (int r = 0; r < rows; r++)
            {
                string row = glyph[rows - 1 - r];
                for (int c = 0; c < row.Length; c++)
                {
                    if (row[c] != '1')
                        continue;

                    for (int sy = 0; sy < scale; sy++)
                    {
                        for (int sx = 0; sx < scale; sx++)
                        {
                            int px = startX + c * scale + sx;
                            int py = startY + r * scale + sy;
                            if (px >= 0 && px < tex.width && py >= 0 && py < tex.height)
                                tex.SetPixel(px, py, color);
                        }
                    }
                }
            }
        }
    }
}