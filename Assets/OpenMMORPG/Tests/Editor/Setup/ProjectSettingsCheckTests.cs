using System.Linq;
using NUnit.Framework;
using OpenMMORPG.Setup;

namespace OpenMMORPG.Tests
{
    /// <summary>
    /// Whether a project has the tags and layers Import Project Settings brings. A project that skipped the import
    /// logged about 590 "Tag: HarvestableTag is not defined." errors (and the same for the other six tags) in its first
    /// seconds of Play, and nothing said why.
    /// </summary>
    [Category(TestCategories.Logic)]
    public class ProjectSettingsCheckTests
    {
        // A new project's tags: Unity's built-in ones, and nothing else.
        private static readonly string[] NewProjectTags =
            { "Untagged", "Respawn", "Finish", "EditorOnly", "MainCamera", "Player", "GameController" };

        // A new project's layer names, by number: Unity's own five, and the rest empty.
        private static string[] NewProjectLayers()
        {
            string[] names = Enumerable.Repeat("", 32).ToArray();
            names[0] = "Default";
            names[1] = "TransparentFX";
            names[2] = "Ignore Raycast";
            names[4] = "Water";
            names[5] = "UI";
            return names;
        }

        private static string[] KitLayers()
        {
            string[] names = NewProjectLayers();
            foreach (ProjectSettingsCheck.Layer layer in ProjectSettingsCheck.RequiredLayers)
                names[layer.Index] = layer.Name;
            return names;
        }

        [Test]
        public void TheRequiredTagsAreTheOnesTheKitGivesItsEntities()
        {
            Assert.That(ProjectSettingsCheck.RequiredTags, Is.EquivalentTo(new[]
                { "PlayerTag", "MonsterTag", "NpcTag", "ItemDropTag", "BuildingTag", "HarvestableTag", "VehicleTag" }));
        }

        [Test]
        public void ANewProjectLacksEveryKitTag()
        {
            Assert.That(ProjectSettingsCheck.MissingTags(NewProjectTags), Is.EqualTo(ProjectSettingsCheck.RequiredTags));
        }

        [Test]
        public void AProjectWithTheKitsTagsLacksNone()
        {
            Assert.That(ProjectSettingsCheck.MissingTags(NewProjectTags.Concat(ProjectSettingsCheck.RequiredTags)), Is.Empty);
        }

        [Test]
        public void OnlyTheTagsTheProjectLacksAreMissingInTheKitsOrder()
        {
            string[] defined = NewProjectTags.Concat(new[] { "VehicleTag", "PlayerTag", "NpcTag", "MyOwnTag" }).ToArray();
            Assert.That(ProjectSettingsCheck.MissingTags(defined),
                Is.EqualTo(new[] { "MonsterTag", "ItemDropTag", "BuildingTag", "HarvestableTag" }));
        }

        // Unity's tags are case-sensitive: an object tagged "playertag" doesn't match "PlayerTag".
        [Test]
        public void ATagInAnotherCaseIsStillMissing()
        {
            string[] defined = ProjectSettingsCheck.RequiredTags.Select(tag => tag == "PlayerTag" ? "playertag" : tag).ToArray();
            Assert.That(ProjectSettingsCheck.MissingTags(defined), Is.EqualTo(new[] { "PlayerTag" }));
        }

        [Test]
        public void NoTagListMeansEveryTagIsMissing()
        {
            Assert.That(ProjectSettingsCheck.MissingTags(null), Is.EqualTo(ProjectSettingsCheck.RequiredTags));
        }

        [Test]
        public void ANewProjectHasNoNameForAnyKitLayer()
        {
            Assert.That(ProjectSettingsCheck.UnnamedLayers(NewProjectLayers()), Is.EqualTo(ProjectSettingsCheck.RequiredLayers));
        }

        [Test]
        public void AProjectWithTheKitsLayerNamesLacksNone()
        {
            Assert.That(ProjectSettingsCheck.UnnamedLayers(KitLayers()), Is.Empty);
        }

        [Test]
        public void OnlyTheLayersWithNoNameAreMissing()
        {
            string[] names = KitLayers();
            names[8] = "";
            names[13] = null;
            Assert.That(ProjectSettingsCheck.UnnamedLayers(names).Select(layer => layer.Index), Is.EqualTo(new[] { 8, 13 }));
        }

        // The kit refers to its layers by number, so a renamed layer still works and isn't reported.
        [Test]
        public void ALayerWithAnotherNameIsNotMissing()
        {
            string[] names = KitLayers();
            names[8] = "Characters";
            names[20] = "Mounts";
            Assert.That(ProjectSettingsCheck.UnnamedLayers(names), Is.Empty);
        }

        [Test]
        public void LayersPastTheEndOfAShortListHaveNoName()
        {
            string[] names = KitLayers().Take(13).ToArray();
            Assert.That(ProjectSettingsCheck.UnnamedLayers(names).Select(layer => layer.Index),
                Is.EqualTo(new[] { 13, 14, 15, 16, 17, 18, 19, 20 }));
            Assert.That(ProjectSettingsCheck.UnnamedLayers(null), Is.EqualTo(ProjectSettingsCheck.RequiredLayers));
        }

        // Unity names 0 to 2, 4 and 5 in every project, so requiring them would only ever pass, and they can't be renamed.
        [Test]
        public void TheRequiredLayersAreUserLayersEachNamedOnce()
        {
            int[] indices = ProjectSettingsCheck.RequiredLayers.Select(layer => layer.Index).ToArray();
            Assert.That(indices, Is.Unique);
            Assert.That(indices.Where(i => i != 3 && (i < 6 || i > 31)), Is.Empty, "layers Unity names itself, or out of range");
            Assert.That(ProjectSettingsCheck.RequiredLayers.Select(layer => layer.Name), Is.All.Not.Empty);
        }

        [Test]
        public void TheDescriptionNamesEveryMissingTagAndLayer()
        {
            string text = ProjectSettingsCheck.Describe(
                ProjectSettingsCheck.MissingTags(NewProjectTags), ProjectSettingsCheck.UnnamedLayers(NewProjectLayers()));
            foreach (string tag in ProjectSettingsCheck.RequiredTags)
                Assert.That(text, Does.Contain(tag));
            foreach (ProjectSettingsCheck.Layer layer in ProjectSettingsCheck.RequiredLayers)
                Assert.That(text, Does.Contain(layer.Index.ToString()).And.Contain(layer.Name));
        }

        [Test]
        public void TheDescriptionReadsForOneOfEach()
        {
            Assert.That(ProjectSettingsCheck.Describe(new[] { "VehicleTag" }, new[] { new ProjectSettingsCheck.Layer(13, "Building") }),
                Is.EqualTo("The tag VehicleTag is not defined. Layer 13 has no name (the kit's Building)."));
            Assert.That(ProjectSettingsCheck.Describe(new[] { "NpcTag", "VehicleTag" }, new ProjectSettingsCheck.Layer[0]),
                Is.EqualTo("The tags NpcTag, VehicleTag are not defined."));
            Assert.That(ProjectSettingsCheck.Describe(new string[0],
                    new[] { new ProjectSettingsCheck.Layer(6, "MapTile"), new ProjectSettingsCheck.Layer(8, "Character") }),
                Is.EqualTo("Layers 6, 8 have no name (the kit's MapTile, Character)."));
        }

        [Test]
        public void NothingMissingIsDescribedAsNothing()
        {
            Assert.That(ProjectSettingsCheck.Describe(new string[0], new ProjectSettingsCheck.Layer[0]), Is.Empty);
            Assert.That(ProjectSettingsCheck.Describe(null, null), Is.Empty);
        }

        // The importPackage events fire for every archive imported, addons and pipeline content included.
        [Test]
        public void OnlyTheSettingsArchivesImportIsReported()
        {
            Assert.That(ProjectSettingsInstaller.IsSettingsArchive("OpenMMORPG_Settings"), Is.True);
            Assert.That(ProjectSettingsInstaller.IsSettingsArchive("Assets/OpenMMORPG/Tools/Install/OpenMMORPG_Settings.unitypackage"), Is.True);
            Assert.That(ProjectSettingsInstaller.IsSettingsArchive(@"D:\Kit\Tools\Install\OpenMMORPG_Settings.unitypackage"), Is.True);
            Assert.That(ProjectSettingsInstaller.IsSettingsArchive("OpenMMORPG_Settings_Old"), Is.False);
            Assert.That(ProjectSettingsInstaller.IsSettingsArchive("URP"), Is.False);
            Assert.That(ProjectSettingsInstaller.IsSettingsArchive(""), Is.False);
            Assert.That(ProjectSettingsInstaller.IsSettingsArchive(null), Is.False);
        }

        [Test]
        public void TheImportReportSaysWhatIsStillMissing()
        {
            Assert.That(ProjectSettingsInstaller.ImportReport(""), Does.Contain("all in place"));
            string missing = ProjectSettingsCheck.Describe(new[] { "PlayerTag" }, new ProjectSettingsCheck.Layer[0]);
            Assert.That(ProjectSettingsInstaller.ImportReport(missing), Does.Contain(missing).And.Contain("TagManager.asset"));
        }

        [Test]
        public void TheRestoredPipelineIsNamed()
        {
            Assert.That(ProjectSettingsInstaller.PipelineRestoredReport("PC_RPAsset"),
                        Does.Contain("PC_RPAsset").And.Contain("Project Settings > Graphics"));
        }
    }
}
