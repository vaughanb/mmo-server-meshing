namespace MultiplayerARPG.MMO
{
    [System.Serializable]
    public struct PostgreSQLConfig
    {
        public string pgAddress;
#pragma warning disable UAC1001 // Unity cannot save an int?, and Json.NET reads this struct, which [NonSerialized] would make skip the port.
        public int? pgPort;
#pragma warning restore UAC1001
        public string pgUsername;
        public string pgPassword;
        public string pgDbName;
        public string pgConnectionString;
    }
}
