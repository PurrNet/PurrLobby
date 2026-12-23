# PurrLobby

A drop-in lobby and matchmaking front-end for [PurrNet](https://purrnet.dev/).

PurrLobby gives you the multiplayer menu flow most games need: create a lobby,
share a code, browse open lobbies when the selected backend supports it, chat,
ready up, matchmake, and move everyone into a game scene together. The UI is
already built. You choose a backend, assign your game scene, and customize the
prefabs as needed.

## Documentation

Full documentation lives at [purrnet.dev/docs](https://purrnet.dev/docs). This
README is a quick overview; the docs cover setup, providers, and customization
in depth.

## Requirements

- Unity `2022.3` or newer.
- [PurrNet](https://github.com/PurrNet/PurrNet).
- PurrServices when using the PurrNet Services lobby provider; version 1.3.0+
  for service matchmaking.
- Optional provider packages:
  - [Steamworks.NET](https://github.com/rlabrecque/Steamworks.NET) for Steam
    providers.
  - [Nakama Unity](https://github.com/heroiclabs/nakama-unity) for Nakama
    providers.

Provider code is compiled out when its SDK is absent, so you only need the
packages for the backends you actually use.

## Installing

Install through the PurrNet package manager: open **Tools > PurrNet > PurrNet
Packages** (`Ctrl+Shift+Alt+P`), find **PurrLobby** in the list, and install.
The version dropdown lets you pick a release or dev build.

The package page is at
[purrnet.dev/packages/purrlobby](https://purrnet.dev/packages/purrlobby).

For local development, clone the repository and open it with a supported Unity
version. The checked-in `Packages/manifest.json` points at the dependency
versions used by the sample project.

## Updating

> **Updating replaces the contents of the package.** Any edits you have made to
> the shipped prefabs, scenes, materials, or scripts are overwritten.

Two ways to keep your customizations:

- **Deselect your files during import.** PurrLobby imports into
  `Assets/PurrLobby`, so updating opens Unity's interactive import window.
  Uncheck anything you have modified to keep your version and take the rest of
  the update.
- **Duplicate before you edit.** Copy any prefab or asset you plan to change
  into your own folder outside `Assets/PurrLobby` and point your scenes at the
  copy. Updates then never touch your version.

The second approach is worth doing up front if you expect to restyle the UI
heavily, since it keeps your work fully separate from the package.

**Coming from 1.x with your own lobby screens?** PurrLobby 2.0 brings its own UI
parts instead of using PurrUI, so screens you made need moving. Commit first (there
is no undo), then run **Tools > PurrNet > PurrLobby > Move Screens Off PurrUI...**
on their folder. If your code stops compiling before you can open that menu, change
`using PurrNet.UI;` to `using PurrNet.Lobby.UI;` in your lobby scripts and reference
the assembly `PurrNet.Lobby.UI` instead of the PurrUI ones.

## What's Included

- Menu flow: main menu, create lobby, join by code, lobby browser, matchmaking,
  and an in-lobby view with a player list and chat.
- Ready-up and owner-driven game start.
- A scene handoff that loads the game scene, connects the network transport,
  and returns to the menu on leave, game over, or connection loss.
- Swappable provider interfaces for sessions, lobbies, matchmaking, and game
  allocation.
- Prefabs and sample scenes under `Assets/PurrLobby`.

## Providers

| Provider | Lobbies | Lobby Browser | Matchmaking | Game Allocation |
|----------|---------|---------------|-------------|-----------------|
| PurrNet Services | yes | yes | service queues or generic lobby matchmaker | Relay/NAT or dedicated/direct UDP |
| Steam | yes | yes | via generic lobby matchmaker | Steam sockets |
| Nakama | create/join by id or code | basic (ids only) | yes | Nakama relayed match |

**PurrNet Services with Steam accounts.** `Orchestrator.PurrNetSteam` (under
`Providers/PurrNet/Preset`) is the PurrNet Services setup with players signed
in by their Steam account instead of a device id (`PurrNetSteamSessionProvider`).
It needs Steamworks.NET and PurrServices 1.2.0 or newer, and Steam sign-in
switched on for your project on purrnet.dev (**Auth → Steam**: your App ID and a
publisher Web API key). Valve's test app 480 cannot be verified, so use your own
App ID in `steam_appid.txt`.

[Service matchmaking setup](Assets/PurrLobby/MATCHMAKING.md) covers the casual
and ranked presets, ready checks, parties, secure game admission, and dedicated
server integration. The sample project pins the matching PurrServices SDK
commit, so it can be opened without a sibling source checkout.

Providers advertise optional lobby actions through `LobbyCapabilities`. The
menu hides unsupported buttons automatically, so a backend without lobby
browsing will not show the browser entry point.

**About the Nakama row:** those entries describe this provider, not Nakama.
Nakama is fully capable of everything in the table, including rich lobby
listings, private lobbies and random join, through a custom server module
written against its Go, Lua, or TypeScript runtime. It deliberately targets a
**stock Nakama server** so it works with no server-side setup and no extra
dependencies. The trade-off is that relayed matches expose no name, metadata,
or max size to the browser, every match is publicly listed, and query filters
are ignored. Add your own server RPC and extend `QueryLobbies` to lift any of
these limits. Matchmaking is unaffected: `NakamaMatchmakingProvider` runs
Nakama's real matchmaker with tickets and min/max party size, no server module
required, and is the supported path for dropping players into a game together.

## Getting Started

1. Open `Assets/PurrLobby/Scenes/MenuScene.unity` for a working example.
2. Select the `LobbyManager` in the scene and assign a `GameOrchestrator`.
   Preset orchestrators live under `Assets/PurrLobby/Providers/.../Preset`.
3. Choose the session, lobby, matchmaking, and game allocator providers for
   your backend.
4. Set the allocator's game scene to your gameplay scene.
5. Make sure the gameplay scene has a `NetworkManager`. The allocator starts
   the host or client and adds the transport after loading the scene.

Auto-start flags can stay on. PurrLobby suppresses them for the duration of its
own scene load and restores them afterwards, so your game scene doubles as a
direct-play testing environment without getting in the lobby's way.

To customize the UI, edit the prefabs under `Assets/PurrLobby/Prefabs/Views`
and the smaller elements under `Assets/PurrLobby/Prefabs/Elements`, after
reading [Updating](#updating).

**Testing with two copies on one PC.** Copies of a desktop build on one PC share
one guest account, so the second one can't join the first one's lobby. Start each
extra copy with its own name, `Game.exe -purrlobby-account second`, and it gets its
own guest account and saved sign-in. With the PurrNet Services provider this needs
a PurrServices that has `PurrServicesSettings.SeparateSavedSession` (newer than
1.4.0); older versions ignore the argument with a warning and keep sharing the
sign-in.

Full documentation, including scene setup, provider settings, UI customization
and writing your own backend, is at
[purrnet.dev/docs](https://purrnet.dev/docs).

## Dedicated Servers

With the PurrNet Services provider, a lobby's game or a matchmaking match can run
on a server your own cloud function starts, where PurrNet has opened this for
your project. Players need nothing new: the lobby or the search waits for the
server and everyone joins it. For matches, set the queue's hosting to dedicated
server on the dashboard.

The server is your game, built for Unity's Dedicated Server platform. A normal
Linux build crashes at startup on a machine without a display. Start it with these
environment variables and it runs as the server instead of showing the menu:

| Variable | Value |
|----------|-------|
| `PURR_SERVER_KEY` | `serverKey` from the function's call |
| `PURR_REPORT_URL` | `reportUrl` from the function's call |
| `PURR_SERVER_ADDRESS` | host name or IP players connect to |
| `PURR_SERVER_PORT` | UDP port players connect to |
| `PURR_LISTEN_PORT` | only when the port inside the container differs |

On Gameye and Edgegap, leave out `PURR_SERVER_ADDRESS` and `PURR_SERVER_PORT`: the
provider tells the server its own address. Set `PURR_LISTEN_PORT` to the UDP port
you opened there.

It loads the allocator's game scene, says when players can join, and quits when
the game is over, 60 seconds after the last player left, or after 5 minutes if
nobody came.

The server asks PurrNet about everyone who connects and lets in only the players
of its lobby or match, so knowing its address is not enough and a kicked player
cannot come back. In a competitive queue, say who won before you end the game
(the team's index, or null for a draw):

```csharp
_ = DedicatedGameServer.current.ReportResultAsync(winningTeam);
```

The server waits for that report to arrive before it quits. A competitive match
whose server ends without one changes nobody's rating.

Good to know: this check takes the place of an authenticator of your own on the
`NetworkManager` for these games. The server is in no lobby, so
`GameSession.TryGetLobbyPlayer` finds nobody there. Browsers cannot use UDP:
override `ConfigureServerTransport` on your allocator for a WebGL game.

## Writing A Backend

Implement the provider base classes in `Assets/PurrLobby/Runtime/Providers`:

- `SessionProvider`
- `LobbyProvider`
- `MatchmakingProvider`
- `GameAllocatorProvider`

Lobby objects should implement the contracts in
`Assets/PurrLobby/Runtime/Contracts`, especially `ILobby`, `IPlayer`,
`IMetadata`, and `ILobbyChat`. The PurrNet provider under
`Assets/PurrLobby/Providers/PurrNet` is the smallest complete example; Nakama
is a fuller reference for relayed-match lobby state. A lobby whose service starts
the game itself also implements `IGameStartingLobby`; the PurrNet allocators then
use the address it answers (PurrServices 1.4.0-beta.4 and newer).

## License

See [`Assets/PurrLobby/LICENSE.txt`](Assets/PurrLobby/LICENSE.txt).
