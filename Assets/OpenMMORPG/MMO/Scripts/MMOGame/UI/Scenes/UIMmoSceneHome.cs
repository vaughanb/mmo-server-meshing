using UnityEngine;
using UnityEngine.Events;
using LiteNetLib;
using LiteNetLib.Utils;
using LiteNetLibManager;
using System.Net.Sockets;

namespace MultiplayerARPG.MMO
{
    public class UIMmoSceneHome : UIHistory
    {
        public UIMmoLogin uiLogin;
        /// <summary>
        /// Shown after leaving a central server: a failed connection, a disconnect, or Back from
        /// the login screen. Set it when <see cref="UIHistory.firstUI"/> is a title screen rather
        /// than the server list, so leaving a server goes back to the list. When it is empty,
        /// leaving a server shows the first UI.
        /// </summary>
        [Tooltip("Shown after leaving a central server. Set it when the first UI is a title screen rather than the server list. Empty shows the first UI.")]
        public UIBase uiServerList;
        public UnityEvent onValidateAccessTokenSuccess;

        private void OnEnable()
        {
            MMOClientInstance.OnCentralClientConnectedEvent += OnCentralServerConnected;
            MMOClientInstance.OnCentralClientDisconnectedEvent += OnCentralServerDisconnected;
            MMOClientInstance.OnCentralClientStoppedEvent += OnCentralClientStopped;
            if (MMOClientInstance.Singleton.IsConnectedToCentralServer())
                OnCentralServerConnected();
            else if (!string.IsNullOrEmpty(MMOClientInstance.SelectedCentralAddress) && MMOClientInstance.SelectedCentralPort > 0)
                MMOClientInstance.Singleton.StartCentralClient(MMOClientInstance.SelectedCentralAddress, MMOClientInstance.SelectedCentralPort);
        }

        private void OnDisable()
        {
            MMOClientInstance.OnCentralClientConnectedEvent -= OnCentralServerConnected;
            MMOClientInstance.OnCentralClientDisconnectedEvent -= OnCentralServerDisconnected;
            MMOClientInstance.OnCentralClientStoppedEvent -= OnCentralClientStopped;
        }

        public void OnCentralServerConnected()
        {
            ClearHistory();
            Next(uiLogin);
            if (!string.IsNullOrEmpty(GameInstance.UserId) && !string.IsNullOrEmpty(GameInstance.AccessToken))
                MMOClientInstance.Singleton.RequestValidateAccessToken(GameInstance.UserId, GameInstance.AccessToken, OnValidateAccessToken);
        }

        public void OnCentralServerDisconnected(DisconnectReason reason, SocketError socketError, UITextKeys message)
        {
            UISceneGlobal.Singleton.ShowDisconnectDialog(reason, socketError, message, "CentralClient");
            BackToServerList();
        }

        public void OnCentralClientStopped()
        {
            BackToServerList();
        }

        private void BackToServerList()
        {
            ClearHistory();
            if (uiServerList != null && uiServerList != firstUI)
                Next(uiServerList);
        }

        public void OnClickLogout()
        {
            MMOClientInstance.Singleton.RequestUserLogout(OnUserLogout);
        }

        public void OnClickDisconnect()
        {
            MMOClientInstance.Singleton.StopCentralClient();
        }

        public void OnClickExit()
        {
            Application.Quit();
        }

        private void OnUserLogout(ResponseHandlerData responseHandler, AckResponseCode responseCode, INetSerializable response)
        {
            if (responseCode == AckResponseCode.Success)
            {
                ClearHistory();
                Next(uiLogin);
            }
        }

        private void OnValidateAccessToken(ResponseHandlerData responseHandler, AckResponseCode responseCode, ResponseValidateAccessTokenMessage response)
        {
            if (responseCode == AckResponseCode.Success)
            {
                if (onValidateAccessTokenSuccess != null)
                    onValidateAccessTokenSuccess.Invoke();
            }
        }
    }
}
