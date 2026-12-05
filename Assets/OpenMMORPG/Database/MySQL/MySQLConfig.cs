namespace MultiplayerARPG.MMO
{
    [System.Serializable]
    public struct MySQLConfig
    {
        public string mySqlAddress;
#pragma warning disable UAC1001 // Unity cannot save an int?, and Json.NET reads this struct, which [NonSerialized] would make skip the port.
        public int? mySqlPort;
#pragma warning restore UAC1001
        public string mySqlUsername;
        public string mySqlPassword;
        public string mySqlDbName;
        public string mySqlConnectionString;
    }
}
