#if (UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using LiteNetLib.Utils;
using LiteNetLibManager;
using MultiplayerARPG;
using MultiplayerARPG.MMO;
using NUnit.Framework;
using UnityEngine;

namespace OpenMMORPG.Tests
{
    /// <summary>
    /// A guild's storage can be changed from any map server, so the database reserves it for the
    /// request which reads it and refuses everyone else until it is written back. A request which
    /// read it and never gave it back left it reserved until the servers restarted, and the next
    /// request for it asked the database again without a pause, for ever: the guild's storage was
    /// dead after its first use, and every such request stayed in memory with its connection.
    /// The map server's copy of it is only worth keeping while a member of the guild is in the map:
    /// kept regardless, the items of every guild which ever had a member there stay until the server
    /// stops. So it is forgotten when no member is there, and read again when one opens it.
    /// Run on a MapNetworkManager which was never started, with a <see cref="TestDatabaseClient"/>
    /// as its database.
    /// </summary>
    [Category(TestCategories.Harnessed)]
    public class MapServerGuildStorageTests : KitTestFixture
    {
        private const long Connection = 7;
        private const string UserId = "user-1";
        private const int GuildId = 3;

        private TestDatabaseClient _db;
        private MapNetworkManager _map;
        private DefaultServerUserHandlers _users;
        private DefaultServerGuildHandlers _guilds;
        private MMOServerStorageHandlers _storage;
        private MMOServerStorageMessageHandlers _storageMessages;
        private BaseGameNetworkManager _previousManager;
        private IServerUserHandlers _previousUsers;
        private IServerGuildHandlers _previousGuilds;
        private IServerStorageHandlers _previousStorage;
        private PlayerCharacterData _player;
        private TestGameMessages _messages;
        private Item _first, _second;
        // What the database holds, by storage
        private readonly Dictionary<StorageId, List<CharacterItem>> _saved = new Dictionary<StorageId, List<CharacterItem>>();

        private static StorageId GuildStorage => new StorageId(StorageType.Guild, GuildId.ToString());
        private static StorageId PlayerStorage => new StorageId(StorageType.Player, UserId);

        [SetUp]
        public void SetUp()
        {
            UseGameInstance();
            _messages = TestGameMessages.Use(Objects);
            TestInventory.UseServerLog(Objects);
            _saved.Clear();
            _db = TestDatabaseClient.Install(Objects);
            _db.Succeed(nameof(IDatabaseClient.UpdateStorageItemsAsync));
            _db.Succeed(nameof(IDatabaseClient.UpdateStorageAndCharacterItemsAsync));

            // Awake and Start never run in edit mode, so nothing listens or connects.
            GameObject gameObject = Objects.NewGameObject(nameof(MapServerGuildStorageTests));
            _users = gameObject.AddComponent<DefaultServerUserHandlers>();
            _guilds = gameObject.AddComponent<DefaultServerGuildHandlers>();
            _storage = gameObject.AddComponent<MMOServerStorageHandlers>();
            _storageMessages = gameObject.AddComponent<MMOServerStorageMessageHandlers>();
            _map = gameObject.AddComponent<MapNetworkManager>();
            TestReflection.SetProperty(_map, "ServerUserHandlers", _users);
            TestReflection.SetProperty(_map, "ServerGuildHandlers", _guilds);
            TestReflection.SetProperty(_map, "ServerStorageHandlers", _storage);
            // No pause between two tries, so a request ends within the test
            TestReflection.SetField(_map, "loadStorageRetryMillisecondsDelay", 0);

            _previousManager = BaseGameNetworkManager.Singleton;
            _previousUsers = GameInstance.ServerUserHandlers;
            _previousGuilds = GameInstance.ServerGuildHandlers;
            _previousStorage = GameInstance.ServerStorageHandlers;
            TestReflection.SetStaticProperty(typeof(BaseGameNetworkManager), nameof(BaseGameNetworkManager.Singleton), _map);
            GameInstance.ServerUserHandlers = _users;
            GameInstance.ServerGuildHandlers = _guilds;
            GameInstance.ServerStorageHandlers = _storage;
            _users.ClearUsersAndPlayerCharacters();
            _guilds.ClearGuild();

            // A member of the guild, in the map
            _guilds.SetGuild(GuildId, new GuildData(GuildId, "Wolves", "leader", new GuildRoleData[0]));
            _player = TestInventory.Player(Objects);
            _player.UserId = UserId;
            _player.GuildId = GuildId;
            Assert.That(_users.AddUserId(Connection, UserId));
            Assert.That(_users.AddPlayerCharacter(Connection, _player));

            _first = TestInventory.Item(Objects);
            _second = TestInventory.Item(Objects);
            _saved[GuildStorage] = new List<CharacterItem>() { CharacterItem.Create(_first), CharacterItem.Create(_second) };
            _saved[PlayerStorage] = new List<CharacterItem>() { CharacterItem.Create(_first), CharacterItem.Create(_second) };
        }

        [TearDown]
        public void TearDown()
        {
            _users.ClearUsersAndPlayerCharacters();
            _guilds.ClearGuild();
            GameInstance.ServerStorageHandlers = _previousStorage;
            GameInstance.ServerGuildHandlers = _previousGuilds;
            GameInstance.ServerUserHandlers = _previousUsers;
            TestReflection.SetStaticProperty(typeof(BaseGameNetworkManager), nameof(BaseGameNetworkManager.Singleton), _previousManager);
        }

        /// <summary>The database hands the storages out. Without this it refuses, as it does for one which is reserved.</summary>
        private void DatabaseHandsStoragesOut()
        {
            _db.On<GetStorageItemsReq, GetStorageItemsResp>(nameof(IDatabaseClient.GetStorageItemsAsync), request => new GetStorageItemsResp()
            {
                StorageItems = new List<CharacterItem>(_saved[new StorageId(request.StorageType, request.StorageOwnerId)]),
            });
        }

        private static RequestHandlerData Request()
        {
            return new RequestHandlerData(0, 0, null, Connection, new NetDataReader(new byte[0]));
        }

        private (AckResponseCode code, UITextKeys message) Swap(StorageId storageId, int from, int to)
        {
            AckResponseCode code = AckResponseCode.Unimplemented;
            UITextKeys message = UITextKeys.NONE;
            _storageMessages.HandleRequestSwapOrMergeStorageItem(Request(),
                new RequestSwapOrMergeStorageItemMessage() { storageType = storageId.storageType, storageOwnerId = storageId.storageOwnerId, fromIndex = from, toIndex = to },
                (responseCode, response, serializer) => { code = responseCode; message = response.message; }).Forget();
            return (code, message);
        }

        private int Asked()
        {
            return _db.Calls.Count(call => call == nameof(IDatabaseClient.GetStorageItemsAsync));
        }

        [Test]
        public void AGuildStorageWhichStaysReservedIsRefusedAfterAFewTries()
        {
            // The database refuses every time, as it does while another request has the storage
            (AckResponseCode code, UITextKeys message) = Swap(GuildStorage, 0, 1);

            Assert.That(code, Is.EqualTo(AckResponseCode.Error));
            Assert.That(message, Is.EqualTo(UITextKeys.UI_ERROR_OTHER_GUILD_MEMBER_ACCESSING_STORAGE));
            Assert.That(Asked(), Is.EqualTo(MapNetworkManager.LOAD_RESERVED_STORAGE_ATTEMPTS), "asked a few times, not for ever");
            Assert.That(_db.WasCalled(nameof(IDatabaseClient.UpdateStorageItemsAsync)), Is.False, "it was never this request's to write");
        }

        [Test]
        public void AfterBeingRefusedThePlayerCanAskAgain()
        {
            Swap(GuildStorage, 0, 1);
            DatabaseHandsStoragesOut();

            (AckResponseCode code, UITextKeys message) = Swap(GuildStorage, 0, 1);

            Assert.That(code, Is.EqualTo(AckResponseCode.Success), message.ToString());
        }

        [Test]
        public void AGuildStorageIsGivenBackByTheMoveWhichWritesIt()
        {
            DatabaseHandsStoragesOut();

            (AckResponseCode code, UITextKeys message) = Swap(GuildStorage, 0, 1);

            Assert.That(code, Is.EqualTo(AckResponseCode.Success), message.ToString());
            UpdateStorageItemsReq save = _db.LastRequest<UpdateStorageItemsReq>(nameof(IDatabaseClient.UpdateStorageItemsAsync));
            Assert.That(save.StorageItems.Select(i => i.dataId), Is.EqualTo(new[] { _second.DataId, _first.DataId }));
            Assert.That(save.DeleteStorageReservation, "left reserved, nobody can use the guild's storage again");
        }

        [Test]
        public void AGuildStorageIsGivenBackWhenTheMoveIsRefused()
        {
            DatabaseHandsStoragesOut();

            (AckResponseCode code, UITextKeys message) = Swap(GuildStorage, 0, 9);

            Assert.That(code, Is.EqualTo(AckResponseCode.Error));
            Assert.That(message, Is.EqualTo(UITextKeys.UI_ERROR_INVALID_ITEM_INDEX));
            UpdateStorageItemsReq save = _db.LastRequest<UpdateStorageItemsReq>(nameof(IDatabaseClient.UpdateStorageItemsAsync));
            Assert.That(save.DeleteStorageReservation, "reading it reserved it, whatever came of the request");
            Assert.That(save.StorageItems.Select(i => i.dataId), Is.EqualTo(new[] { _first.DataId, _second.DataId }), "written back as it was read");
        }

        [Test]
        public void PuttingAnItemIntoAGuildStorageGivesItBack()
        {
            DatabaseHandsStoragesOut();
            Item third = TestInventory.Item(Objects);
            _player.NonEquipItems.Add(CharacterItem.Create(third));

            AckResponseCode code = AckResponseCode.Unimplemented;
            UITextKeys message = UITextKeys.NONE;
            _storageMessages.HandleRequestMoveItemToStorage(Request(), new RequestMoveItemToStorageMessage()
            {
                storageType = StorageType.Guild, storageOwnerId = GuildId.ToString(), inventoryType = InventoryType.NonEquipItems,
                inventoryItemIndex = 0, inventoryItemAmount = 1, storageItemIndex = -1,
            }, (responseCode, response, serializer) => { code = responseCode; message = response.message; }).Forget();

            Assert.That(code, Is.EqualTo(AckResponseCode.Success), message.ToString());
            UpdateStorageAndCharacterItemsReq save = _db.LastRequest<UpdateStorageAndCharacterItemsReq>(nameof(IDatabaseClient.UpdateStorageAndCharacterItemsAsync));
            Assert.That(save.StorageItems.Select(i => i.dataId), Is.EquivalentTo(new[] { _first.DataId, _second.DataId, third.DataId }));
            Assert.That(save.DeleteStorageReservation);
        }

        [Test]
        public void EveryRequestForAGuildStorageReadsItAgain()
        {
            DatabaseHandsStoragesOut();

            Swap(GuildStorage, 0, 1);
            Swap(GuildStorage, 0, 1);

            Assert.That(Asked(), Is.EqualTo(2), "it may have been changed from another map server in between");
        }

        [Test]
        public void APlayersOwnStorageIsNotReserved()
        {
            DatabaseHandsStoragesOut();

            (AckResponseCode code, UITextKeys message) = Swap(PlayerStorage, 0, 1);

            Assert.That(code, Is.EqualTo(AckResponseCode.Success), message.ToString());
            Assert.That(_db.LastRequest<UpdateStorageItemsReq>(nameof(IDatabaseClient.UpdateStorageItemsAsync)).DeleteStorageReservation, Is.False);
        }

        /// <summary>What a player stands at to open a storage: an NPC, a chest.</summary>
        private sealed class StoragePoint : IActivatableEntity
        {
            public StoragePoint(GameObject gameObject) { EntityGameObject = gameObject; }
            public Transform EntityTransform => EntityGameObject.transform;
            public GameObject EntityGameObject { get; }
            public bool SetAsTargetInOneClick() => true;
            public bool NotBeingSelectedOnClick() => false;
            public float GetActivatableDistance() => 5f;
            public bool ShouldClearTargetAfterActivated() => false;
            public bool ShouldBeAttackTarget() => false;
            public bool ShouldNotActivateAfterFollowed() => false;
            public bool CanActivate() => true;
            public void OnActivate() { }
        }

        /// <summary>The player opens a storage, standing at something which lets them.</summary>
        private void Open(StorageId storageId)
        {
            _storage.OpenStorage(Connection, _player, new StoragePoint(Objects.NewGameObject("StoragePoint")), storageId);
        }

        private bool IsOpen(StorageId storageId)
        {
            IDictionary usingStorageClients = (IDictionary)TestReflection.GetField<object>(_storage, "usingStorageClients");
            return usingStorageClients.Contains(storageId) && ((HashSet<long>)usingStorageClients[storageId]).Contains(Connection);
        }

        private bool IsHere(StorageId storageId)
        {
            return _storage.GetAllStorageItems().ContainsKey(storageId);
        }

        /// <summary>The part of the map server's cache pass which forgets the guilds' storages.</summary>
        private void ForgetUnusedGuildStorages()
        {
            TestReflection.Invoke(_map, "ForgetUnusedGuildStorages");
        }

        [Test]
        public void TheStorageOfAGuildWithNoMemberInTheMapIsForgotten()
        {
            StorageId otherGuildStorage = new StorageId(StorageType.Guild, (GuildId + 1).ToString());
            StorageId otherPlayerStorage = new StorageId(StorageType.Player, "user-2");
            StorageId chest = new StorageId(StorageType.Building, "chest");
            foreach (StorageId storageId in new[] { GuildStorage, otherGuildStorage, otherPlayerStorage, chest })
            {
                _storage.SetStorageItems(storageId, new List<CharacterItem>() { CharacterItem.Create(_first) });
            }

            ForgetUnusedGuildStorages();

            Assert.That(_storage.GetAllStorageItems().Keys, Is.EquivalentTo(new[] { GuildStorage, otherPlayerStorage, chest }),
                "kept, it stays with its items for every guild which ever had a member here");
        }

        [Test]
        public void AGuildStorageIsForgottenOnceItsLastMemberHasLeft()
        {
            _storage.SetStorageItems(GuildStorage, new List<CharacterItem>() { CharacterItem.Create(_first) });
            ForgetUnusedGuildStorages();
            Assert.That(IsHere(GuildStorage), "a member is in the map");

            Assert.That(_users.RemovePlayerCharacter(Connection, out _, out _));
            ForgetUnusedGuildStorages();

            Assert.That(IsHere(GuildStorage), Is.False);
        }

        [Test]
        public void AGuildStorageSomeoneStillHasOpenIsKept()
        {
            DatabaseHandsStoragesOut();
            Open(GuildStorage);
            Assert.That(IsOpen(GuildStorage));
            // They left the guild with its storage open
            _player.GuildId = 0;

            ForgetUnusedGuildStorages();

            Assert.That(IsHere(GuildStorage), "they are shown its items when it changes");
        }

        [Test]
        public void AGuildStorageWhichIsBeingReadIsKept()
        {
            StorageId otherGuildStorage = new StorageId(StorageType.Guild, (GuildId + 1).ToString());
            _storage.SetStorageItems(otherGuildStorage, new List<CharacterItem>());
            TestReflection.Invoke(TestReflection.GetField<object>(_map, "_loadingStorageIds"), "Add", otherGuildStorage);

            ForgetUnusedGuildStorages();

            Assert.That(IsHere(otherGuildStorage), "the request which reads it puts it back; the next pass looks again");
        }

        [Test]
        public void OpeningAGuildStorageWhichIsNotHereReadsItFirst()
        {
            DatabaseHandsStoragesOut();
            Assert.That(IsHere(GuildStorage), Is.False);

            Open(GuildStorage);

            Assert.That(IsOpen(GuildStorage));
            Assert.That(_storage.GetStorageItems(GuildStorage).Where(i => i.dataId != 0).Select(i => i.dataId), Is.EqualTo(new[] { _first.DataId, _second.DataId }),
                "an empty list here shows the guild an empty storage");
            Assert.That(Asked(), Is.EqualTo(1));
        }

        [Test]
        public void OpeningAGuildStorageGivesBackWhatReadingItReserved()
        {
            DatabaseHandsStoragesOut();

            Open(GuildStorage);

            UpdateStorageItemsReq save = _db.LastRequest<UpdateStorageItemsReq>(nameof(IDatabaseClient.UpdateStorageItemsAsync));
            Assert.That(save.DeleteStorageReservation, "left reserved, nobody can use the guild's storage again");
            Assert.That(save.StorageItems.Select(i => i.dataId), Is.EqualTo(new[] { _first.DataId, _second.DataId }), "written back as it was read");
        }

        [Test]
        public void OpeningAGuildStorageWhichIsHereDoesNotReadItAgain()
        {
            DatabaseHandsStoragesOut();
            _storage.SetStorageItems(GuildStorage, new List<CharacterItem>() { CharacterItem.Create(_first) });

            Open(GuildStorage);

            Assert.That(IsOpen(GuildStorage));
            Assert.That(Asked(), Is.EqualTo(0));
            Assert.That(_db.WasCalled(nameof(IDatabaseClient.UpdateStorageItemsAsync)), Is.False);
        }

        [Test]
        public void OpeningAGuildStorageAnotherRequestHasIsRefused()
        {
            // The database refuses every time, as it does while another request has the storage
            Open(GuildStorage);

            Assert.That(IsOpen(GuildStorage), Is.False);
            Assert.That(IsHere(GuildStorage), Is.False, "an empty list left here would be shown as the guild's storage next time");
            Assert.That(_messages.Messages, Is.EqualTo(new[] { UITextKeys.UI_ERROR_OTHER_GUILD_MEMBER_ACCESSING_STORAGE }));
            Assert.That(_db.WasCalled(nameof(IDatabaseClient.UpdateStorageItemsAsync)), Is.False, "it was never this request's to write");
        }
    }
}
#endif
