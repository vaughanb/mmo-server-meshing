using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MultiplayerARPG;
using NUnit.Framework;
using OpenMMORPG.Setup;
using OpenMMORPG.Tests;
using UnityEditor;
using UnityEngine;
// Not the whole namespace: its CategoryAttribute would clash with NUnit's.
using UnityLayer = Insthync.UnityEditorUtils.UnityLayer;
using UnityTag = Insthync.UnityEditorUtils.UnityTag;

namespace OpenMMORPG.Demo.Tests
{
    /// <summary>
    /// The demo's GameInstance tags and layers its entities with names and numbers that Import Project Settings
    /// defines, and that <see cref="ProjectSettingsCheck"/> therefore looks for. A tag the settings don't define
    /// would log "Tag: ... is not defined." for every entity given it, even after the import.
    /// </summary>
    [Category(TestCategories.Content)]
    public class DemoProjectSettingsTests
    {
        // Unity names these in every project.
        private static readonly int[] UnityLayers = { 0, 1, 2, 4, 5 };

        private static GameInstance DemoGameInstance()
        {
            string path = DemoTestPaths.Root + "/Prefabs/GameInstance.prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.That(prefab, Is.Not.Null, $"{path} must exist.");
            GameInstance gameInstance = prefab.GetComponent<GameInstance>();
            Assert.That(gameInstance, Is.Not.Null, $"{path} must have a GameInstance.");
            return gameInstance;
        }

        private static IEnumerable<FieldInfo> PublicFields()
        {
            return typeof(GameInstance).GetFields(BindingFlags.Public | BindingFlags.Instance);
        }

        [Test]
        public void EveryTagTheDemoGameInstanceGivesIsOneTheCheckLooksFor()
        {
            GameInstance gameInstance = DemoGameInstance();
            string[] tags = PublicFields()
                .Where(field => field.FieldType == typeof(UnityTag))
                .Select(field => ((UnityTag)field.GetValue(gameInstance)).Tag)
                .ToArray();
            Assert.That(tags, Is.Not.Empty);
            Assert.That(tags.Distinct(), Is.SubsetOf(ProjectSettingsCheck.RequiredTags));
        }

        [Test]
        public void EveryLayerTheDemoGameInstanceUsesIsOneTheCheckLooksFor()
        {
            GameInstance gameInstance = DemoGameInstance();
            var layers = new List<int>();
            foreach (FieldInfo field in PublicFields())
            {
                if (field.FieldType == typeof(UnityLayer))
                    layers.Add(((UnityLayer)field.GetValue(gameInstance)).LayerIndex);
                else if (field.FieldType == typeof(UnityLayer[]))
                    layers.AddRange(((UnityLayer[])field.GetValue(gameInstance)).Select(layer => layer.LayerIndex));
            }
            Assert.That(layers, Is.Not.Empty);
            // Distinct: SubsetOf counts repeats, and the player and playing layers are both 17.
            Assert.That(layers.Distinct(), Is.SubsetOf(ProjectSettingsCheck.RequiredLayers.Select(layer => layer.Index).Concat(UnityLayers)));
        }
    }
}
