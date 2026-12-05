# Changelog

What changed in each release of Open MMORPG, newest first. To update, use
**Tools > Open MMORPG > Update > Check for Updates**, or import the new package over your project.

## 1.6.9 (2026-12-04)

Includes everything from 1.6.0 to 1.6.8. The 1.6.8 release was withdrawn to add this changelog,
and 1.6.9 is the same kit with it. Rebuild your servers and clients. On HDRP, reinstall the HDRP
content from **Tools > Open MMORPG > Install > Render Pipeline Content**: several HDRP scripts and
the `01Home-Singleplayer` scene changed.

**Unity 6.0 LTS is now the oldest supported version** (it was 6000.3). The kit's own code compiles
with no errors and no obsolete or analyzer warnings from Unity 6.0 to 6.7, and on Unity 7.0 alpha,
under URP and HDRP.

- **Saves have a new format.** Singleplayer and LAN games save with the kit's own network
  serialisers instead of `BinaryFormatter`, which Unity 7 doesn't have. A save goes through a
  temporary file, so a crash mid-save keeps the old one, and a save from a build with other
  serialisation defines is refused with a message instead of misread. Unity 6 still reads old
  saves and converts them at the next save. Unity 7 skips them with a warning. Older versions of
  the kit can't read the new saves.
- **The project settings archive changed.** `DynamicsManager.asset` is re-saved in a format Unity
  6.7 reads without a warning, and `ProjectSettings.asset` no longer has Android Round and Legacy
  icons, which 6.7 doesn't support. Importing the archive again is optional, and it replaces the
  files you tick.

Newer Unity versions:

- **Unity 7 compiles the kit.** Besides the saves, the server-only database code is kept out of
  Unity, and LiteNetLib's upstream project file moved to `Upstream~`, so Unity 7 no longer builds
  it. If a project was opened in Unity 7 with an earlier version, delete
  `Assets/OpenMMORPG/ThirdParty/LiteNetLibManager/Plugins/LiteNetLib/obj`.
- **Statics on Unity 6.7.** Every kit type with static fields is marked `[AutoStaticsCleanup]` or
  `[NoAutoStaticsCleanup]`, so Play mode works with domain reload off, 6.7's default for new
  projects, and the UAL0010 and UAL0013 warnings are gone. Editors before 6.5 get stand-ins that
  do nothing. The bundled UniTask, ZString and LiteNetLib keep their statics.
- **No import warnings from the kit's files** from Unity 6.4 to 7.0:
  - 84 demo models used Unity's legacy external materials, which logged hundreds of warnings. They
    now remap the same materials.
  - The two prop shaders say `FallBack Off`. A shader with both `UsePass` and a fallback warns on
    import.
  - Five xNode textures and `OwningCharacterAudioListener.prefab` are re-saved in a newer format.
  - ZString's nullable and ref-safety warnings on Unity 7 are switched off in its `csc.rsp`.
- **Unity's analyzer warnings** from 6.5 on are cleared from the kit's code. Checks for
  `UNITY_EDITOR || DEVELOPMENT_BUILD` are now `DEBUG`.
- **Demo builds on 6.7** no longer warn about Read/Write or pre-baked collision. The demo's
  collider, skinned and terrain detail meshes and its detail textures are readable, and its
  collider models pre-bake triangle collision. Clients using the demo models keep about 20 MB more
  mesh data in memory. Servers keep what they did.
- **Import Project Settings keeps the render pipeline.** On Unity 7 the archive's Quality levels
  left a new URP project on the Built-in pipeline, and a demo server build then listed billions of
  shader variants. The import now makes the project's pipeline the Graphics default when that
  happens, and the Welcome window offers the demo's pipeline when URP is installed but unused.
- **Build Demo Map Server** checks for a render pipeline first, and a cancelled or failed build no
  longer starts a second one.
- **The Render Pipeline Content window** recognises the URP content after Unity 6.7 or 7 upgrades
  its materials. It used to open by itself and say the content wasn't installed.
- **A UI shown before its `Awake` stays shown.** Unity 7 runs `Awake` in another order, and the
  singleplayer home screen came up empty.
- On Unity 7 the editor no longer accepts self-signed certificates for `wss://`.

Demo:

- **A title screen** opens both home scenes, with Play, Settings and Quit. Quit is hidden in web
  builds. The Exit buttons on the server list, register and character list screens are now Back
  buttons that return to the title.
- **The kit offers to add the demo's scenes to the scene list Play uses**: from the Welcome
  window, when Play is pressed in a demo scene, and from
  **Tools > Open MMORPG > Demo > Add Demo Scenes to Scene List**. Before, playing
  `00Init-Singleplayer` in a new project stopped with "couldn't be loaded". A scene that won't load
  is now logged instead of throwing.
- **Missing tags and layers are reported** in the Welcome window, when Play is pressed in a demo
  scene, and after the settings import. Before, Play logged hundreds of "Tag: ... is not defined"
  errors.
- **The Shadows setting works** under URP and HDRP. It set `QualitySettings.shadows`, which only
  the Built-in pipeline reads. On Unity 7, URP's shadow distance and cascades are set through a
  `ShadowsVolumeOverride`.
- `00Init` no longer logs a false "did not prove that it has this deployment's `serverSecret`"
  error at start. Requests to the database now wait for the proof.
- Chat history keeps recording after a game is left or the client disconnects.
- The Kit Updater announces and selects only official releases, not pre-releases.

For custom code:

- `ShadowsSetting` has its own enum in place of `ShadowQuality`, with the same values.
- `UIMinimapRenderer._markersPool` is keyed by `RectTransform`.
- `ClientConfig` is `[Serializable]`, so a `ClientConfigData` asset can hold a config.

## 1.5.3 (2026-12-01)

Rebuild your servers and clients. Project settings, the demo and the HDRP content are unchanged.

Most of these are memory that grew for as long as a server ran. They were found by running the demo
servers for hours under bot clients.

- **Guild storage works after its first use.** Nothing released the database's reservation of a
  guild's storage, so every later request for it was refused. The map server asked again at once,
  for ever, and kept each request in memory. Each update now releases the storage, and one that
  stays reserved is refused after 30 tries with the "another guild member is using the storage"
  message.
- **The database cache forgets what nobody uses.** A character, an account's list of characters or
  a player's storage that nothing reads or writes for `cacheIdleSeconds` is removed, and read from
  the database again when it is asked for. The default is 1800 seconds, and `0` keeps everything.
  It is a field on the Database Network Manager, a `serverConfig.json` key and the
  `-cacheIdleSeconds` argument. The database web API has `CacheIdleSeconds` in `appsettings.json`.
- **Map servers forget what nobody in the map uses.** A player's storage goes when they leave. A
  guild's storage goes when none of its members is in the map. A party or guild goes when nobody in
  the map belongs to it, where before it was reloaded every few minutes until the server stopped.
  Each is loaded again when it is needed. Opening a guild's storage now reads it from the database
  first, so the first open in a map shows what is in it.
- **Action animations** no longer leave a playable in the character's animation graph for every
  attack, skill or hit. This was on the server and on every client that could see the character.
- Material copies made for body parts are destroyed with the model.
- Servers let go of the following when they are no longer needed:
  - the hit validations and damage records of attackers that have left
  - chat flood stats that no longer matter
  - day-old "last online" marks
  - the last attacker held by a pooled missile or damage area
- The grid interest manager no longer loses its native result lists when a pass throws or runs twice
  before `LateUpdate`.
- A user could stay marked as logged in with no connection. This happened when a second user signed
  in on the same connection, or a login finished after its connection closed. Connection ids are
  reused, so that user's next login could kick another player.
- A kept character whose player came back and left again while it was loading is despawned. Before,
  it stayed in the map with no owner.
- Characters on another map server are marked as online. They were marked under their user id,
  which nothing looks up.
- Taking an item from a storage slot that does not exist is refused with "invalid item index", not
  an internal server error.
- A player entering a map no longer loses their party or guild there when its cache runs out during
  the entry.

For custom server code:

- A map server no longer keeps every player's and guild's storage, so load a storage before you read
  it, as the kit's storage handlers do. One that is not loaded reads as empty, and writing it back
  would empty it.
- Reading a guild's storage with `GetStorageItemsAsync` reserves it. Writing it back with
  `UpdateStorageItemsAsync` and `DeleteStorageReservation` set releases it.
- A party or guild nobody in the map belongs to is not in `ServerPartyHandlers` or
  `ServerGuildHandlers` until a member enters.

## 1.5.2 (2026-11-28)

Rebuild your servers. Project settings and the HDRP content are unchanged.

- **Faster logins.** Since 1.5.1 a password was hashed with 210,000 rounds of PBKDF2 on the
  server loop, almost four seconds a login on a Unity server. The rounds are now a setting,
  `passwordHashIterations`, 1,000 unless you set it: a field on the Database Network Manager, a
  `serverConfig.json` key and the `-passwordHashIterations` argument.
- Each password hash stores its own rounds, so every account keeps working whatever the setting.
  Accounts hashed by 1.5.0 or 1.5.1 are re-hashed at their next login.
- A connection refused because its address already has too many open gets the "too many requests"
  error instead of a silent disconnect.

## 1.5.1 (2026-11-23)

Rebuild your servers and clients. On HDRP, reinstall the HDRP content: the `00Init` scene changed.

- **Security audit fixes**, for all nine high-severity findings:
  - A client could mark its own chat message as sent by the server to run GM commands, or post
    as another player.
  - Item and gold duplication is closed in vending, storage moves, the bank, mail and item drops.
  - Passwords are stored with PBKDF2 and a random salt per account instead of unsalted MD5.
    Existing accounts still log in and are upgraded when they do.
  - Builds validate TLS certificates. Only the editor still accepts any certificate, so a
    self-signed one no longer passes in a build.
- **Server secret.** One `serverSecret` per deployment protects the cluster and database ports.
  With a secret set, servers register with an HMAC and the database answers only connections that
  proved it. Without one, those ports answer connections from the same machine only, so servers
  on more than one machine must all be given the same secret (`-serverSecret`, an environment
  variable or `Config/serverConfig.json`).
- **Login flood protection.** The login server limits connections per address, requests per
  connection, login and registration attempts, and characters per account. Each limit is a field
  under Flood Protection on the Login Network Manager, a `serverConfig.json` key and an argument;
  `0` turns one off.
- **Server logs.** `BufferedServerLogHandlers` implements the server log hooks for combat,
  economy, social and session events, written to a file per group. It is set up in the demo's
  `00Init` scene.
- A custom `IDatabaseUserLogin` needs the new `NeedsRehash` method.
- Teleports and dashes on Simple and 2D movement reach every player.
- Raycast tracers play at full range on a miss.
- Zoom overrides are removed when a zoom is force-ended.
- A destroyed vehicle counts as no vehicle.
- Requirement lists show owned and required amounts.

## 1.5.0 (2026-11-23)

Tagged without a package. Everything it was meant to carry is in 1.5.1.

## 1.4.2 (2026-11-16)

- Asset Store validator fixes in the demo. Nothing looks different.
  - The sky shader is tagged for URP, and the crypt's sky uses it in place of Unity's built-in
    cubemap skybox.
  - The unused Built-in pipeline projector shader is removed.
  - The 64 collision meshes import no materials.
  - The three iron vein rock prefabs have zero root transforms.

## 1.4.1 (2026-11-16)

- **Root motion works in the demo**, for players and monsters. A player's Animator sits on the
  entity, where the kit's root motion hook expects it, and monsters get `NavMeshRootMotion`, which
  honours the per-animation root motion flag and keeps them on the nav mesh. Root rotation is
  still not applied.
- Corrections to the demo's credits.

## 1.4.0 (2026-11-16)

Rebuild your servers. If your own scripts or addons use the kit's UI or utility types from
outside the `MultiplayerARPG` namespace, add `using MultiplayerARPG;`.

- **Exploit fixes:**
  - Hit validation: a client could fake its distance to hit someone from across the map, or claim
    extra weapon spread to land up to 255 hits. The server checks both.
  - No more looting or interacting through walls.
  - A negative gold exploit in vending is closed, with more checks on each sale.
  - A player could accept their own trade or duel request and force it on someone else.
- Gear in every weapon set counts toward a character's total weight.
  `countSocketsWeightIntoTotal` on the GameInstance adds socketed items too (off by default).
- Every kit script's types live in a namespace. The UI and utility types that were global
  (`UIBase`, `UIList`, `GenericUtils` and about 40 more) are in `MultiplayerARPG`.
- Every demo model and skin has a prefab: 81 new ones, in each art pack's `Prefabs` folder.
- **Add-on Manager:** the addon list and the selected addon's details sit side by side. An install
  stays tied to the addon it started with, and a failed download no longer leaves Install and
  Delete disabled.
- The demo's title uses the code-drawn logo.

## 1.3.0 (2026-10-30)

- **`LiteNetLibManager.MigrateClient(address, port)`** reconnects a running client to another
  server while the game keeps going. The objects on the client's screen are adopted by the new
  server's spawns of the same objects instead of being destroyed and created again. Nothing
  changes for a game that doesn't call it.
- The PostgreSQL backend defaults to a database named `mmorpgtemplate`, the same as MySQL,
  instead of `mmorpg_kit`. With `pgDbName` unset, set it to `mmorpg_kit` or rename your database
  before you rebuild your servers.

## 1.2.1 (2026-10-29)

- The singleplayer scenes have proper lights and cameras on HDRP.
- The updater works in HDRP projects.
- A login server started without the central server can send players to maps again.
- Character saves that are not due yet no longer use up a tick's share of saves.

## 1.2.0 (2026-10-29)

Rebuild your servers and clients: the position format changed, so all of them must run the same
build. Players have to log in again, because older login tokens no longer validate.

- **Singleplayer demo.** Open `Demo/Scenes/00Init-Singleplayer` and press Play to play the island
  locally, with no map server to build. The MMO flow from `00Init` is unchanged.
- **Update in place.** Tools > Open MMORPG > Update > Check for Updates downloads only the files
  that changed since your release. It never overwrites a kit file you edited without asking, and
  it backs everything up first. Changes Since Install lists what you have edited, moved or
  deleted. The daily release check is off until you turn it on, and the updater never adds or
  removes packages.
- **Unit test suite**, over 1,100 tests, with fixes for the bugs it found:
  - Items lost or duplicated when stacks ran out, when refining or socketing, or when selling
    from a second weapon set.
  - A shop price overflow that let huge orders cost almost nothing.
  - Repair prices that ignored how worn the item was.
  - Guessable login tokens: they now use random bytes.
  - Saves that ignored the minimum save interval, or brought a deleted character back.
- **Position quantization** is on and has no world-edge limit, so any map size, negative
  coordinates and any height work. Distant entities send position updates in as few as 7 bytes,
  down from 12.
- The Render Pipeline Content window lists the packages a project no longer needs and never
  removes them itself.

## 1.1.4 (2026-10-26)

- Players are no longer locked out after a map server crashes. When a map server disconnects,
  the cluster server tells the others to drop its players from their online lists.
- `MapNetworkManager.BuildingPersistenceChannelId` can be overridden so that several processes
  serving one channel's map share the same buildings.

## 1.1.3 (2026-10-13)

- **Characters no longer lose progress between sessions.** A character save that arrived while
  another was waiting replaced it, so level, experience, gold and position could be left at an
  older value. Waiting saves now combine. Saves still queued when you stop Play in the editor are
  written instead of dropped.
- The Render Pipeline Content window has a Don't ask again button. Not now, or closing the
  window, keeps it shut until Unity restarts.

## 1.1.2 (2026-10-09)

- Shop signs and trim props are no longer dark at night. On URP they are lit by torches and
  lamps. On HDRP a sign's face gets a small glow of its own, tuned by Sign Glow on the sign
  material (0 turns it off).

## 1.1.1 (2026-10-09)

- The shop sign symbols in the HDRP version of the demo are dark paint on the boards again.
- Village NPCs turn to face whoever is talking to them, then return to where they were looking.

## 1.1.0 (2026-10-09)

- **HDRP.** The kit still imports as URP. In an HDRP project the Render Pipeline Content window
  opens by itself and installs the HDRP version of the demo's materials, shaders, scenes, lights
  and cameras, backing up anything you had edited. Tools > Open MMORPG > Install > Render Pipeline
  Content reopens it.

## 1.0.0 (2026-10-08)

- First release: the kit with the demo island.
