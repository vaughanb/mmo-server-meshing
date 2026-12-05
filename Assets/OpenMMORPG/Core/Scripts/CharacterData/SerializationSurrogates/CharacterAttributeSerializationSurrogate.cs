// BinaryFormatter support, only for reading saves made before PersistentSaveFile. .NET 5 and later (Unity 7) have no BinaryFormatter.
#if !NET5_0_OR_GREATER
using System.Runtime.Serialization;

namespace MultiplayerARPG
{
    public class CharacterAttributeSerializationSurrogate : ISerializationSurrogate
    {
        public void GetObjectData(
            object obj,
            SerializationInfo info,
            StreamingContext context)
        {
            CharacterAttribute data = (CharacterAttribute)obj;
            info.AddValue("dataId", data.dataId);
            info.AddValue("amount", data.amount);
        }

        public object SetObjectData(
            object obj,
            SerializationInfo info,
            StreamingContext context,
            ISurrogateSelector selector)
        {
            CharacterAttribute data = (CharacterAttribute)obj;
            data.dataId = info.GetInt32("dataId");
            data.amount = info.GetInt32("amount");
            obj = data;
            return obj;
        }
    }
}
#endif
