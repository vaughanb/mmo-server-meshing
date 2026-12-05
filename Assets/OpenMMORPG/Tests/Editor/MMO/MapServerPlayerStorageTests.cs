#if (UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using LiteNetLib.Utils;
using LiteNetLibManager;
using MultiplayerARPG;
using MultiplayerARPG.MMO;
using NUnit.Framework;
using UnityEngine;

namespace OpenMMORPG.Tests
{
    /// <summary>
    /// A map server keeps the items of a player's storage while that player is in the map, and
    /// forgets them when they leave: kept, there would be a list for every player who was ever
    /// there until the server stops. A list which is not there used to mean an empty storage, so
    /// whatever changes a storage has to load a forgotten one first, or the player's items are
    /// saved over with nothing. Run on a MapNetworkManager which was never started, with a
    /// <see cref="TestDatabaseClient"/> as its database.
    /// </summary>
    [Category(TestCategories.Harnessed)]
    public class MapServerPlayerStorageTests : KitTestFixture
    {
        private const long Connection = 7;
        private const string UserId = "user-1";

        private TestDatabaseClient _db;
        private MapNetworkManager _map;
        private DefaultServerUserHandlers _users;
        private MMOServerStorageHandlers _storage;
        private MMOServerStorageMessageHandlers _storageMessages;
        private BaseGameNetworkManager _previousManager;
        private IServerUserHandlers _previousUsers;
        private IServerStorageHandlers _previousStorage;
        // What the database holds, by storage
        private readonly Dictionary<StorageId, List<CharacterItem>> _saved = new Dictionary<StorageId, List<CharacterItem>>();

        private static StorageId PlayerStorage => new StorageId(StorageType.Player, UserId);

        [SetUp]
        public void SetUp()
        {
            UseGameInstance();
            TestGameMessages.Use(Objects);
            TestInventory.UseServerLog(Objects);
            _saved.Clear();
            _db = TestDatabaseClient.Install(Objects);
            _db.On<GetStorageItemsReq, GetStorageItemsResp>(nameof(IDatabaseClient.GetStorageItemsAsync), request => new GetStorageItemsResp()
            {
                StorageItems = _saved.TryGetValue(new StorageId(request.StorageType, request.StorageOwnerId), out List<CharacterItem> items) ? new List<CharacterItem>(items) : new List<CharacterItem>(),
            });
            _db.Succeed(nameof(IDatabaseClient.UpdateStorageItemsAsync));

            // Awake and Start never run in edit mode, so nothing listens or connects.
            GameObject gameObject = Objects.NewGameObject(nameof(MapServerPlayerStorageTests));
            _users = gameObject.AddComponent<DefaultServerUserHandlers>();
            _storage = gameObject.AddComponent<MMOServerStorageHandlers>();
            _storageMessages = gameObject.AddComponent<MMOServerStorageMessageHandlers>();
            _map = gameObject.AddComponent<MapNetworkManager>();
            TestReflection.SetProperty(_map, "ServerUserHandlers", _users);
            TestReflection.SetProperty(_map, "ServerStorageHandlers", _storage);

            _previousManager = BaseGameNetworkManager.Singleton;
            _previousUsers = GameInstance.ServerUserHandlers;
            _previousStorage = GameInstance.ServerStorageHandlers;
            TestReflection.SetStaticProperty(typeof(BaseGameNetworkManager), nameof(BaseGameNetworkManager.Singleton), _map);
            GameInstance.ServerUserHandlers = _users;
            GameInstance.ServerStorageHandlers = _storage;
            _users.ClearUsersAndPlayerCharacters();
        }

        [TearDown]
        public void TearDown()
        {
            _users.ClearUsersAndPlayerCharacters();
            GameInstance.ServerStorageHandlers = _previousStorage;
            GameInstance.ServerUserHandlers = _previousUsers;
            TestReflection.SetStaticProperty(typeof(BaseGameNetworkManager), nameof(BaseGameNetworkManager.Singleton), _previousManager);
        }

        /// <summary>A player in the map on <see cref="Connection"/>, whose storage is loaded as it is when they enter.</summary>
        private PlayerCharacterData Enter()
        {
            PlayerCharacterData player = TestCharacters.NewPlayer();
            player.UserId = UserId;
            Assert.That(_users.AddUserId(Connection, UserId));
            Assert.That(_users.AddPlayerCharacter(Connection, player));
            Load(PlayerStorage);
            return player;
        }

        // Both are internal to the kit's assembly
        private void Load(StorageId storageId)
        {
            TestAsync.Wait((UniTask<bool>)TestReflection.Invoke(_map, "LoadStorageRoutine", storageId));
        }

        private bool IsForgotten(StorageId storageId)
        {
            return (bool)TestReflection.Invoke(_map, "IsPlayerStorageForgotten", storageId);
        }

        private IDictionary Field(string name)
        {
            return (IDictionary)TestReflection.GetField<object>(_storage, name);
        }

        [Test]
        public void APlayersStorageIsForgottenWhenTheyLeave()
        {
            _saved[PlayerStorage] = new List<CharacterItem>() { CharacterItem.Create(TestInventory.Item(Objects)) };
            Enter();
            Assert.That(_storage.GetAllStorageItems().ContainsKey(PlayerStorage), "it is loaded when the player enters");

            _map.UnregisterUserIdAndAccessToken(Connection);

            Assert.That(_storage.GetAllStorageItems().ContainsKey(PlayerStorage), Is.False);
            Assert.That(IsForgotten(PlayerStorage));
        }

        [Test]
        public void OnlyThePlayersOwnStorageIsForgotten()
        {
            StorageId guildStorage = new StorageId(StorageType.Guild, "3");
            StorageId otherPlayerStorage = new StorageId(StorageType.Player, "user-2");
            _storage.SetStorageItems(guildStorage, new List<CharacterItem>());
            _storage.SetStorageItems(otherPlayerStorage, new List<CharacterItem>());
            Enter();

            _map.UnregisterUserIdAndAccessToken(Connection);

            Assert.That(_storage.GetAllStorageItems().Keys, Is.EquivalentTo(new[] { guildStorage, otherPlayerStorage }));
        }

        [Test]
        public void AGuildOrBuildingStorageWhichIsNotLoadedIsNotTakenForAForgottenOne()
        {
            Assert.That(IsForgotten(new StorageId(StorageType.Guild, "3")), Is.False);
            Assert.That(IsForgotten(new StorageId(StorageType.Building, "chest")), Is.False);
        }

        [Test]
        public void ConvertingItemsOfAForgottenStorageLoadsItFirst()
        {
            Item item = TestInventory.Item(Objects);
            _saved[PlayerStorage] = new List<CharacterItem>() { CharacterItem.Create(item) };
            Assert.That(IsForgotten(PlayerStorage));

            // Nothing to convert: the storage must be saved as it was
            bool converted = TestAsync.Wait(_storage.ConvertStorageItems(PlayerStorage, new List<StorageConvertItemsEntry>(), new List<CharacterItem>()));

            Assert.That(converted);
            UpdateStorageItemsReq save = _db.LastRequest<UpdateStorageItemsReq>(nameof(IDatabaseClient.UpdateStorageItemsAsync));
            Assert.That(save.StorageItems.Select(i => i.dataId), Is.EqualTo(new[] { item.DataId }), "an empty list here wipes the player's storage");
        }

        [Test]
        public void SwappingItemsOfAForgottenStorageLoadsItFirst()
        {
            Item first = TestInventory.Item(Objects);
            Item second = TestInventory.Item(Objects);
            _saved[PlayerStorage] = new List<CharacterItem>() { CharacterItem.Create(first), CharacterItem.Create(second) };
            Enter();
            // Forgotten while its player is still here, as when the same user left on another connection
            _storage.RemovePlayerStorage(UserId);

            AckResponseCode code = AckResponseCode.Unimplemented;
            ResponseSwapOrMergeStorageItemMessage response = default;
            _storageMessages.HandleRequestSwapOrMergeStorageItem(
                new RequestHandlerData(0, 0, null, Connection, new NetDataReader(new byte[0])),
                new RequestSwapOrMergeStorageItemMessage() { storageType = StorageType.Player, storageOwnerId = UserId, fromIndex = 0, toIndex = 1 },
                (responseCode, responseMessage, serializer) => { code = responseCode; response = responseMessage; }).Forget();

            Assert.That(code, Is.EqualTo(AckResponseCode.Success), response.message.ToString());
            UpdateStorageItemsReq save = _db.LastRequest<UpdateStorageItemsReq>(nameof(IDatabaseClient.UpdateStorageItemsAsync));
            Assert.That(save.StorageItems.Select(i => i.dataId), Is.EqualTo(new[] { second.DataId, first.DataId }));
        }

        [Test]
        public void ClosingAStorageNobodyElseHasOpenLeavesNoEntry()
        {
            IDictionary usingStorageClients = Field("usingStorageClients");
            IDictionary userUsingStorages = Field("userUsingStorages");
            usingStorageClients[PlayerStorage] = new HashSet<long>() { Connection };
            userUsingStorages[Connection] = new List<UserUsingStorageData>() { new UserUsingStorageData() { Id = PlayerStorage } };

            _storage.CloseStorage(Connection, PlayerStorage);

            Assert.That(usingStorageClients, Is.Empty, "an emptied set would stay for every storage which was ever opened");
            Assert.That(userUsingStorages, Is.Empty, "an emptied list would stay for every connection which ever opened one");
        }

        [Test]
        public void AStorageSomeoneElseStillHasOpenStaysOpenForThem()
        {
            const long otherConnection = 8;
            StorageId guildStorage = new StorageId(StorageType.Guild, "3");
            IDictionary usingStorageClients = Field("usingStorageClients");
            IDictionary userUsingStorages = Field("userUsingStorages");
            usingStorageClients[guildStorage] = new HashSet<long>() { Connection, otherConnection };
            userUsingStorages[Connection] = new List<UserUsingStorageData>() { new UserUsingStorageData() { Id = guildStorage } };
            userUsingStorages[otherConnection] = new List<UserUsingStorageData>() { new UserUsingStorageData() { Id = guildStorage } };

            _storage.CloseStorage(Connection, guildStorage);

            Assert.That((HashSet<long>)usingStorageClients[guildStorage], Is.EquivalentTo(new[] { otherConnection }));
            Assert.That(userUsingStorages.Keys, Is.EquivalentTo(new[] { otherConnection }));
        }

        [Test]
        public void TheStoragesOfAConnectionWhichIsGoneAreClosed()
        {
            IDictionary usingStorageClients = Field("usingStorageClients");
            IDictionary userUsingStorages = Field("userUsingStorages");
            usingStorageClients[PlayerStorage] = new HashSet<long>() { Connection };
            userUsingStorages[Connection] = new List<UserUsingStorageData>() { new UserUsingStorageData() { Id = PlayerStorage } };
            // No player character on the connection; make the once-a-second check due
            TestReflection.SetField(_storage, "_lastUpdateTime", -1000f);

            TestReflection.Invoke(_storage, "Update");

            Assert.That(usingStorageClients, Is.Empty);
            Assert.That(userUsingStorages, Is.Empty);
        }
    }
}
#endif
