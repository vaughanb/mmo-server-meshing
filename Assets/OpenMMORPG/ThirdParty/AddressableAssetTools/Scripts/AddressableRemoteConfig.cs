using System.Collections.Generic;

namespace Insthync.AddressableAssetTools
{
    [System.Serializable]
    public class AddressableRemoteConfig
    {
#pragma warning disable UAC1009, UAC1015 // Unity has never saved this; Json.NET carries it, and [NonSerialized] would make Json.NET skip it.
        public Dictionary<string, string> replaceRuntimeProperties = new Dictionary<string, string>();
#pragma warning restore UAC1009, UAC1015
        public List<string> catalogUrls = new List<string>();
    }
}
