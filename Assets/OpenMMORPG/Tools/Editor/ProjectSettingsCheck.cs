using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace OpenMMORPG.Setup
{
    /// <summary>
    /// Whether the project has the tags and layers that Import Project Settings brings.
    ///
    /// The kit tags every entity it spawns (GameInstance's Object Tags: PlayerTag, MonsterTag and the rest), and Unity
    /// logs "Tag: PlayerTag is not defined." each time it is given a tag the project lacks. A project that skipped the
    /// import fills the console with hundreds of those errors as soon as Play starts, and none of them says why.
    ///
    /// Layers are different. The kit refers to them by number (GameInstance's layer fields, the prefabs, the physics
    /// collision matrix), so a layer someone renamed still works. A layer with no name does not: Unity's layer menus
    /// leave it out, and the building placement check looks colliders up by their layer's name and finds none. So a
    /// layer counts as missing only when it has no name.
    ///
    /// The Welcome window shows the result beside its first step, pressing Play in a demo scene offers the import
    /// (<see cref="AskBeforePlay"/>), and the console says what is still missing once the settings archive has been
    /// imported (<see cref="ProjectSettingsInstaller"/>).
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class ProjectSettingsCheck
    {
        /// <summary>A layer the kit names, by its number.</summary>
        public struct Layer
        {
            public readonly int Index;
            public readonly string Name;

            public Layer(int index, string name)
            {
                Index = index;
                Name = name;
            }

            public override string ToString()
            {
                return Index + " " + Name;
            }
        }

        /// <summary>The tags the settings archive's TagManager.asset defines, in its order.</summary>
        public static readonly string[] RequiredTags =
        {
            "PlayerTag",
            "MonsterTag",
            "NpcTag",
            "ItemDropTag",
            "BuildingTag",
            "HarvestableTag",
            "VehicleTag",
        };

        /// <summary>
        /// The layers the settings archive's TagManager.asset names, apart from Unity's own (0 to 2, 4 and 5), which
        /// every project has.
        /// </summary>
        public static readonly Layer[] RequiredLayers =
        {
            new Layer(6, "MapTile"),
            new Layer(8, "Character"),
            new Layer(9, "ItemDrop"),
            new Layer(10, "MiniMap"),
            new Layer(11, "WarpPortalOrSafeArea"),
            new Layer(12, "DamageEntity"),
            new Layer(13, "Building"),
            new Layer(14, "Harvestable"),
            new Layer(15, "CharacterUI"),
            new Layer(16, "Ragdoll"),
            new Layer(17, "Player"),
            new Layer(18, "Monster"),
            new Layer(19, "Npc"),
            new Layer(20, "Vehicle"),
        };

        /// <summary>The kit's tags that are not among <paramref name="definedTags"/>, in <see cref="RequiredTags"/> order. Case counts.</summary>
        public static string[] MissingTags(IEnumerable<string> definedTags)
        {
            var defined = new HashSet<string>(definedTags ?? Enumerable.Empty<string>(), StringComparer.Ordinal);
            return RequiredTags.Where(tag => !defined.Contains(tag)).ToArray();
        }

        /// <summary>
        /// The kit's layers that have no name in <paramref name="layerNames"/>, the project's layer names by number. A
        /// layer with another name is not missing.
        /// </summary>
        public static Layer[] UnnamedLayers(IList<string> layerNames)
        {
            return RequiredLayers
                .Where(layer => layerNames == null || layer.Index >= layerNames.Count || string.IsNullOrEmpty(layerNames[layer.Index]))
                .ToArray();
        }

        /// <summary>The kit's tags this project does not define.</summary>
        public static string[] MissingTags()
        {
            return MissingTags(InternalEditorUtility.tags);
        }

        /// <summary>The kit's layers that have no name in this project.</summary>
        public static Layer[] UnnamedLayers()
        {
            return UnnamedLayers(Enumerable.Range(0, 32).Select(LayerMask.LayerToName).ToArray());
        }

        /// <summary>
        /// What is missing, in a sentence for each kind: "The tags PlayerTag, MonsterTag are not defined. Layers 6, 8
        /// have no name (the kit's MapTile, Character)." Empty when nothing is.
        /// </summary>
        public static string Describe(string[] missingTags, Layer[] unnamedLayers)
        {
            var sentences = new List<string>();
            if (missingTags != null && missingTags.Length > 0)
            {
                sentences.Add(missingTags.Length == 1
                    ? "The tag " + missingTags[0] + " is not defined."
                    : "The tags " + string.Join(", ", missingTags) + " are not defined.");
            }
            if (unnamedLayers != null && unnamedLayers.Length > 0)
            {
                string numbers = string.Join(", ", unnamedLayers.Select(layer => layer.Index.ToString()));
                string names = string.Join(", ", unnamedLayers.Select(layer => layer.Name));
                sentences.Add(unnamedLayers.Length == 1
                    ? "Layer " + numbers + " has no name (the kit's " + names + ")."
                    : "Layers " + numbers + " have no name (the kit's " + names + ").");
            }
            return string.Join(" ", sentences);
        }

        /// <summary>What this project is missing, as <see cref="Describe(string[], Layer[])"/> puts it. Empty when nothing is.</summary>
        public static string Describe()
        {
            return Describe(MissingTags(), UnnamedLayers());
        }

        /// <summary>
        /// What this project is missing and what that does, for the Welcome window and the Play check. Empty when
        /// nothing is.
        /// </summary>
        public static string Explain()
        {
            return Explain(MissingTags(), UnnamedLayers());
        }

        /// <summary>
        /// <see cref="Describe(string[], Layer[])"/>, followed by the errors Play logs when tags are missing. Empty when
        /// nothing is.
        /// </summary>
        public static string Explain(string[] missingTags, Layer[] unnamedLayers)
        {
            string text = Describe(missingTags, unnamedLayers);
            if (missingTags != null && missingTags.Length > 0)
                text += " Without them, every entity Play spawns logs an error such as \"Tag: " + missingTags[0] + " is not defined.\"";
            return text;
        }

        /// <summary>
        /// Called when Play is pressed in a demo scene. With anything missing, offers to import the project settings
        /// instead. Returns whether Play goes on: false when the user cancels or starts the import, which opens Unity's
        /// import window and finishes later, so Play has to be pressed again afterwards.
        /// </summary>
        public static bool AskBeforePlay()
        {
            string missing = Explain();
            if (missing.Length == 0)
                return true;
            int choice = EditorUtility.DisplayDialogComplex("Import the Project Settings",
                "This project lacks tags and layers the kit uses. They come from Tools > Open MMORPG > Install > " +
                "Import Project Settings, which looks to have been skipped.\n\n" + missing + "\n\n" +
                "The import replaces six files in ProjectSettings, so anything you changed in the input, physics, tags and " +
                "layers, quality or time settings is lost. Unity lists the files and asks before writing them. Press Play " +
                "again once the import is done.",
                "Import Settings", "Cancel", "Play Anyway");
            if (choice == 0)
            {
                // After this callback: the import opens Unity's own window, which shouldn't start in the middle of Play
                // being cancelled.
                EditorApplication.delayCall += () => ProjectSettingsInstaller.Import(false);
                return false;
            }
            return choice == 2;
        }
    }
}
