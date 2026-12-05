using System;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpenMMORPG.Setup
{
    /// <summary>
    /// Imports the project settings the kit expects: input, physics, tags and layers,
    /// quality and time.
    ///
    /// These settings ship inside the kit so that a project importing it, for example
    /// from the Asset Store, is not left running on Unity's defaults.
    ///
    /// The import finishes after the call that starts it has returned: Unity shows its import
    /// window and reports the outcome through AssetDatabase's importPackage events. Once the
    /// archive has been imported, through this menu item or by hand, the console says whether the
    /// kit's tags and layers are all there (see <see cref="ProjectSettingsCheck"/>). Unity 7 also
    /// warns that it can't verify the archive because it has no signature. That warning doesn't
    /// mean the import failed.
    ///
    /// The archive's Quality levels have no render pipeline asset, so that they suit URP and HDRP
    /// alike. A project that sets its pipeline only on its Quality levels, as Unity 7's URP template
    /// does, would lose it and drop to the Built-in Render Pipeline. So the import remembers the
    /// pipeline the project renders with and, if the new levels leave it with none, makes that
    /// pipeline the project's default.
    /// </summary>
    [InitializeOnLoad]
    public static class ProjectSettingsInstaller
    {
        internal const string ARCHIVE_NAME = "OpenMMORPG_Settings";
        private const string RELEASES_URL = "https://github.com/open-mmorpg/OpenMMORPG/releases";
        private const string ReportPendingKey = "OpenMMORPG.ProjectSettingsInstaller.ReportPending";
        private const string PipelineKey = "OpenMMORPG.ProjectSettingsInstaller.Pipeline";

        /// <summary>Files the archive replaces, shown before anything is overwritten.</summary>
        private static readonly string[] ReplacedFiles =
        {
            "ProjectSettings/DynamicsManager.asset",
            "ProjectSettings/InputManager.asset",
            "ProjectSettings/ProjectSettings.asset",
            "ProjectSettings/QualitySettings.asset",
            "ProjectSettings/TagManager.asset",
            "ProjectSettings/TimeManager.asset",
        };

        static ProjectSettingsInstaller()
        {
            AssetDatabase.importPackageStarted += OnImportStarted;
            AssetDatabase.importPackageCompleted += OnImportCompleted;
            AssetDatabase.importPackageFailed += OnImportFailed;
            AssetDatabase.importPackageCancelled += OnImportCancelled;
            // The new settings can recompile scripts. The report waits for that, across the domain reload.
            if (SessionState.GetBool(ReportPendingKey, false))
                EditorApplication.update += ReportWhenSettled;
        }

        [MenuItem("Tools/Open MMORPG/Install/Import Project Settings", false, -1000)]
        private static void ImportProjectSettings()
        {
            Import(true);
        }

        /// <summary>
        /// Starts importing the settings archive through Unity's import window, and returns before it
        /// finishes. With <paramref name="confirm"/>, first lists the files it replaces and asks. Without,
        /// the caller has already said what the import does.
        /// </summary>
        public static void Import(bool confirm)
        {
            string path = FindArchive();
            if (string.IsNullOrEmpty(path))
            {
                EditorUtility.DisplayDialog(
                    "Settings Not Found",
                    "Could not find " + ARCHIVE_NAME + ".unitypackage in this project.\n\n" +
                    "It normally sits in the kit's Tools/Install folder. Reimport the kit, or download the " +
                    "archive from " + RELEASES_URL + " and import it through Assets > Import Package > Custom Package.",
                    "OK");
                return;
            }

            string fileList = string.Join("\n", ReplacedFiles);
            bool proceed = !confirm || EditorUtility.DisplayDialog(
                "Import Open MMORPG Project Settings",
                "This replaces the following files:\n\n" + fileList + "\n\n" +
                "Input, physics, tags and layers, quality and time settings will then match what the kit " +
                "expects. Anything you have customised in those files is lost, so do this on a new project " +
                "or when you want to reset them.\n\n" +
                "Unity will ask once more before importing.",
                "Import Settings", "Cancel");

            if (!proceed)
                return;

            SessionState.EraseString(PipelineKey);
            RememberPipeline();
            // Interactive on purpose: Unity lists what will be written and the user can
            // still back out or deselect individual files.
#if UNITY_6000_6_OR_NEWER
            UnityEditor.AssetPackage.Package.Import(path, true);
#else
            AssetDatabase.ImportPackage(path, true);
#endif
        }

        /// <summary>
        /// Locates the archive by name rather than a fixed path, so it still works when
        /// the kit folder has been renamed or moved.
        /// </summary>
        internal static string FindArchive()
        {
            foreach (string guid in AssetDatabase.FindAssets(ARCHIVE_NAME))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!string.IsNullOrEmpty(path) && path.EndsWith(ARCHIVE_NAME + ".unitypackage"))
                    return path;
            }

            return null;
        }

        /// <summary>Whether an importPackage event is about the settings archive. Unity passes the archive's name, or its path.</summary>
        internal static bool IsSettingsArchive(string packageName)
        {
            if (string.IsNullOrEmpty(packageName))
                return false;
            // By hand rather than through Path, which can throw on characters it doesn't accept in a path.
            string name = packageName.Replace('\\', '/');
            name = name.Substring(name.LastIndexOf('/') + 1);
            const string extension = ".unitypackage";
            if (name.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
                name = name.Substring(0, name.Length - extension.Length);
            return name == ARCHIVE_NAME;
        }

        /// <summary>
        /// The console line once the archive has been imported, given what <see cref="ProjectSettingsCheck.Describe()"/>
        /// says is still missing.
        /// </summary>
        internal static string ImportReport(string missing)
        {
            if (string.IsNullOrEmpty(missing))
                return "[Open MMORPG] Imported the project settings. The kit's tags and layers are all in place.";
            return "[Open MMORPG] Imported the project settings, but some of the kit's tags and layers are still missing. " +
                   missing + " Was TagManager.asset left unticked in the import window? Run Tools > Open MMORPG > Install > " +
                   "Import Project Settings again with it ticked.";
        }

        /// <summary>The console line when <see cref="RestorePipeline"/> has made <paramref name="pipeline"/> the project's default.</summary>
        internal static string PipelineRestoredReport(string pipeline)
        {
            return "[Open MMORPG] The imported Quality levels have no render pipeline asset, which left this project on the " +
                   "Built-in Render Pipeline. Its default render pipeline (Project Settings > Graphics) is now " + pipeline +
                   ", the one it was rendering with.";
        }

        /// <summary>
        /// Notes the pipeline the project renders with, before the archive replaces its Quality levels. Nothing is
        /// noted for a project on the Built-in Render Pipeline.
        /// </summary>
        private static void RememberPipeline()
        {
            RenderPipelineAsset current = GraphicsSettings.currentRenderPipeline;
            if (current == null)
                return;
            string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(current));
            if (!string.IsNullOrEmpty(guid))
                SessionState.SetString(PipelineKey, guid);
        }

        /// <summary>
        /// Makes the pipeline <see cref="RememberPipeline"/> noted the project's default, if the imported Quality
        /// levels have left the project with none. Returns the console line saying so, or null if nothing changed.
        /// </summary>
        private static string RestorePipeline()
        {
            string guid = SessionState.GetString(PipelineKey, "");
            SessionState.EraseString(PipelineKey);
            if (guid.Length == 0 || GraphicsSettings.currentRenderPipeline != null)
                return null;
            var pipeline = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(guid));
            if (pipeline == null)
                return null;
            GraphicsSettings.defaultRenderPipeline = pipeline;
            AssetDatabase.SaveAssets();
            return PipelineRestoredReport(pipeline.name);
        }

        private static void OnImportStarted(string packageName)
        {
            // Also covers importing the archive through Assets > Import Package, which doesn't go through Import.
            if (IsSettingsArchive(packageName))
                RememberPipeline();
        }

        private static void OnImportCompleted(string packageName)
        {
            if (!IsSettingsArchive(packageName))
                return;
            SessionState.SetBool(ReportPendingKey, true);
            EditorApplication.update -= ReportWhenSettled;
            EditorApplication.update += ReportWhenSettled;
        }

        private static void OnImportFailed(string packageName, string errorMessage)
        {
            if (!IsSettingsArchive(packageName))
                return;
            SessionState.EraseString(PipelineKey);
            Debug.LogError("[Open MMORPG] Import Project Settings failed: " + errorMessage);
        }

        private static void OnImportCancelled(string packageName)
        {
            if (!IsSettingsArchive(packageName))
                return;
            SessionState.EraseString(PipelineKey);
            Debug.Log("[Open MMORPG] Import Project Settings was cancelled. No settings were changed.");
        }

        /// <summary>
        /// Once the editor has taken in the new settings, puts back the project's render pipeline if they dropped
        /// it, and says whether anything is still missing.
        /// </summary>
        private static void ReportWhenSettled()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                return;
            EditorApplication.update -= ReportWhenSettled;
            SessionState.EraseBool(ReportPendingKey);
            string restored = RestorePipeline();
            if (restored != null)
                Debug.Log(restored);
            string missing = ProjectSettingsCheck.Describe();
            if (missing.Length == 0)
                Debug.Log(ImportReport(missing));
            else
                Debug.LogWarning(ImportReport(missing));
            // The Welcome window shows the same check beside its first step.
            InternalEditorUtility.RepaintAllViews();
        }
    }
}
