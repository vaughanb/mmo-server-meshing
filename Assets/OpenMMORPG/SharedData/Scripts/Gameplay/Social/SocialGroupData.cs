using LiteNetLib.Utils;
using System.Collections.Generic;
using System.Linq;

namespace MultiplayerARPG
{
    [System.Serializable]
    public partial class SocialGroupData : INetSerializable
    {
        public int id;
        public string leaderId;
#pragma warning disable UAC1009, UAC1015 // Unity has never saved this; Json.NET carries it, and [NonSerialized] would make Json.NET skip it.
        public Dictionary<string, SocialCharacterData> members;
#pragma warning restore UAC1009, UAC1015

        public SocialGroupData()
        {
            id = 0;
            leaderId = string.Empty;
            members = new Dictionary<string, SocialCharacterData>();
        }

        public SocialGroupData(int id) : this()
        {
            this.id = id;
        }

        public SocialGroupData(int id, string leaderId) : this(id)
        {
            this.leaderId = leaderId;
            AddMember(new SocialCharacterData() { id = leaderId });
        }

        public virtual void AddMember(SocialCharacterData memberData)
        {
            if (string.IsNullOrWhiteSpace(memberData.id))
            {
                return;
            }
            if (!members.ContainsKey(memberData.id))
            {
                members.Add(memberData.id, memberData);
                return;
            }
            SocialCharacterData oldMemberData = members[memberData.id];
            oldMemberData.characterName = memberData.characterName;
            oldMemberData.dataId = memberData.dataId;
            oldMemberData.level = memberData.level;
            members[memberData.id] = oldMemberData;
        }

        public virtual void UpdateMember(SocialCharacterData memberData)
        {
            if (!members.ContainsKey(memberData.id))
                return;
            members[memberData.id] = memberData;
        }

        public virtual bool RemoveMember(string characterId)
        {
            return members.Remove(characterId);
        }

        public virtual void ClearMembers()
        {
            members.Clear();
        }

        public bool IsMember(string characterId)
        {
            return members.ContainsKey(characterId);
        }

        public int CountMember()
        {
            return members.Count;
        }

        public bool ContainsMemberId(string characterId)
        {
            return members.ContainsKey(characterId);
        }

        public string[] GetMemberIds()
        {
            return members.Keys.ToArray();
        }

        public SocialCharacterData[] GetMembers()
        {
            return members.Values.ToArray();
        }

        public bool TryGetMember(string id, out SocialCharacterData result)
        {
            return members.TryGetValue(id, out result);
        }

        public SocialCharacterData GetMember(string id)
        {
            return members[id];
        }

        public bool IsLeader(string characterId)
        {
            return characterId.Equals(leaderId);
        }

        public virtual void SetLeader(string characterId)
        {
            if (members.ContainsKey(characterId))
                leaderId = characterId;
        }

        public SocialCharacterData GetLeader()
        {
            return members[leaderId];
        }

        public virtual void Serialize(NetDataWriter writer)
        {
            writer.Put(id);
            writer.Put(leaderId);
            writer.PutDictionary(members);
        }

        public virtual void Deserialize(NetDataReader reader)
        {
            id = reader.GetInt();
            leaderId = reader.GetString();
            members = reader.GetDictionary<string, SocialCharacterData>();
        }
    }
}
