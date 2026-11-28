#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Text;
using ProjectFrontier.Llm;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Player;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ProjectFrontier.Editor
{
    /// <summary>
    /// #36: personal Android development builds with the owner's LLM key injected at build time from local untracked
    /// config (UserSettings/FrontierLlm.json, the git-ignored .env, or FRONTIER_LLM_* environment variables).
    /// The key is written to the git-ignored <see cref="DevKeySourceGenerator.GeneratedPath"/> just for the build and
    /// deleted afterwards. It is never committed, never used by CI, and release builds refuse to run while the file
    /// exists (<see cref="DevKeyReleaseGuard"/>). The proper fix, a server proxy, is #38.
    /// </summary>
    public static class DevKeyBuild
    {
        public const string DefaultApkPath = "Builds/Android/ProjectFrontier-dev.apk";

        [MenuItem("ProjectFrontier/Build/Android Dev APK (embed local key)")]
        public static void BuildAndroidDevApkMenu()
        {
            string result = BuildAndroidDevApk(DefaultApkPath);
            Debug.Log("[DevKey] " + result);
        }

        /// <summary>Development + IL2CPP ARM64 APK at <paramref name="apkPath"/>. Returns a status line (never the key).</summary>
        public static string BuildAndroidDevApk(string apkPath)
        {
            if (!WriteGeneratedSource(out string error)) return "Not built: " + error;
            try
            {
                var options = new BuildPlayerOptions
                {
                    scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                    locationPathName = apkPath,
                    target = BuildTarget.Android,
                    targetGroup = BuildTargetGroup.Android,
                    options = BuildOptions.Development
                };
                BuildReport report = BuildPipeline.BuildPlayer(options);
                return $"{report.summary.result}: {apkPath} ({report.summary.totalSize / (1024 * 1024)} MB, " +
                       $"{report.summary.totalErrors} errors). Key embedded from local config; generated file removed.";
            }
            finally
            {
                DeleteGeneratedSource();
            }
        }

        /// <summary>
        /// Verification without a 15-minute APK build: compiles the Android player scripts with and without
        /// DEVELOPMENT_BUILD and reports whether the embedded-key type (and the key bytes) end up in the player
        /// assembly. Never prints the key.
        /// </summary>
        public static string CheckPlayerCompile()
        {
            var sb = new StringBuilder();
            if (!WriteGeneratedSource(out string error)) return "Not checked: " + error;
            try
            {
                string key = LoadLocalConfig().apiKey.Trim();
                sb.Append("dev: ").Append(CompileAndInspect(development: true, key));
                sb.Append(" | release: ").Append(CompileAndInspect(development: false, key));
            }
            finally
            {
                DeleteGeneratedSource();
            }
            sb.Append(" | generatedFileLeft=").Append(File.Exists(DevKeySourceGenerator.GeneratedPath));
            return sb.ToString();
        }

        private static string CompileAndInspect(bool development, string key)
        {
            string outDir = Path.Combine(Path.GetTempPath(), "pf-devkey-check-" + (development ? "dev" : "rel"));
            if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
            Directory.CreateDirectory(outDir);
            var settings = new ScriptCompilationSettings
            {
                group = BuildTargetGroup.Android,
                target = BuildTarget.Android,
                options = development ? ScriptCompilationOptions.DevelopmentBuild : ScriptCompilationOptions.None
            };
            ScriptCompilationResult result = PlayerBuildInterface.CompilePlayerScripts(settings, outDir);
            string dll = Path.Combine(outDir, "Assembly-CSharp.dll");
            if (!File.Exists(dll)) return $"compile failed ({result.assemblies.Count} assemblies)";
            byte[] bytes = File.ReadAllBytes(dll);
            bool hasType = Contains(bytes, Encoding.ASCII.GetBytes("DevKeyEmbedded"));
            bool hasKey = !string.IsNullOrEmpty(key) && Contains(bytes, Encoding.Unicode.GetBytes(key));
            Directory.Delete(outDir, true);
            return $"type={(hasType ? "yes" : "no")} keyInDll={(hasKey ? "yes" : "no")}";
        }

        private static bool Contains(byte[] haystack, byte[] needle)
        {
            for (int i = 0; i <= haystack.Length - needle.Length; i++)
            {
                int j = 0;
                while (j < needle.Length && haystack[i + j] == needle[j]) j++;
                if (j == needle.Length) return true;
            }
            return false;
        }

        private static LlmEndpointConfig LoadLocalConfig() =>
            LlmEndpointConfig.Load(FrontierLlmManager.ConfigPath, FrontierLlmManager.DotEnvPath);

        private static bool WriteGeneratedSource(out string error)
        {
            if (!DevKeySourceGenerator.TryGenerate(LoadLocalConfig(), out string source, out error)) return false;
            if (!IsGitIgnored(DevKeySourceGenerator.GeneratedPath))
            {
                error = $"{DevKeySourceGenerator.GeneratedPath} is not git-ignored; refusing to write a key there";
                return false;
            }
            Directory.CreateDirectory(DevKeySourceGenerator.GeneratedFolder);
            File.WriteAllText(DevKeySourceGenerator.GeneratedPath, source);
            AssetDatabase.ImportAsset(DevKeySourceGenerator.GeneratedPath, ImportAssetOptions.ForceSynchronousImport);
            return true;
        }

        public static void DeleteGeneratedSource()
        {
            if (AssetDatabase.DeleteAsset(DevKeySourceGenerator.GeneratedPath)) return;
            if (File.Exists(DevKeySourceGenerator.GeneratedPath)) File.Delete(DevKeySourceGenerator.GeneratedPath);
            string meta = DevKeySourceGenerator.GeneratedPath + ".meta";
            if (File.Exists(meta)) File.Delete(meta);
        }

        /// <summary>Asks git whether the path is ignored, so a missing ignore rule can never leak the key into a commit.</summary>
        private static bool IsGitIgnored(string path)
        {
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo("git", $"check-ignore -q \"{path}\"")
                {
                    WorkingDirectory = Path.GetDirectoryName(Application.dataPath) ?? ".",
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using var p = System.Diagnostics.Process.Start(psi);
                p.WaitForExit(10000);
                return p.HasExited && p.ExitCode == 0;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }

    /// <summary>
    /// The "dev key embedded" guard: a release (non-development) build fails while the generated key file exists,
    /// and a development build that will embed it says so loudly in the build log.
    /// </summary>
    public sealed class DevKeyReleaseGuard : IPreprocessBuildWithReport
    {
        public int callbackOrder => -1000;

        public void OnPreprocessBuild(BuildReport report)
        {
            if (!File.Exists(DevKeySourceGenerator.GeneratedPath)) return;
            bool development = (report.summary.options & BuildOptions.Development) != 0;
            if (!development)
                throw new BuildFailedException(
                    $"{DevKeySourceGenerator.GeneratedPath} (embedded LLM dev key) exists. Release builds must not carry a " +
                    "key: delete the file (ProjectFrontier/Build/Delete Embedded Dev Key) and build again.");
            Debug.LogWarning("[DevKey] DEV KEY EMBEDDED in this development build. Personal use only; never distribute (#38).");
        }

        [MenuItem("ProjectFrontier/Build/Delete Embedded Dev Key")]
        private static void DeleteMenu()
        {
            DevKeyBuild.DeleteGeneratedSource();
            Debug.Log("[DevKey] Generated key file removed (if it existed).");
        }
    }
}
#endif
