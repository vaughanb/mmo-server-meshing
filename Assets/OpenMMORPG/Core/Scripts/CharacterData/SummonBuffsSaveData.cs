using LiteNetLib.Utils;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
#if !NET5_0_OR_GREATER
using Insthync.SerializationSurrogates;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Formatters.Binary;
#endif

namespace MultiplayerARPG
{
    [System.Serializable]
    public class SummonBuffsSaveData
    {
        public List<CharacterBuff> summonBuffs = new List<CharacterBuff>();

        public void SavePersistentData(string id)
        {
            SaveToFile(Application.persistentDataPath + "/" + id + "_summon_buffs.sav");
        }

        public void LoadPersistentData(string id)
        {
            LoadFromFile(Application.persistentDataPath + "/" + id + "_summon_buffs.sav");
        }

        /// <summary>Writes the summons' buffs to <paramref name="path"/> in the <see cref="PersistentSaveFile"/> format.</summary>
        public void SaveToFile(string path)
        {
            PersistentSaveFile.Write(path, writer =>
            {
                writer.PutPackedInt(summonBuffs.Count);
                for (int i = 0; i < summonBuffs.Count; ++i)
                    summonBuffs[i].Serialize(writer);
            });
        }

        /// <summary>Reads the buffs saved at <paramref name="path"/>, in this format or the BinaryFormatter one before it.</summary>
        public void LoadFromFile(string path)
        {
            summonBuffs.Clear();
            if (!File.Exists(path))
                return;
            byte[] bytes = File.ReadAllBytes(path);
            if (PersistentSaveFile.TryOpen(bytes, path, out NetDataReader reader))
            {
                int count = reader.GetPackedInt();
                for (int i = 0; i < count; ++i)
                {
                    CharacterBuff buff = default;
                    buff.Deserialize(reader);
                    summonBuffs.Add(buff);
                }
                return;
            }
#if !NET5_0_OR_GREATER
            summonBuffs = ReadLegacyFile(bytes).summonBuffs;
#else
            PersistentSaveFile.LogUnreadableLegacySave(path);
#endif
        }

#if !NET5_0_OR_GREATER
#pragma warning disable UAC0023 // BinaryFormatter only reads saves made before PersistentSaveFile, so they can be converted.
        private static SummonBuffsSaveData ReadLegacyFile(byte[] bytes)
        {
            BinaryFormatter binaryFormatter = new BinaryFormatter();
            SurrogateSelector surrogateSelector = new SurrogateSelector();
            surrogateSelector.AddAllUnitySurrogate();
            CharacterBuffSerializationSurrogate characterBuffSS = new CharacterBuffSerializationSurrogate();
            SummonBuffsSaveDataSerializationSurrogate summonBuffsSaveDataSS = new SummonBuffsSaveDataSerializationSurrogate();
            surrogateSelector.AddSurrogate(typeof(CharacterBuff), new StreamingContext(StreamingContextStates.All), characterBuffSS);
            surrogateSelector.AddSurrogate(typeof(SummonBuffsSaveData), new StreamingContext(StreamingContextStates.All), summonBuffsSaveDataSS);
            binaryFormatter.SurrogateSelector = surrogateSelector;
            binaryFormatter.Binder = new PlayerCharacterDataTypeBinder();
            using (MemoryStream stream = new MemoryStream(bytes))
                return (SummonBuffsSaveData)binaryFormatter.Deserialize(stream);
        }
#pragma warning restore UAC0023
#endif
    }
}
