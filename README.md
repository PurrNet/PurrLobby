# PurrLobby


Ready-made lobby and matchmaking menus for [PurrNet Lion](https://github.com/PurrNet/PurrNet).

- Create a lobby, join by code, browse lobbies, matchmake
- Player list, chat and ready-up
- Loads your game scene, connects everyone, and returns to the menu afterwards
- Swap backends without changing the UI
- Restyle it by editing prefabs

## Install

In Unity, open **Tools > PurrNet > PurrNet Packages** (`Ctrl+Shift+Alt+P`), find **PurrLobby** and press **Install**.

You need:

- Unity `2022.3` or newer
- [PurrNet Lion](https://github.com/PurrNet/PurrNet)
- The package for your backend, below

## Backends

| Backend | Lobbies | Browser | Matchmaking | Needs |
|---------|---------|---------|-------------|-------|
| PurrNet Services | Yes | Yes | Yes, with queues | PurrServices (1.3.0+ for queues) |
| Steam | Yes | Yes | Yes | [Steamworks.NET](https://github.com/rlabrecque/Steamworks.NET) |
| Nakama | By ID or code | IDs only | Yes | [Nakama Unity](https://github.com/heroiclabs/nakama-unity) |

Nakama's limits come from supporting a stock server. [Lift them with your own server module](https://purrnet.dev/docs/tools/purrlobby/nakama).

## Quick start

1. Open `Assets/PurrLobby/Scenes/MenuScene.unity` for a working example.
2. On **LobbyManager**, assign a `GameOrchestrator` from `Assets/PurrLobby/Providers/<backend>/Preset`.
3. Set your gameplay scene on its game allocator.
4. Make sure that scene has a `NetworkManager`, and add it to the build settings.

## Good to know

- **Updating overwrites the package.** Copy prefabs out of `Assets/PurrLobby` before you edit them, or uncheck your files in the import window.
- **Coming from 1.x with your own screens?** Commit first, then run **Tools > PurrNet > PurrLobby > Move Screens Off PurrUI...**. If your code doesn't compile, change `using PurrNet.UI;` to `using PurrNet.Lobby.UI;` and reference the `PurrNet.Lobby.UI` assembly.
- **Testing two copies on one PC?** Start the second with `Game.exe -purrlobby-account second`. With PurrNet Services this needs a PurrServices newer than 1.4.0.

- **Steam accounts with PurrNet Services:** use `Orchestrator.PurrNetSteam` in `Providers/PurrNet/Preset`. It needs Steamworks.NET, PurrServices 1.2.0+, and your App ID and publisher Web API key under **Auth → Steam** on your dashboard. Valve's test app 480 doesn't work.
- **Writing a backend whose service starts the game itself?** Implement `IGameStartingLobby` on the lobby. Needs PurrServices 1.4.0-beta.4 or newer.

## Dedicated servers

With PurrNet Services, a match can run on a server your cloud function starts, where PurrNet has opened this for your project. Build for Unity's **Dedicated Server** platform and set these environment variables:

| Variable | Value |
|----------|-------|
| `PURR_SERVER_KEY` | `serverKey` from the function's call |
| `PURR_REPORT_URL` | `reportUrl` from the function's call |
| `PURR_SERVER_ADDRESS` | Host name or IP players connect to (not on Gameye or Edgegap) |
| `PURR_SERVER_PORT` | UDP port players connect to (not on Gameye or Edgegap) |
| `PURR_LISTEN_PORT` | Port inside the container, when it differs. On Gameye and Edgegap, the UDP port you opened |

- Only players of that lobby or match can join. This replaces your own authenticator on the `NetworkManager`.
- The server quits when the game ends, 60 seconds after the last player leaves, or after 5 minutes if nobody comes.
- In competitive queues, report the winner before you end the game (`null` for a draw), or no rating changes:

```csharp
_ = DedicatedGameServer.current.ReportResultAsync(winningTeam);
```

- Browsers can't use UDP. Override `ConfigureServerTransport` on your allocator for WebGL.
- The server is in no lobby, so `GameSession.TryGetLobbyPlayer` finds nobody there.

## Links

[Docs](https://purrnet.dev/docs/tools/purrlobby) · [Customize the UI](https://purrnet.dev/docs/tools/purrlobby/customizing-the-ui) · [Write a backend](https://purrnet.dev/docs/tools/purrlobby/custom-providers) · [Matchmaking setup](Assets/PurrLobby/MATCHMAKING.md) · [Discord](https://discord.gg/HnNKdkq9ta) · [License](Assets/PurrLobby/LICENSE.txt)
