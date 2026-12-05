using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using NUnit.Framework;
using OpenMMORPG.Setup;

namespace OpenMMORPG.Tests
{
    /// <summary>
    /// The tags and layers <see cref="ProjectSettingsCheck"/> looks for are the ones the settings archive
    /// (Tools/Install/OpenMMORPG_Settings.unitypackage) brings, so a tag added to the archive is checked for
    /// too, and the check never asks for something the import can't add.
    /// </summary>
    [Category(TestCategories.Content)]
    public class ProjectSettingsArchiveTests
    {
        [Test]
        public void TheCheckedTagsAreTheArchivesTags()
        {
            Assert.That(ProjectSettingsCheck.RequiredTags, Is.EqualTo(YamlList(ArchivedTagManager(), "tags")));
        }

        [Test]
        public void TheCheckedLayersAreTheLayersTheArchiveNames()
        {
            List<string> layers = YamlList(ArchivedTagManager(), "layers");
            Assert.That(layers, Has.Count.EqualTo(32));
            int[] unityLayers = { 0, 1, 2, 4, 5 };
            var named = Enumerable.Range(0, layers.Count)
                .Where(i => !unityLayers.Contains(i) && layers[i].Length > 0)
                .Select(i => i + " " + layers[i]);
            Assert.That(ProjectSettingsCheck.RequiredLayers.Select(layer => layer.ToString()), Is.EqualTo(named));
        }

        // The archive suits URP and HDRP projects alike, so its Quality levels name no pipeline asset. The installer
        // keeps the project's own pipeline for that reason (ProjectSettingsInstaller.RestorePipeline).
        [Test]
        public void TheArchivesQualityLevelsNameNoPipeline()
        {
            string archive = ProjectSettingsInstaller.FindArchive();
            Assert.That(archive, Is.Not.Null, "The settings archive was not found in the project.");
            string[] pipelines = ReadFromUnityPackage(archive, "ProjectSettings/QualitySettings.asset")
                .Split('\n').Select(line => line.Trim()).Where(line => line.StartsWith("customRenderPipeline:")).ToArray();
            Assert.That(pipelines, Is.Not.Empty);
            Assert.That(pipelines, Is.All.EqualTo("customRenderPipeline: {fileID: 0}"));
        }

        private static string ArchivedTagManager()
        {
            string archive = ProjectSettingsInstaller.FindArchive();
            Assert.That(archive, Is.Not.Null, "The settings archive was not found in the project.");
            return ReadFromUnityPackage(archive, "ProjectSettings/TagManager.asset");
        }

        /// <summary>
        /// A file in a .unitypackage: a gzipped tar holding a folder per asset, with the asset's path in
        /// <c>pathname</c> and its contents in <c>asset</c>.
        /// </summary>
        private static string ReadFromUnityPackage(string archive, string assetPath)
        {
            var files = new Dictionary<string, byte[]>();
            using (FileStream file = File.OpenRead(archive))
            using (var gzip = new GZipStream(file, CompressionMode.Decompress))
            {
                var header = new byte[512];
                string longName = null;
                while (ReadBlock(gzip, header) && header[0] != 0)
                {
                    string name = longName ?? Encoding.UTF8.GetString(header, 0, 100).TrimEnd('\0');
                    longName = null;
                    long size = Convert.ToInt64(Encoding.ASCII.GetString(header, 124, 12).Trim('\0', ' '), 8);
                    var data = new byte[size];
                    Assert.That(ReadBlock(gzip, data), Is.True, archive + " ends inside " + name + ".");
                    if (size % 512 != 0)
                        ReadBlock(gzip, new byte[512 - size % 512]);
                    char type = (char)header[156];
                    if (type == 'L')
                        longName = Encoding.UTF8.GetString(data).TrimEnd('\0');
                    else if (type == '0' || type == '\0')
                        files[name.StartsWith("./") ? name.Substring(2) : name] = data;
                }
            }
            foreach (KeyValuePair<string, byte[]> entry in files)
            {
                if (!entry.Key.EndsWith("/pathname") || Encoding.UTF8.GetString(entry.Value).Split('\n')[0].Trim() != assetPath)
                    continue;
                string folder = entry.Key.Substring(0, entry.Key.Length - "pathname".Length);
                Assert.That(files.ContainsKey(folder + "asset"), archive + " lists " + assetPath + " without its contents.");
                return Encoding.UTF8.GetString(files[folder + "asset"]);
            }
            Assert.Fail(archive + " has no " + assetPath + ".");
            return null;
        }

        private static bool ReadBlock(Stream stream, byte[] buffer)
        {
            int read = 0;
            while (read < buffer.Length)
            {
                int count = stream.Read(buffer, read, buffer.Length - read);
                if (count == 0)
                    return false;
                read += count;
            }
            return true;
        }

        /// <summary>The items of a top-level list in TagManager.asset, such as <c>tags:</c>; an empty item is "".</summary>
        private static List<string> YamlList(string yaml, string key)
        {
            var items = new List<string>();
            bool inList = false;
            foreach (string raw in yaml.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (!inList)
                {
                    inList = line == "  " + key + ":";
                    continue;
                }
                if (!line.StartsWith("  -"))
                    break;
                items.Add(line.Substring(3).Trim());
            }
            Assert.That(inList, "TagManager.asset has no " + key + " list.");
            return items;
        }
    }
}
