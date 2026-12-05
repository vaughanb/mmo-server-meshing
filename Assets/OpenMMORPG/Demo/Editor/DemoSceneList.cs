using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MultiplayerARPG.Demo.EditorTools
{
    /// <summary>
    /// Puts the demo's scenes in the scene list Play uses. The demo moves between its scenes by name
    /// (00Init loads 01Home, starting a character loads DemoMap), and Unity loads a scene by name only
    /// when it is in the scene list of the active build profile, or in the shared scene list that
    /// platform profiles use. An Asset Store package can't ship a project's build settings, so the kit
    /// keeps its list in the Demo Client build profile, and a new project's list holds only its
    /// template's sample scene.
    ///
    /// The Welcome window's Open buttons, `Tools > Open MMORPG > Demo > Add Demo Scenes to Scene List`,
    /// and pressing Play in a demo scene (<see cref="DemoPlayCheck"/>) each offer to add the missing scenes,
    /// and change nothing unless the user agrees. The scenes go at the end of whichever list is in effect,
    /// and the rest of that list stays as it is.
    /// </summary>
    public static class DemoSceneList
    {
        private const string ClientProfilePath = "Assets/OpenMMORPG/Demo/Build Profiles/Demo Client.asset";
        private const string WhyText =
            "The demo moves between its scenes by name, and Unity only loads a scene by name when it is in the scene list.";

        /// <summary>The scenes the Demo Client profile builds, which are the ones the demo loads.</summary>
        public static string[] DemoScenes()
        {
            var profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(ClientProfilePath);
            if (profile == null)
                return new string[0];
            return profile.scenes
                .Where(s => s.enabled && AssetDatabase.LoadAssetAtPath<SceneAsset>(s.path) != null)
                .Select(s => s.path)
                .ToArray();
        }

        /// <summary>The demo's scenes Play can't load: missing from the list in effect, or switched off in it.</summary>
        public static string[] MissingScenes()
        {
            var listed = new HashSet<string>(ListedScenes().Where(s => s.enabled).Select(s => s.path));
            return DemoScenes().Where(path => !listed.Contains(path)).ToArray();
        }

        /// <summary>Names the list Play uses, for the messages.</summary>
        public static string ListInEffect()
        {
            BuildProfile profile = ProfileWithOwnList();
            return profile != null ? "the scene list of the active build profile, " + profile.name : "the shared scene list";
        }

        /// <summary>The active build profile when it has a scene list of its own, which Play then uses instead of the shared one.</summary>
        internal static BuildProfile ProfileWithOwnList()
        {
            BuildProfile active = BuildProfile.GetActiveBuildProfile();
            if (active == null)
                return null;
            // Read by its serialized name, which every build profile asset has, rather than through
            // BuildProfile.overrideGlobalScenes, so it doesn't depend on which 6.0 release made that public.
            SerializedProperty overrides = new SerializedObject(active).FindProperty("m_OverrideGlobalSceneList");
            return overrides != null && overrides.boolValue ? active : null;
        }

        private static EditorBuildSettingsScene[] ListedScenes()
        {
            BuildProfile profile = ProfileWithOwnList();
            return profile != null ? profile.scenes : EditorBuildSettings.scenes;
        }

        /// <summary>
        /// Adds the demo's missing scenes to the end of the list Play uses, and switches on any that are there but off.
        /// With <paramref name="ask"/>, asks first. Returns whether Play can load all the demo's scenes afterwards.
        /// </summary>
        public static bool AddMissingScenes(bool ask)
        {
            string[] missing = MissingScenes();
            if (missing.Length == 0)
                return true;
            if (ask && !EditorUtility.DisplayDialog("Add the Demo Scenes",
                    WhyText + " These are not in " + ListInEffect() + " yet:\n\n" + Names(missing) + "\n\n" +
                    "Add them to the end of it? The rest of the list stays as it is.",
                    "Add Scenes", "Not Now"))
                return false;

            List<EditorBuildSettingsScene> scenes = ListedScenes().ToList();
            foreach (string path in missing)
            {
                EditorBuildSettingsScene listed = scenes.FirstOrDefault(s => s.path == path);
                if (listed != null)
                    listed.enabled = true;
                else
                    scenes.Add(new EditorBuildSettingsScene(path, true));
            }
            BuildProfile profile = ProfileWithOwnList();
            if (profile != null)
            {
                // Through the profile itself. In a 6.0 test, setting EditorBuildSettings.scenes changed the
                // profile's list for the session but left the asset on disk as it was.
                profile.scenes = scenes.ToArray();
                EditorUtility.SetDirty(profile);
            }
            else
            {
                EditorBuildSettings.scenes = scenes.ToArray();
            }
            AssetDatabase.SaveAssets();

            string[] stillMissing = MissingScenes();
            if (stillMissing.Length > 0)
            {
                Debug.LogWarning("[Open MMORPG] Could not add these demo scenes to " + ListInEffect() + ": " +
                                 string.Join(", ", stillMissing.Select(Path.GetFileNameWithoutExtension)) +
                                 ". Add them under File > Build Profiles > Scene List.");
                return false;
            }
            Debug.Log("[Open MMORPG] Added the demo's scenes to " + ListInEffect() + ": " +
                      string.Join(", ", missing.Select(Path.GetFileNameWithoutExtension)) + ".");
            return true;
        }

        [MenuItem("Tools/Open MMORPG/Demo/Add Demo Scenes to Scene List", false, 2)]
        private static void AddFromMenu()
        {
            if (DemoScenes().Length == 0)
            {
                EditorUtility.DisplayDialog("Add the Demo Scenes", "Could not find the Demo Client build profile at " + ClientProfilePath + ".", "OK");
                return;
            }
            if (MissingScenes().Length == 0)
            {
                EditorUtility.DisplayDialog("Add the Demo Scenes", "The demo's scenes are already in " + ListInEffect() + ".", "OK");
                return;
            }
            AddMissingScenes(true);
        }

        /// <summary>
        /// Pressing Play in a demo scene with the demo's scenes missing would stop at the first scene change, with
        /// Unity's "couldn't be loaded" error. Offers to add them before that. Returns whether Play goes on.
        /// </summary>
        internal static bool AskBeforePlay()
        {
            string[] missing = MissingScenes();
            if (missing.Length == 0)
                return true;
            int choice = EditorUtility.DisplayDialogComplex("Add the Demo Scenes",
                WhyText + " These are not in " + ListInEffect() + ":\n\n" + Names(missing) + "\n\n" +
                "Without them Play stops at the first scene change. Add them to the end of the list? The rest of it stays as it is.",
                "Add Scenes and Play", "Cancel", "Play Without Them");
            if (choice == 0)
                AddMissingScenes(false);
            return choice != 1;
        }

        /// <summary>Whether any open scene is one of the demo's.</summary>
        internal static bool IsDemoSceneOpen()
        {
            string[] demoScenes = DemoScenes();
            for (int i = 0; i < SceneManager.sceneCount; ++i)
            {
                if (demoScenes.Contains(SceneManager.GetSceneAt(i).path))
                    return true;
            }
            return false;
        }

        private static string Names(string[] paths)
        {
            return string.Join("\n", paths.Select(Path.GetFileNameWithoutExtension));
        }
    }
}
