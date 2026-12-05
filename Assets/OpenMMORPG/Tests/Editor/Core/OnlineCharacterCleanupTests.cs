using MultiplayerARPG;
using NUnit.Framework;

namespace OpenMMORPG.Tests
{
    /// <summary>
    /// A game server notes when each character was last online. A note which is too old to say
    /// anything has to go, or there is one for every character which was ever online until the
    /// server stops.
    /// </summary>
    [Category(TestCategories.Logic)]
    public class OnlineCharacterCleanupTests : KitTestFixture
    {
        [TearDown]
        public void ForgetOnlineCharacters()
        {
            DefaultServerCharacterHandlers.OnlineCharacterIds.Clear();
        }

        [Test]
        public void ACharacterWhichWasNotOnlineForADayIsForgotten()
        {
            float now = 1000000f;
            DefaultServerCharacterHandlers.OnlineCharacterIds["long gone"] = now - DefaultServerCharacterHandlers.ForgetOnlineCharacterDuration - 1f;
            DefaultServerCharacterHandlers.OnlineCharacterIds["left an hour ago"] = now - 3600f;
            DefaultServerCharacterHandlers.OnlineCharacterIds["online"] = now;

            DefaultServerCharacterHandlers.CleanOnlineCharacters(now);

            Assert.That(DefaultServerCharacterHandlers.OnlineCharacterIds.Keys, Is.EquivalentTo(new[] { "left an hour ago", "online" }));
        }
    }
}
