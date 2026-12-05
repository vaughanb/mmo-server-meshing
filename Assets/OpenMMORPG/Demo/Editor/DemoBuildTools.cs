using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
#if UNITY_6000_0_OR_NEWER
using UnityEditor.Build.Profile;
#endif
using UnityEngine;
using UnityEngine.Rendering;

namespace MultiplayerARPG.Demo.EditorTools
{
    public static class DemoBuildTools
    {
        public const string DemoServerProfilePath = "Assets/OpenMMORPG/Demo/Build Profiles/Demo Map Server.asset";
        public const string ServerBuildRelativePath = "builds/OpenMMORPG.exe";

        public static readonly string[] DemoScenes = new string[]
        {
            "Assets/OpenMMORPG/Demo/Scenes/00Init.unity",
            "Assets/OpenMMORPG/Demo/Scenes/01Home.unity",
            "Assets/OpenMMORPG/Demo/Scenes/DemoMap.unity",
            "Assets/OpenMMORPG/Demo/Scenes/DemoDungeon.unity",
        };

        public static string GetServerBuildFullPath()
        {
            return Path.Combine(Path.GetDirectoryName(Application.dataPath), ServerBuildRelativePath);
        }

        public static bool IsServerBuilt()
        {
            return File.Exists(GetServerBuildFullPath());
        }

        [MenuItem("Tools/Open MMORPG/Demo/Build Demo Map Server", false, 1)]
        [MenuItem("Tools/Open MMORPG/Build/Build Demo Map Server", false, -1001)]
        public static void BuildDemoMapServerMenu()
        {
            BuildDemoMapServer(false);
        }

        /// <summary>
        /// Whether every Quality level renders with a pipeline asset, its own or the project's default. On one that
        /// doesn't, a build can't use the pipeline's settings to skip shader variants. The URP terrain shader's
        /// variants alone then take Unity 7 hours and tens of gigabytes to list, though the server keeps none.
        /// </summary>
        internal static bool EveryQualityLevelHasAPipeline()
        {
            if (GraphicsSettings.defaultRenderPipeline != null)
                return true;
            int levels = QualitySettings.names.Length;
            for (int i = 0; i < levels; ++i)
            {
                if (QualitySettings.GetRenderPipelineAssetAt(i) == null)
                    return false;
            }
            return levels > 0;
        }

        /// <summary>
        /// Before a server build, makes sure the project has a render pipeline (see <see cref="EveryQualityLevelHasAPipeline"/>),
        /// offering the demo's. False if it hasn't and the build should not start.
        /// </summary>
        private static bool EnsureRenderPipeline(bool silent)
        {
            if (EveryQualityLevelHasAPipeline())
                return true;
            const string problem = "This project has no default render pipeline asset (Project Settings > Graphics), and " +
                                   "not every Quality level has one. A server build without one can run for hours and use " +
                                   "tens of gigabytes of memory on URP's shaders.";
            if (silent || AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(DemoWelcomeWindow.RenderPipelinePath) == null)
            {
                Debug.LogError("[Open MMORPG] Didn't build the Demo Map Server. " + problem +
                               " Set a default render pipeline asset first.");
                if (!silent)
                    EditorUtility.DisplayDialog("No Render Pipeline", problem + "\n\nSet a default render pipeline asset first.", "OK");
                return false;
            }
            if (!EditorUtility.DisplayDialog("No Render Pipeline",
                    problem + "\n\nUse the demo's URP asset? It becomes the project's default, and each Quality level " +
                    "gets one, as with Use Demo Render Pipeline in the Welcome window.",
                    "Use It and Build", "Cancel"))
                return false;
            DemoWelcomeWindow.ApplyDemoPipeline();
            return EveryQualityLevelHasAPipeline();
        }

        public static bool BuildDemoMapServer(bool silent = false)
        {
            if (!EnsureRenderPipeline(silent))
                return false;

            string fullExePath = GetServerBuildFullPath();
            string buildDir = Path.GetDirectoryName(fullExePath);

            if (!Directory.Exists(buildDir))
            {
                Directory.CreateDirectory(buildDir);
            }

            BuildReport report = null;

#if UNITY_6000_0_OR_NEWER
            BuildProfile profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(DemoServerProfilePath);
            if (profile != null)
            {
                try
                {
                    Debug.Log($"[Open MMORPG] Building Demo Map Server using profile '{profile.name}' to: {fullExePath}");
                    var profileOptions = new BuildPlayerWithProfileOptions
                    {
                        buildProfile = profile,
                        locationPathName = fullExePath,
                        options = BuildOptions.None,
                    };
                    report = BuildPipeline.BuildPlayer(profileOptions);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[Open MMORPG] Profile build threw exception: {ex.Message}. Falling back to standard standalone build...");
                }
            }
#endif

            // Fallback only if the profile couldn't be used. A profile build that ran and failed, or was cancelled,
            // isn't followed by another build.
            if (report == null)
            {
                Debug.Log($"[Open MMORPG] Building Demo Map Server using standalone player fallback to: {fullExePath}");
                var playerOptions = new BuildPlayerOptions
                {
                    scenes = DemoScenes,
                    locationPathName = fullExePath,
                    target = EditorUserBuildSettings.activeBuildTarget,
                    subtarget = (int)StandaloneBuildSubtarget.Player,
                    options = BuildOptions.None,
                };
                report = BuildPipeline.BuildPlayer(playerOptions);
            }

            bool success = report != null && report.summary.result == BuildResult.Succeeded;

            if (success)
            {
                Debug.Log($"[Open MMORPG] Demo Map Server successfully built! Output: {fullExePath} (Duration: {report.summary.totalTime.TotalSeconds:F1}s)");
                if (!silent)
                {
                    EditorUtility.DisplayDialog(
                        "Demo Map Server Built",
                        $"The Demo Map Server has been successfully built to:\n\n{fullExePath}\n\nYou can now open '00Init' and press Play to experience the demo!",
                        "OK");
                }
            }
            else if (report != null && report.summary.result == BuildResult.Cancelled)
            {
                Debug.Log("[Open MMORPG] The Demo Map Server build was cancelled.");
            }
            else
            {
                string errors = report != null ? $"Errors: {report.summary.totalErrors}" : "Unknown error";
                Debug.LogError($"[Open MMORPG] Failed to build Demo Map Server. {errors}");
                if (!silent)
                {
                    EditorUtility.DisplayDialog(
                        "Build Failed",
                        $"Failed to build the Demo Map Server.\n\n{errors}\n\nPlease check the Unity Console for detailed build errors.",
                        "OK");
                }
            }

            return success;
        }
    }
}
