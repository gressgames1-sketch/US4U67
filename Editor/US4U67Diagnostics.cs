using System.Collections.Generic;
using UnityEngine;
using Unity.Scripting.LifecycleManagement;

namespace US4U67.Editor
{
    [NoAutoStaticsCleanup]
    public static class US4U67Diagnostics
    {
        // When set by the Studio, receives a copy of warnings and errors.
        internal static List<string> Capture;

        public static void LogInfo(string assetPath, string message)
        {
            Debug.Log($"[US4U67] {assetPath}: {message}");
        }

        public static void LogWarning(string assetPath, int line, int column, string code, string message, string help)
        {
            Capture?.Add($"[WARNING] line {line}, column {column} - {code}: {message} {help}");
            Debug.LogWarning(
                $"{assetPath}({line},{column}): warning {code}: {message} " +
                $"US4U67 diagnostic guidance: {help}"
            );
        }

        public static void LogError(string assetPath, int line, int column, string code, string message, string help)
        {
            Capture?.Add($"[ERROR] line {line}, column {column} - {code}: {message} {help}");
            Debug.LogError(
                $"{assetPath}({line},{column}): error {code}: {message} " +
                $"US4U67 diagnostic guidance: {help}"
            );
        }
    }
}