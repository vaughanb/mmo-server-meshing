#if (UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE
using System.Collections;
using Cysharp.Threading.Tasks;
using MultiplayerARPG;
using MultiplayerARPG.MMO;
using NUnit.Framework;
using UnityEngine;

namespace OpenMMORPG.Tests
{
    /// <summary>
    /// When a player disconnects, a map server keeps their character in the map for a few
    /// seconds so they can come back to it, and holds it in a table of characters waiting to
    /// despawn. A character which is in the map but in no table is never saved or destroyed: it
    /// stands there, belonging to nobody, until the server stops. These cover the ways a kept
    /// character fell out of the table. Run on a MapNetworkManager which was never started, with
    /// a <see cref="TestDatabaseClient"/> as its database; the delay itself needs a running
    /// player loop and is not run here.
    /// </summary>
    [Category(TestCategories.Harnessed)]
    public class MapServerKeptCharacterTests : KitTestFixture
    {
        private const long Connection = 7;
        private const string UserId = "user-1";

        private TestDatabaseClient _db;
        private MapNetworkManager _map;
        private DefaultServerUserHandlers _users;
        private PlayerCharacterEntity _character;
        private BaseGameNetworkManager _previousManager;

        [SetUp]
        public void SetUp()
        {
            UseGameInstance();
            _db = TestDatabaseClient.Install(Objects);

            // Awake and Start never run in edit mode, so nothing listens or connects.
            GameObject gameObject = Objects.NewGameObject(nameof(MapServerKeptCharacterTests));
            _users = gameObject.AddComponent<DefaultServerUserHandlers>();
            MapNetworkManagerDataUpdater dataUpdater = gameObject.AddComponent<MapNetworkManagerDataUpdater>();
            _map = gameObject.AddComponent<MapNetworkManager>();
            TestReflection.SetProperty(dataUpdater, nameof(MapNetworkManagerDataUpdater.Manager), _map);
            TestReflection.SetProperty(_map, "ServerUserHandlers", _users);
            TestReflection.SetProperty(_map, nameof(MapNetworkManager.DataUpdater), dataUpdater);
            // A character entity asks the running manager which map and channel it is in when its data is copied to save
            _previousManager = BaseGameNetworkManager.Singleton;
            TestReflection.SetStaticProperty(typeof(BaseGameNetworkManager), nameof(BaseGameNetworkManager.Singleton), _map);
            TestReflection.SetProperty(_map, nameof(BaseGameNetworkManager.MapInfo), Objects.Create<MapInfo>());
            // Long enough that no test sees a delayed despawn run
            _map.playerCharacterDespawnMillisecondsDelay = 600000;
            _users.ClearUsersAndPlayerCharacters();

            _character = TestCombatants.Create<PlayerCharacterEntity>(Objects);
            _character.Id = "character-1";
            _character.UserId = UserId;
        }

        [TearDown]
        public void TearDown()
        {
            // End the delays which are still waiting, so they hold nothing after the test
            foreach (object waiting in new ArrayList(Despawning().Values))
            {
                ((ObjectWithCancellationTokenSource<BasePlayerCharacterEntity>)waiting).Cancel();
            }
            _users.ClearUsersAndPlayerCharacters();
            TestReflection.SetStaticProperty(typeof(BaseGameNetworkManager), nameof(BaseGameNetworkManager.Singleton), _previousManager);
        }

        /// <summary>The characters waiting to despawn, by user id.</summary>
        private IDictionary Despawning()
        {
            return (IDictionary)TestReflection.GetField<object>(_map, "_despawningPlayerCharacterCancellations");
        }

        /// <summary>The characters which were kept or loaded for a user who is entering, by user id.</summary>
        private IDictionary PendingSpawn()
        {
            return (IDictionary)TestReflection.GetField<object>(_map, "_pendingSpawnPlayerCharactersByUserId");
        }

        private static ObjectWithCancellationTokenSource<BasePlayerCharacterEntity> Waiting(BasePlayerCharacterEntity character)
        {
            return new ObjectWithCancellationTokenSource<BasePlayerCharacterEntity>(character);
        }

        [Test]
        public void AKeptCharacterWhosePlayerLeavesBeforeTakingItOverWaitsToDespawnAgain()
        {
            // The player came back, which took the character out of the despawn table, and is still entering
            Assert.That(_users.AddUserId(Connection, UserId));
            PendingSpawn()[UserId] = _character;

            _map.UnregisterUserIdAndAccessToken(Connection);

            Assert.That(PendingSpawn().Contains(UserId), Is.False);
            Assert.That(Despawning().Contains(UserId), "in neither table, the character stays in the map for good");
            Assert.That(((ObjectWithCancellationTokenSource<BasePlayerCharacterEntity>)Despawning()[UserId]).Object, Is.SameAs(_character));
        }

        [Test]
        public void ACharacterWhichWasOnlyLoadedForAPlayerWhoLeavesIsNotMadeToDespawn()
        {
            // Read from the database for a player who had no character in the map: there is nothing in the map to despawn
            Assert.That(_users.AddUserId(Connection, UserId));
            PlayerCharacterData loaded = TestCharacters.NewPlayer();
            loaded.UserId = UserId;
            PendingSpawn()[UserId] = loaded;

            _map.UnregisterUserIdAndAccessToken(Connection);

            Assert.That(PendingSpawn().Contains(UserId), Is.False);
            Assert.That(Despawning(), Is.Empty);
        }

        [Test]
        public void ADespawnWhichEndsLeavesANewerOneOfTheSameUserWaiting()
        {
            // The player came back and left again: the first wait was cancelled and a second one started
            ObjectWithCancellationTokenSource<BasePlayerCharacterEntity> older = Waiting(_character);
            ObjectWithCancellationTokenSource<BasePlayerCharacterEntity> newer = Waiting(_character);
            older.Cancel();
            Despawning()[UserId] = newer;

            TestAsync.Wait((UniTask)TestReflection.Invoke(_map, "DespawnPlayerCharacterAfterDelay", UserId, older));

            Assert.That(Despawning()[UserId], Is.SameAs(newer), "removed, nothing can find the character to despawn it or hand it back");
            Assert.That(newer.IsCancellationRequested, Is.False);
        }

        [Test]
        public void ADespawnWhichEndsRemovesItsOwnEntry()
        {
            ObjectWithCancellationTokenSource<BasePlayerCharacterEntity> waiting = Waiting(_character);
            waiting.Cancel();
            Despawning()[UserId] = waiting;

            TestAsync.Wait((UniTask)TestReflection.Invoke(_map, "DespawnPlayerCharacterAfterDelay", UserId, waiting));

            Assert.That(Despawning(), Is.Empty);
        }

        [Test]
        public void ACharacterDestroyedWhileItsDataWasBeingSavedIsNotDestroyedAgain()
        {
            Despawning()[UserId] = Waiting(_character);
            // The delayed despawn of the same character gets as far as destroying it during the save
            _db.On<UpdateCharacterReq, CharacterResp>(nameof(IDatabaseClient.UpdateCharacterAsync), request =>
            {
                Object.DestroyImmediate(_character.gameObject);
                return new CharacterResp();
            });

            Assert.DoesNotThrow(() => TestAsync.Wait(_map.SaveAndDespawnPendingPlayerCharacter(UserId)));

            Assert.That(_db.WasCalled(nameof(IDatabaseClient.UpdateCharacterAsync)));
            Assert.That(Despawning(), Is.Empty);
        }
    }
}
#endif
