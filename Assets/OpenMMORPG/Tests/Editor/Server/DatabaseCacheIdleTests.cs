#if (UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using LiteNetLibManager;
using MultiplayerARPG;
using MultiplayerARPG.MMO;
using NUnit.Framework;

namespace OpenMMORPG.Tests
{
    /// <summary>
    /// The database server keeps the characters, the lists of characters and the storages it read, to
    /// answer from memory. The ones nobody has asked for in a while are removed, or every account
    /// which ever logged in would stay in memory until the server stops. Removing one must never
    /// lose anything: a character whose deferred save is not written yet has to stay (the database
    /// is behind it), and what was removed has to be read back whole from the database. Handlers
    /// are called directly on a <see cref="TestDatabaseServer"/>, with a clock the test moves.
    /// </summary>
    [Category(TestCategories.Harnessed)]
    public class DatabaseCacheIdleTests : KitTestFixture
    {
        private const float IdleSeconds = 60f;
        private TestDatabaseServer _server;
        private string _alice;
        private long _now;

        [SetUp]
        public void SetUp()
        {
            _server = TestDatabaseServer.Create(Objects);
            _alice = _server.Db.CreateUser("alice", "secret");
            _now = 1000;
            _server.Cache.Clock = () => _now;
            _server.Manager.CacheClock = () => _now;
            _server.Manager.CacheIdleSeconds = IdleSeconds;
        }

        private void Pass(float seconds)
        {
            _now += (long)(seconds * 1000f);
        }

        private ConcurrentDictionary<string, PlayerCharacterData> CachedCharacters => TestReflection.GetField<ConcurrentDictionary<string, PlayerCharacterData>>(_server.Cache, "_cachedPlayerCharacters");
        private ConcurrentDictionary<string, List<PlayerCharacterData>> CachedLists => TestReflection.GetField<ConcurrentDictionary<string, List<PlayerCharacterData>>>(_server.Manager, "_charactersByUserIdCache");

        private PlayerCharacterData CreateFor(string userId, string name)
        {
            PlayerCharacterData character = TestCharacters.NewPlayer(name);
            Assert.That(_server.Request<CreateCharacterReq, CharacterResp>("CreateCharacter", new CreateCharacterReq() { UserId = userId, CharacterData = character }).Code, Is.EqualTo(AckResponseCode.Success));
            return character;
        }

        private PlayerCharacterData Read(string userId, string characterId)
        {
            return _server.Request<GetCharacterReq, CharacterResp>("GetCharacter", new GetCharacterReq() { UserId = userId, CharacterId = characterId }).Response.CharacterData;
        }

        private List<PlayerCharacterData> List(string userId)
        {
            return _server.Request<GetCharactersReq, CharactersResp>("GetCharacters", new GetCharactersReq() { UserId = userId }).Response.List;
        }

        private void Update(PlayerCharacterData character)
        {
            TestDatabaseServer.Reply<CharacterResp> reply = _server.Request<UpdateCharacterReq, CharacterResp>("UpdateCharacter", new UpdateCharacterReq()
            {
                State = TransactionUpdateCharacterState.Character,
                CharacterData = character,
            });
            Assert.That(reply.Code, Is.EqualTo(AckResponseCode.Success));
        }

        /// <summary>The character as a map server holds it: the loaded row, for the test to change.</summary>
        private PlayerCharacterData Loaded(string characterId)
        {
            return TestAsync.Wait(_server.Db.Database.GetCharacter(characterId));
        }

        [Test]
        public void WhatNobodyAskedForInAWhileIsRemovedAndReadBackFromTheDatabase()
        {
            PlayerCharacterData rowan = CreateFor(_alice, "Rowan");
            Read(_alice, rowan.Id);
            List(_alice);
            Assert.That(CachedCharacters.ContainsKey(rowan.Id), Is.True);
            Assert.That(CachedLists.ContainsKey(_alice), Is.True);

            Pass(IdleSeconds + 1f);
            int removed = _server.Manager.RemoveIdleCacheEntries();

            Assert.That(removed, Is.GreaterThanOrEqualTo(2));
            Assert.That(CachedCharacters, Is.Empty);
            Assert.That(CachedLists, Is.Empty);
            Assert.That(_server.Cache.TrackedCharacterCount, Is.Zero);
            Assert.That(Read(_alice, rowan.Id).CharacterName, Is.EqualTo("Rowan"));
            Assert.That(List(_alice).Select(c => c.CharacterName), Is.EqualTo(new[] { "Rowan" }));
        }

        [Test]
        public void WhatIsStillAskedForStays()
        {
            PlayerCharacterData rowan = CreateFor(_alice, "Rowan");
            Read(_alice, rowan.Id);
            List(_alice);

            Pass(IdleSeconds - 10f);
            Read(_alice, rowan.Id);
            List(_alice);
            Pass(IdleSeconds - 10f);

            Assert.That(_server.Manager.RemoveIdleCacheEntries(), Is.Zero);
            Assert.That(CachedCharacters.ContainsKey(rowan.Id), Is.True);
            Assert.That(CachedLists.ContainsKey(_alice), Is.True);
        }

        [Test]
        public void ACharacterWhoseSaveIsNotWrittenYetStaysHoweverLongItWaits()
        {
            _server.UseSaveScheduler();
            PlayerCharacterData rowan = CreateFor(_alice, "Rowan");
            List(_alice);
            PlayerCharacterData changed = Loaded(rowan.Id);
            changed.Level = 9;
            Update(changed);

            Pass(IdleSeconds * 10f);
            _server.Manager.RemoveIdleCacheEntries();

            Assert.That(Loaded(rowan.Id).Level, Is.EqualTo(1), "the save is still waiting");
            Assert.That(Read(_alice, rowan.Id).Level, Is.EqualTo(9), "so the character was not removed: the database would have rolled it back");
            Assert.That(List(_alice).Single().Level, Is.EqualTo(9), "nor was the list it is in");

            TestAsync.Wait(_server.Manager.FlushCharacterSavesAsync());
            Pass(IdleSeconds * 10f);
            _server.Manager.RemoveIdleCacheEntries();

            Assert.That(CachedCharacters, Is.Empty, "once it is written it may go");
            Assert.That(Read(_alice, rowan.Id).Level, Is.EqualTo(9));
        }

        [Test]
        public void AListReadWhileASaveIsWaitingShowsTheSavedCharacter()
        {
            _server.UseSaveScheduler();
            PlayerCharacterData rowan = CreateFor(_alice, "Rowan");
            // Nobody has asked for the list, so it is not kept
            PlayerCharacterData changed = Loaded(rowan.Id);
            changed.Level = 9;
            Update(changed);

            Assert.That(List(_alice).Single().Level, Is.EqualTo(9), "the list comes from the database, which is behind the save");
        }

        [Test]
        public void ASaveForAnAccountWhoseListIsNotKeptDoesNotHideItsOtherCharacters()
        {
            PlayerCharacterData rowan = CreateFor(_alice, "Rowan");
            CreateFor(_alice, "Ash");
            // The list is not kept: nobody asked for it since the last character was made
            PlayerCharacterData changed = Loaded(rowan.Id);
            changed.Level = 5;
            Update(changed);

            Assert.That(List(_alice).Select(c => c.CharacterName), Is.EquivalentTo(new[] { "Rowan", "Ash" }));
        }

        [Test]
        public void DeletingACharacterOfAnAccountWhoseListIsNotKeptDoesNotHideItsOtherCharacters()
        {
            PlayerCharacterData rowan = CreateFor(_alice, "Rowan");
            CreateFor(_alice, "Ash");

            _server.Request<DeleteCharacterReq, EmptyMessage>("DeleteCharacter", new DeleteCharacterReq() { UserId = _alice, CharacterId = rowan.Id });

            Assert.That(List(_alice).Select(c => c.CharacterName), Is.EqualTo(new[] { "Ash" }));
        }

        [Test]
        public void ASaveOfARemovedCharacterKeepsThePartyTheDatabaseHas()
        {
            _server.UseSaveScheduler();
            PlayerCharacterData rowan = CreateFor(_alice, "Rowan");
            Read(_alice, rowan.Id);
            int partyId = _server.Request<CreatePartyReq, PartyResp>("CreateParty", new CreatePartyReq() { LeaderCharacterId = rowan.Id }).Response.PartyData.id;
            Assert.That(Read(_alice, rowan.Id).PartyId, Is.EqualTo(partyId));
            Pass(IdleSeconds + 1f);
            _server.Manager.RemoveIdleCacheEntries();
            Assert.That(CachedCharacters, Is.Empty);

            // A map server saves the character with the party it had when it loaded it: none
            PlayerCharacterData stale = Loaded(rowan.Id);
            stale.PartyId = 0;
            stale.Level = 3;
            Update(stale);

            Assert.That(Read(_alice, rowan.Id).PartyId, Is.EqualTo(partyId), "as for a character which was never removed");
            Assert.That(Read(_alice, rowan.Id).Level, Is.EqualTo(3));
        }

        [Test]
        public void ZeroKeepsEverything()
        {
            PlayerCharacterData rowan = CreateFor(_alice, "Rowan");
            Read(_alice, rowan.Id);
            List(_alice);
            _server.Manager.CacheIdleSeconds = 0f;

            Pass(1000000f);

            Assert.That(_server.Manager.RemoveIdleCacheEntries(), Is.Zero);
            Assert.That(CachedCharacters.ContainsKey(rowan.Id), Is.True);
            Assert.That(CachedLists.ContainsKey(_alice), Is.True);
        }

        [Test]
        public void AnIdlePlayerStorageIsRemovedButAGuildStorageIsNot()
        {
            List<CharacterItem> items = new List<CharacterItem>();
            TestAsync.Wait(_server.Cache.SetStorageItems(StorageType.Player, _alice, items));
            TestAsync.Wait(_server.Cache.SetStorageItems(StorageType.Guild, "7", items));

            Pass(IdleSeconds + 1f);
            _server.Cache.RemoveIdle((long)(IdleSeconds * 1000f));

            Assert.That(TestAsync.Wait(_server.Cache.GetStorageItems(StorageType.Player, _alice)).HasValue, Is.False);
            Assert.That(TestAsync.Wait(_server.Cache.GetStorageItems(StorageType.Guild, "7")).HasValue, Is.True, "there is one per guild, not one per account");
        }
    }
}
#endif
