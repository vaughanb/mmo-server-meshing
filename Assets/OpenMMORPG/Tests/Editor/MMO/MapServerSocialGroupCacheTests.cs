#if (UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE
using System.Collections;
using System.Linq;
using MultiplayerARPG;
using MultiplayerARPG.MMO;
using NUnit.Framework;
using UnityEngine;

namespace OpenMMORPG.Tests
{
    /// <summary>
    /// A map server keeps a copy of each party and guild its players belong to, and reads it from
    /// the database again when it is a few minutes old. That is only worth doing while someone in
    /// the map belongs to it or is invited to it: kept and reloaded regardless, every party and
    /// guild which ever had a member in the map costs a database request every few minutes until
    /// the server stops. Run on a MapNetworkManager which was never started, with a
    /// <see cref="TestDatabaseClient"/> as its database.
    /// </summary>
    [Category(TestCategories.Harnessed)]
    public class MapServerSocialGroupCacheTests : KitTestFixture
    {
        private const int PartyId = 5;
        private const int GuildId = 9;
        // When the cache pass runs; long enough after zero for the first sweep to be due
        private const float Now = 100000f;

        private TestDatabaseClient _db;
        private MapNetworkManager _map;
        private DefaultServerUserHandlers _users;
        private DefaultServerPartyHandlers _parties;
        private DefaultServerGuildHandlers _guilds;
        private long _nextConnection;

        [SetUp]
        public void SetUp()
        {
            _db = TestDatabaseClient.Install(Objects);
            _db.On<GetPartyReq, PartyResp>(nameof(IDatabaseClient.GetPartyAsync), request => new PartyResp() { PartyData = NewParty(request.PartyId) });
            _db.On<GetGuildReq, GuildResp>(nameof(IDatabaseClient.GetGuildAsync), request => new GuildResp() { GuildData = NewGuild(request.GuildId) });

            // Awake and Start never run in edit mode, so nothing listens or connects.
            GameObject gameObject = Objects.NewGameObject(nameof(MapServerSocialGroupCacheTests));
            _users = gameObject.AddComponent<DefaultServerUserHandlers>();
            _parties = gameObject.AddComponent<DefaultServerPartyHandlers>();
            _guilds = gameObject.AddComponent<DefaultServerGuildHandlers>();
            _map = gameObject.AddComponent<MapNetworkManager>();
            TestReflection.SetProperty(_map, "ServerUserHandlers", _users);
            TestReflection.SetProperty(_map, "ServerPartyHandlers", _parties);
            TestReflection.SetProperty(_map, "ServerGuildHandlers", _guilds);
            ClearHandlers();
            _nextConnection = 1;
        }

        [TearDown]
        public void ClearHandlers()
        {
            // The kit's handlers keep these in static tables
            _users.ClearUsersAndPlayerCharacters();
            _parties.ClearParty();
            _guilds.ClearGuild();
        }

        private static PartyData NewParty(int id)
        {
            return new PartyData(id, true, false, "leader");
        }

        private static GuildData NewGuild(int id)
        {
            return new GuildData(id, "Wolves", "leader", new GuildRoleData[0]);
        }

        /// <summary>A player character in the map.</summary>
        private PlayerCharacterData Enter(int partyId = 0, int guildId = 0)
        {
            long connection = _nextConnection++;
            PlayerCharacterData player = TestCharacters.NewPlayer("Player" + connection);
            player.UserId = "user-" + connection;
            player.PartyId = partyId;
            player.GuildId = guildId;
            Assert.That(_users.AddPlayerCharacter(connection, player));
            return player;
        }

        /// <summary>A party in the cache which was read from the database <paramref name="age"/> seconds before <see cref="Now"/>.</summary>
        private void CacheLoadedParty(int id, float age)
        {
            _parties.SetParty(id, NewParty(id));
            LoadedTimes("_loadedPartyTimes")[id] = Now - age;
        }

        private void CacheLoadedGuild(int id, float age)
        {
            _guilds.SetGuild(id, NewGuild(id));
            LoadedTimes("_loadedGuildTimes")[id] = Now - age;
        }

        private IDictionary LoadedTimes(string field)
        {
            return (IDictionary)TestReflection.GetField<object>(_map, field);
        }

        /// <summary>The pass the map server's Update runs every frame.</summary>
        private void UpdateCaches()
        {
            TestReflection.Invoke(_map, "UpdateSocialGroupCaches", Now);
        }

        /// <summary>What <see cref="MapNetworkManager.RegisterPlayerCharacter"/> does for the player's party and guild once they are registered.</summary>
        private void Registered(PlayerCharacterData player)
        {
            TestReflection.Invoke(_map, "LoadMissingSocialGroups", player);
        }

        [Test]
        public void ACachedPartyNobodyHereBelongsToIsForgottenInsteadOfReloaded()
        {
            CacheLoadedParty(PartyId, MapNetworkManager.PARTY_CACHE_EXPIRING + 1f);
            Enter(partyId: PartyId + 1);

            UpdateCaches();

            Assert.That(_parties.ContainsParty(PartyId), Is.False);
            Assert.That(LoadedTimes("_loadedPartyTimes").Contains(PartyId), Is.False, "left there, it is looked at every frame for good");
            Assert.That(_db.WasCalled(nameof(IDatabaseClient.GetPartyAsync)), Is.False);
        }

        [Test]
        public void ACachedPartyWithAMemberHereIsReloaded()
        {
            CacheLoadedParty(PartyId, MapNetworkManager.PARTY_CACHE_EXPIRING + 1f);
            Enter(partyId: PartyId);

            UpdateCaches();

            Assert.That(_db.LastRequest<GetPartyReq>(nameof(IDatabaseClient.GetPartyAsync)).PartyId, Is.EqualTo(PartyId));
            Assert.That(_parties.ContainsParty(PartyId));
            Assert.That(LoadedTimes("_loadedPartyTimes").Contains(PartyId));
        }

        [Test]
        public void ACachedPartySomeoneHereIsInvitedToIsKept()
        {
            CacheLoadedParty(PartyId, MapNetworkManager.PARTY_CACHE_EXPIRING + 1f);
            PlayerCharacterData invited = Enter();
            // What AppendPartyInvitation adds; it also starts a timer, which needs a running game
            DefaultServerPartyHandlers.PartyInvitations.Add($"{PartyId}_{invited.Id}");
            Assert.That(_parties.HasPartyInvitation(PartyId, invited.Id));

            UpdateCaches();

            Assert.That(_parties.ContainsParty(PartyId), "accepting the invitation needs the party");
        }

        [Test]
        public void ACachedPartyWhichIsNotOldYetIsLeftAlone()
        {
            CacheLoadedParty(PartyId, 10f);

            UpdateCaches();

            Assert.That(_parties.ContainsParty(PartyId));
            Assert.That(_db.WasCalled(nameof(IDatabaseClient.GetPartyAsync)), Is.False);
        }

        [Test]
        public void APartyMadeInThisMapIsForgottenOnceNobodyHereBelongsToIt()
        {
            // One made here is put in the cache without being read from the database, so it has no load time
            _parties.SetParty(PartyId, NewParty(PartyId));
            _parties.SetParty(PartyId + 1, NewParty(PartyId + 1));
            Enter(partyId: PartyId + 1);

            UpdateCaches();

            Assert.That(_parties.GetParties().Select(p => p.id), Is.EquivalentTo(new[] { PartyId + 1 }));
        }

        [Test]
        public void ACachedGuildNobodyHereBelongsToIsForgottenInsteadOfReloaded()
        {
            CacheLoadedGuild(GuildId, MapNetworkManager.GUILD_CACHE_EXPIRING + 1f);
            Enter(guildId: GuildId + 1);

            UpdateCaches();

            Assert.That(_guilds.ContainsGuild(GuildId), Is.False);
            Assert.That(LoadedTimes("_loadedGuildTimes").Contains(GuildId), Is.False);
            Assert.That(_db.WasCalled(nameof(IDatabaseClient.GetGuildAsync)), Is.False);
        }

        [Test]
        public void ACachedGuildWithAMemberHereIsReloaded()
        {
            CacheLoadedGuild(GuildId, MapNetworkManager.GUILD_CACHE_EXPIRING + 1f);
            Enter(guildId: GuildId);

            UpdateCaches();

            Assert.That(_db.LastRequest<GetGuildReq>(nameof(IDatabaseClient.GetGuildAsync)).GuildId, Is.EqualTo(GuildId));
            Assert.That(_guilds.ContainsGuild(GuildId));
        }

        [Test]
        public void ACachedGuildSomeoneHereIsInvitedToIsKept()
        {
            CacheLoadedGuild(GuildId, MapNetworkManager.GUILD_CACHE_EXPIRING + 1f);
            PlayerCharacterData invited = Enter();
            DefaultServerGuildHandlers.GuildInvitations.Add($"{GuildId}_{invited.Id}");
            Assert.That(_guilds.HasGuildInvitation(GuildId, invited.Id));

            UpdateCaches();

            Assert.That(_guilds.ContainsGuild(GuildId));
        }

        [Test]
        public void AGuildMadeInThisMapIsForgottenOnceNobodyHereBelongsToIt()
        {
            _guilds.SetGuild(GuildId, NewGuild(GuildId));
            _guilds.SetGuild(GuildId + 1, NewGuild(GuildId + 1));
            Enter(guildId: GuildId + 1);

            UpdateCaches();

            Assert.That(_guilds.GetGuilds().Select(g => g.id), Is.EquivalentTo(new[] { GuildId + 1 }));
        }

        [Test]
        public void TheStorageOfAGuildNobodyHereBelongsToIsForgottenWithIt()
        {
            MMOServerStorageHandlers storage = _map.gameObject.AddComponent<MMOServerStorageHandlers>();
            TestReflection.SetProperty(_map, "ServerStorageHandlers", storage);
            StorageId unused = new StorageId(StorageType.Guild, GuildId.ToString());
            StorageId used = new StorageId(StorageType.Guild, (GuildId + 1).ToString());
            storage.SetStorageItems(unused, new System.Collections.Generic.List<CharacterItem>());
            storage.SetStorageItems(used, new System.Collections.Generic.List<CharacterItem>());
            Enter(guildId: GuildId + 1);

            UpdateCaches();

            Assert.That(storage.GetAllStorageItems().Keys, Is.EquivalentTo(new[] { used }),
                "kept, it stays with its items for every guild which ever had a member here");
        }

        [Test]
        public void APartyForgottenWhileAMemberWasEnteringIsLoadedWhenTheyAreRegistered()
        {
            // Entering found the party here and did not load it; it ran out before the member was registered,
            // while nobody here was registered as belonging to it
            CacheLoadedParty(PartyId, MapNetworkManager.PARTY_CACHE_EXPIRING + 1f);
            UpdateCaches();
            Assert.That(_parties.ContainsParty(PartyId), Is.False);

            PlayerCharacterData member = Enter(partyId: PartyId);
            Registered(member);

            Assert.That(_db.LastRequest<GetPartyReq>(nameof(IDatabaseClient.GetPartyAsync)).PartyId, Is.EqualTo(PartyId));
            Assert.That(_parties.ContainsParty(PartyId), "without it the member has no party chat or shared experience in this map");
            Assert.That(LoadedTimes("_loadedPartyTimes").Contains(PartyId), "the pass would not reload it when it runs out again");
        }

        [Test]
        public void APartyMadeInThisMapAndForgottenWhileAMemberWasEnteringIsLoadedWhenTheyAreRegistered()
        {
            _parties.SetParty(PartyId, NewParty(PartyId));
            UpdateCaches();
            Assert.That(_parties.ContainsParty(PartyId), Is.False);

            Registered(Enter(partyId: PartyId));

            Assert.That(_parties.ContainsParty(PartyId));
        }

        [Test]
        public void AGuildForgottenWhileAMemberWasEnteringIsLoadedWhenTheyAreRegistered()
        {
            CacheLoadedGuild(GuildId, MapNetworkManager.GUILD_CACHE_EXPIRING + 1f);
            UpdateCaches();
            Assert.That(_guilds.ContainsGuild(GuildId), Is.False);

            PlayerCharacterData member = Enter(guildId: GuildId);
            Registered(member);

            Assert.That(_db.LastRequest<GetGuildReq>(nameof(IDatabaseClient.GetGuildAsync)).GuildId, Is.EqualTo(GuildId));
            Assert.That(_guilds.ContainsGuild(GuildId), "without it the member has no guild chat or shared experience in this map");
            Assert.That(LoadedTimes("_loadedGuildTimes").Contains(GuildId));
        }

        [Test]
        public void RegisteringAPlayerWhosePartyAndGuildAreHereLoadsNothing()
        {
            CacheLoadedParty(PartyId, 10f);
            CacheLoadedGuild(GuildId, 10f);

            Registered(Enter(partyId: PartyId, guildId: GuildId));
            Registered(Enter());

            Assert.That(_db.WasCalled(nameof(IDatabaseClient.GetPartyAsync)), Is.False);
            Assert.That(_db.WasCalled(nameof(IDatabaseClient.GetGuildAsync)), Is.False);
        }
    }
}
#endif
