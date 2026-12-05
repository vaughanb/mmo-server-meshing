// BinaryFormatter support, only for reading saves made before PersistentSaveFile. .NET 5 and later (Unity 7) have no BinaryFormatter.
#if !NET5_0_OR_GREATER
using System.Runtime.Serialization;

namespace MultiplayerARPG
{
    public class CharacterMountSerializationSurrogate : ISerializationSurrogate
    {
        public void GetObjectData(
            object obj,
            SerializationInfo info,
            StreamingContext context)
        {
            CharacterMount data = (CharacterMount)obj;
            info.AddValue("type", (byte)data.type);
            info.AddValue("sourceId", data.sourceId);
            info.AddValue("mountRemainsDuration", data.mountRemainsDuration);
            info.AddValue("level", data.level);
            info.AddValue("currentHp", data.currentHp);
        }

        public object SetObjectData(
            object obj,
            SerializationInfo info,
            StreamingContext context,
            ISurrogateSelector selector)
        {
            CharacterMount data = (CharacterMount)obj;
            data.type = (MountType)info.GetByte("type");
            data.sourceId = info.GetString("sourceId");
            data.mountRemainsDuration = info.GetSingle("mountRemainsDuration");
            data.level = info.GetInt32("level");
            data.currentHp = info.GetInt32("currentHp");
            obj = data;
            return obj;
        }
    }
}
#endif
