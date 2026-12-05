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
    public class StorageSaveData
    {
        public List<StorageCharacterItem> storageItems = new List<StorageCharacterItem>();

        public void SavePersistentData(string id)
        {
            SaveToFile(Application.persistentDataPath + "/" + id + "_storage.sav");
        }

        public void LoadPersistentData(string id)
        {
            LoadFromFile(Application.persistentDataPath + "/" + id + "_storage.sav");
        }

        /// <summary>Writes the storage's items to <paramref name="path"/> in the <see cref="PersistentSaveFile"/> format.</summary>
        public void SaveToFile(string path)
        {
            PersistentSaveFile.Write(path, writer =>
            {
                writer.PutPackedInt(storageItems.Count);
                for (int i = 0; i < storageItems.Count; ++i)
                    storageItems[i].Serialize(writer);
            });
        }

        /// <summary>Reads the items saved at <paramref name="path"/>, in this format or the BinaryFormatter one before it.</summary>
        public void LoadFromFile(string path)
        {
            storageItems.Clear();
            if (!File.Exists(path))
                return;
            byte[] bytes = File.ReadAllBytes(path);
            if (PersistentSaveFile.TryOpen(bytes, path, out NetDataReader reader))
            {
                int count = reader.GetPackedInt();
                for (int i = 0; i < count; ++i)
                {
                    StorageCharacterItem item = default;
                    item.Deserialize(reader);
                    storageItems.Add(item);
                }
                return;
            }
#if !NET5_0_OR_GREATER
            storageItems = ReadLegacyFile(bytes).storageItems;
#else
            PersistentSaveFile.LogUnreadableLegacySave(path);
#endif
        }

#if !NET5_0_OR_GREATER
#pragma warning disable UAC0023 // BinaryFormatter only reads saves made before PersistentSaveFile, so they can be converted.
        private static StorageSaveData ReadLegacyFile(byte[] bytes)
        {
            BinaryFormatter binaryFormatter = new BinaryFormatter();
            SurrogateSelector surrogateSelector = new SurrogateSelector();
            surrogateSelector.AddAllUnitySurrogate();
            StorageCharacterItemSerializationSurrogate storageCharacterItemSS = new StorageCharacterItemSerializationSurrogate();
            StorageSaveDataSerializationSurrogate storageSaveDataSS = new StorageSaveDataSerializationSurrogate();
            surrogateSelector.AddSurrogate(typeof(StorageCharacterItem), new StreamingContext(StreamingContextStates.All), storageCharacterItemSS);
            surrogateSelector.AddSurrogate(typeof(StorageSaveData), new StreamingContext(StreamingContextStates.All), storageSaveDataSS);
            binaryFormatter.SurrogateSelector = surrogateSelector;
            binaryFormatter.Binder = new PlayerCharacterDataTypeBinder();
            using (MemoryStream stream = new MemoryStream(bytes))
                return (StorageSaveData)binaryFormatter.Deserialize(stream);
        }
#pragma warning restore UAC0023
#endif
    }
}
