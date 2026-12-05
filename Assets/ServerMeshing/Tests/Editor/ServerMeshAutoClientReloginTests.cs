using LiteNetLib;
using LiteNetLibManager;
using NUnit.Framework;

namespace MultiplayerARPG.MMO.Mesh.Tests
{
    /// <summary>The auto client's Slice 2d re-login lines (slices/slice2d_design.md decision 14), read by rigsplitcrash.</summary>
    public class ServerMeshAutoClientReloginTests
    {
        [Test]
        public void SessionLostLine_IsTheContractFormat()
        {
            Assert.That(ServerMeshAutoClient.SessionLostLine("Timeout", 1), Is.EqualTo("Session lost (Timeout); re-login 1"));
        }

        [Test]
        public void SessionLostLine_KeepsTheReasonParseable()
        {
            Assert.That(ServerMeshAutoClient.SessionLostLine("a (b)\nc {d}", 2), Is.EqualTo("Session lost (a [b] c [d]); re-login 2"));
            Assert.That(ServerMeshAutoClient.SessionLostLine(null, -1), Is.EqualTo("Session lost (unknown); re-login 0"));
        }

        [Test]
        public void AfterLoginRefusal_TriesAgainWhatMayPass_AndRegistersOnlyAnUnknownAccount()
        {
            const int last = ServerMeshAutoClient.LoginAttempts;
            // The flood limit, a busy server and a timeout say nothing about the account
            Assert.That(ServerMeshAutoClient.AfterLoginRefusal(AckResponseCode.Error, UITextKeys.UI_ERROR_TOO_MANY_REQUESTS, 1, true), Is.EqualTo(ServerMeshAutoClient.LoginRefusal.Retry));
            Assert.That(ServerMeshAutoClient.AfterLoginRefusal(AckResponseCode.Error, UITextKeys.UI_ERROR_SERVICE_NOT_AVAILABLE, 2, true), Is.EqualTo(ServerMeshAutoClient.LoginRefusal.Retry));
            Assert.That(ServerMeshAutoClient.AfterLoginRefusal(AckResponseCode.Timeout, UITextKeys.NONE, last - 1, false), Is.EqualTo(ServerMeshAutoClient.LoginRefusal.Retry));
            // ...and a flood limit that does not pass never becomes a registration
            Assert.That(ServerMeshAutoClient.AfterLoginRefusal(AckResponseCode.Error, UITextKeys.UI_ERROR_TOO_MANY_REQUESTS, last, true), Is.EqualTo(ServerMeshAutoClient.LoginRefusal.Fail));
            // The server said the account is not there: the first login registers it, a re-login never does
            Assert.That(ServerMeshAutoClient.AfterLoginRefusal(AckResponseCode.Error, UITextKeys.UI_ERROR_INVALID_USERNAME_OR_PASSWORD, 1, true), Is.EqualTo(ServerMeshAutoClient.LoginRefusal.Register));
            Assert.That(ServerMeshAutoClient.AfterLoginRefusal(AckResponseCode.Error, UITextKeys.UI_ERROR_INVALID_USERNAME_OR_PASSWORD, 1, false), Is.EqualTo(ServerMeshAutoClient.LoginRefusal.Fail));
            // No answer at all, to the end: as before, the first login tries to register
            Assert.That(ServerMeshAutoClient.AfterLoginRefusal(AckResponseCode.Timeout, UITextKeys.NONE, last, true), Is.EqualTo(ServerMeshAutoClient.LoginRefusal.Register));
            // Anything else is final
            Assert.That(ServerMeshAutoClient.AfterLoginRefusal(AckResponseCode.Error, UITextKeys.UI_ERROR_USER_BANNED, 1, true), Is.EqualTo(ServerMeshAutoClient.LoginRefusal.Fail));
            Assert.That(ServerMeshAutoClient.AfterLoginRefusal(AckResponseCode.Error, UITextKeys.UI_ERROR_ALREADY_LOGGED_IN, 1, true), Is.EqualTo(ServerMeshAutoClient.LoginRefusal.Fail));
        }

        [Test]
        public void SessionLostWhy_NamesTheReasonTheKickAndAFailedMigration()
        {
            Assert.That(ServerMeshAutoClient.SessionLostWhy(DisconnectReason.Timeout, UITextKeys.NONE, false), Is.EqualTo("Timeout"));
            Assert.That(ServerMeshAutoClient.SessionLostWhy(DisconnectReason.RemoteConnectionClose, UITextKeys.UI_ERROR_KICKED_FROM_SERVER, false),
                Is.EqualTo("RemoteConnectionClose/UI_ERROR_KICKED_FROM_SERVER"));
            Assert.That(ServerMeshAutoClient.SessionLostWhy(DisconnectReason.Timeout, UITextKeys.NONE, true), Is.EqualTo("migration failed: Timeout"));
        }

        [Test]
        public void LoginConnectedLine_SaysHowLongThePeerTook()
        {
            Assert.That(ServerMeshAutoClient.LoginConnectedLine(2, 17.4f), Is.EqualTo("Connected to login server (peer up after 2 frame(s), 17 ms)"));
            Assert.That(ServerMeshAutoClient.LoginConnectedLine(-1, float.NaN), Is.EqualTo("Connected to login server (peer up after 0 frame(s), 0 ms)"));
        }

        [Test]
        public void ReloginRoutedLine_AndSuffix_AreTheContractFormat()
        {
            Assert.That(ServerMeshAutoClient.ReloginRoutedLine("192.168.0.2", 8004), Is.EqualTo("Re-login routed to 192.168.0.2:8004"));
            Assert.That(ServerMeshAutoClient.ReloginRoutedLine(null, 0), Is.EqualTo("Re-login routed to ?:0"));
            Assert.That(ServerMeshAutoClient.ReloginSuffix(1), Is.EqualTo(" relogins=1"));
            Assert.That(ServerMeshAutoClient.ReloginSuffix(-3), Is.EqualTo(" relogins=0"));
        }
    }
}
