using System.Collections.Generic;
using System.Linq;
using MultiplayerARPG;
using NUnit.Framework;

namespace OpenMMORPG.Tests
{
    /// <summary>
    /// The client keeps its last chat messages in <see cref="UIChatHistory"/> for the whole session, and a chat window
    /// made later fills itself from them. Stopping a client or server cleans every handler off the client actions,
    /// the history's with them, so the network manager subscribes the history again each time a client starts. Before
    /// that, the history stopped recording after the first disconnect. These run the stop and the start on the
    /// actions alone: <see cref="ClientGenericActions.Clean"/> is what a stop calls and
    /// <see cref="UIChatHistory.Subscribe"/> is what a start calls.
    /// </summary>
    [Category(TestCategories.Logic)]
    public class ChatHistoryReconnectTests : KitTestFixture
    {
        private const string ChatEvent = nameof(ClientGenericActions.onClientReceiveChatMessage);

        private ClientGenericActions.ChatMessageHandler _previousHandlers;
        private List<ChatMessage> _previousHistory;

        [SetUp]
        public void SetUp()
        {
            _previousHandlers = TestReflection.GetStaticField<ClientGenericActions.ChatMessageHandler>(typeof(ClientGenericActions), ChatEvent);
            _previousHistory = new List<ChatMessage>(UIChatHistory.ChatMessages);
            TestReflection.SetStaticField(typeof(ClientGenericActions), ChatEvent, null);
            UIChatHistory.ChatMessages.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            TestReflection.SetStaticField(typeof(ClientGenericActions), ChatEvent, _previousHandlers);
            UIChatHistory.ChatMessages.Clear();
            UIChatHistory.ChatMessages.AddRange(_previousHistory);
        }

        private static void Receive(string text)
        {
            ClientGenericActions.ClientReceiveChatMessage(new ChatMessage()
            {
                channel = ChatChannel.Global,
                senderName = "Someone",
                message = text,
            });
        }

        private static IEnumerable<string> History()
        {
            return UIChatHistory.ChatMessages.Select(chatMessage => chatMessage.message);
        }

        [Test]
        public void TheHistoryRecordsAgainOnTheNextConnection()
        {
            UIChatHistory.Subscribe();
            Receive("first connection");

            ClientGenericActions.Clean();
            UIChatHistory.Subscribe();
            Receive("second connection");

            Assert.That(History(), Is.EqualTo(new[] { "first connection", "second connection" }), "the history keeps the first connection's messages and records the second's");
        }

        [Test]
        public void SubscribingAgainRecordsEachMessageOnce()
        {
            // Every client start subscribes, whether or not a stop cleaned the actions before it
            UIChatHistory.Subscribe();
            UIChatHistory.Subscribe();
            Receive("hello");

            Assert.That(History(), Is.EqualTo(new[] { "hello" }));
        }
    }
}
