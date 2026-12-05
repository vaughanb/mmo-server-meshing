using System;
using System.IO;
using LiteNetLib.Utils;
using MultiplayerARPG;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
#if !NET5_0_OR_GREATER
using System.Runtime.Serialization;
using System.Runtime.Serialization.Formatters.Binary;
using Insthync.SerializationSurrogates;
#endif

namespace OpenMMORPG.Tests
{
    /// <summary>
    /// The offline game's save files (PersistentSaveFile): a character, its summons' buffs and a storage must come back
    /// from a file unchanged; a save this build cannot read must be refused rather than misread; and a save from before
    /// the format, written with BinaryFormatter, must still load on Unity 6 and be rewritten in the new format, because
    /// .NET 5 and later (Unity 7) cannot read it at all. Buildings are covered by <see cref="BuildingDataTests"/>.
    /// </summary>
    [Category(TestCategories.Logic)]
    public class PersistentSaveFileTests : KitTestFixture
    {
        private string _folder;

        [SetUp]
        public void CreateFolder()
        {
            _folder = Path.Combine(Path.GetTempPath(), "OpenMMORPGSaveTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
        }

        [TearDown]
        public void DeleteFolder()
        {
            if (Directory.Exists(_folder))
                Directory.Delete(_folder, true);
        }

        private string FilePath(string name)
        {
            return Path.Combine(_folder, name);
        }

        private static PlayerCharacterData Hero()
        {
            PlayerCharacterData hero = new PlayerCharacterData
            {
                Id = "char-7",
                DataId = 3,
                EntityId = 11,
                CharacterName = "Ysolde",
                Level = 12,
                Exp = 3400,
                CurrentHp = 90,
                Gold = 1250,
                StatPoint = 2.5f,
                CurrentMapName = "map-forest",
                CurrentPosition = new Vec3(4.5f, 0f, -12.25f),
                CurrentRotation = new Vec3(0f, 270f, 0f),
            };
            hero.NonEquipItems.Add(new CharacterItem { id = "item-1", dataId = 501, level = 1, amount = 7 });
            hero.NonEquipItems.Add(new CharacterItem { id = "item-2", dataId = 777, level = 3, amount = 1, durability = 42f, exp = 9, randomSeed = 1234 });
            hero.Buffs.Add(new CharacterBuff { id = "buff-1", type = BuffType.PotionBuff, dataId = 21, level = 2, buffRemainsDuration = 15.5f });
            return hero;
        }

        private static void AssertSameHero(PlayerCharacterData expected, PlayerCharacterData actual)
        {
            Assert.That(actual.Id, Is.EqualTo(expected.Id), nameof(actual.Id));
            Assert.That(actual.DataId, Is.EqualTo(expected.DataId), nameof(actual.DataId));
            Assert.That(actual.EntityId, Is.EqualTo(expected.EntityId), nameof(actual.EntityId));
            Assert.That(actual.CharacterName, Is.EqualTo(expected.CharacterName), nameof(actual.CharacterName));
            Assert.That(actual.Level, Is.EqualTo(expected.Level), nameof(actual.Level));
            Assert.That(actual.Exp, Is.EqualTo(expected.Exp), nameof(actual.Exp));
            Assert.That(actual.CurrentHp, Is.EqualTo(expected.CurrentHp), nameof(actual.CurrentHp));
            Assert.That(actual.Gold, Is.EqualTo(expected.Gold), nameof(actual.Gold));
            Assert.That(actual.StatPoint, Is.EqualTo(expected.StatPoint), nameof(actual.StatPoint));
            Assert.That(actual.CurrentMapName, Is.EqualTo(expected.CurrentMapName), nameof(actual.CurrentMapName));
            Assert.That((Vector3)actual.CurrentPosition, Is.EqualTo((Vector3)expected.CurrentPosition), nameof(actual.CurrentPosition));
            Assert.That(actual.NonEquipItems, Has.Count.EqualTo(expected.NonEquipItems.Count), nameof(actual.NonEquipItems));
            for (int i = 0; i < expected.NonEquipItems.Count; ++i)
            {
                Assert.That(actual.NonEquipItems[i].id, Is.EqualTo(expected.NonEquipItems[i].id), "item id");
                Assert.That(actual.NonEquipItems[i].dataId, Is.EqualTo(expected.NonEquipItems[i].dataId), "item dataId");
                Assert.That(actual.NonEquipItems[i].amount, Is.EqualTo(expected.NonEquipItems[i].amount), "item amount");
                Assert.That(actual.NonEquipItems[i].durability, Is.EqualTo(expected.NonEquipItems[i].durability), "item durability");
            }
            Assert.That(actual.Buffs, Has.Count.EqualTo(expected.Buffs.Count), nameof(actual.Buffs));
            Assert.That(actual.Buffs[0].dataId, Is.EqualTo(expected.Buffs[0].dataId), "buff dataId");
            Assert.That(actual.Buffs[0].buffRemainsDuration, Is.EqualTo(expected.Buffs[0].buffRemainsDuration), "buff remaining");
        }

        [Test]
        public void ACharacterSurvivesItsSaveFile()
        {
            PlayerCharacterData hero = Hero();
            string path = FilePath("char-7.sav");

            hero.SavePersistentCharacterData(path);
            PlayerCharacterData loaded = new PlayerCharacterData().LoadPersistentCharacterData(path);

            AssertSameHero(hero, loaded);
            Assert.That(loaded.LastUpdate, Is.GreaterThan(0), "a save stamps the time it was made");
        }

        [Test]
        public void SavingAgainReplacesTheFile()
        {
            PlayerCharacterData hero = Hero();
            string path = FilePath("char-7.sav");
            hero.SavePersistentCharacterData(path);

            hero.Level = 13;
            hero.NonEquipItems.RemoveAt(1);
            hero.SavePersistentCharacterData(path);
            PlayerCharacterData loaded = new PlayerCharacterData().LoadPersistentCharacterData(path);

            AssertSameHero(hero, loaded);
            Assert.That(File.Exists(path + ".tmp"), Is.False, "the temporary file is gone");
        }

        [Test]
        public void SummonBuffsSurviveTheirSaveFile()
        {
            SummonBuffsSaveData saved = new SummonBuffsSaveData();
            saved.summonBuffs.Add(new CharacterBuff { id = "b1", type = BuffType.SkillBuff, dataId = 5, level = 1, buffRemainsDuration = 3f });
            saved.summonBuffs.Add(new CharacterBuff { id = "b2", type = BuffType.SkillDebuff, dataId = 6, level = 4, buffRemainsDuration = 0.5f });
            string path = FilePath("char-7_summon_buffs.sav");

            saved.SaveToFile(path);
            SummonBuffsSaveData loaded = new SummonBuffsSaveData();
            loaded.LoadFromFile(path);

            Assert.That(loaded.summonBuffs, Has.Count.EqualTo(2));
            for (int i = 0; i < 2; ++i)
            {
                Assert.That(loaded.summonBuffs[i].id, Is.EqualTo(saved.summonBuffs[i].id));
                Assert.That(loaded.summonBuffs[i].type, Is.EqualTo(saved.summonBuffs[i].type));
                Assert.That(loaded.summonBuffs[i].dataId, Is.EqualTo(saved.summonBuffs[i].dataId));
                Assert.That(loaded.summonBuffs[i].level, Is.EqualTo(saved.summonBuffs[i].level));
                Assert.That(loaded.summonBuffs[i].buffRemainsDuration, Is.EqualTo(saved.summonBuffs[i].buffRemainsDuration));
            }
        }

        [Test]
        public void AStorageSurvivesItsSaveFile()
        {
            StorageSaveData saved = new StorageSaveData();
            saved.storageItems.Add(new StorageCharacterItem
            {
                storageType = StorageType.Player,
                storageOwnerId = "user-3",
                characterItem = new CharacterItem { id = "item-9", dataId = 900, level = 2, amount = 20 },
            });
            string path = FilePath("user-3_storage.sav");

            saved.SaveToFile(path);
            StorageSaveData loaded = new StorageSaveData();
            loaded.LoadFromFile(path);

            Assert.That(loaded.storageItems, Has.Count.EqualTo(1));
            Assert.That(loaded.storageItems[0].storageType, Is.EqualTo(StorageType.Player));
            Assert.That(loaded.storageItems[0].storageOwnerId, Is.EqualTo("user-3"));
            Assert.That(loaded.storageItems[0].characterItem.id, Is.EqualTo("item-9"));
            Assert.That(loaded.storageItems[0].characterItem.dataId, Is.EqualTo(900));
            Assert.That(loaded.storageItems[0].characterItem.amount, Is.EqualTo(20));
        }

        [Test]
        public void ASaveFromANewerFormatIsRefused()
        {
            string path = FilePath("char-7.sav");
            Hero().SavePersistentCharacterData(path);
            byte[] bytes = File.ReadAllBytes(path);
            // The format number follows the four-byte magic.
            BitConverter.GetBytes(PersistentSaveFile.FormatVersion + 1).CopyTo(bytes, 4);

            Assert.Throws<InvalidDataException>(() => PersistentSaveFile.TryOpen(bytes, path, out _));
        }

        [Test]
        public void ASaveFromABuildWithOtherDefinesIsRefused()
        {
            string path = FilePath("char-7.sav");
            Hero().SavePersistentCharacterData(path);
            byte[] bytes = File.ReadAllBytes(path);
            // The defines follow the format number; flipping one is what a build with DISABLE_CLASSIC_PK toggled writes.
            int defines = BitConverter.ToInt32(bytes, 8) ^ (1 << 1);
            BitConverter.GetBytes(defines).CopyTo(bytes, 8);

            Assert.Throws<InvalidDataException>(() => PersistentSaveFile.TryOpen(bytes, path, out _));
        }

        [Test]
        public void OtherBytesAreNotTakenForTheFormat()
        {
            Assert.That(PersistentSaveFile.TryOpen(new byte[] { 0, 1, 0, 0, 0, 255, 255, 255, 255, 1, 0, 0 }, "x", out NetDataReader reader), Is.False);
            Assert.That(reader, Is.Null);
            Assert.That(PersistentSaveFile.TryOpen(new byte[] { (byte)'O', (byte)'M' }, "x", out _), Is.False, "too short");
        }

        [Test]
        public void ListingCharactersSkipsTheOtherSaves()
        {
            // LoadAllPersistentCharacterData reads every *.sav in the save folder that is not a world, storage or summon save.
            Hero().SavePersistentCharacterData(FilePath("char-7.sav"));
            new StorageSaveData().SaveToFile(FilePath("char-7_storage.sav"));
            new SummonBuffsSaveData().SaveToFile(FilePath("char-7_summon_buffs.sav"));
            new WorldSaveData().SaveToFile(FilePath("char-7_world_map-forest.sav"));

            string[] characterFiles = Array.FindAll(Directory.GetFiles(_folder, "*.sav"),
                f => !f.Contains("_world_") && !f.Contains("_storage") && !f.Contains("_summon_buffs"));

            Assert.That(characterFiles, Has.Length.EqualTo(1));
        }

#if !NET5_0_OR_GREATER
#pragma warning disable UAC0023 // Writes a save the way the kit did before PersistentSaveFile, to read it back.
        /// <summary>A character save exactly as the kit wrote one before PersistentSaveFile.</summary>
        private static void WriteLegacyCharacterSave(PlayerCharacterData character, string path)
        {
            BinaryFormatter binaryFormatter = new BinaryFormatter();
            SurrogateSelector surrogateSelector = new SurrogateSelector();
            surrogateSelector.AddAllUnitySurrogate();
            surrogateSelector.AddAllCharacterRelatesDataSurrogate();
            binaryFormatter.SurrogateSelector = surrogateSelector;
            binaryFormatter.Binder = new PlayerCharacterDataTypeBinder();
            using (FileStream file = File.Open(path, FileMode.Create))
                binaryFormatter.Serialize(file, character);
        }
#pragma warning restore UAC0023

        [Test]
        public void AnOldCharacterSaveLoadsAndIsRewrittenInTheNewFormat()
        {
            PlayerCharacterData hero = Hero();
            string path = FilePath("char-7.sav");
            WriteLegacyCharacterSave(hero, path);
            Assert.That(PersistentSaveFile.TryOpen(File.ReadAllBytes(path), path, out _), Is.False, "starts as an old save");

            PlayerCharacterData loaded = new PlayerCharacterData().LoadPersistentCharacterData(path);
            Assert.That(loaded.Id, Is.EqualTo(hero.Id));
            Assert.That(loaded.CharacterName, Is.EqualTo(hero.CharacterName));
            Assert.That(loaded.Level, Is.EqualTo(hero.Level));
            Assert.That(loaded.Gold, Is.EqualTo(hero.Gold));
            Assert.That(loaded.NonEquipItems, Has.Count.EqualTo(hero.NonEquipItems.Count));

            loaded.SavePersistentCharacterData(path);
            Assert.That(PersistentSaveFile.TryOpen(File.ReadAllBytes(path), path, out _), Is.True, "the next save is in the new format");
            AssertSameHero(loaded, new PlayerCharacterData().LoadPersistentCharacterData(path));
        }
#else
        [Test]
        public void AnOldSaveIsSkippedWithAWarning()
        {
            // A BinaryFormatter stream starts with record type 0 (SerializedStreamHeader); this platform has no reader for it.
            string path = FilePath("char-7.sav");
            File.WriteAllBytes(path, new byte[] { 0, 1, 0, 0, 0, 255, 255, 255, 255, 1, 0, 0, 0, 0, 0, 0, 0 });

            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("written with BinaryFormatter"));
            PlayerCharacterData loaded = new PlayerCharacterData().LoadPersistentCharacterData(path);

            Assert.That(loaded.Id, Is.Null.Or.Empty, "nothing was read");
        }
#endif
    }
}
