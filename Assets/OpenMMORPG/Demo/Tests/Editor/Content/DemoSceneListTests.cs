using System.Linq;
using MultiplayerARPG.Demo.EditorTools;
using NUnit.Framework;
using OpenMMORPG.Tests;
using UnityEditor;
using UnityEditor.Build.Profile;

namespace OpenMMORPG.Demo.Tests
{
    [Category(TestCategories.Content)]
    public class DemoSceneListTests
    {
        private static string ClientProfilePath => DemoTestPaths.Root + "/Build Profiles/Demo Client.asset";
        private static string ScenePath(string name) => DemoTestPaths.Root + "/Scenes/" + name + ".unity";

        [Test]
        public void TheDemoScenesAreTheOnesTheDemoClientProfileBuilds()
        {
            BuildProfile profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(ClientProfilePath);
            Assert.That(profile, Is.Not.Null, $"{ClientProfilePath} must exist.");
            Assert.That(DemoSceneList.DemoScenes(), Is.EqualTo(profile.scenes.Where(s => s.enabled).Select(s => s.path).ToArray()));
            foreach (string name in new[] { "00Init", "01Home", "DemoMap", "DemoDungeon", "00Init-Singleplayer", "01Home-Singleplayer" })
                Assert.That(DemoSceneList.DemoScenes(), Does.Contain(ScenePath(name)));
        }

        // A new project's list holds the template's sample scene. Adding keeps what is there, in its place, switches on a
        // demo scene that is listed but off, and puts the rest at the end in the profile's order.
        [Test]
        public void AddingTheMissingScenesKeepsTheListAndAppendsTheRest()
        {
            // With a profile that has its own list, the scenes would be written into that profile's asset.
            if (DemoSceneList.ProfileWithOwnList() != null)
                Assert.Ignore("Runs with a platform profile active, so that it only changes the shared scene list, and puts that back.");
            EditorBuildSettingsScene[] before = EditorBuildSettings.scenes;
            try
            {
                string kept = ScenePath("DemoDungeon");
                string switchedOff = ScenePath("01Home-Singleplayer");
                EditorBuildSettings.scenes = new[]
                {
                    new EditorBuildSettingsScene(kept, true),
                    new EditorBuildSettingsScene(switchedOff, false),
                };
                Assert.That(DemoSceneList.MissingScenes(), Does.Contain(switchedOff).And.Not.Contain(kept));

                Assert.That(DemoSceneList.AddMissingScenes(false), Is.True);

                string[] expected = new[] { kept, switchedOff }
                    .Concat(DemoSceneList.DemoScenes().Where(p => p != kept && p != switchedOff))
                    .ToArray();
                Assert.That(EditorBuildSettings.scenes.Select(s => s.path).ToArray(), Is.EqualTo(expected));
                Assert.That(EditorBuildSettings.scenes.All(s => s.enabled), Is.True);
                Assert.That(DemoSceneList.MissingScenes(), Is.Empty);
                Assert.That(DemoSceneList.AddMissingScenes(false), Is.True, "Nothing left to add is a success.");
                Assert.That(EditorBuildSettings.scenes.Length, Is.EqualTo(expected.Length), "A second add must not duplicate anything.");
            }
            finally
            {
                EditorBuildSettings.scenes = before;
            }
        }
    }
}
