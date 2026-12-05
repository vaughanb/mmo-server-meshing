// Server Meshing add-on — Setup window, where the add-on sits and what of the game's sits in it (DESIGN.md 1.63).
//
// The kit's Add-on Manager finds an installed add-on by its guid marker, an empty file named after the guid, and takes the
// folder holding the marker for the add-on: it moves that folder's contents to Assets/OpenMMORPG_addons/<category>/<name>
// when it installs the add-on, and deletes the folder before it imports an update. The marker sits at the add-on's root
// (Assets/ServerMeshing when the package is imported by hand), so a registry or gameplay rule of the game's inside that
// folder is lost at the next update, and every prefab that names it loses it. Up to 0.99.0 the window created the
// registry in Assets/ServerMeshing; the Manager now moves it with the add-on. The window creates both outside the add-on
// (Assets/); Validate offers to move one it finds inside, and the console warns of it once an editor session.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace MultiplayerARPG.MMO.Mesh.Editor
{
    public partial class ServerMeshSetupWindow
    {
        /// <summary>AddOnGuid is the add-on's guid: the name of its marker file, and the "guid" of its package.json.</summary>
        internal const string AddOnGuid = "87f3a860-3714-407a-8bd2-3ae097a78867";

        /// <summary>The package's own gameplay rule (Mesh/MeshGameplayRule-CE.asset), which every update brings back.</summary>
        private const string ShippedGameplayRuleGuid = "7e4a2b3c1d5f4e6a9b8c7d6e5f4a3b21";

        /// <summary>
        /// AddOnFolders is every folder holding the add-on's marker, each ending in a slash: what the Add-on Manager moves
        /// and deletes as the add-on. Empty in the source repository, where the package builder adds the marker only while
        /// it exports.
        /// </summary>
        internal static List<string> AddOnFolders()
        {
            List<string> folders = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets(AddOnGuid))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileName(path) == AddOnGuid)
                    folders.Add(Path.GetDirectoryName(path).Replace('\\', '/') + "/");
            }
            return folders;
        }

        /// <summary>CreateRegistry is panel 1's Create: an empty registry at <see cref="DefaultRegistryPath"/>, numbered when taken.</summary>
        private static MeshWorldRegistry CreateRegistry()
        {
            MeshWorldRegistry created = CreateInstance<MeshWorldRegistry>();
            AssetDatabase.CreateAsset(created, AssetDatabase.GenerateUniqueAssetPath(DefaultRegistryPath));
            AssetDatabase.SaveAssets();
            return created;
        }

        /// <summary>The add-on's folder, and each registry or gameplay rule of the game's inside it, with a Fix that moves it to Assets/.</summary>
        private void AddLocationChecks()
        {
            List<string> folders = AddOnFolders();
            if (folders.Count == 0)
                return;
            List<string> inside = GameAssetsIn(folders);
            if (inside.Count == 0)
                _checks.Add(new Check { ok = true, text = $"Add-on folder {string.Join(", ", folders)}: no registry or gameplay rule of the game's in it." });
            foreach (string path in inside)
            {
                string captured = path;
                _checks.Add(new Check
                {
                    ok = false,
                    text = $"{path}: inside the add-on's folder, which the next update through the Add-on Manager deletes. Moving it keeps every reference to it.",
                    fixLabel = "Move to Assets/",
                    fix = () => MoveToAssets(captured),
                });
            }
        }

        /// <summary>
        /// After a domain reload, the same finding as a console warning, once per editor session: an update through the
        /// Add-on Manager moves a registry the window created in Assets/ServerMeshing up to 0.99.0 into the add-on's
        /// folder without a word, and the update after that deletes it, so it should not wait for Validate.
        /// </summary>
        [InitializeOnLoadMethod]
        private static void WarnOnLoad()
        {
            EditorApplication.delayCall += WarnIfInside;
        }

        /// <summary>WarnIfInside logs the warning <see cref="WarnOnLoad"/> describes, unless this session has logged it for the same assets.</summary>
        private static void WarnIfInside()
        {
            List<string> folders = AddOnFolders();
            if (folders.Count == 0)
                return;
            List<string> inside = GameAssetsIn(folders);
            string key = "ServerMeshing.InsideAddOnWarned:" + string.Join("|", inside);
            if (inside.Count == 0 || SessionState.GetBool(key, false))
                return;
            SessionState.SetBool(key, true);
            Debug.LogWarning($"[Mesh] {string.Join(", ", inside)}: inside the Server Meshing add-on's folder, which the next update through the " +
                "Add-on Manager deletes. Validate in Tools ▸ Open MMORPG ▸ Server Meshing ▸ Setup moves it to Assets/ and keeps every reference to it.");
        }

        /// <summary>The world registries and gameplay rules under <paramref name="folders"/>, but the rule the package itself brings.</summary>
        private static List<string> GameAssetsIn(List<string> folders)
        {
            List<string> paths = new List<string>();
            foreach (string filter in new[] { "t:" + nameof(MeshWorldRegistry), "t:" + nameof(MeshGameplayRule) })
            {
                foreach (string guid in AssetDatabase.FindAssets(filter))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (guid != ShippedGameplayRuleGuid && !paths.Contains(path) && folders.Exists(f => path.StartsWith(f)))
                        paths.Add(path);
                }
            }
            return paths;
        }

        /// <summary>MoveToAssets moves an asset to the Assets folder (numbered when the name is taken). The guid stays, so references hold.</summary>
        private static void MoveToAssets(string path)
        {
            string target = AssetDatabase.GenerateUniqueAssetPath("Assets/" + Path.GetFileName(path));
            string error = AssetDatabase.MoveAsset(path, target);
            if (!string.IsNullOrEmpty(error))
                Debug.LogError($"[Mesh] Could not move {path} to {target}: {error}");
        }
    }
}
