// BinaryFormatter support, only for reading saves made before PersistentSaveFile. .NET 5 and later (Unity 7) have no BinaryFormatter.
#if !NET5_0_OR_GREATER
using Insthync.SerializationSurrogates;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace MultiplayerARPG
{
    public class WorldSaveDataSerializationSurrogate : ISerializationSurrogate
    {
        public void GetObjectData(
            object obj,
            SerializationInfo info,
            StreamingContext context)
        {
            WorldSaveData data = (WorldSaveData)obj;
            info.AddListValue("buildings", data.buildings);
        }

        public object SetObjectData(
            object obj,
            SerializationInfo info,
            StreamingContext context,
            ISurrogateSelector selector)
        {
            WorldSaveData data = (WorldSaveData)obj;
            data.buildings = new List<BuildingSaveData>(info.GetListValue<BuildingSaveData>("buildings"));
            obj = data;
            return obj;
        }
    }
}
#endif
