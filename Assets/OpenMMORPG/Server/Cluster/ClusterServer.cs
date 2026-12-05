// CE security: #31

using Cysharp.Threading.Tasks;
using LiteNetLib;
using LiteNetLib.Utils;
using LiteNetLibManager;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace MultiplayerARPG.MMO
{
    public class ClusterServer : LiteNetLibServer
    {
        public override string LogTag { get { return nameof(ClusterServer); } }

        private readonly CentralNetworkManager _centralNetworkManager;
#if ((NET || NETCOREAPP) && !UNITY_5_3_OR_NEWER) || ((UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE)
        // Login server peers
        private Dictionary<long, CentralServerPeerInfo> _loginServerPeers = new Dictionary<long, CentralServerPeerInfo>();
        public Dictionary<long, CentralServerPeerInfo> LoginServerPeers => _loginServerPeers;
        // Map spawn server peers
        private Dictionary<long, CentralServerPeerInfo> _mapSpawnServerPeers = new Dictionary<long, CentralServerPeerInfo>();
        public Dictionary<long, CentralServerPeerInfo> MapSpawnServerPeers => _mapSpawnServerPeers;

        // Map server peers
        private Dictionary<long, CentralServerPeerInfo> _mapServerPeers = new Dictionary<long, CentralServerPeerInfo>();
        public Dictionary<long, CentralServerPeerInfo> MapServerPeers => _mapServerPeers;

        private Dictionary<string, CentralServerPeerInfo> _mapServerPeersByKey = new Dictionary<string, CentralServerPeerInfo>();
        /// <summary>
        /// Key is `{channelId}_{refId}`
        /// </summary>
        public Dictionary<string, CentralServerPeerInfo> MapServerPeersByKey => _mapServerPeersByKey;

        private Dictionary<string, CentralServerPeerInfo> _instanceMapServerPeersByKey = new Dictionary<string, CentralServerPeerInfo>();
        /// <summary>
        /// Key is `{channelId}_{refId}`
        /// </summary>
        public Dictionary<string, CentralServerPeerInfo> InstanceMapServerPeersByKey => _instanceMapServerPeersByKey;

        private Dictionary<string, List<CentralServerPeerInfo>> _allocateMapServerPeersByRefId = new Dictionary<string, List<CentralServerPeerInfo>>();
        /// <summary>
        /// Key is `{refId}`
        /// </summary>
        public Dictionary<string, List<CentralServerPeerInfo>> AllocateMapServerPeersByRefId => _allocateMapServerPeersByRefId;

        private Dictionary<string, RequestProceedResultDelegate<ResponseSpawnMapMessage>> _mapSpawnResultActions = new Dictionary<string, RequestProceedResultDelegate<ResponseSpawnMapMessage>>();
        /// <summary>
        /// Key is `{channelId}_{refId}`
        /// </summary>
        public Dictionary<string, RequestProceedResultDelegate<ResponseSpawnMapMessage>> MapSpawnResultActions => _mapSpawnResultActions;

        // Online users by user ID, and the connection ID of the map server which hosts each of them,
        // entries are removed when that connection disconnects (before its ID can be reused)
        private Dictionary<string, SocialCharacterData> _mapUsersByUserId = new Dictionary<string, SocialCharacterData>();
        private Dictionary<string, long> _mapUserConnectionIds = new Dictionary<string, long>();

        // Which connections are served, see `ServerPeerGate`: a connection is a server of this deployment
        // once it registered with a valid hash, until then only its register request is read
        private readonly ServerPeerGate _gate = new ServerPeerGate(nameof(ClusterServer), "cluster");
        private readonly List<long> _timedOutConnectionIds = new List<long>();
        public ServerPeerGate Gate => _gate;
#endif

        public ClusterServer(CentralNetworkManager centralNetworkManager) : base(new LiteNetLibTransport("CLUSTER", 16, 16))
        {
            _centralNetworkManager = centralNetworkManager;
#if ((NET || NETCOREAPP) && !UNITY_5_3_OR_NEWER) || ((UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE)
            EnableRequestResponse(MMOMessageTypes.Request, MMOMessageTypes.Response);
            // Generic
            RegisterRequestHandler<RequestAppServerRegisterMessage, ResponseAppServerRegisterMessage>(MMORequestTypes.AppServerRegister, HandleRequestAppServerRegister);
            RegisterRequestHandler<RequestAppServerAddressMessage, ResponseAppServerAddressMessage>(MMORequestTypes.AppServerAddress, HandleRequestAppServerAddress);
            //Login
            RegisterMessageHandler(MMOMessageTypes.KickUser, HandleKickMapUser);
            RegisterMessageHandler(MMOMessageTypes.PlayerCharacterRemoved, HandlePlayerCharacterRemoved);
            RegisterRequestHandler<EmptyMessage, ResponseChannelsMessage>(MMORequestTypes.Channels, HandleRequestChannels);
            RegisterRequestHandler<RequestForceDespawnCharacterMessage, EmptyMessage>(MMORequestTypes.ForceDespawnCharacter, HandleRequestForceDespawnCharacter);
            RegisterRequestHandler<RequestCheckChannelsLimit, EmptyMessage>(MMORequestTypes.CheckChannelsLimit, HandleRequestCheckChannelsLimit);
            RegisterRequestHandler<RequestFindOnlineUserMessage, ResponseFindOnlineUserMessage>(MMORequestTypes.FindOnlineUser, HandleRequestFindOnlineUser);
            // Map
            RegisterResponseHandler<RequestForceDespawnCharacterMessage, EmptyMessage>(MMORequestTypes.ForceDespawnCharacter);
            RegisterResponseHandler<RequestSpawnMapMessage, ResponseSpawnMapMessage>(MMORequestTypes.RunMap);
            RegisterResponseHandler<RequestFindOnlineUserMessage, ResponseFindOnlineUserMessage>(MMORequestTypes.FindOnlineUser);
            RegisterMessageHandler(MMOMessageTypes.Chat, HandleChat);
            RegisterMessageHandler(MMOMessageTypes.UpdateMapUser, HandleUpdateMapUser);
            RegisterMessageHandler(MMOMessageTypes.UpdatePartyMember, HandleUpdatePartyMember);
            RegisterMessageHandler(MMOMessageTypes.UpdateParty, HandleUpdateParty);
            RegisterMessageHandler(MMOMessageTypes.UpdateGuildMember, HandleUpdateGuildMember);
            RegisterMessageHandler(MMOMessageTypes.UpdateGuild, HandleUpdateGuild);
            RegisterMessageHandler(MMOMessageTypes.UpdateUserCount, HandleUpdateUserCount);
            // Map-spawn
            RegisterRequestHandler<RequestSpawnMapMessage, ResponseSpawnMapMessage>(MMORequestTypes.SpawnMap, HandleRequestSpawnMap);
            RegisterResponseHandler<RequestSpawnMapMessage, ResponseSpawnMapMessage>(MMORequestTypes.SpawnMap);
            RegisterRequestHandler<EmptyMessage, ResponseUserCountMessage>(MMORequestTypes.UserCount, HandleRequestUserCount);
#endif
        }

#if ((NET || NETCOREAPP) && !UNITY_5_3_OR_NEWER) || ((UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE)
        public bool StartServer()
        {
            return StartServer(_centralNetworkManager.clusterServerPort, int.MaxValue);
        }
#endif

#if ((NET || NETCOREAPP) && !UNITY_5_3_OR_NEWER) || ((UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE)
        protected override void OnStartServer()
        {
            base.OnStartServer();
            ServerPeerGate.PinPeerAddresses(Transport);
        }

        protected override void OnStopServer()
        {
            base.OnStopServer();
            _gate.Clear();
            _loginServerPeers.Clear();
            _mapSpawnServerPeers.Clear();
            _mapServerPeers.Clear();
            _mapServerPeersByKey.Clear();
            _instanceMapServerPeersByKey.Clear();
            _allocateMapServerPeersByRefId.Clear();
            _mapUsersByUserId.Clear();
            _mapUserConnectionIds.Clear();
        }
#endif

#if ((NET || NETCOREAPP) && !UNITY_5_3_OR_NEWER) || ((UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE)
        public override void OnServerReceive(TransportEventData eventData)
        {
            CentralServerPeerInfo tempPeerInfo;
            switch (eventData.type)
            {
                case ENetworkEvent.ConnectEvent:
                    Logging.Log(LogTag, $"OnPeerConnected peer.ConnectionId: {eventData.connectionId}");
                    ConnectionIds.Add(eventData.connectionId);
                    if (!_gate.OnPeerConnected(eventData.connectionId, Transport))
                        Transport.ServerDisconnect(eventData.connectionId);
                    break;
                case ENetworkEvent.DataEvent:
                    // Kicking players, chat, spawning maps and the rest are for registered servers only
                    if (!_gate.Accepts(eventData.connectionId, eventData.reader, RequestMessageType, MMORequestTypes.AppServerRegister))
                        break;
                    ReadPacket(eventData.connectionId, eventData.reader);
                    break;
                case ENetworkEvent.DisconnectEvent:
                    Logging.Log(LogTag, $"OnPeerDisconnected peer.ConnectionId: {eventData.connectionId} disconnectInfo.Reason: {eventData.disconnectInfo.Reason}");
                    ConnectionIds.Remove(eventData.connectionId);
                    _gate.OnPeerDisconnected(eventData.connectionId);
                    // Remove disconnect login server
                    _loginServerPeers.Remove(eventData.connectionId);
                    // Remove disconnect map spawn server
                    _mapSpawnServerPeers.Remove(eventData.connectionId);
                    // Remove disconnect map server
                    if (_mapServerPeers.TryGetValue(eventData.connectionId, out tempPeerInfo))
                    {
                        string key = tempPeerInfo.GetPeerInfoKey();
                        _mapServerPeersByKey.Remove(key);
                        _instanceMapServerPeersByKey.Remove(key);
                        _mapServerPeers.Remove(eventData.connectionId);
                    }
                    RemoveAllocateMapServer(eventData.connectionId);
                    // Tell other map servers that users of the disconnected map server are offline,
                    // it could not tell them by itself if it crashed or was killed
                    RemoveMapUsers(eventData.connectionId);
                    break;
                case ENetworkEvent.ErrorEvent:
                    Logging.LogError(LogTag, $"OnPeerNetworkError endPoint: {eventData.endPoint} socketErrorCode {eventData.socketError} errorMessage {eventData.errorMessage}");
                    break;
            }
        }
#endif

#if ((NET || NETCOREAPP) && !UNITY_5_3_OR_NEWER) || ((UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE)
        /// <summary>
        /// Disconnect connections which did not register in time, call it every frame
        /// </summary>
        public void DisconnectUnregisteredPeers()
        {
            if (!IsNetworkActive)
                return;
            _timedOutConnectionIds.Clear();
            _gate.TakeTimedOut(ServerPeerGate.NowMilliseconds, _timedOutConnectionIds);
            for (int i = 0; i < _timedOutConnectionIds.Count; ++i)
            {
                Logging.Log(LogTag, $"Disconnecting [{_timedOutConnectionIds[i]}]: it did not register within {ServerPeerGate.AuthorizeTimeoutSeconds} seconds");
                Transport.ServerDisconnect(_timedOutConnectionIds[i]);
            }
        }
#endif

#if ((NET || NETCOREAPP) && !UNITY_5_3_OR_NEWER) || ((UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE)
        public void RemoveAllocateMapServer(long connectionId)
        {
            List<string> keys = new List<string>(_allocateMapServerPeersByRefId.Keys);
            for (int i = 0; i < keys.Count; ++i)
            {
                string key = keys[i];
                List<CentralServerPeerInfo> allocatePeers = _allocateMapServerPeersByRefId[key];
                for (int j = allocatePeers.Count - 1; j >= 0; --j)
                {
                    if (allocatePeers[j].connectionId == connectionId)
                    {
                        _allocateMapServerPeersByRefId[key].RemoveAt(j);
                    }
                }
            }
        }
#endif

#if ((NET || NETCOREAPP) && !UNITY_5_3_OR_NEWER) || ((UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE)
        private UniTaskVoid HandleRequestAppServerRegister(
            RequestHandlerData requestHandler,
            RequestAppServerRegisterMessage request,
            RequestProceedResultDelegate<ResponseAppServerRegisterMessage> result)
        {
            long connectionId = requestHandler.ConnectionId;
            UITextKeys message = UITextKeys.NONE;
            long now = ServerSecret.Now;
            ServerSecretCheck check = request.CheckHash(ServerSecret.Value, now);
            // With a secret a proof is accepted once. Without one the hash is the old kind, the same for every registration of a type
            if (check == ServerSecretCheck.Valid && ServerSecret.IsSet && !_gate.TryUseProof(request.hash, request.time, now))
                check = ServerSecretCheck.Replayed;
            if (check == ServerSecretCheck.Valid)
            {
                // It is a server of this deployment, whether or not what it registers is accepted below
                _gate.Authorize(connectionId);
                CentralServerPeerInfo peerInfo = request.peerInfo;
                string key = peerInfo.GetPeerInfoKey();
                peerInfo.connectionId = connectionId;
                switch (request.peerInfo.peerType)
                {
                    case CentralServerPeerType.LoginServer:
                        _loginServerPeers[connectionId] = peerInfo;
                        Logging.Log(LogTag, $"Register Login Server: [{connectionId}]");
                        BroadcastAppServersToLoginServer(connectionId);
                        break;
                    case CentralServerPeerType.MapSpawnServer:
                        _mapSpawnServerPeers[connectionId] = peerInfo;
                        Logging.Log(LogTag, $"Register Map Spawn Server: [{connectionId}]");
                        break;
                    case CentralServerPeerType.MapServer:
                        if (!_mapServerPeersByKey.ContainsKey(key))
                        {
                            BroadcastAppServers(connectionId, peerInfo);
                            // Tell the map-server which request for a spawning that the map spawned
                            if (_mapSpawnResultActions.TryGetValue(key, out RequestProceedResultDelegate<ResponseSpawnMapMessage> resultForMapServer))
                            {
                                resultForMapServer.Invoke(AckResponseCode.Success, new ResponseSpawnMapMessage()
                                {
                                    message = UITextKeys.NONE,
                                    peerInfo = peerInfo,
                                });
                            }
                            // Collects server data
                            _mapServerPeersByKey[key] = peerInfo;
                            _mapServerPeers[connectionId] = peerInfo;
                            Logging.Log(LogTag, $"Register Map Server: [{connectionId}] [{key}]");
                        }
                        else
                        {
                            message = UITextKeys.UI_ERROR_MAP_EXISTED;
                            Logging.Log(LogTag, $"Register Map Server Failed: [{connectionId}] [{key}] [{message}]");
                        }
                        break;
                    case CentralServerPeerType.InstanceMapServer:
                        if (!_instanceMapServerPeersByKey.ContainsKey(key))
                        {
                            BroadcastAppServers(connectionId, peerInfo);
                            // Tell the map-server which request for a spawning that the map spawned
                            if (_mapSpawnResultActions.TryGetValue(key, out RequestProceedResultDelegate<ResponseSpawnMapMessage> resultForMapServer))
                            {
                                resultForMapServer.Invoke(AckResponseCode.Success, new ResponseSpawnMapMessage()
                                {
                                    message = UITextKeys.NONE,
                                    peerInfo = peerInfo,
                                });
                            }
                            // Collects server data
                            _instanceMapServerPeersByKey[key] = peerInfo;
                            _mapServerPeers[connectionId] = peerInfo;
                            Logging.Log(LogTag, $"Register Instance Map Server: [{connectionId}] [{key}]");
                        }
                        else
                        {
                            message = UITextKeys.UI_ERROR_EVENT_EXISTED;
                            Logging.Log(LogTag, $"Register Instance Map Server Failed: [{connectionId}] [{key}] [{message}]");
                        }
                        break;
                    case CentralServerPeerType.AllocateMapServer:
                        // Create a new collection if it is not existed
                        if (!_allocateMapServerPeersByRefId.ContainsKey(peerInfo.refId))
                            _allocateMapServerPeersByRefId.Add(peerInfo.refId, new List<CentralServerPeerInfo>());
                        _allocateMapServerPeersByRefId[peerInfo.refId].Add(peerInfo);
                        Logging.Log(LogTag, $"Register Allocate Map Server: [{connectionId}] [{peerInfo.refId}] [{_allocateMapServerPeersByRefId[peerInfo.refId].Count}]");
                        break;
                }
            }
            else
            {
                message = UITextKeys.UI_ERROR_INVALID_SERVER_HASH;
                string reason;
                if (check == ServerSecretCheck.Replayed)
                    reason = "this exact registration was accepted before. Someone is replaying a captured one, or two servers send the same one.";
                else if (check == ServerSecretCheck.WrongTime)
                    reason = $"its clock differs from this server's by {System.Math.Abs(now - request.time)} seconds, the limit is {ServerSecret.MaxClockDifferenceSeconds}. Synchronise the clocks of both machines.";
                else if (ServerSecret.IsSet)
                    reason = $"it does not have this server's `{ProcessArguments.CONFIG_SERVER_SECRET}`. Every server of one deployment must be given the same one.";
                else
                    reason = $"its hash is wrong. This server has no `{ProcessArguments.CONFIG_SERVER_SECRET}`, if the other server has one, set the same here.";
                Logging.LogError(LogTag, $"Register Server Failed: [{connectionId}] [{message}] {reason}");
            }
            // Response
            result.Invoke(
                !message.IsError() ? AckResponseCode.Success : AckResponseCode.Error,
                new ResponseAppServerRegisterMessage()
                {
                    message = message,
                });
            return default;
        }
#endif

#if ((NET || NETCOREAPP) && !UNITY_5_3_OR_NEWER) || ((UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE)
        /// <summary>
        /// This function will be used to send connection information to connected map servers and cluster servers
        /// </summary>
        /// <param name="connectionId"></param>
        /// <param name="broadcastPeerInfo"></param>
        private void BroadcastAppServers(long connectionId, CentralServerPeerInfo broadcastPeerInfo)
        {
            // Send map peer info to other map server
            foreach (CentralServerPeerInfo mapPeerInfo in _mapServerPeers.Values)
            {
                // Send other info to current peer
                SendPacket(connectionId, 0, DeliveryMethod.ReliableOrdered, MMOMessageTypes.AppServerAddress, (writer) => writer.PutValue(new ResponseAppServerAddressMessage()
                {
                    message = UITextKeys.NONE,
                    peerInfo = mapPeerInfo,
                }));
                // Send current info to other peer
                SendPacket(mapPeerInfo.connectionId, 0, DeliveryMethod.ReliableOrdered, MMOMessageTypes.AppServerAddress, (writer) => writer.PutValue(new ResponseAppServerAddressMessage()
                {
                    message = UITextKeys.NONE,
                    peerInfo = broadcastPeerInfo,
                }));
            }

            // Send map peer info to login servers
            foreach (CentralServerPeerInfo loginPeerInfo in _loginServerPeers.Values)
            {
                // Send current info to other peer
                SendPacket(loginPeerInfo.connectionId, 0, DeliveryMethod.ReliableOrdered, MMOMessageTypes.AppServerAddress, (writer) => writer.PutValue(new ResponseAppServerAddressMessage()
                {
                    message = UITextKeys.NONE,
                    peerInfo = broadcastPeerInfo,
                }));
            }
        }
        private void BroadcastAppServersToLoginServer(long connectionId)
        {
            // Send map peer info to login server
            foreach (CentralServerPeerInfo mapPeerInfo in _mapServerPeers.Values)
            {
                SendPacket(connectionId, 0, DeliveryMethod.ReliableOrdered, MMOMessageTypes.AppServerAddress, (writer) => writer.PutValue(new ResponseAppServerAddressMessage()
                {
                    message = UITextKeys.NONE,
                    peerInfo = mapPeerInfo,
                }));
            }
        }
#endif

#if ((NET || NETCOREAPP) && !UNITY_5_3_OR_NEWER) || ((UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE)
        private UniTaskVoid HandleRequestAppServerAddress(
            RequestHandlerData requestHandler,
            RequestAppServerAddressMessage request,
            RequestProceedResultDelegate<ResponseAppServerAddressMessage> result)
        {
            long connectionId = requestHandler.ConnectionId;
            UITextKeys message = UITextKeys.NONE;
            CentralServerPeerInfo peerInfo = new CentralServerPeerInfo();
            string key = request.GetPeerInfoKey();
            switch (request.peerType)
            {
                case CentralServerPeerType.LoginServer:
                    if (_loginServerPeers.Count > 0)
                    {
                        peerInfo = _loginServerPeers.Values.First();
                        Logging.Log(LogTag, $"Request Login Server Address: [{connectionId}]");
                    }
                    else
                    {
                        message = UITextKeys.UI_ERROR_SERVER_NOT_FOUND;
                        Logging.Log(LogTag, $"Request Login Server Address: [{connectionId}] [{message}]");
                    }
                    break;
                // TODO: Balancing servers when there are multiple servers with same type
                case CentralServerPeerType.MapSpawnServer:
                    if (_mapSpawnServerPeers.Count > 0)
                    {
                        peerInfo = _mapSpawnServerPeers.Values.First();
                        Logging.Log(LogTag, $"Request Map Spawn Address: [{connectionId}]");
                    }
                    else
                    {
                        message = UITextKeys.UI_ERROR_SERVER_NOT_FOUND;
                        Logging.Log(LogTag, $"Request Map Spawn Address: [{connectionId}] [{message}]");
                    }
                    break;
                case CentralServerPeerType.MapServer:
                    if (!_mapServerPeersByKey.TryGetValue(key, out peerInfo))
                    {
                        message = UITextKeys.UI_ERROR_SERVER_NOT_FOUND;
                        Logging.Log(LogTag, $"Request Map Address: [{connectionId}] [{key}] [{message}]");
                    }
                    break;
                case CentralServerPeerType.InstanceMapServer:
                    if (!_instanceMapServerPeersByKey.TryGetValue(key, out peerInfo))
                    {
                        message = UITextKeys.UI_ERROR_SERVER_NOT_FOUND;
                        Logging.Log(LogTag, $"Request Map Address: [{connectionId}] [{key}] [{message}]");
                    }
                    break;
            }
            // Response
            result.Invoke(
                !message.IsError() ? AckResponseCode.Success : AckResponseCode.Error,
                new ResponseAppServerAddressMessage()
                {
                    message = message,
                    peerInfo = peerInfo,
                });
            return default;
        }
#endif

#if ((NET || NETCOREAPP) && !UNITY_5_3_OR_NEWER) || ((UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE)
        private void HandleChat(MessageHandlerData messageHandler)
        {
            long connectionId = messageHandler.ConnectionId;
            ChatMessage message = messageHandler.ReadMessage<ChatMessage>();
            // Send message to all map servers, let's map servers filter messages
            SendPacketToAllConnections(0, DeliveryMethod.ReliableUnordered, MMOMessageTypes.Chat, (writer) =>
            {
                writer.PutValue(message);
            });
        }
#endif

#if ((NET || NETCOREAPP) && !UNITY_5_3_OR_NEWER) || ((UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE)
        private void HandleUpdateMapUser(MessageHandlerData messageHandler)
        {
            long connectionId = messageHandler.ConnectionId;
            UpdateUserCharacterMessage message = messageHandler.ReadMessage<UpdateUserCharacterMessage>();
            UpdateMapUser(message.type, message.character, connectionId);
            TrackMapUser(message.type, message.character, connectionId);
        }
#endif

#if ((NET || NETCOREAPP) && !UNITY_5_3_OR_NEWER) || ((UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE)
        private void TrackMapUser(UpdateUserCharacterMessage.UpdateType updateType, SocialCharacterData userData, long connectionId)
        {
            if (string.IsNullOrEmpty(userData.userId))
                return;
            bool tracked = _mapUserConnectionIds.TryGetValue(userData.userId, out long hostConnectionId);
            switch (updateType)
            {
                case UpdateUserCharacterMessage.UpdateType.Add:
                    // A registering map server also sends users which it knows from other map servers,
                    // so `Add` does not replace the known host
                    if (!tracked)
                    {
                        _mapUsersByUserId[userData.userId] = userData;
                        _mapUserConnectionIds[userData.userId] = connectionId;
                    }
                    break;
                case UpdateUserCharacterMessage.UpdateType.Online:
                    // Only the hosting map server sends `Online`
                    _mapUsersByUserId[userData.userId] = userData;
                    _mapUserConnectionIds[userData.userId] = connectionId;
                    break;
                case UpdateUserCharacterMessage.UpdateType.Remove:
                    // The user may be hosted by another map server already (moved to another map)
                    if (tracked && hostConnectionId == connectionId)
                    {
                        _mapUsersByUserId.Remove(userData.userId);
                        _mapUserConnectionIds.Remove(userData.userId);
                    }
                    break;
            }
        }
#endif

#if ((NET || NETCOREAPP) && !UNITY_5_3_OR_NEWER) || ((UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE)
        private void RemoveMapUsers(long connectionId)
        {
            List<string> userIds = new List<string>();
            foreach (KeyValuePair<string, long> pair in _mapUserConnectionIds)
            {
                if (pair.Value == connectionId)
                    userIds.Add(pair.Key);
            }
            foreach (string userId in userIds)
            {
                SocialCharacterData userData = _mapUsersByUserId[userId];
                _mapUsersByUserId.Remove(userId);
                _mapUserConnectionIds.Remove(userId);
                UpdateMapUser(UpdateUserCharacterMessage.UpdateType.Remove, userData, connectionId);
            }
        }
#endif

#if ((NET || NETCOREAPP) && !UNITY_5_3_OR_NEWER) || ((UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE)
        private void HandleKickMapUser(MessageHandlerData messageHandler)
        {
            string kickUserId = messageHandler.Reader.GetString();
            UITextKeys message = (UITextKeys)messageHandler.Reader.GetPackedUShort();
            KickUser(kickUserId, message);
        }
#endif

#if ((NET || NETCOREAPP) && !UNITY_5_3_OR_NEWER) || ((UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE)
        private void HandlePlayerCharacterRemoved(MessageHandlerData messageHandler)
        {
            string kickUserId = messageHandler.Reader.GetString();
            string characterId = messageHandler.Reader.GetString();
            PlayerCharacterRemoved(kickUserId, characterId);
        }
#endif

#if ((NET || NETCOREAPP) && !UNITY_5_3_OR_NEWER) || ((UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE)
        public void HandleUpdatePartyMember(MessageHandlerData messageHandler)
        {
            long connectionId = messageHandler.ConnectionId;
            UpdateSocialMemberMessage message = messageHandler.ReadMessage<UpdateSocialMemberMessage>();
            if (!_mapServerPeers.ContainsKey(connectionId))
                return;
            foreach (long mapServerConnectionId in _mapServerPeers.Keys)
            {
                if (mapServerConnectionId != connectionId)
                    SendPacket(mapServerConnectionId, 0, DeliveryMethod.ReliableOrdered, MMOMessageTypes.UpdatePartyMember, (writer) => writer.PutValue(message));
            }
        }
#endif

#if ((NET || NETCOREAPP) && !UNITY_5_3_OR_NEWER) || ((UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE)
        public void HandleUpdateParty(MessageHandlerData messageHandler)
        {
            long connectionId = messageHandler.ConnectionId;
            UpdatePartyMessage message = messageHandler.ReadMessage<UpdatePartyMessage>();
            if (!_mapServerPeers.ContainsKey(connectionId))
                return;
            foreach (long mapServerConnectionId in _mapServerPeers.Keys)
            {
                if (mapServerConnectionId != connectionId)
                    SendPacket(mapServerConnectionId, 0, DeliveryMethod.ReliableOrdered, MMOMessageTypes.UpdateParty, (writer) => writer.PutValue(message));
            }
        }
#endif

#if ((NET || NETCOREAPP) && !UNITY_5_3_OR_NEWER) || ((UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE)
        public void HandleUpdateGuildMember(MessageHandlerData messageHandler)
        {
            long connectionId = messageHandler.ConnectionId;
            UpdateSocialMemberMessage message = messageHandler.ReadMessage<UpdateSocialMemberMessage>();
            if (!_mapServerPeers.ContainsKey(connectionId))
                return;
            foreach (long mapServerConnectionId in _mapServerPeers.Keys)
            {
                if (mapServerConnectionId != connectionId)
                    SendPacket(mapServerConnectionId, 0, DeliveryMethod.ReliableOrdered, MMOMessageTypes.UpdateGuildMember, (writer) => writer.PutValue(message));
            }
        }
#endif

#if ((NET || NETCOREAPP) && !UNITY_5_3_OR_NEWER) || ((UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE)
        public void HandleUpdateGuild(MessageHandlerData messageHandler)
        {
            long connectionId = messageHandler.ConnectionId;
            UpdateGuildMessage message = messageHandler.ReadMessage<UpdateGuildMessage>();
            if (!_mapServerPeers.ContainsKey(connectionId))
                return;
            foreach (long mapServerConnectionId in _mapServerPeers.Keys)
            {
                if (mapServerConnectionId != connectionId)
                    SendPacket(mapServerConnectionId, 0, DeliveryMethod.ReliableOrdered, MMOMessageTypes.UpdateGuild, (writer) => writer.PutValue(message));
            }
        }
#endif

#if ((NET || NETCOREAPP) && !UNITY_5_3_OR_NEWER) || ((UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE)
        public void HandleUpdateUserCount(MessageHandlerData messageHandler)
        {
            long connectionId = messageHandler.ConnectionId;
            UpdateUserCountMessage message = messageHandler.ReadMessage<UpdateUserCountMessage>();
            if (!_mapServerPeers.TryGetValue(connectionId, out CentralServerPeerInfo peerInfo))
                return;
            peerInfo.currentUsers = message.currentUsers;
            peerInfo.maxUsers = message.maxUsers;
            _mapServerPeers[connectionId] = peerInfo;
        }
#endif

#if ((NET || NETCOREAPP) && !UNITY_5_3_OR_NEWER) || ((UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE)
        public void UpdateMapUser(UpdateUserCharacterMessage.UpdateType updateType, SocialCharacterData userData, long exceptConnectionId)
        {
            foreach (long mapServerConnectionId in _mapServerPeers.Keys)
            {
                if (mapServerConnectionId == exceptConnectionId)
                    continue;
                UpdateMapUser(mapServerConnectionId, updateType, userData);
            }
        }
#endif

#if ((NET || NETCOREAPP) && !UNITY_5_3_OR_NEWER) || ((UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE)
        public void UpdateMapUser(long connectionId, UpdateUserCharacterMessage.UpdateType updateType, SocialCharacterData userData)
        {
            UpdateUserCharacterMessage message = new UpdateUserCharacterMessage();
            message.type = updateType;
            message.character = userData;
            SendPacket(connectionId, 0, DeliveryMethod.ReliableOrdered, MMOMessageTypes.UpdateMapUser, (writer) => writer.PutValue(message));
        }
#endif

#if ((NET || NETCOREAPP) && !UNITY_5_3_OR_NEWER) || ((UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE)
        public void PlayerCharacterRemoved(string userId, string characterId)
        {
            List<long> mapServerPeerConnectionIds = new List<long>(_mapServerPeers.Keys);
            foreach (long connectionId in mapServerPeerConnectionIds)
            {
                SendPacket(connectionId, 0, DeliveryMethod.ReliableOrdered, MMOMessageTypes.PlayerCharacterRemoved, (writer) =>
                {
                    writer.Put(userId);
                    writer.Put(characterId);
                });
            }
        }
#endif

#if ((NET || NETCOREAPP) && !UNITY_5_3_OR_NEWER) || ((UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE)
        public void KickUser(string userId, UITextKeys message)
        {
            List<long> connectionIds = new List<long>(_mapServerPeers.Keys);
            foreach (long connectionId in connectionIds)
            {
                SendPacket(connectionId, 0, DeliveryMethod.ReliableUnordered, MMOMessageTypes.KickUser, (writer) =>
                {
                    writer.Put(userId);
                    writer.PutPackedUShort((ushort)message);
                });
            }
        }
#endif

        internal async UniTaskVoid HandleRequestFindOnlineUser(
    RequestHandlerData requestHandler,
    RequestFindOnlineUserMessage request,
    RequestProceedResultDelegate<ResponseFindOnlineUserMessage> result)
        {
#if ((NET || NETCOREAPP) && !UNITY_5_3_OR_NEWER) || ((UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE)
            bool despawned = true;
            if (!string.IsNullOrEmpty(request.userId))
                despawned = await MapContainsUser(request.userId);

            result.InvokeSuccess(new ResponseFindOnlineUserMessage()
            {
                isFound = despawned
            });
#endif
        }

        // Request handler delegates require async UniTaskVoid; this handler has no asynchronous work.
#pragma warning disable CS1998
        internal async UniTaskVoid HandleRequestChannels(
RequestHandlerData requestHandler,
EmptyMessage request,
RequestProceedResultDelegate<ResponseChannelsMessage> result)
        {
#if ((NET || NETCOREAPP) && !UNITY_5_3_OR_NEWER) || ((UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE)
            result.InvokeSuccess(new ResponseChannelsMessage()
            {
                channels = GetChannels()
            });
#endif
        }
#pragma warning restore CS1998

        internal async UniTaskVoid HandleRequestForceDespawnCharacter(
            RequestHandlerData requestHandler,
            RequestForceDespawnCharacterMessage request,
            RequestProceedResultDelegate<EmptyMessage> result)
        {
#if ((NET || NETCOREAPP) && !UNITY_5_3_OR_NEWER) || ((UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE)
            bool despawned = true;
            if (!string.IsNullOrEmpty(request.userId))
                despawned = await ConfirmDespawnCharacter(request.userId, request.characterId, request.channelId);

            if (despawned)
                result.InvokeSuccess(EmptyMessage.Value);
            else
                result.InvokeError(EmptyMessage.Value);
#endif
        }

        // Request handler delegates require async UniTaskVoid; this handler has no asynchronous work.
#pragma warning disable CS1998
        internal async UniTaskVoid HandleRequestCheckChannelsLimit(
    RequestHandlerData requestHandler,
    RequestCheckChannelsLimit request,
    RequestProceedResultDelegate<EmptyMessage> result)
        {
#if ((NET || NETCOREAPP) && !UNITY_5_3_OR_NEWER) || ((UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE)
            string channelId = request.channelId;
            if (_centralNetworkManager.Channels.TryGetValue(channelId, out ChannelData channelData))
            {

                int maxConnections = channelData.maxConnections <= 0 ? _centralNetworkManager.defaultChannelMaxConnections : channelData.maxConnections;
                if (CountUsers(channelId) >= maxConnections)
                {
                    result.InvokeError(EmptyMessage.Value);
                    return;
                }
            }
            result.InvokeSuccess(EmptyMessage.Value);
            return;
#endif
        }
#pragma warning restore CS1998

        public async UniTask RequestSpawnMap(long mapSpawnConnectionId, RequestSpawnMapMessage request, string key, RequestProceedResultDelegate<ResponseSpawnMapMessage> resultForMapServer)
        {
#if ((NET || NETCOREAPP) && !UNITY_5_3_OR_NEWER) || ((UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE)
            AsyncResponseData<ResponseSpawnMapMessage> spawnResult = await SendRequestAsync<RequestSpawnMapMessage, ResponseSpawnMapMessage>(mapSpawnConnectionId, MMORequestTypes.SpawnMap, request, _centralNetworkManager.mapSpawnMillisecondsTimeout);
            if (!spawnResult.IsSuccess)
            {
                // Send error to map-server immediately
                resultForMapServer.Invoke(spawnResult.ResponseCode, spawnResult.Response);
            }
            // Awaiting for the instance's connection
            _mapSpawnResultActions[key] = resultForMapServer;
#else
            await UniTask.Yield();
#endif
        }

        /// <summary>
        /// This is function which read request from map server to spawn another map server
        /// Then it will response back when requested map server is ready
        /// </summary>
        /// <param name="messageHandler"></param>
        protected async UniTaskVoid HandleRequestSpawnMap(
            RequestHandlerData requestHandler,
            RequestSpawnMapMessage request,
            RequestProceedResultDelegate<ResponseSpawnMapMessage> result)
        {
#if ((NET || NETCOREAPP) && !UNITY_5_3_OR_NEWER) || ((UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE)
            // Generate a new instance ID, it won't being generated by map-server anymore
            request.instanceId = _centralNetworkManager.DataManager.GenerateMapSpawnInstanceId();
            // Run a map from allocated map-server collection
            if (_allocateMapServerPeersByRefId.ContainsKey(request.mapName))
            {
                List<CentralServerPeerInfo> allocatePeers = _allocateMapServerPeersByRefId[request.mapName];
                for (int i = 0; i < allocatePeers.Count; ++i)
                {
                    AsyncResponseData<ResponseSpawnMapMessage> runResult = await SendRequestAsync<RequestSpawnMapMessage, ResponseSpawnMapMessage>(_allocateMapServerPeersByRefId[request.mapName][i].connectionId, MMORequestTypes.RunMap, request);
                    if (!runResult.IsSuccess)
                        continue;
                    _allocateMapServerPeersByRefId[request.mapName].RemoveAt(i);
                    result.Invoke(AckResponseCode.Success, runResult.Response);
                    return;
                }
            }
            // Spawning a map-server by a map-spawn server
            string key = PeerInfoExtensions.GetPeerInfoKey(request.channelId, request.instanceId);
            List<long> connectionIds = new List<long>(_mapSpawnServerPeers.Keys);
            // Random map-spawn server to spawn map, will use returning ackId as reference to map-server's transport handler and ackId
            System.Random random = new System.Random(System.DateTime.Now.Millisecond);
            await RequestSpawnMap(connectionIds[random.Next(0, connectionIds.Count)], request, key, result);
#else
            await UniTask.Yield();
#endif
        }

        /// <summary>
        /// This is function which read request from any server to get online users count (May being used by GM command)
        /// </summary>
        /// <param name="messageHandler"></param>
        protected UniTaskVoid HandleRequestUserCount(
            RequestHandlerData requestHandler,
            EmptyMessage request,
            RequestProceedResultDelegate<ResponseUserCountMessage> result)
        {
#if ((NET || NETCOREAPP) && !UNITY_5_3_OR_NEWER) || ((UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE)
            result.InvokeSuccess(new ResponseUserCountMessage()
            {
                userCount = CountUsers(),
            });
#endif
            return default;
        }

        public List<ChannelEntry> GetChannels()
        {
#if ((NET || NETCOREAPP) && !UNITY_5_3_OR_NEWER) || ((UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE)
            Dictionary<string, int> connectionCounts = new Dictionary<string, int>();
            foreach (var peerInfo in MapServerPeers.Values)
            {
                if (!connectionCounts.ContainsKey(peerInfo.channelId))
                    connectionCounts[peerInfo.channelId] = 0;
                connectionCounts[peerInfo.channelId] += peerInfo.currentUsers;
            }
            List<ChannelEntry> result = new List<ChannelEntry>();
            foreach (ChannelData data in _centralNetworkManager.Channels.Values)
            {
                result.Add(new ChannelEntry()
                {
                    id = data.id,
                    title = data.title,
                    maxConnections = data.maxConnections <= 0 ? _centralNetworkManager.defaultChannelMaxConnections : data.maxConnections,
                    connections = connectionCounts.ContainsKey(data.id) ? connectionCounts[data.id] : 0,
                });
            }
            return result;
#else
            return new List<ChannelEntry>();
#endif
        }

        public async UniTask<bool> MapContainsUser(string userId)
        {
#if ((NET || NETCOREAPP) && !UNITY_5_3_OR_NEWER) || ((UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE)
            List<long> connectionIds = new List<long>(_mapServerPeers.Keys);
            foreach (long connectionId in connectionIds)
            {
                AsyncResponseData<ResponseFindOnlineUserMessage> result = await SendRequestAsync<RequestFindOnlineUserMessage, ResponseFindOnlineUserMessage>(connectionId, MMORequestTypes.FindOnlineUser, new RequestFindOnlineUserMessage()
                {
                    userId = userId,
                });
                switch (result.ResponseCode)
                {
                    case AckResponseCode.Success:
                        // Confirmed by map-server that the character was despawned
                        if (result.Response.isFound)
                            return true;
                        break;
                    case AckResponseCode.Timeout:
                        // TODO: May tell client what is happening
                        // Error occurs but we don't want user to login, so return `TRUE`
                        return true;
                    case AckResponseCode.Error:
                        // TODO: May tell client what is happening
                        // Error occurs but we don't want user to login, so return `TRUE`
                        return true;
                    case AckResponseCode.Unimplemented:
                        // TODO: May tell client what is happening
                        // Error occurs but we don't want user to login, so return `TRUE`
                        return true;
                    case AckResponseCode.Exception:
                        // TODO: May tell client what is happening
                        // Error occurs but we don't want user to login, so return `TRUE`
                        return true;
                }
            }
#else
            await UniTask.Yield();
#endif
            return false;
        }

        public async UniTask<bool> ConfirmDespawnCharacter(string userId, string characterId, string channelId)
        {
            bool allDone = true;
#if ((NET || NETCOREAPP) && !UNITY_5_3_OR_NEWER) || ((UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE)
            List<long> connectionIds = new List<long>(_mapServerPeers.Keys);
            foreach (long connectionId in connectionIds)
            {
                AsyncResponseData<EmptyMessage> result = await SendRequestAsync<RequestForceDespawnCharacterMessage, EmptyMessage>(connectionId, MMORequestTypes.ForceDespawnCharacter, new RequestForceDespawnCharacterMessage()
                {
                    userId = userId,
                    characterId = characterId,
                    channelId = channelId,
                });
                switch (result.ResponseCode)
                {
                    case AckResponseCode.Success:
                        // Confirmed by map-server that the character was despawned
                        break;
                    case AckResponseCode.Timeout:
                        // TODO: May tell client what is happening
                        allDone = false;
                        break;
                    case AckResponseCode.Error:
                        // TODO: May tell client what is happening
                        allDone = false;
                        break;
                    case AckResponseCode.Unimplemented:
                        // TODO: May tell client what is happening
                        allDone = false;
                        break;
                    case AckResponseCode.Exception:
                        // TODO: May tell client what is happening
                        allDone = false;
                        break;
                }
            }
#else
            await UniTask.Yield();
#endif
            return allDone;
        }

        public int CountUsers()
        {
#if ((NET || NETCOREAPP) && !UNITY_5_3_OR_NEWER) || ((UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE)
            int count = 0;
            foreach (var peerInfo in MapServerPeers.Values)
            {
                count += peerInfo.currentUsers;
            }
            return count;
#else
            return 0;
#endif
        }

        public int CountUsers(string channelId)
        {

#if ((NET || NETCOREAPP) && !UNITY_5_3_OR_NEWER) || ((UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE)
            int count = 0;
            foreach (CentralServerPeerInfo peerInfo in MapServerPeers.Values)
            {
                if (peerInfo.channelId == channelId)
                    count += peerInfo.currentUsers;
            }
            return count;
#else
            return 0;
#endif
        }

        public static string GetAppServerRegisterHash(CentralServerPeerType peerType, long time)
        {
            MD5 algorithm = MD5.Create();  // or use SHA256.Create();
            return Encoding.UTF8.GetString(algorithm.ComputeHash(Encoding.UTF8.GetBytes(peerType.ToString() + time.ToString())));
        }
    }
}
