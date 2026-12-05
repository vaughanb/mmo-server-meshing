// The database server and its SQLite database compile for standalone server builds only.
#if (UNITY_EDITOR || UNITY_SERVER || !EXCLUDE_SERVER_CODES) && UNITY_STANDALONE
using System.Collections;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using Cysharp.Threading.Tasks;
using LiteNetLib;
using LiteNetLib.Utils;
using LiteNetLibManager;
using MultiplayerARPG.MMO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace OpenMMORPG.Tests
{
    /// <summary>
    /// The servers' end of the database connection (the central, login, map spawn and map servers
    /// use it). Its proof of the server secret is the first packet on the connection, and nothing
    /// else goes out before the database server answered it: the database server drops a request
    /// which comes before the proof, and reports the connection as one without the secret.
    /// A transport carries packets as soon as it is connected, a frame or more before the client
    /// reads its connect event, and the central server asks for its first user count in that frame
    /// when the editor starts every server. One DatabaseNetworkManager is the database server and
    /// its client, as in the editor, over a <see cref="LoopbackTransport"/>.
    /// </summary>
    [Category(TestCategories.Harnessed)]
    public class DatabaseClientProofTests : KitTestFixture
    {
        private const string Secret = "correct-horse-battery-staple";
        // Frames the request may take to be answered: the client reads an answer once a frame
        private const int MaxFrames = 300;

        private TestDatabaseServer _database;
        private DatabaseServerHandler _server;
        private LoopbackTransport _loopback;
        private string _savedSecret;
        private ServerSecretSource _savedSource;

        [SetUp]
        public void SetUp()
        {
            TestLogger.Use(Objects);
            _savedSecret = ServerSecret.Value;
            _savedSource = ServerSecret.Source;
            ServerSecret.Set(Secret, ServerSecretSource.ConfigFile);

            _database = TestDatabaseServer.Create(Objects);
            // What Awake does in a build: creates the client and server sides and registers the handlers.
            TestReflection.Invoke(_database.Manager, "InitTransportAndHandlers");
            _server = (DatabaseServerHandler)_database.Manager.Server;
            _loopback = new LoopbackTransport();
            _server.Transport = _loopback;
            // StartClient builds its transport with the manager's transport factory
            _database.Manager.gameObject.AddComponent<LoopbackTransportFactory>().Transport = _loopback;
        }

        [TearDown]
        public void TearDown()
        {
            _database.Manager.StopClient();
            ServerSecret.Set(_savedSecret, _savedSource);
        }

        /// <summary>Hands each side what the other sent, as the managers do when they update.</summary>
        private void Pump()
        {
            while (_loopback.ServerReceive(out TransportEventData serverEvent))
                _server.OnServerReceive(serverEvent);
            _database.Manager.Client.Update();
        }

        private UniTask<DatabaseApiResult>.Awaiter AskForTheUserCount()
        {
            return _database.Manager.UpdateUserCount(new UpdateUserCountReq() { UserCount = 3 }).GetAwaiter();
        }

        [UnityTest]
        public IEnumerator ARequestMadeBeforeTheConnectEventIsReadIsSentAfterTheProof()
        {
            Assert.That(_database.Manager.StartClient("127.0.0.1", 6000), Is.True);
            // Connected, and the connect event not read yet
            UniTask<DatabaseApiResult>.Awaiter request = AskForTheUserCount();
            Assert.That(_loopback.ClientRequestTypes(), Is.Empty, "nothing goes out before the proof");

            for (int frame = 0; frame < MaxFrames && !request.IsCompleted; ++frame)
            {
                Pump();
                yield return null;
            }

            Assert.That(request.IsCompleted, Is.True, $"answered within {MaxFrames} frames");
            Assert.That(request.GetResult().IsError, Is.False);
            Assert.That(_loopback.ClientRequestTypes(), Is.EqualTo(new[] { DatabaseRequestTypes.ServerAuthenticate, DatabaseRequestTypes.UpdateUserCount }), "the proof first");
            Assert.That(_server.Gate.IsAuthorized(LoopbackTransport.ConnectionId), Is.True);
            // And the database server reported nothing: an error nobody expected fails the test
        }

        [Test]
        public void ARequestMadeWhileConnectingFailsWhenTheConnectionDoesNotComeUp()
        {
            LogAssert.Expect(LogType.Error, new Regex("Cannot UpdateUserCount: not connected to the database server"));
            _loopback.FailToConnect = true;
            Assert.That(_database.Manager.StartClient("127.0.0.1", 6000), Is.True);
            UniTask<DatabaseApiResult>.Awaiter request = AskForTheUserCount();

            Pump();

            Assert.That(request.IsCompleted, Is.True, "it does not wait for a proof which never comes");
            Assert.That(request.GetResult().IsError, Is.True);
            Assert.That(_loopback.ClientRequestTypes(), Is.Empty);
            Assert.That(_database.Manager.IsClient, Is.False);
        }

        private sealed class LoopbackTransportFactory : BaseTransportFactory
        {
            public ITransport Transport;

            public override ITransport Build()
            {
                return Transport;
            }
        }

        /// <summary>
        /// Both ends of one connection, in memory. Like LiteNetLib once its handshake is done, what
        /// one end sends is on its way at once, and each end reads its events (the connect event
        /// first) only when it polls.
        /// </summary>
        private sealed class LoopbackTransport : ITransport
        {
            public const long ConnectionId = 0;

            public bool FailToConnect;
            public readonly List<byte[]> ClientSent = new List<byte[]>();
            private readonly Queue<TransportEventData> _clientEvents = new Queue<TransportEventData>();
            private readonly Queue<TransportEventData> _serverEvents = new Queue<TransportEventData>();
            private bool _connected;

            public int ServerPeersCount { get { return _connected ? 1 : 0; } }
            public int ServerMaxConnections { get { return int.MaxValue; } }
            public bool IsClientStarted { get; private set; }
            public bool IsServerStarted { get { return true; } }
            public bool HasImplementedPing { get { return false; } }
            public bool IsReliableOnly { get { return true; } }

            public bool StartClient(string address, int port)
            {
                IsClientStarted = true;
                if (FailToConnect)
                {
                    _clientEvents.Enqueue(new TransportEventData()
                    {
                        type = ENetworkEvent.DisconnectEvent,
                        disconnectInfo = new DisconnectInfo() { Reason = DisconnectReason.ConnectionFailed, SocketErrorCode = SocketError.Success },
                    });
                    return true;
                }
                _connected = true;
                _serverEvents.Enqueue(TestTransport.Connect(ConnectionId));
                _clientEvents.Enqueue(new TransportEventData() { type = ENetworkEvent.ConnectEvent });
                return true;
            }

            public bool ClientSend(byte dataChannel, DeliveryMethod deliveryMethod, NetDataWriter writer)
            {
                // LiteNetLib drops what is sent on a connection which is not up
                if (!_connected)
                    return false;
                byte[] data = writer.CopyData();
                ClientSent.Add(data);
                _serverEvents.Enqueue(new TransportEventData() { type = ENetworkEvent.DataEvent, connectionId = ConnectionId, reader = new NetDataReader(data) });
                return true;
            }

            public bool ClientReceive(out TransportEventData eventData)
            {
                return _clientEvents.TryDequeue(out eventData);
            }

            public void StopClient()
            {
                IsClientStarted = false;
                _connected = false;
            }

            public bool StartServer(int port, int maxConnections)
            {
                return true;
            }

            public bool ServerSend(long connectionId, byte dataChannel, DeliveryMethod deliveryMethod, NetDataWriter writer)
            {
                if (!_connected)
                    return false;
                _clientEvents.Enqueue(new TransportEventData() { type = ENetworkEvent.DataEvent, reader = new NetDataReader(writer.CopyData()) });
                return true;
            }

            public bool ServerReceive(out TransportEventData eventData)
            {
                return _serverEvents.TryDequeue(out eventData);
            }

            public bool ServerDisconnect(long connectionId)
            {
                _connected = false;
                return true;
            }

            public void StopServer() { }
            public void Destroy() { }
            public long GetClientRtt() { return 0; }
            public long GetServerRtt(long connectionId) { return 0; }

            /// <summary>The request types the client sent, oldest first.</summary>
            public List<ushort> ClientRequestTypes()
            {
                List<ushort> requestTypes = new List<ushort>();
                foreach (byte[] data in ClientSent)
                {
                    NetDataReader reader = new NetDataReader(data);
                    if (reader.GetPackedUShort() == MMOMessageTypes.Request)
                        requestTypes.Add(reader.GetPackedUShort());
                }
                return requestTypes;
            }
        }
    }
}
#endif
