using System.Collections;
using System.Linq;
using MultiplayerARPG;
using NUnit.Framework;
using UnityEngine;

namespace OpenMMORPG.Tests
{
    /// <summary>
    /// A game server notes when each character last chatted, to slow down and mute the ones which
    /// flood. A note which no longer says anything has to go, or there is one for every character
    /// which ever chatted until the server stops.
    /// </summary>
    [Category(TestCategories.Logic)]
    public class ChatStatsCleanupTests : KitTestFixture
    {
        [Test]
        public void ChatStatsWhichNoLongerSayAnythingAreRemoved()
        {
            DefaultServerChatHandlers chat = Objects.NewGameObject(nameof(ChatStatsCleanupTests)).AddComponent<DefaultServerChatHandlers>();
            float keep = Mathf.Max(chat.chatDelay, chat.unmuteDuration * 60f);
            // One too-fast message each makes their stats
            chat.ChatFlooded("quiet");
            chat.ChatFlooded("talking");
            chat.ChatFlooded("muted");
            IDictionary stats = (IDictionary)TestReflection.GetField<object>(chat, "_characterChatStats");
            float now = 100000f;
            TestReflection.SetField(stats["quiet"], "lastChatTime", now - keep - 1f);
            TestReflection.SetField(stats["talking"], "lastChatTime", now - 1f);
            TestReflection.SetField(stats["muted"], "lastChatTime", now - keep - 1f);
            TestReflection.SetField(stats["muted"], "lastMuteTime", now - keep + 1f);

            chat.CleanChatStats(now);

            Assert.That(stats.Keys.Cast<string>(), Is.EquivalentTo(new[] { "talking", "muted" }), "the mute count of a character still counts until it would be forgiven");
        }
    }
}
