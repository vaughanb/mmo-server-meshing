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
    public class WorldSaveData
    {
        public List<BuildingSaveData> buildings = new List<BuildingSaveData>();

        public void SavePersistentData(string id, string map)
        {
            SaveToFile(Application.persistentDataPath + "/" + id + "_world_" + map + ".sav");
        }

        public void LoadPersistentData(string id, string map)
        {
            LoadFromFile(Application.persistentDataPath + "/" + id + "_world_" + map + ".sav");
        }

        /// <summary>Writes the buildings to <paramref name="path"/> in the <see cref="PersistentSaveFile"/> format.</summary>
        public void SaveToFile(string path)
        {
            PersistentSaveFile.Write(path, writer =>
            {
                writer.PutPackedInt(buildings.Count);
                for (int i = 0; i < buildings.Count; ++i)
                    buildings[i].Serialize(writer);
            });
        }

        /// <summary>Reads the buildings saved at <paramref name="path"/>, in this format or the BinaryFormatter one before it.</summary>
        public void LoadFromFile(string path)
        {
            buildings.Clear();
            if (!File.Exists(path))
                return;
            byte[] bytes = File.ReadAllBytes(path);
            if (PersistentSaveFile.TryOpen(bytes, path, out NetDataReader reader))
            {
                int count = reader.GetPackedInt();
                for (int i = 0; i < count; ++i)
                {
                    BuildingSaveData building = new BuildingSaveData();
                    building.Deserialize(reader);
                    buildings.Add(building);
                }
                return;
            }
#if !NET5_0_OR_GREATER
            buildings = ReadLegacyFile(bytes).buildings;
#else
            PersistentSaveFile.LogUnreadableLegacySave(path);
#endif
        }

#if !NET5_0_OR_GREATER
#pragma warning disable UAC0023 // BinaryFormatter only reads saves made before PersistentSaveFile, so they can be converted.
        private static WorldSaveData ReadLegacyFile(byte[] bytes)
        {
            BinaryFormatter binaryFormatter = new BinaryFormatter();
            SurrogateSelector surrogateSelector = new SurrogateSelector();
            surrogateSelector.AddAllUnitySurrogate();
            BuildingSaveDataSerializationSurrogate buildingSaveDataSS = new BuildingSaveDataSerializationSurrogate();
            WorldSaveDataSerializationSurrogate worldSaveDataSS = new WorldSaveDataSerializationSurrogate();
            surrogateSelector.AddSurrogate(typeof(BuildingSaveData), new StreamingContext(StreamingContextStates.All), buildingSaveDataSS);
            surrogateSelector.AddSurrogate(typeof(WorldSaveData), new StreamingContext(StreamingContextStates.All), worldSaveDataSS);
            binaryFormatter.SurrogateSelector = surrogateSelector;
            binaryFormatter.Binder = new PlayerCharacterDataTypeBinder();
            using (MemoryStream stream = new MemoryStream(bytes))
                return (WorldSaveData)binaryFormatter.Deserialize(stream);
        }
#pragma warning restore UAC0023
#endif
    }
}
