// ce scability: #53

using Cysharp.Text;
using Cysharp.Threading.Tasks;
using LiteNetLibManager;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace MultiplayerARPG.MMO
{
    public partial class MapNetworkManager
    {
#if (UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE
        /// <summary>
        /// How many times a guild's storage is asked for while another request has it reserved, before this one gives up
        /// </summary>
        public const int LOAD_RESERVED_STORAGE_ATTEMPTS = 30;
        /// <summary>
        /// Milliseconds between two tries to load a storage
        /// </summary>
        internal int loadStorageRetryMillisecondsDelay = 100;

        /// <summary>
        /// Loads a storage's items from the database. A player's or a building's is asked for until it comes.
        /// A guild's is reserved in the database by the request which reads it, until that request writes it back, so
        /// that two map servers cannot change it at once. One which stays reserved is given up after
        /// `LOAD_RESERVED_STORAGE_ATTEMPTS` tries: false, and the request which wanted it is refused.
        /// A guild's storage which this returns true for is reserved: give it back with the update which writes it,
        /// or with `ReleaseReservedStorage`
        /// </summary>
        /// <param name="storageId"></param>
        /// <returns></returns>
        internal async UniTask<bool> LoadStorageRoutine(StorageId storageId)
        {
            bool reserves = storageId.storageType == StorageType.Guild;
            if (_loadingStorageIds.Contains(storageId))
            {
                do { await UniTask.Delay(100); } while (_loadingStorageIds.Contains(storageId));
                // What the other request loaded is there for this one too. Not a guild's: that is reserved for the
                // other request, this one takes its own turn
                if (!reserves)
                    return true;
            }
            _loadingStorageIds.Add(storageId);
            try
            {
                int attempts = 0;
                while (true)
                {
                    DatabaseApiResult<GetStorageItemsResp> resp = await DatabaseClient.GetStorageItemsAsync(new GetStorageItemsReq()
                    {
                        StorageType = storageId.storageType,
                        StorageOwnerId = storageId.storageOwnerId,
                    });
                    if (resp.IsSuccess)
                    {
                        ServerStorageHandlers.SetStorageItems(storageId, resp.Response.StorageItems);
                        return true;
                    }
                    // Asking again at once, for ever, kept the request and its connection in memory and the database busy
                    if (reserves && ++attempts >= LOAD_RESERVED_STORAGE_ATTEMPTS)
                        return false;
                    if (loadStorageRetryMillisecondsDelay > 0)
                        await UniTask.Delay(loadStorageRetryMillisecondsDelay);
                }
            }
            finally
            {
                _loadingStorageIds.TryRemove(storageId);
            }
        }

        /// <summary>
        /// Gives back a guild's storage which a request reserved by reading it and then did not write: puts back what
        /// was read, here and in the database, which is what lets the reservation go. Does nothing when nothing was
        /// reserved (`reservedStorageItems` is null)
        /// </summary>
        internal async UniTask ReleaseReservedStorage(StorageId storageId, List<CharacterItem> reservedStorageItems)
        {
            if (reservedStorageItems == null)
                return;
            try
            {
                ServerStorageHandlers.SetStorageItems(storageId, reservedStorageItems);
                DatabaseApiResult result = await DatabaseClient.UpdateStorageItemsAsync(new UpdateStorageItemsReq()
                {
                    StorageType = storageId.storageType,
                    StorageOwnerId = storageId.storageOwnerId,
                    StorageItems = reservedStorageItems,
                    DeleteStorageReservation = true,
                });
                if (result.IsError)
                    Logging.LogError(LogTag, $"Storage [{storageId}] could not be given back, it stays reserved until the servers restart");
            }
            catch (System.Exception ex)
            {
                Logging.LogError(LogTag, $"Storage [{storageId}] could not be given back\n{ex.Message}\n{ex.StackTrace}");
            }
        }
#endif

#if (UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE
        /// <summary>
        /// Load data repeatedly until it loaded
        /// </summary>
        /// <param name="id"></param>
        /// <returns></returns>
        internal async UniTask LoadPartyRoutine(int id, bool clearCache = false)
        {
            if (id <= 0)
                return;
            if (_loadingPartyIds.Contains(id))
            {
                do { await UniTask.Delay(100); } while (_loadingPartyIds.Contains(id));
                return;
            }
            _loadingPartyIds.Add(id);
            _loadedPartyTimes.TryRemove(id, out _);
            DatabaseApiResult<PartyResp> resp;
            do
            {
                resp = await DatabaseClient.GetPartyAsync(new GetPartyReq()
                {
                    PartyId = id,
                    ForceClearCache = clearCache,
                });
            } while (!resp.IsSuccess);
            _loadedPartyTimes[id] = Time.unscaledTime;
            ServerPartyHandlers.SetParty(id, resp.Response.PartyData);
            _loadingPartyIds.TryRemove(id);
        }
#endif

#if (UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE
        /// <summary>
        /// Load data repeatedly until it loaded
        /// </summary>
        /// <param name="id"></param>
        /// <returns></returns>
        internal async UniTask LoadGuildRoutine(int id, bool clearCache = false)
        {
            if (id <= 0)
                return;
            if (_loadingGuildIds.Contains(id))
            {
                do { await UniTask.Delay(100); } while (_loadingGuildIds.Contains(id));
                return;
            }
            _loadingGuildIds.Add(id);
            _loadedGuildTimes.TryRemove(id, out _);
            DatabaseApiResult<GuildResp> resp;
            do
            {
                resp = await DatabaseClient.GetGuildAsync(new GetGuildReq()
                {
                    GuildId = id,
                    ForceClearCache = clearCache,
                });
            } while (!resp.IsSuccess);
            _loadedGuildTimes[id] = Time.unscaledTime;
            ServerGuildHandlers.SetGuild(id, resp.Response.GuildData);
            _loadingGuildIds.TryRemove(id);
        }

        /// <summary>
        /// Reloads the cached parties and guilds whose cache time ran out, and forgets the ones nobody in this map
        /// belongs to or is invited to
        /// </summary>
        private void UpdateSocialGroupCaches(float currentTime)
        {
            foreach (var kv in _loadedPartyTimes)
            {
                if (currentTime - kv.Value > PARTY_CACHE_EXPIRING && !_loadingPartyIds.Contains(kv.Key))
                {
                    if (IsPartyInUse(kv.Key))
                    {
                        LoadPartyRoutine(kv.Key).Forget();
                    }
                    else
                    {
                        // Nobody of it is in this map, it is loaded when one of them enters. Loading it again
                        // would go on until the server stops, for every party there ever was, disbanded ones too
                        _loadedPartyTimes.TryRemove(kv.Key, out _);
                        ServerPartyHandlers.RemoveParty(kv.Key);
                    }
                }
            }
            foreach (var kv in _loadedGuildTimes)
            {
                if (currentTime - kv.Value > GUILD_CACHE_EXPIRING && !_loadingGuildIds.Contains(kv.Key))
                {
                    if (IsGuildInUse(kv.Key))
                    {
                        LoadGuildRoutine(kv.Key).Forget();
                    }
                    else
                    {
                        // Nobody of it is in this map, it is loaded when one of them enters
                        _loadedGuildTimes.TryRemove(kv.Key, out _);
                        ServerGuildHandlers.RemoveGuild(kv.Key);
                    }
                }
            }
            // The parties and guilds which were made in this map were never loaded, so nothing above forgets them
            if (currentTime - _lastForgetUnusedSocialGroupsTime >= PARTY_CACHE_EXPIRING)
            {
                _lastForgetUnusedSocialGroupsTime = currentTime;
                foreach (PartyData party in ServerPartyHandlers.GetParties())
                {
                    if (party != null && !_loadedPartyTimes.ContainsKey(party.id) && !_loadingPartyIds.Contains(party.id) && !IsPartyInUse(party.id))
                        ServerPartyHandlers.RemoveParty(party.id);
                }
                foreach (GuildData guild in ServerGuildHandlers.GetGuilds())
                {
                    if (guild != null && !_loadedGuildTimes.ContainsKey(guild.id) && !_loadingGuildIds.Contains(guild.id) && !IsGuildInUse(guild.id))
                        ServerGuildHandlers.RemoveGuild(guild.id);
                }
                ForgetUnusedGuildStorages();
            }
        }

        /// <summary>
        /// Forgets the storages of the guilds which have no member in this map. Nothing else does: a guild's storage
        /// which was read once would stay, with its items, for every guild which ever had a member here, until the
        /// server stops. It is read from the database again when one of them opens it or changes it
        /// </summary>
        private void ForgetUnusedGuildStorages()
        {
            if (!(ServerStorageHandlers is MMOServerStorageHandlers storageHandlers))
                return;
            // The keys of a concurrent dictionary are a copy, so removing while going through them is safe
            foreach (StorageId storageId in storageHandlers.GetAllStorageItems().Keys)
            {
                if (storageId.storageType != StorageType.Guild)
                    continue;
                // A request is reading or writing it, it puts it back when it is done. The next pass looks again
                if (_loadingStorageIds.Contains(storageId) || savingStorageIds.Contains(storageId))
                    continue;
                // Not a guild's ID: not one this knows how to ask about, leave it
                if (!int.TryParse(storageId.storageOwnerId, out int guildId) || IsGuildInUse(guildId))
                    continue;
                storageHandlers.RemoveGuildStorage(storageId);
            }
        }

        /// <summary>
        /// Loads the party and the guild of a player who was just registered, when this map does not have them.
        /// Entering does not load one this map already has, and until the player is registered nobody here counts as
        /// belonging to it, so the pass above can forget it in between. Nothing else would load it again while the
        /// player stays, and the map would go without it: no party or guild chat, no shared experience
        /// </summary>
        private void LoadMissingSocialGroups(IPlayerCharacterData playerCharacter)
        {
            if (playerCharacter == null)
                return;
            if (playerCharacter.PartyId > 0 && !ServerPartyHandlers.ContainsParty(playerCharacter.PartyId))
                LoadPartyRoutine(playerCharacter.PartyId).Forget();
            if (playerCharacter.GuildId > 0 && !ServerGuildHandlers.ContainsGuild(playerCharacter.GuildId))
                LoadGuildRoutine(playerCharacter.GuildId).Forget();
        }

        /// <summary>
        /// Is a member of the party in this map, or someone who was invited to it?
        /// </summary>
        private bool IsPartyInUse(int partyId)
        {
            foreach (IPlayerCharacterData playerCharacter in ServerUserHandlers.GetPlayerCharacters())
            {
                if (playerCharacter == null)
                    continue;
                if (playerCharacter.PartyId == partyId || ServerPartyHandlers.HasPartyInvitation(partyId, playerCharacter.Id))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Is a member of the guild in this map, or someone who was invited to it?
        /// </summary>
        private bool IsGuildInUse(int guildId)
        {
            foreach (IPlayerCharacterData playerCharacter in ServerUserHandlers.GetPlayerCharacters())
            {
                if (playerCharacter == null)
                    continue;
                if (playerCharacter.GuildId == guildId || ServerGuildHandlers.HasGuildInvitation(guildId, playerCharacter.Id))
                    return true;
            }
            return false;
        }
#endif


#if (UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE
        internal async UniTask<bool> SaveStorage(StorageId storageId, List<CharacterItem> storageItems, bool deleteStorageReservation)
        {
            if (savingStorageIds.Contains(storageId))
                return false;
            savingStorageIds.Add(storageId);
            // Update building
            var updateResult = await DatabaseClient.UpdateStorageItemsAsync(new UpdateStorageItemsReq()
            {
                StorageType = storageId.storageType,
                StorageOwnerId = storageId.storageOwnerId,
                StorageItems = storageItems,
                DeleteStorageReservation = deleteStorageReservation,
            });
            // Update done, clear pending status data
            savingStorageIds.TryRemove(storageId);
            if (LogDebug)
                Logging.Log(LogTag, $"Storage [{storageId}] Saved, Success? {updateResult.IsSuccess}");
            return updateResult.IsSuccess;
        }
#endif

#if (UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE
        internal async UniTask<bool> WaitAndSaveStorage(StorageId storageId, List<CharacterItem> storageItems, bool deleteStorageReservation, CancellationToken cancellationToken, byte retireAttempts = 30, int retireDelayMs = 100)
        {
            int count = 0;
            while (!await SaveStorage(storageId, storageItems, deleteStorageReservation))
            {
                count++;
                if (count > retireAttempts)
                    return false;
                await UniTask.Delay(retireDelayMs, cancellationToken: cancellationToken);
            }
            return true;
        }
#endif

#if (UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE
        internal async UniTask<bool> WaitAndSaveStorage(StorageId storageId, List<CharacterItem> storageItems, bool deleteStorageReservation, byte retireAttempts = 30, int retireDelayMs = 100)
        {
            int count = 0;
            while (!await SaveStorage(storageId, storageItems, deleteStorageReservation))
            {
                count++;
                if (count > retireAttempts)
                    return false;
                await UniTask.Delay(retireDelayMs);
            }
            return true;
        }
#endif

#if (UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE
        private List<CharacterBuff> BuildSummonBuffsForSave(TransactionUpdateCharacterState state, PlayerCharacterData savingCharacterData)
        {
            List<CharacterBuff> summonBuffs = new List<CharacterBuff>();
            if (!state.Has(TransactionUpdateCharacterState.Summons))
                return summonBuffs;

            CharacterSummon tempSummon;
            CharacterBuff tempBuff;
            for (int i = 0; i < savingCharacterData.Summons.Count; ++i)
            {
                tempSummon = savingCharacterData.Summons[i];
                if (tempSummon.CacheEntity == null || tempSummon.CacheEntity.Buffs == null || tempSummon.CacheEntity.Buffs.Count == 0)
                    continue;

                for (int j = 0; j < tempSummon.CacheEntity.Buffs.Count; ++j)
                {
                    tempBuff = tempSummon.CacheEntity.Buffs[j];
                    summonBuffs.Add(new CharacterBuff()
                    {
                        id = ZString.Concat(savingCharacterData.Id, '_', i, '_', j),
                        type = tempBuff.type,
                        dataId = tempBuff.dataId,
                        level = tempBuff.level,
                        buffRemainsDuration = tempBuff.buffRemainsDuration,
                    });
                }
            }

            return summonBuffs;
        }

        private static void ApplyCharacterMapSaveData(PlayerCharacterData savingCharacterData,
            bool changeMap, string mapName,
            Vector3 position, bool overrideRotation, Vector3 rotation)
        {
            if (!changeMap)
                return;

            savingCharacterData.CurrentMapName = mapName;
            savingCharacterData.CurrentPosition = position;
            if (overrideRotation)
                savingCharacterData.CurrentRotation = rotation;
        }

        internal async UniTask<bool> SaveCharacter(TransactionUpdateCharacterState state, PlayerCharacterData savingCharacterData,
            bool changeMap = false, string mapName = "",
            Vector3 position = default, bool overrideRotation = false, Vector3 rotation = default)
        {
            if (savingCharacters.Contains(savingCharacterData.Id))
                return false;

            ApplyCharacterMapSaveData(savingCharacterData, changeMap, mapName, position, overrideRotation, rotation);
            List<CharacterBuff> summonBuffs = BuildSummonBuffsForSave(state, savingCharacterData);

            savingCharacters.Add(savingCharacterData.Id);
            var updateResult = await DatabaseClient.UpdateCharacterAsync(new UpdateCharacterReq()
            {
                State = state,
                CharacterData = savingCharacterData,
                SummonBuffs = summonBuffs,
                DeleteStorageReservation = cancellingReserveStorageCharacterIds.Contains(savingCharacterData.Id),
            });
            cancellingReserveStorageCharacterIds.TryRemove(savingCharacterData.Id);
            savingCharacters.TryRemove(savingCharacterData.Id);
            if (LogDebug)
                Logging.Log(LogTag, $"Character [{savingCharacterData.Id}] Save Enqueued, Success? {updateResult.IsSuccess}");
            return updateResult.IsSuccess;
        }

        internal async UniTask<bool> ForceSaveCharacter(TransactionUpdateCharacterState state, PlayerCharacterData savingCharacterData,
            bool changeMap = false, string mapName = "",
            Vector3 position = default, bool overrideRotation = false, Vector3 rotation = default)
        {
            ApplyCharacterMapSaveData(savingCharacterData, changeMap, mapName, position, overrideRotation, rotation);
            List<CharacterBuff> summonBuffs = BuildSummonBuffsForSave(state, savingCharacterData);

            int waitLoops = 0;
            while (savingCharacters.Contains(savingCharacterData.Id))
            {
                waitLoops++;
                if (waitLoops > 300)
                    break;
                await UniTask.Delay(50);
            }

            savingCharacters.Add(savingCharacterData.Id);
            var updateResult = await DatabaseClient.UpdateCharacterAsync(new UpdateCharacterReq()
            {
                State = state,
                CharacterData = savingCharacterData,
                SummonBuffs = summonBuffs,
                DeleteStorageReservation = true,
            });
            cancellingReserveStorageCharacterIds.TryRemove(savingCharacterData.Id);
            savingCharacters.TryRemove(savingCharacterData.Id);
            if (LogDebug)
                Logging.Log(LogTag, $"Character [{savingCharacterData.Id}] Forced Save Enqueued, Success? {updateResult.IsSuccess}");
            return updateResult.IsSuccess;
        }
#endif

#if (UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE
        internal async UniTask<bool> WaitAndSaveCharacter(TransactionUpdateCharacterState state, PlayerCharacterData savingCharacterData, CancellationToken cancellationToken,
            bool changeMap = false, string mapName = "",
            Vector3 position = default, bool overrideRotation = false, Vector3 rotation = default,
            byte retireAttempts = 30, int retireDelayMs = 100)
        {
            int count = 0;
            while (!await SaveCharacter(state, savingCharacterData, changeMap, mapName, position, overrideRotation, rotation))
            {
                count++;
                if (count > retireAttempts)
                    return false;
                await UniTask.Delay(retireDelayMs, cancellationToken: cancellationToken);
            }
            return true;
        }
#endif

#if (UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE
        internal async UniTask<bool> WaitAndSaveCharacter(TransactionUpdateCharacterState state, PlayerCharacterData savingCharacterData,
            bool changeMap = false, string mapName = "",
            Vector3 position = default, bool overrideRotation = false, Vector3 rotation = default,
            byte retireAttempts = 30, int retireDelayMs = 100)
        {
            int count = 0;
            while (!await SaveCharacter(state, savingCharacterData, changeMap, mapName, position, overrideRotation, rotation))
            {
                count++;
                if (count > retireAttempts)
                    return false;
                await UniTask.Delay(retireDelayMs);
            }
            return true;
        }
#endif

#if (UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE
        internal async UniTask<bool> WaitAndForceSaveCharacter(TransactionUpdateCharacterState state, PlayerCharacterData savingCharacterData, CancellationToken cancellationToken,
            bool changeMap = false, string mapName = "",
            Vector3 position = default, bool overrideRotation = false, Vector3 rotation = default,
            byte retireAttempts = 60, int retireDelayMs = 100)
        {
            int count = 0;
            while (!await ForceSaveCharacter(state, savingCharacterData, changeMap, mapName, position, overrideRotation, rotation))
            {
                count++;
                if (count > retireAttempts)
                    return false;
                await UniTask.Delay(retireDelayMs, cancellationToken: cancellationToken);
            }
            return true;
        }
#endif

#if (UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE
        internal async UniTask<bool> WaitAndForceSaveCharacter(TransactionUpdateCharacterState state, PlayerCharacterData savingCharacterData,
            bool changeMap = false, string mapName = "",
            Vector3 position = default, bool overrideRotation = false, Vector3 rotation = default,
            byte retireAttempts = 60, int retireDelayMs = 100)
        {
            int count = 0;
            while (!await ForceSaveCharacter(state, savingCharacterData, changeMap, mapName, position, overrideRotation, rotation))
            {
                count++;
                if (count > retireAttempts)
                    return false;
                await UniTask.Delay(retireDelayMs);
            }
            return true;
        }
#endif

#if (UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE
        internal async UniTask<bool> SaveBuilding(TransactionUpdateBuildingState state, BuildingSaveData savingBuildingData)
        {
            if (savingBuildings.Contains(savingBuildingData.Id))
                return false;
            savingBuildings.Add(savingBuildingData.Id);
            var updateResult = await DatabaseClient.UpdateBuildingAsync(new UpdateBuildingReq()
            {
                State = state,
                ChannelId = BuildingPersistenceChannelId,
                MapName = CurrentMapInfo.Id,
                BuildingData = savingBuildingData,
            });
            savingBuildings.TryRemove(savingBuildingData.Id);
            if (LogDebug)
                Logging.Log(LogTag, $"Building [{savingBuildingData.Id}] Save Enqueued, Success? {updateResult.IsSuccess}");
            return updateResult.IsSuccess;
        }

        internal async UniTask<bool> ForceSaveBuilding(TransactionUpdateBuildingState state, BuildingSaveData savingBuildingData)
        {
            int waitLoops = 0;
            while (savingBuildings.Contains(savingBuildingData.Id))
            {
                waitLoops++;
                if (waitLoops > 300)
                    break;
                await UniTask.Delay(50);
            }

            savingBuildings.Add(savingBuildingData.Id);
            var updateResult = await DatabaseClient.UpdateBuildingAsync(new UpdateBuildingReq()
            {
                State = state,
                ChannelId = BuildingPersistenceChannelId,
                MapName = CurrentMapInfo.Id,
                BuildingData = savingBuildingData,
            });
            savingBuildings.TryRemove(savingBuildingData.Id);
            if (LogDebug)
                Logging.Log(LogTag, $"Building [{savingBuildingData.Id}] Forced Save Enqueued, Success? {updateResult.IsSuccess}");
            return updateResult.IsSuccess;
        }
#endif

#if (UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE
        internal async UniTask<bool> WaitAndSaveBuilding(TransactionUpdateBuildingState state, BuildingSaveData savingBuildingData, CancellationToken cancellationToken, byte retireAttempts = 30, int retireDelayMs = 100)
        {
            int count = 0;
            while (!await SaveBuilding(state, savingBuildingData))
            {
                count++;
                if (count > retireAttempts)
                    return false;
                await UniTask.Delay(retireDelayMs, cancellationToken: cancellationToken);
            }
            return true;
        }
#endif

#if (UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE
        internal async UniTask<bool> WaitAndSaveBuilding(TransactionUpdateBuildingState state, BuildingSaveData savingBuildingData, byte retireAttempts = 30, int retireDelayMs = 100)
        {
            int count = 0;
            while (!await SaveBuilding(state, savingBuildingData))
            {
                count++;
                if (count > retireAttempts)
                    return false;
                await UniTask.Delay(retireDelayMs);
            }
            return true;
        }
#endif

#if (UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE
        internal async UniTask<bool> WaitAndForceSaveBuilding(TransactionUpdateBuildingState state, BuildingSaveData savingBuildingData, CancellationToken cancellationToken, byte retireAttempts = 60, int retireDelayMs = 100)
        {
            int count = 0;
            while (!await ForceSaveBuilding(state, savingBuildingData))
            {
                count++;
                if (count > retireAttempts)
                    return false;
                await UniTask.Delay(retireDelayMs, cancellationToken: cancellationToken);
            }
            return true;
        }
#endif

#if (UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE
        internal async UniTask<bool> WaitAndForceSaveBuilding(TransactionUpdateBuildingState state, BuildingSaveData savingBuildingData, byte retireAttempts = 60, int retireDelayMs = 100)
        {
            int count = 0;
            while (!await ForceSaveBuilding(state, savingBuildingData))
            {
                count++;
                if (count > retireAttempts)
                    return false;
                await UniTask.Delay(retireDelayMs);
            }
            return true;
        }
#endif

#if (UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE
        public override async UniTask<BuildingEntity> CreateBuildingEntity(BuildingSaveData saveData, bool initialize)
        {
            if (!initialize)
            {
                await DatabaseClient.CreateBuildingAsync(new CreateBuildingReq()
                {
                    ChannelId = BuildingPersistenceChannelId,
                    MapName = CurrentMapInfo.Id,
                    BuildingData = saveData,
                });
            }
            BuildingEntity entity = await base.CreateBuildingEntity(saveData, initialize);
            // Add updater if it is not existed
            if (!entity.TryGetComponent<BuildingDataUpdater>(out _))
                entity.gameObject.AddComponent<BuildingDataUpdater>();
            return entity;
        }
#endif

#if (UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE
        public override async UniTask DestroyBuildingEntity(string id, bool isSceneObject)
        {
            if (!isSceneObject)
                await DestroyBuildingEntityRoutine(id);
            await base.DestroyBuildingEntity(id, isSceneObject);
        }

        internal async UniTask DestroyBuildingEntityRoutine(string id)
        {
            await DatabaseClient.DeleteBuildingAsync(new DeleteBuildingReq()
            {
                ChannelId = BuildingPersistenceChannelId,
                MapName = CurrentMapInfo.Id,
                BuildingId = id
            });
        }
#endif
    }
}
