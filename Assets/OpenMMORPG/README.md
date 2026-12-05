# Open MMORPG: A free, community-maintained Unity MMO framework

![image](Resources/OpenMMORPG.png)

**Open MMORPG** is an opinonated community-maintained distribution of MMORPG Kit. After the original asset was removed from the Unity Asset Store, Ittipon Teerapruettikulchai (insthync) open sourced his work. **Open MMORPG** exists to preserve, improve, and evolve this foundation, and will continue to pull improvements and fixes from his core repos into this distribution where it makes sense.

### The Three S's Guiding Principle

Every change, fix, or removal in Open MMORPG is evaluated against these core goals:

- **Scalability**: Can the system handle hundreds or thousands of concurrent players?
- **Stability**: Does it reduce bugs, crashes, edge cases, and unexpected behavior?
- **Security**: Does it harden the codebase against exploits, cheating, and data leaks?

**No other feature requests or enhancements** are considered unless they demonstrably advance one or more of these three goals. In fact, non-essential or problematic features may be **removed** or **moved to addons** if doing so improves any of the three S's.

## What's Included

### Addon Manager
Addon Manager is an in-editor interface that allows the community and team to modularize functionality.

- Former "core" features that were too niche, experimental, or optional can be extracted into addons.
- Addons are discovered, installed, and updated directly inside Unity, similar to a private Unity Package Manager.
- This keeps the **core distribution lean**, focused, and easier to maintain long-term.

### Login Manager
Login Manager is a clean separation of login/authentication logic from the central game servers.

- Improved scalability: Concurrent login limit prevents the login server from being overwhelmed during spikes. The dedicated login server + cluster client allows independent scaling of auth traffic away from game logic.

### Sharded DatabaseNetworkManager
Added lanes, queueing, deferred/throttled saves, and a working in-memory cache.

- Improved scalability: Vastly improved horizontal/concurrency scaling with sharded lanes + locks + ConcurrentDictionary support higher player counts and multi-threaded server ops without contention or overload. Limits (e.g., max saves/proceed) provide predictable load.

### Cell-Based Position Quantization
Cell-based position quantization dramatically improves network efficiency for entity movement.

- Improved scalability: Lower network traffic supports more concurrent players, higher update rates, and denser entity populations.
- LOD based compression: Close entities (the ones the player actually interacts with) keep high-precision modes, while distant entities (the majority in large MMO worlds) send position data in as little as 7 bytes, against 12 for raw floats.

**World Size:** The world is cut into cubic cells (128 m by default) that start at the world origin and have no edge. Each position carries its cell as three signed packed integers, one byte each within about 15 km of the origin, so maps of any size, negative coordinates and any height work.

**Compatibility:** Quantization is on by default (`isDisabled` in `DefaultGridManagerComponent`), and every server and client must run the same build. The 2D and simple movement types keep sending their own formats, because their clients can't read quantized states.

### Jobs Movement Pipeline
All entity movement data processing converted from monothreaded per-entity updates to Unity Jobs + Burst parallel processing.

- Improved scalability: Combined with vector quantization and packed serialization, network payloads shrink dramatically, improving both server tick rate and bandwidth usage.

## Quick Start

Open MMORPG targets **Unity 6000.0** (Unity 6 LTS) or newer and runs on the **Universal Render Pipeline (URP)** or the **High Definition Render Pipeline (HDRP)**. The kit's code is the same for both; the demo's materials, shaders, scenes, lights and cameras are not, so the kit carries both versions and installs the one that matches your project (see **Choose your render pipeline** below). Importing the kit adds URP and the other Unity packages it needs so that it compiles before anything is chosen.

1. **Import the kit**

Get Open MMORPG from the Unity Asset Store and import it from Window → **Package Manager** → My Assets, or download `OpenMMORPG.unitypackage` from the [latest release](https://github.com/open-mmorpg/OpenMMORPG/releases/latest) and import it via Assets → Import Package → **Custom Package**. Either way the kit lands in `Assets/OpenMMORPG`.

2. **Import the project settings**

Run Tools → Open MMORPG → Install → **Import Project Settings**. It lists exactly which files it replaces before doing anything:

 - ProjectSettings/DynamicsManager.asset
 - ProjectSettings/InputManager.asset
 - ProjectSettings/ProjectSettings.asset
 - ProjectSettings/QualitySettings.asset
 - ProjectSettings/TagManager.asset
 - ProjectSettings/TimeManager.asset

`TagManager.asset` holds the tags the kit gives the entities it spawns (PlayerTag, MonsterTag, NpcTag, ItemDropTag, BuildingTag, HarvestableTag and VehicleTag) and the names of its layers (6 and 8 to 20). Without the tags, Play fills the console with errors such as "Tag: HarvestableTag is not defined.", hundreds of them in the first few seconds. So the kit checks for them: the Welcome window says beside its first step whether they are there, and pressing Play in a demo scene while any are missing offers to run the import (**Import Settings**, **Cancel** or **Play Anyway**). Unity's import window lists the files again, and the import finishes after it closes; the console then says whether anything is still missing. Unity 7 also warns that it can't verify the package because it has no signature. That is expected, and the import still works. The archive's Quality levels name no render pipeline asset, so that they suit URP and HDRP alike. Unity 7's URP template sets its pipeline only on its Quality levels, so the import would leave such a project on the Built-in Render Pipeline. Instead it makes the pipeline the project was using its default (Project Settings → Graphics), and says so in the console. Renaming one of the kit's layers afterwards is fine, since the kit uses layers by number, but a layer with no name counts as missing: Unity's layer menus leave it out, and the building placement check finds colliders by their layer's name.

3. **Choose your render pipeline**

The kit's demo content ships as URP. If the project renders with URP there is nothing to do. If it renders with HDRP, a **Render Pipeline Content** window opens by itself after the import; press **Install HDRP content**. It replaces the demo's pipeline-specific files (shaders, materials, scenes, prefabs with lights or cameras, and a few scripts) with their HDRP versions and removes the URP-only ones, after copying any of those files you had edited to `OpenMMORPG_PipelineBackups` beside `Assets`. Afterwards it lists the URP packages the import added, which HDRP does not need, each with an **Open Package Manager** button; remove them there if you want to (the kit never adds or removes packages itself). Tools → Open MMORPG → Install → **Render Pipeline Content** brings the window back, to check what is installed or to switch pipelines later. If your project does not use the demo, press **Don't ask again** and the window stops opening by itself in that project; **Not now**, or closing it, only puts it off until Unity next starts.

After installation, browse available addons via the Addon Manager window (Tools → Open MMORPG → Develop → **Addon Manager**). Have fun building!

## Running the demo

The kit ships with a demo in `Assets/OpenMMORPG/Demo`: a small island with a village, three enemy families, a rideable horse and a dungeon, running on the kit's MMO servers. A **Welcome** window walks through these steps the first time the project opens, and Tools → Open MMORPG → Demo → **Welcome** brings it back.

1. **Import the project settings**, as in Quick Start.
2. **Use the demo's render settings.**
   - **URP.** The demo is lit for its own URP asset, `Demo/Settings/DemoURP`, and the sea needs the depth and opaque textures it turns on. Press **Use Demo Render Pipeline** in the Welcome window: it sets that as the default and gives the lower half of your Quality levels the lighter `DemoURP_Low` (no ambient occlusion, two shadow cascades, hard shadows), so the Quality setting does something on a slower machine. Or set `DemoURP` yourself under Project Settings → Graphics → Default Render Pipeline. The window offers the same button when the project has URP but no pipeline asset at all, and so renders with the Built-in Render Pipeline. A project set up on Unity 7 with an earlier version of the kit can be in that state.
   - **HDRP.** Install the HDRP content first (Quick Start, step 3). The demo needs nothing special of your HDRP asset, which is left alone: the sky, fog, exposure and sun shadows are Volumes in the scenes, and the lights are in physical units. The Welcome window offers to turn on dynamic resolution, which the Resolution Scaling graphics setting uses.
3. **Build the map server.** In the MMO flow each map is hosted by a separate process that the map spawner launches, and that process is a build of this project. Until it exists, Play gets as far as character select and stops there, with nowhere to enter.
   - Install **Windows Dedicated Server Build Support** for your editor from the Unity Hub (Installs → Add modules).
   - Open File → **Build Profiles**, select **Demo Map Server** (under `Demo/Build Profiles`), press **Switch Profile**, then **Build**, and save it as `builds/OpenMMORPG.exe` in the project folder, beside `Assets`.
   - Switch back to **Demo Client** afterwards. While the server profile is active the editor compiles as a server, and Play does not work.
   - Rebuild it whenever you change a scene, an entity or any game data the server uses. A client that disagrees with a stale server is turned away when it tries to enter the map.
   - The build needs a render pipeline asset, though the server draws nothing. Without one, Unity can't use the pipeline's settings to skip shader variants. Listing every variant of URP's terrain shader then takes Unity 7 hours and tens of gigabytes of memory. So the Welcome window's **Build Demo Map Server** button and Tools → Open MMORPG → Build → **Build Demo Map Server** stop and offer the demo's URP asset if any Quality level has no pipeline and there is no default. Cancelling that build doesn't start another one.
4. **Play.**
   - **Put the demo's scenes in the scene list.** The demo moves between its scenes by name, and Unity only loads a scene by name when it is in the scene list of the active build profile, or in the shared scene list that platform profiles use. A new project's list holds only its template's `SampleScene`, so Play would stop at the first scene change with "Scene '01Home-Singleplayer' couldn't be loaded". The Welcome window's **Open 00Init** and **Open 00Init-Singleplayer** buttons offer to add the demo's six scenes to the end of the list, and so does pressing Play in a demo scene while any are missing. Tools → Open MMORPG → Demo → **Add Demo Scenes to Scene List** does the same. Nothing else in the list changes. To do it yourself, add the scenes the **Demo Client** profile lists under File → Build Profiles → Scene List, or switch to the Demo Client profile, which has them.
   - Open `Demo/Scenes/00Init` and press Play. The editor runs the login, central, database (SQLite) and map spawn servers and opens on the title screen; press **Play** for the server list, then register an account, create a character and start.
   - Or open `Demo/Scenes/00Init-Singleplayer` to play locally in singleplayer mode (`00Init-Singleplayer` → `01Home-Singleplayer` → `DemoMap`) without building the map server. Its title screen's **Play** goes straight to the character list.

The map server build is Windows only, because the spawner launches `OpenMMORPG.exe`. On other platforms, change the spawn path on `MMOServerInstance` in `00Init` to your own server build.

`Demo/README.md` describes how the demo is put together, and `Demo/CREDITS.md` lists where every asset comes from.

## Hosting servers without Unity (optional)

Only map servers need a Unity build. The database, central, login and map spawn servers can also run as one small .NET 10 program, and the database can run as a web API. Both are built from the kit's own `Server/`, `Database/` and `SharedData/` code, so they behave like the Unity servers. They are useful on a VPS or another machine without Unity, when you want PostgreSQL (which only these hosts support), or when a website or tool needs the database. For making the game and testing it in the editor, the Unity servers above are all you need.

The hosts live in [`Hosts~`](Hosts~/README.md), which Unity ignores. The Asset Store package and the release `.unitypackage` leave that folder out, so take it from this repository, at the release that matches your kit. [Running Servers Without Unity](https://open-mmorpg.github.io/documentation/mmo/servers-without-unity/) in the documentation walks through setting them up.

## Deploying servers

A game runs as several server processes. Players connect to two kinds of them. The others talk only to each other, and nothing outside your own servers should be able to reach them. The ports below are the demo's defaults; yours are whatever your `MMOServerInstance` prefab, `Config/serverConfig.json` or command line set.

| Server | Default port | Open it to players? |
|---|---|---|
| Login | 7500 | Yes |
| Map servers | 8000 and up, one port per running map | Yes |
| Central | 7000 | No |
| Central's cluster port, where the other servers register | 6010 | **Never** |
| Database | 6100 | **Never** |
| Map spawn | 6001 | No |
| Database web API (.NET host) | 5757 | **Never** |

Whoever can use the cluster port can kick players and start map servers, and whoever can use the database port or the web API can read and change every account. Two things keep them closed:

1. **A firewall, first.** Allow the login and map ports from the internet and nothing else. Traffic between your server machines is not encrypted, so keep it on a private network or a VPN.
2. **The server secret, second.** Give every server process of your deployment the same `serverSecret`: in `Config/serverConfig.json`, in an environment variable named `serverSecret`, or with `-serverSecret <value>` (a command line can be read by other users of the machine, so prefer the first two). The central and database servers then serve only peers that prove they have it. Use a long random value of at least 16 characters, for example the output of `openssl rand -hex 32`. Map servers that a map spawn server starts get it from the spawner.

A server outside the editor **does not start** without a `serverSecret`, or with one shorter than 16 characters, and says why in its log. A secret is needed even when every server runs on one machine: an address cannot show that a peer is one of yours (a forwarder on the machine makes every outside peer look local), and a short secret could be guessed from one captured proof. Every server must be restarted to set or change it. Servers on different machines must keep their clocks within a minute of each other, which any synchronised clock does.

A proof can be used once: a server refuses a copy of one it already accepted, so a captured proof is no use to someone listening on the network. That does not stop someone who also blocks the original, and it does not encrypt anything, so keep traffic between server machines on a private network.

In the editor there is nothing to set up. Each time you press Play the editor makes a random secret for that session and gives it to the map servers it spawns, so only they can join its servers. `MMOServerInstance` has a **Server Secret** field for the case where a server you start yourself (another build, another editor, the .NET host) has to join the editor's servers: set the same value on both. The field is not in builds. It is saved in the project, so do not put a real deployment's secret in it.

Two more defaults to change before going public. A server says so in its log at start while they are unchanged:

- **`connectKey`** on your network managers' transport factory is `SampleConnectKey` in every copy of the kit. It ships inside your client build, so it is not a secret. It only turns away clients that were not built from your project. Change it in your project so that your server and client builds get the same one.
- **The database web API's `ApiSecretKey`** (and `dbSecretKey` on the servers that use it) is `secret`. Change it, and put the API behind TLS.

## Updating Open MMORPG

Tools → Open MMORPG → Update → **Check for Updates** updates the kit in place. It downloads only the files that changed since the release you installed, and it never overwrites a kit file you have edited without asking: those are listed with an **Overwrite** box, unticked, and the summary afterwards lists what was kept and links to the upstream changes. Files you deleted stay deleted, nothing is added inside a kit folder you deleted, and files you moved are updated where you put them. Everything the update changes is backed up to `OpenMMORPGBackups` beside `Assets` first, and if the result does not compile it offers to restore the backup; the window can restore the last update at any time. A project switched to the HDRP content counts that content as the kit's own: its HDRP files are not listed as your edits, and they are updated to the new release's HDRP versions, never to its URP ones.

If a release needs a newer version of a Unity package, the window lists it with a button to Package Manager; the updater never adds, upgrades or removes packages itself, and updates once you have.

The kit can also check for new releases by itself: the Check for Updates window asks once, and nothing is checked until you say yes. If you do, then once a day at most, when the editor starts, it asks GitHub's public release list whether a newer version is out, and if one is, says so in the Console and ticks **Check for Updates** in the menu. It never opens a window or downloads anything by itself, and sends nothing about you or your project. **Check for a new release once a day** at the foot of the window changes your answer.

Tools → Open MMORPG → Update → **Changes Since Install** lists the kit files you have edited, moved or deleted since the release you installed. Both compare the kit with the record each release carries in `Tools/Install/KitManifest.json`. A kit installed from a release made before that record existed has none: import the newer version the same way you installed it, from the Asset Store or a GitHub release, once, which overwrites every kit file it ships. In a git checkout of the kit, use git instead.

Re-run **Import Project Settings** only if the release notes say the settings changed.

## Developing Open MMORPG

The kit lives directly in your project's `Assets` folder, so you can work on it in place. Delete the imported `Assets/OpenMMORPG` directory and clone this repository in its place:

```sh
git clone https://github.com/open-mmorpg/OpenMMORPG.git Assets/OpenMMORPG
```

The clone checks out `master`, which carries everything merged since the last release. To match a released version instead, check out its tag (`git checkout v1.4.2`, say).

See [CONTRIBUTING.md](CONTRIBUTING.md) for the branch model and how the kit is assembled from its source repositories.

## License

The copy of Open MMORPG distributed through the Unity Asset Store is covered by the [Asset Store End User License Agreement](https://unity.com/legal/as-terms). The licence of the source repository is in its `LICENSE` file on [GitHub](https://github.com/open-mmorpg/OpenMMORPG). [Third-Party Notices.txt](Third-Party%20Notices.txt) lists every third-party component bundled with the kit, with its licence, and [Demo/CREDITS.md](Demo/CREDITS.md) credits the demo's art, animation, sound and music.

## Community & Support

Join our [Discord community](https://discord.gg/Czgrg4YGgq) for support, questions, and discussion with other developers and contributors.

## Thanks

Huge thanks to Ittipon Teerapruettikulchai for open sourcing the original kit, and to the MmoKitCE team at [Denarii Games](https://github.com/denariigames) for preserving and hardening it, and for blessing this continuation. Special thanks to the entire community of former customers and new developers who continue to keep this ecosystem alive.

