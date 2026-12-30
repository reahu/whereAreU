using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using WhereAreU.Core.Common;

namespace WhereAreU.Editor.Build
{
    /// <summary>
    /// Builds the Windows x64 standalone player into <c>Builds/Windows/WhereAreU.exe</c>
    /// (ignored by Git) using the enabled scenes in <see cref="EditorBuildSettings"/>.
    /// </summary>
    public static class BuildPlayer
    {
        private const string DefaultOutputRelativePath = "Builds/Windows/WhereAreU.exe";
        private const string OutputArg = "-buildOutput";
        private const string DevelopmentArg = "-development";

        /// <summary>
        /// Builds the Windows x64 player from the Unity Editor menu.
        /// </summary>
        [MenuItem("Tools/Where Are U/Build Windows Player")]
        public static void BuildWindowsFromMenu()
        {
            var exePath = GetDefaultExecutablePath();
            BuildWindows(exePath, development: false);
        }

        /// <summary>
        /// Batch-mode entry point invoked by <c>Tools/build.ps1</c>.
        /// Accepts optional <c>-buildOutput &lt;path&gt;</c> and <c>-development</c> arguments.
        /// </summary>
        public static void BuildWindowsBatch()
        {
            var args = Environment.GetCommandLineArgs();
            var exePath = ResolveExecutablePath(GetArgValue(args, OutputArg));
            var development = HasFlag(args, DevelopmentArg);

            try
            {
                var report = BuildWindows(exePath, development);
                if (report.summary.result != BuildResult.Succeeded)
                {
                    EditorApplication.Exit(1);
                }
            }
            catch (Exception ex)
            {
                Log.Exception(ex);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>
        /// Performs a Windows x64 build at <paramref name="executablePath"/> and returns Unity's <see cref="BuildReport"/>.
        /// </summary>
        public static BuildReport BuildWindows(string executablePath, bool development)
        {
            if (string.IsNullOrWhiteSpace(executablePath))
            {
                throw new ArgumentException("Executable path must not be empty.", nameof(executablePath));
            }

            var scenes = CollectEnabledScenes();
            if (scenes.Length == 0)
            {
                throw new InvalidOperationException("No enabled scenes found in EditorBuildSettings.");
            }

            var fullExePath = Path.GetFullPath(executablePath);
            var outputDir = Path.GetDirectoryName(fullExePath);
            if (string.IsNullOrEmpty(outputDir))
            {
                throw new InvalidOperationException($"Cannot determine output directory for '{fullExePath}'.");
            }

            PrepareOutputDirectory(outputDir);

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = fullExePath,
                target = BuildTarget.StandaloneWindows64,
                options = development ? BuildOptions.Development : BuildOptions.None,
            };

            Log.Info($"[BuildPlayer] Starting Windows x64 build ({scenes.Length} scene(s), development={development}) -> '{fullExePath}'");
            var report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                var sizeMb = summary.totalSize / (1024d * 1024d);
                Log.Info(
                    $"[BuildPlayer] Succeeded in {summary.totalTime.TotalSeconds:F1}s | " +
                    $"{sizeMb:F1} MB | warnings={summary.totalWarnings} | output='{fullExePath}'");
            }
            else
            {
                Log.Error(
                    $"[BuildPlayer] Failed: result={summary.result}, errors={summary.totalErrors}, " +
                    $"warnings={summary.totalWarnings}, output='{fullExePath}'");
            }

            return report;
        }

        private static string[] CollectEnabledScenes()
        {
            var projectRoot = GetProjectRoot();
            var enabled = new List<string>();

            foreach (var scene in EditorBuildSettings.scenes)
            {
                if (!scene.enabled || string.IsNullOrWhiteSpace(scene.path))
                {
                    continue;
                }

                var fullScenePath = Path.GetFullPath(Path.Combine(projectRoot, scene.path));
                if (!File.Exists(fullScenePath))
                {
                    throw new FileNotFoundException($"Enabled build scene is missing: '{scene.path}'.", fullScenePath);
                }

                enabled.Add(scene.path);
            }

            return enabled.ToArray();
        }

        private static void PrepareOutputDirectory(string outputDir)
        {
            var buildsRoot = Path.GetFullPath(Path.Combine(GetProjectRoot(), "Builds"));
            var normalizedDir = Path.GetFullPath(outputDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var buildsPrefix = buildsRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;

            // Only clean directories strictly inside <ProjectRoot>/Builds/ to prevent accidental deletion elsewhere.
            if (Directory.Exists(normalizedDir)
                && normalizedDir.StartsWith(buildsPrefix, StringComparison.OrdinalIgnoreCase))
            {
                Directory.Delete(normalizedDir, recursive: true);
            }

            Directory.CreateDirectory(normalizedDir);
        }

        private static string GetProjectRoot()
        {
            return Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        }

        private static string GetDefaultExecutablePath()
        {
            return Path.GetFullPath(Path.Combine(GetProjectRoot(), DefaultOutputRelativePath));
        }

        private static string ResolveExecutablePath(string rawPath)
        {
            if (string.IsNullOrWhiteSpace(rawPath))
            {
                return GetDefaultExecutablePath();
            }

            var full = Path.IsPathRooted(rawPath)
                ? Path.GetFullPath(rawPath)
                : Path.GetFullPath(Path.Combine(GetProjectRoot(), rawPath));

            return full.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                ? full
                : Path.Combine(full, "WhereAreU.exe");
        }

        private static string GetArgValue(string[] args, string key)
        {
            for (var i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], key, StringComparison.OrdinalIgnoreCase))
                {
                    return args[i + 1];
                }
            }

            return null;
        }

        private static bool HasFlag(string[] args, string flag)
        {
            for (var i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
