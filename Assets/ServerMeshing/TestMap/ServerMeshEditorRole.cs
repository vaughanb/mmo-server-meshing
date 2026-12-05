// Server Meshing test rig — the editor as a client only (Slice 5, slices/slice5_design.md decision 14). The rig's
// split-process topology runs the central, login, database manager and spawner as build processes; the editor's Play then
// hosts no server. The kit's MMOServerInstance starts, in the editor, the servers the scene's four start-on-awake flags
// name, and reads them in its Awake; this component sits on the same object with an earlier execution order and clears
// them when the editor runs with MESH_EDITOR_SERVERS=0 (the play runner sets it from the Play request's environment).
//
// Kit 1.5.1 gave the same place two more jobs, each asked for by a variable of the Play request:
//   serverSecret=<16+ characters>      the rig's secret (Tools/ServerMeshing/rigsecret.py) becomes the editor's. The
//                                      kit's editor takes its secret from the inspector or makes a random one for the
//                                      session, never from the environment, so a build process or the other machine's
//                                      cell could not prove itself to an editor-hosted central.
//   MESH_LOGIN_PER_ADDRESS_LIMITS=0    the login's per-address flood limits are turned off: the other machine's bots
//                                      all share one address (this machine's are loopback, which the kit exempts).
// In a build, or without the variables, it does nothing.
using System;
using LiteNetLibManager;
using UnityEngine;

namespace MultiplayerARPG.MMO.Mesh
{
    /// <summary>ServerMeshEditorRole clears the kit's start-on-awake flags for a client-only editor Play.</summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class ServerMeshEditorRole : MonoBehaviour
    {
        /// <summary>EnvServers is the variable: "0" makes the editor a client only.</summary>
        public const string EnvServers = "MESH_EDITOR_SERVERS";

        /// <summary>ClientOnly: the variable's value asks for no servers in the editor ("0", trimmed).</summary>
        public static bool ClientOnly(string value) => value != null && value.Trim() == "0";

        /// <summary>Line is what is logged once the flags are cleared.</summary>
        public static string Line => $"Editor role: client only ({EnvServers}=0)";

        /// <summary>EnvSecret is the kit's own variable for the servers' shared secret (ProcessArguments.CONFIG_SERVER_SECRET).</summary>
        public const string EnvSecret = "serverSecret";
        /// <summary>The kit's least length for a secret (ServerSecret.MinimumLength; that class is server code only).</summary>
        public const int SecretMinimumLength = 16;
        /// <summary>EnvLoginLimits is the variable: "0" turns the login's per-address limits off in the editor.</summary>
        public const string EnvLoginLimits = "MESH_LOGIN_PER_ADDRESS_LIMITS";

        /// <summary>UsableSecret: the kit would start a server with this secret (trimmed, as the kit trims it).</summary>
        public static bool UsableSecret(string value) => value != null && value.Trim().Length >= SecretMinimumLength;

        /// <summary>LimitsOff: the variable's value asks for no per-address login limits ("0", trimmed).</summary>
        public static bool LimitsOff(string value) => value != null && value.Trim() == "0";

        /// <summary>
        /// OpenLogin turns off what the login limits per address (connections, logins, failures, registrations). What it
        /// limits per connection, and its queue, stay.
        /// </summary>
        public static void OpenLogin(LoginFloodProtectionSettings limits)
        {
            if (limits == null)
                return;
            limits.loginMaxConnectionsPerAddress = 0;
            limits.loginMaxAttemptsPerAddress = 0;
            limits.loginFailuresPerAddress = 0;
            limits.registerMaxAttemptsPerAddress = 0;
            limits.registerMaxAccountsPerAddress = 0;
        }

        private void Awake()
        {
            if (!Application.isEditor)
                return;
            bool clientOnly = ClientOnly(Environment.GetEnvironmentVariable(EnvServers));
            string secret = Environment.GetEnvironmentVariable(EnvSecret);
            bool limitsOff = LimitsOff(Environment.GetEnvironmentVariable(EnvLoginLimits));
            MMOServerInstance instance = GetComponent<MMOServerInstance>();
            if (instance == null)
            {
                if (clientOnly)
                    Logging.LogWarning("Mesh", $"{EnvServers}=0 but no MMOServerInstance sits on {name}; the editor starts its servers as usual");
                return;
            }
#if UNITY_EDITOR
            if (UsableSecret(secret))
            {
                // Before the kit's Awake, which reads it: the editor's servers, and the cells its spawner starts, then
                // share the secret the rig gives every other server process. This instance only, never the asset.
                instance.ServerSecretForTesting = secret.Trim();
                Logging.Log("Mesh", $"Editor role: the servers' secret is the rig's ({EnvSecret} in the environment)");
            }
#endif
            if (limitsOff && !clientOnly && instance.LoginNetworkManager != null)
            {
                OpenLogin(instance.LoginNetworkManager.floodProtection);
                Logging.Log("Mesh", $"Editor role: the login's per-address limits are off ({EnvLoginLimits}=0)");
            }
            if (!clientOnly)
                return;
            instance.startCentralOnAwake = false;
            instance.startLoginOnAwake = false;
            instance.startDatabaseOnAwake = false;
            instance.startMapSpawnOnAwake = false;
            Logging.Log("Mesh", Line);
        }
    }
}
