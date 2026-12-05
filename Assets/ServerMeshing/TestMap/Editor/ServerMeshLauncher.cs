using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace MultiplayerARPG.MMO.Mesh.Editor
{
    /// <summary>
    /// The rig's server secret for processes started from the editor (kit 1.5.1: a build starts no server without the
    /// deployment's `serverSecret`). The same rule as Tools/ServerMeshing/rigsecret.py, and the same file: the
    /// environment's when the kit would take it, else UserSettings/ServerMesh.RigSecret, made on first use. A test
    /// rig's secret, kept in a plain git-ignored file; not for a deployment.
    /// </summary>
    internal static class ServerMeshRigSecret
    {
        public const string Env = ServerMeshEditorRole.EnvSecret;
        public static string FilePath => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "UserSettings", "ServerMesh.RigSecret"));

        public static string Value()
        {
            string fromEnv = Environment.GetEnvironmentVariable(Env);
            if (ServerMeshEditorRole.UsableSecret(fromEnv))
                return fromEnv.Trim();
            string path = FilePath;
            if (File.Exists(path))
            {
                string stored = File.ReadAllText(path);
                if (ServerMeshEditorRole.UsableSecret(stored))
                    return stored.Trim();
            }
            byte[] bytes = new byte[32];
            using (var random = System.Security.Cryptography.RandomNumberGenerator.Create())
                random.GetBytes(bytes);
            string made = BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, made + Environment.NewLine);
            return made;
        }
    }

    /// <summary>
    /// Editor window to launch the full 9-zone server mesh cluster for testing.
    /// Starts a central server, database server, and 9 map server instances.
    /// </summary>
    public class ServerMeshLauncher : EditorWindow
    {
        private const string WindowTitle = "Server Mesh Launcher";
        private const int DefaultCentralPort = 6000;
        private const int DefaultLoginPort = 7500;
        private const int DefaultClusterPort = 6010;
        private const int DefaultDatabasePort = 6100;
        private const int DefaultBaseMapPort = 7770;
        private const string DefaultMapName = "ServerMeshTestMap";

        [SerializeField] private MeshWorldRegistry world;
        [SerializeField] private string executablePath = "";
        [SerializeField] private string centralAddress = "127.0.0.1";
        [SerializeField] private int centralPort = DefaultCentralPort;
        [SerializeField] private int loginPort = DefaultLoginPort;
        [SerializeField] private int clusterPort = DefaultClusterPort;
        [SerializeField] private int databasePort = DefaultDatabasePort;
        [SerializeField] private string mapName = DefaultMapName;
        [SerializeField] private string zonesToLaunchCsv = "";
        [SerializeField] private bool launchCentralServer = true;
        [SerializeField] private bool launchLoginServer = true;
        [SerializeField] private bool launchDatabaseServer = true;
        [SerializeField] private bool batchMode = true;

        private readonly List<Process> _runningProcesses = new List<Process>();

        [MenuItem("Tools/Open MMORPG/Server Meshing/Testing/Launch Test Cluster")]
        public static void ShowWindow()
        {
            var window = GetWindow<ServerMeshLauncher>(WindowTitle);
            window.minSize = new Vector2(450, 500);
        }

        private void OnEnable()
        {
            if (string.IsNullOrEmpty(executablePath))
            {
                // Default to this project's server build (Build/Server next to Assets/).
                string projectRoot = Path.GetDirectoryName(Application.dataPath) ?? "";
                string candidate = Path.Combine(projectRoot, "Build", "Server", Application.productName + ".exe");
                if (File.Exists(candidate))
                    executablePath = candidate;
            }
            if (world == null)
            {
                string[] guids = AssetDatabase.FindAssets("t:MeshWorldRegistry");
                if (guids.Length > 0)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[0]);
                    world = AssetDatabase.LoadAssetAtPath<MeshWorldRegistry>(path);
                }
            }
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Server Mesh Test Cluster", EditorStyles.boldLabel);
            EditorGUILayout.Space(4);

            world = (MeshWorldRegistry)EditorGUILayout.ObjectField(
                "World Registry", world, typeof(MeshWorldRegistry), false);

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Executable", EditorStyles.boldLabel);

            EditorGUILayout.BeginHorizontal();
            executablePath = EditorGUILayout.TextField("Server Build Path", executablePath);
            if (GUILayout.Button("Browse", GUILayout.Width(60)))
            {
                string selected = EditorUtility.OpenFilePanel("Select Server Executable", "", "exe");
                if (!string.IsNullOrEmpty(selected))
                    executablePath = selected;
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Network Settings", EditorStyles.boldLabel);

            centralAddress = EditorGUILayout.TextField("Central Address", centralAddress);
            centralPort = EditorGUILayout.IntField("Central Port", centralPort);
            loginPort = EditorGUILayout.IntField(new GUIContent("Login Port", "The client connects here for register/login. Must differ from Central Port."), loginPort);
            clusterPort = EditorGUILayout.IntField("Cluster Port", clusterPort);
            databasePort = EditorGUILayout.IntField("Database Port", databasePort);
            mapName = EditorGUILayout.TextField("Map Name", mapName);

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Launch Options", EditorStyles.boldLabel);

            launchCentralServer = EditorGUILayout.Toggle("Launch Central Server", launchCentralServer);
            launchLoginServer = EditorGUILayout.Toggle("Launch Login Server", launchLoginServer);
            launchDatabaseServer = EditorGUILayout.Toggle("Launch Database Server", launchDatabaseServer);
            batchMode = EditorGUILayout.Toggle("Batch Mode (no window)", batchMode);
            zonesToLaunchCsv = EditorGUILayout.TextField(
                new GUIContent("Zones To Launch", "Comma-separated zone IDs (empty = all). E.g. 'C,E' for a 2-zone first test — 9 headless servers is heavy."),
                zonesToLaunchCsv);

            EditorGUILayout.Space(12);

            // Zone summary
            if (world != null && AssetCells().Count > 0)
            {
                EditorGUILayout.LabelField($"Cells of {mapName}: {AssetCells().Count}", EditorStyles.miniLabel);
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                for (int i = 0; i < AssetCells().Count; i++)
                {
                    MeshCell zone = AssetCells()[i];
                    EditorGUILayout.LabelField(
                        $"  [{zone.gridX},{zone.gridY}] {zone.id} → port {(DefaultBaseMapPort + i)}",
                        EditorStyles.miniLabel);
                }
                EditorGUILayout.EndVertical();
            }

            EditorGUILayout.Space(12);

            GUI.backgroundColor = new Color(0.4f, 0.8f, 0.4f);
            if (GUILayout.Button("Launch All Servers", GUILayout.Height(32)))
            {
                LaunchCluster();
            }
            GUI.backgroundColor = Color.white;

            EditorGUILayout.Space(4);

            GUI.backgroundColor = new Color(0.8f, 0.4f, 0.4f);
            if (GUILayout.Button("Stop All Servers", GUILayout.Height(24)))
            {
                StopAll();
            }
            GUI.backgroundColor = Color.white;

            EditorGUILayout.Space(8);

            if (_runningProcesses.Count > 0)
            {
                EditorGUILayout.LabelField($"Running Processes: {_runningProcesses.Count}", EditorStyles.miniLabel);
            }

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Utilities", EditorStyles.boldLabel);

            if (GUILayout.Button("Generate serverConfig_meshtest.json"))
            {
                GenerateConfigJson();
            }

            if (GUILayout.Button("Copy Launch Commands to Clipboard"))
            {
                CopyLaunchCommands();
            }
        }

        /// <summary>
        /// Launches the full cluster: central, database, and 9 zone map servers.
        /// </summary>
        private void LaunchCluster()
        {
            if (string.IsNullOrEmpty(executablePath) || !File.Exists(executablePath))
            {
                EditorUtility.DisplayDialog("Error", "Server executable not found. Please set a valid build path.", "OK");
                return;
            }

            if (world == null || AssetCells().Count == 0)
            {
                EditorUtility.DisplayDialog("Error", "The world registry is missing or has no cells for this map.", "OK");
                return;
            }

            StopAll();

            string batchArg = batchMode ? "-batchmode -nographics" : "";

            // Launch infrastructure (central + login + database) in one process.
            // The client connects to the LOGIN server (loginPort) for register/login; those handlers
            // live only on LoginNetworkManager, not Central — so a login server is required.
            if (launchCentralServer || launchLoginServer || launchDatabaseServer)
            {
                string infraArgs = batchArg;
                if (launchCentralServer)
                    infraArgs += " -startCentralServer";
                if (launchLoginServer)
                    infraArgs += " -startLoginServer";
                if (launchDatabaseServer)
                    infraArgs += " -startDatabaseServer";

                infraArgs += $" -centralPort {centralPort}";
                infraArgs += $" -clusterPort {clusterPort}";
                infraArgs += $" -databaseManagerPort {databasePort}";
                if (launchLoginServer)
                    infraArgs += $" -loginPort {loginPort}";

                LaunchProcess("Central+Login+DB", infraArgs.Trim());
            }

            // Launch map servers (filtered by zonesToLaunchCsv; empty = all)
            HashSet<string> zoneFilter = ParseZonesToLaunch();
            int launchedZones = 0;
            for (int i = 0; i < AssetCells().Count; i++)
            {
                MeshCell zone = AssetCells()[i];
                if (zoneFilter.Count > 0 && !zoneFilter.Contains(zone.id))
                    continue;

                string zoneArgs = $"{batchArg} -startMapServer";
                zoneArgs += $" -centralAddress {centralAddress}";
                zoneArgs += $" -clusterPort {clusterPort}";
                zoneArgs += $" -mapName {mapName}";
                // Each zone needs a UNIQUE cluster key. The cluster registers map servers by
                // {channelId}_{mapName} and rejects duplicates (UI_ERROR_MAP_EXISTED), so we give
                // each zone a distinct channelId (the zoneId). Without this, only one zone registers.
                zoneArgs += $" -channelId {zone.id}";
                zoneArgs += $" -mapPort {(DefaultBaseMapPort + i)}";
                zoneArgs += $" -publicAddress 127.0.0.1";
                // Map servers talk to the database server directly; without these they fall back to
                // serverConfig.json's databaseManagerPort and fail to connect when it differs.
                zoneArgs += $" -databaseManagerAddress {centralAddress}";
                zoneArgs += $" -databaseManagerPort {databasePort}";
                zoneArgs += $" -zoneX {zone.gridX}";
                zoneArgs += $" -zoneY {zone.gridY}";
                zoneArgs += $" -zoneId {zone.id}";

                LaunchProcess($"Zone_{zone.id}", zoneArgs.Trim());
                launchedZones++;
            }

            Debug.Log($"[ServerMesh] Launched cluster: {_runningProcesses.Count} processes ({launchedZones} zones)");
        }

        /// <summary>
        /// Parses the comma-separated zone-id filter. Empty/whitespace = launch all zones.
        /// </summary>
        private HashSet<string> ParseZonesToLaunch()
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(zonesToLaunchCsv))
                return set;
            foreach (string part in zonesToLaunchCsv.Split(','))
            {
                string id = part.Trim();
                if (id.Length > 0)
                    set.Add(id);
            }
            return set;
        }

        private void LaunchProcess(string label, string arguments)
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = executablePath,
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = batchMode,
                WorkingDirectory = Path.GetDirectoryName(executablePath) ?? ""
            };
            // Kit 1.5.1: in the environment, where the kit reads it and a command line does not show it
            startInfo.EnvironmentVariables[ServerMeshRigSecret.Env] = ServerMeshRigSecret.Value();

            try
            {
                Process proc = Process.Start(startInfo);
                if (proc != null)
                {
                    _runningProcesses.Add(proc);
                    Debug.Log($"[ServerMesh] Started {label}: {arguments}");
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[ServerMesh] Failed to start {label}: {ex.Message}");
            }
        }

        /// <summary>
        /// Stops all running server processes launched by this window.
        /// </summary>
        private void StopAll()
        {
            int killed = 0;
            for (int i = _runningProcesses.Count - 1; i >= 0; i--)
            {
                try
                {
                    if (_runningProcesses[i] != null && !_runningProcesses[i].HasExited)
                    {
                        _runningProcesses[i].Kill();
                        killed++;
                    }
                }
                catch (System.Exception ex)
                {
                    Debug.LogWarning($"[ServerMesh] Could not kill process: {ex.Message}");
                }
            }

            _runningProcesses.Clear();

            if (killed > 0)
                Debug.Log($"[ServerMesh] Stopped {killed} server processes.");
        }

        /// <summary>
        /// Generates a serverConfig JSON template for standalone deployment.
        /// </summary>
        private void GenerateConfigJson()
        {
            if (world == null || AssetCells().Count == 0)
            {
                EditorUtility.DisplayDialog("Error", "The world registry is not assigned (or has no layout for this map).", "OK");
                return;
            }

            var spawnMaps = new List<string>();
            for (int i = 0; i < AssetCells().Count; i++)
            {
                spawnMaps.Add(mapName);
            }

            var configObj = new
            {
                centralAddress = this.centralAddress,
                centralPort = this.centralPort,
                loginPort = this.loginPort,
                clusterPort = this.clusterPort,
                databaseManagerPort = this.databasePort,
                publicAddress = "127.0.0.1",
                mapSpawnPort = 6100,
                spawnExePath = "./Server.exe",
                spawnStartPort = DefaultBaseMapPort,
                spawnMaps = spawnMaps
            };

            string json = Newtonsoft.Json.JsonConvert.SerializeObject(configObj, Newtonsoft.Json.Formatting.Indented);

            // Also generate the per-zone launch commands as comments
            string fullContent = json + "\n\n// Per-zone launch commands:\n";
            for (int i = 0; i < AssetCells().Count; i++)
            {
                MeshCell zone = AssetCells()[i];
                fullContent += $"// Zone {zone.id}: -startMapServer -mapName {mapName} " +
                               $"-mapPort {(DefaultBaseMapPort + i)} -zoneX {zone.gridX} -zoneY {zone.gridY} -zoneId {zone.id}\n";
            }

            string outputPath = Path.Combine(Application.dataPath, "ServerMeshing", "TestMap", "Config", "serverConfig_meshtest.json");
            string dir = Path.GetDirectoryName(outputPath);
            if (!Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            File.WriteAllText(outputPath, json);
            AssetDatabase.Refresh();

            Debug.Log($"[ServerMesh] Config written to: {outputPath}");
            EditorUtility.DisplayDialog("Success", $"Config written to:\n{outputPath}", "OK");
        }

        /// <summary>
        /// Copies all launch commands to the clipboard for use in scripts or terminals.
        /// </summary>
        private void CopyLaunchCommands()
        {
            if (world == null || AssetCells().Count == 0)
            {
                EditorUtility.DisplayDialog("Error", "The world registry is not assigned (or has no layout for this map).", "OK");
                return;
            }

            string exe = string.IsNullOrEmpty(executablePath) ? "./Server.exe" : executablePath;
            string batchArg = batchMode ? "-batchmode -nographics " : "";
            var lines = new List<string>();

            lines.Add("@echo off");
            lines.Add("REM === Server Mesh Test Cluster Launch Script ===");
            lines.Add("");
            // Kit 1.5.1: every server needs the deployment's shared secret in its environment. The script reads the
            // rig's from its file rather than carrying it (a clipboard and a pasted script travel).
            ServerMeshRigSecret.Value();
            lines.Add("REM Every server needs the same serverSecret (16+ characters) in its environment");
            lines.Add($"if not defined {ServerMeshRigSecret.Env} set /p {ServerMeshRigSecret.Env}=<\"{ServerMeshRigSecret.FilePath}\"");
            lines.Add("");

            // Central + Login + DB
            lines.Add("REM Central + Login + Database Server");
            lines.Add($"start \"Central\" \"{exe}\" {batchArg}-startCentralServer -startLoginServer -startDatabaseServer " +
                      $"-centralPort {centralPort} -loginPort {loginPort} -clusterPort {clusterPort} -databaseManagerPort {databasePort}");
            lines.Add("");
            lines.Add("timeout /t 3 >nul");
            lines.Add("");

            // Zone servers (filtered by zonesToLaunchCsv; empty = all)
            HashSet<string> zoneFilter = ParseZonesToLaunch();
            int launchedZones = 0;
            lines.Add("REM Map Servers");
            for (int i = 0; i < AssetCells().Count; i++)
            {
                MeshCell zone = AssetCells()[i];
                if (zoneFilter.Count > 0 && !zoneFilter.Contains(zone.id))
                    continue;

                // -channelId gives each zone a unique cluster key ({channelId}_{mapName}).
                lines.Add($"start \"Zone_{zone.id}\" \"{exe}\" {batchArg}-startMapServer " +
                          $"-centralAddress {centralAddress} -clusterPort {clusterPort} " +
                          $"-mapName {mapName} -channelId {zone.id} -mapPort {(DefaultBaseMapPort + i)} " +
                          $"-publicAddress 127.0.0.1 " +
                          $"-databaseManagerAddress {centralAddress} -databaseManagerPort {databasePort} " +
                          $"-zoneX {zone.gridX} -zoneY {zone.gridY} -zoneId {zone.id}");
                launchedZones++;
            }

            lines.Add("");
            lines.Add($"echo {launchedZones} zone servers launched.");
            lines.Add("pause");

            string script = string.Join("\n", lines);
            EditorGUIUtility.systemCopyBuffer = script;

            Debug.Log("[ServerMesh] Launch script copied to clipboard.");
            EditorUtility.DisplayDialog("Copied", "Launch script (.bat) copied to clipboard.", "OK");
        }

        /// <summary>The map's cells as the asset cuts them: a dynamic cell is started by the central's layout coordinator, never from here.</summary>
        private List<MeshCell> AssetCells()
        {
            List<MeshCell> cells = new List<MeshCell>();
            if (world == null)
                return cells;
            foreach (MeshCell cell in world.CellsOf(mapName))
            {
                if (!cell.isDynamic)
                    cells.Add(cell);
            }
            return cells;
        }

        private void OnDestroy()
        {
            // Don't kill processes on window close - they persist intentionally.
            // User must explicitly click "Stop All Servers".
        }
    }
}
