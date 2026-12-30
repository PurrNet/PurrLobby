# [2.0.0-beta.8](https://github.com/PurrNet/PurrLobby/compare/v2.0.0-beta.7...v2.0.0-beta.8) (2026-12-30)


### Features

* get a player's matchmaking team from GameSession ([d6810bd](https://github.com/PurrNet/PurrLobby/commit/d6810bdc8b18d563ad73f8c9556c1bf296fb8d8e))

# [2.0.0-beta.7](https://github.com/PurrNet/PurrLobby/compare/v2.0.0-beta.6...v2.0.0-beta.7) (2026-12-28)


### Bug Fixes

* **ca90d25:** LoadGameScene now sets the latest added scene as active for Additive mode ([7f28f7a](https://github.com/PurrNet/PurrLobby/commit/7f28f7a5086db9b40ed7c1cc6ce9e22010eeb375))

# [2.0.0-beta.6](https://github.com/PurrNet/PurrLobby/compare/v2.0.0-beta.5...v2.0.0-beta.6) (2026-12-28)


### Bug Fixes

* trigger release ([7eb38aa](https://github.com/PurrNet/PurrLobby/commit/7eb38aa0d4b7521342fb2fdc84ea2c3388872a52))

# [2.0.0-beta.5](https://github.com/PurrNet/PurrLobby/compare/v2.0.0-beta.4...v2.0.0-beta.5) (2026-12-26)


### Bug Fixes

* a match whose server is killed no longer stays active ([f88d6b2](https://github.com/PurrNet/PurrLobby/commit/f88d6b2d0bb8865855e1eaa47b3c75dc6b1d67ef))

# [2.0.0-beta.4](https://github.com/PurrNet/PurrLobby/compare/v2.0.0-beta.3...v2.0.0-beta.4) (2026-12-25)


### Bug Fixes

* an always-on server hears every end of its game, and finds setup mistakes before it takes one ([0b2d32f](https://github.com/PurrNet/PurrLobby/commit/0b2d32f2892593b2bc75822bf643919d9e41510c))
* an always-on server's setup check uses a game id the player check accepts ([652dae2](https://github.com/PurrNet/PurrLobby/commit/652dae22457c2c9cf3eba651520386eae25add61))


### Features

* a dedicated server can stay on and wait for its next game ([506f0c9](https://github.com/PurrNet/PurrLobby/commit/506f0c9efe4eb009d20126209c55550c0368affe))

# [2.0.0-beta.3](https://github.com/PurrNet/PurrLobby/compare/v2.0.0-beta.2...v2.0.0-beta.3) (2026-12-23)


### Features

* a dedicated server on Gameye or Edgegap reads its own address ([c8922da](https://github.com/PurrNet/PurrLobby/commit/c8922da4e48e6187220ba40195ae67a50edfb8c1))

# [2.0.0-beta.2](https://github.com/PurrNet/PurrLobby/compare/v2.0.0-beta.1...v2.0.0-beta.2) (2026-12-23)


### Features

* the lobby's owner goes straight into a game the service started ([76528ff](https://github.com/PurrNet/PurrLobby/commit/76528ff48aac8bd3c087dd4648443d315f389a11))

# [2.0.0-beta.1](https://github.com/PurrNet/PurrLobby/compare/v1.3.0-beta.7...v2.0.0-beta.1) (2026-12-23)


* feat!: PurrLobby no longer needs PurrUI ([99c69b2](https://github.com/PurrNet/PurrLobby/commit/99c69b2220dce85edcda2e739a6df33677fe8c82))


### BREAKING CHANGES

* lobby screens a project built on PurrUI must be moved with
Tools > PurrNet > PurrLobby > Move Screens Off PurrUI, and code using
PurrNet.UI for the lobby must use PurrNet.Lobby.UI.

# [1.3.0-beta.7](https://github.com/PurrNet/PurrLobby/compare/v1.3.0-beta.6...v1.3.0-beta.7) (2026-12-23)


### Features

* a matchmaking search follows its ticket at the service's word instead of polling ([08082e0](https://github.com/PurrNet/PurrLobby/commit/08082e053bde3bf2f9bd3e91b11aa75c0bd858fd))

# [1.3.0-beta.6](https://github.com/PurrNet/PurrLobby/compare/v1.3.0-beta.5...v1.3.0-beta.6) (2026-12-21)


### Features

* a player kicked from the lobby is taken out of its running game ([fe678e6](https://github.com/PurrNet/PurrLobby/commit/fe678e6dfaebfb4472599eb104675be5eee275b2))

# [1.3.0-beta.5](https://github.com/PurrNet/PurrLobby/compare/v1.3.0-beta.4...v1.3.0-beta.5) (2026-12-16)


### Features

* A lobby's dedicated server lets in only the lobby's players ([0b3d64c](https://github.com/PurrNet/PurrLobby/commit/0b3d64c4f5d3b4b44dca9e74394cd7d1e7c83b29))

# [1.3.0-beta.4](https://github.com/PurrNet/PurrLobby/compare/v1.3.0-beta.3...v1.3.0-beta.4) (2026-12-16)


### Bug Fixes

* a junk connection cannot keep a player out of a match, and a server nobody stopped ends by itself ([fd4c469](https://github.com/PurrNet/PurrLobby/commit/fd4c46920894a14891d51908d41ed2f502286ffb))

# [1.3.0-beta.3](https://github.com/PurrNet/PurrLobby/compare/v1.3.0-beta.2...v1.3.0-beta.3) (2026-12-16)


### Features

* matchmaking matches on dedicated servers PurrNet starts ([4114ff3](https://github.com/PurrNet/PurrLobby/commit/4114ff3c712bd8a56a32685d8de1a4c6489c18f7))

# [1.3.0-beta.2](https://github.com/PurrNet/PurrLobby/compare/v1.3.0-beta.1...v1.3.0-beta.2) (2026-12-16)


### Features

* run a lobby's game on a dedicated server and join it ([b008af1](https://github.com/PurrNet/PurrLobby/commit/b008af1cb54e94d96d25047892cddf027b77a186))

# [1.3.0-beta.1](https://github.com/PurrNet/PurrLobby/compare/v1.2.1-beta.1...v1.3.0-beta.1) (2026-12-16)


### Features

* start a lobby's game through PurrServices ([c3b20e3](https://github.com/PurrNet/PurrLobby/commit/c3b20e394a370a79ca141bc0616eaf8f05bf233e))

## [1.2.1-beta.1](https://github.com/PurrNet/PurrLobby/compare/v1.2.0...v1.2.1-beta.1) (2026-12-14)


### Bug Fixes

* let a second build on the same PC use its own guest account with -purrlobby-account ([6796b7e](https://github.com/PurrNet/PurrLobby/commit/6796b7e7d7c4115bc051d37357dccea9ac3494a7))

# [1.2.0](https://github.com/PurrNet/PurrLobby/compare/v1.1.0...v1.2.0) (2026-12-14)


### Bug Fixes

* compile against PurrServices with static members ([#11](https://github.com/PurrNet/PurrLobby/issues/11)) ([639a380](https://github.com/PurrNet/PurrLobby/commit/639a3806c4bcbeb56b2d92d0d797c49e89a807b9))
* copying the lobby code in WebGL builds ([5215efb](https://github.com/PurrNet/PurrLobby/commit/5215efbd79dcd1b1cbdb9c2b2339ededf5b9605b))
* fail Steam lobby join with a clear error when both instances share ([51103d2](https://github.com/PurrNet/PurrLobby/commit/51103d2f09f01e6e7bb9b7f9ad738c403140cb1a))
* keep the network manager alive when leaving to the menu ([b693e40](https://github.com/PurrNet/PurrLobby/commit/b693e4068f594e2ab857e34c6432c4624fd306f4))
* network the game scene and keep it while reconnecting ([5eab15e](https://github.com/PurrNet/PurrLobby/commit/5eab15eb4fc24845e8000903678da0d865ae04f1))
* service matchmaking polling in WebGL builds ([414c6a2](https://github.com/PurrNet/PurrLobby/commit/414c6a288c4f1b5432c3e679b2d8808c0b3f222f))
* Strip edgegap ([4f31bb7](https://github.com/PurrNet/PurrLobby/commit/4f31bb79d04f1c45ea645aa9ac654052f93669ff))
* undo steam unauth mistake ([6bea082](https://github.com/PurrNet/PurrLobby/commit/6bea082d77be19c9d4b99beee81e7b19f634a742))
* unload the game scene when leaving to the menu ([a72b174](https://github.com/PurrNet/PurrLobby/commit/a72b1741533275a49b94a566ebb90d3b36ce082a))
* unlock the cursor when returning to the main menu ([1cc3250](https://github.com/PurrNet/PurrLobby/commit/1cc3250072566ef1bc0dad833a0b488d74ce5311))


### Features

* bind game connections to their lobby players in GameSession ([27c4797](https://github.com/PurrNet/PurrLobby/commit/27c4797612b443bcda75c05f64ca5bbd37daa6fa))
* casual and competitive service matchmaking with automatic relay regions ([56abb5a](https://github.com/PurrNet/PurrLobby/commit/56abb5a09a25ab9fdd0d3f5ca0c36b22ba28b149))
* integrate competitive service matchmaking ([b93842f](https://github.com/PurrNet/PurrLobby/commit/b93842fac60c158674922e118619b4c86dd472d2))
* optional host migration hook in GameSession ([6320252](https://github.com/PurrNet/PurrLobby/commit/63202524b5c0534d20a84c826b788678dfaf94c7))
* purrnet steam auth ([384a648](https://github.com/PurrNet/PurrLobby/commit/384a648c936b5135deeab8b67fa7b3c7109a414e))
* service matchmaking follows redirected queue IDs ([ad620ff](https://github.com/PurrNet/PurrLobby/commit/ad620ff0c76877783f089e2969792b91929f46e4))
* service matchmaking with any number of teams ([bea3fb3](https://github.com/PurrNet/PurrLobby/commit/bea3fb3aafcb5a78913b57524cfe8473e6b31f98))

# [1.2.0-beta.16](https://github.com/PurrNet/PurrLobby/compare/v1.2.0-beta.15...v1.2.0-beta.16) (2026-12-10)


### Bug Fixes

* compile against PurrServices with static members ([#11](https://github.com/PurrNet/PurrLobby/issues/11)) ([639a380](https://github.com/PurrNet/PurrLobby/commit/639a3806c4bcbeb56b2d92d0d797c49e89a807b9))

# [1.2.0-beta.15](https://github.com/PurrNet/PurrLobby/compare/v1.2.0-beta.14...v1.2.0-beta.15) (2026-12-06)


### Bug Fixes

* network the game scene and keep it while reconnecting ([5eab15e](https://github.com/PurrNet/PurrLobby/commit/5eab15eb4fc24845e8000903678da0d865ae04f1))

# [1.2.0-beta.14](https://github.com/PurrNet/PurrLobby/compare/v1.2.0-beta.13...v1.2.0-beta.14) (2026-12-06)


### Bug Fixes

* keep the network manager alive when leaving to the menu ([b693e40](https://github.com/PurrNet/PurrLobby/commit/b693e4068f594e2ab857e34c6432c4624fd306f4))

# [1.2.0-beta.13](https://github.com/PurrNet/PurrLobby/compare/v1.2.0-beta.12...v1.2.0-beta.13) (2026-12-05)


### Bug Fixes

* unload the game scene when leaving to the menu ([a72b174](https://github.com/PurrNet/PurrLobby/commit/a72b1741533275a49b94a566ebb90d3b36ce082a))

# [1.2.0-beta.12](https://github.com/PurrNet/PurrLobby/compare/v1.2.0-beta.11...v1.2.0-beta.12) (2026-12-02)


### Bug Fixes

* Strip edgegap ([4f31bb7](https://github.com/PurrNet/PurrLobby/commit/4f31bb79d04f1c45ea645aa9ac654052f93669ff))

# [1.2.0-beta.11](https://github.com/PurrNet/PurrLobby/compare/v1.2.0-beta.10...v1.2.0-beta.11) (2026-11-23)


### Bug Fixes

* unlock the cursor when returning to the main menu ([1cc3250](https://github.com/PurrNet/PurrLobby/commit/1cc3250072566ef1bc0dad833a0b488d74ce5311))

# [1.2.0-beta.10](https://github.com/PurrNet/PurrLobby/compare/v1.2.0-beta.9...v1.2.0-beta.10) (2026-11-13)


### Features

* bind game connections to their lobby players in GameSession ([27c4797](https://github.com/PurrNet/PurrLobby/commit/27c4797612b443bcda75c05f64ca5bbd37daa6fa))

# [1.2.0-beta.9](https://github.com/PurrNet/PurrLobby/compare/v1.2.0-beta.8...v1.2.0-beta.9) (2026-11-12)


### Features

* optional host migration hook in GameSession ([6320252](https://github.com/PurrNet/PurrLobby/commit/63202524b5c0534d20a84c826b788678dfaf94c7))

# [1.2.0-beta.8](https://github.com/PurrNet/PurrLobby/compare/v1.2.0-beta.7...v1.2.0-beta.8) (2026-11-12)


### Bug Fixes

* copying the lobby code in WebGL builds ([5215efb](https://github.com/PurrNet/PurrLobby/commit/5215efbd79dcd1b1cbdb9c2b2339ededf5b9605b))

# [1.2.0-beta.7](https://github.com/PurrNet/PurrLobby/compare/v1.2.0-beta.6...v1.2.0-beta.7) (2026-11-11)


### Features

* service matchmaking follows redirected queue IDs ([ad620ff](https://github.com/PurrNet/PurrLobby/commit/ad620ff0c76877783f089e2969792b91929f46e4))

# [1.2.0-beta.6](https://github.com/PurrNet/PurrLobby/compare/v1.2.0-beta.5...v1.2.0-beta.6) (2026-11-11)


### Bug Fixes

* service matchmaking polling in WebGL builds ([414c6a2](https://github.com/PurrNet/PurrLobby/commit/414c6a288c4f1b5432c3e679b2d8808c0b3f222f))

# [1.2.0-beta.5](https://github.com/PurrNet/PurrLobby/compare/v1.2.0-beta.4...v1.2.0-beta.5) (2026-11-11)


### Features

* service matchmaking with any number of teams ([bea3fb3](https://github.com/PurrNet/PurrLobby/commit/bea3fb3aafcb5a78913b57524cfe8473e6b31f98))

# [1.2.0-beta.4](https://github.com/PurrNet/PurrLobby/compare/v1.2.0-beta.3...v1.2.0-beta.4) (2026-11-11)


### Features

* casual and competitive service matchmaking with automatic relay regions ([56abb5a](https://github.com/PurrNet/PurrLobby/commit/56abb5a09a25ab9fdd0d3f5ca0c36b22ba28b149))

# [1.2.0-beta.3](https://github.com/PurrNet/PurrLobby/compare/v1.2.0-beta.2...v1.2.0-beta.3) (2026-10-30)


### Features

* integrate competitive service matchmaking ([b93842f](https://github.com/PurrNet/PurrLobby/commit/b93842fac60c158674922e118619b4c86dd472d2))

# Unreleased

- Add PurrServices competitive queues, parties, explicit ready checks, and casual/ranked presets.
- Support player-hosted and dedicated matches with verified player admission and claim renewal.
- Handle cancelled searches, account changes, and interrupted scene/game startup without stale handoffs.

# [1.2.0-beta.2](https://github.com/PurrNet/PurrLobby/compare/v1.2.0-beta.1...v1.2.0-beta.2) (2026-09-24)

### Bug Fixes

* undo steam unauth mistake ([6bea082](https://github.com/PurrNet/PurrLobby/commit/6bea082d77be19c9d4b99beee81e7b19f634a742))

# [1.2.0-beta.1](https://github.com/PurrNet/PurrLobby/compare/v1.1.1-beta.1...v1.2.0-beta.1) (2026-09-24)


### Features

* purrnet steam auth ([384a648](https://github.com/PurrNet/PurrLobby/commit/384a648c936b5135deeab8b67fa7b3c7109a414e))

## [1.1.1-beta.1](https://github.com/PurrNet/PurrLobby/compare/v1.1.0...v1.1.1-beta.1) (2026-09-24)


### Bug Fixes

* fail Steam lobby join with a clear error when both instances share ([51103d2](https://github.com/PurrNet/PurrLobby/commit/51103d2f09f01e6e7bb9b7f9ad738c403140cb1a))

# [1.1.0](https://github.com/PurrNet/PurrLobby/compare/v1.0.1...v1.1.0) (2026-09-21)


### Bug Fixes

* enable NAT for lobby by default ([89bc31a](https://github.com/PurrNet/PurrLobby/commit/89bc31a5d19d25bc67be57a098bbe083898657cb))
* mark purrtransport rooms with the context they were created in ([f613fed](https://github.com/PurrNet/PurrLobby/commit/f613fed6c7d302e727bf3e4f3b9162c088a72fe7))
* use themes and update PurrUI ([c936a87](https://github.com/PurrNet/PurrLobby/commit/c936a876d17826d7baf25abc4ec18818ebd231ad))


### Features

* allow PurrTransportGameAllocator to use P2P ([5226137](https://github.com/PurrNet/PurrLobby/commit/52261379baad7ff7f988f1413002f5246e1a2629))
* loading screen + game orchestrator p2p option ([e803f2f](https://github.com/PurrNet/PurrLobby/commit/e803f2fac1301c72a9d2f575ea0bd8dcdac65323))
* views actually use the themes ([1213498](https://github.com/PurrNet/PurrLobby/commit/1213498f4a334cf1ac33dfbb82e3650d15dcaf3d))

# [1.1.0-beta.6](https://github.com/PurrNet/PurrLobby/compare/v1.1.0-beta.5...v1.1.0-beta.6) (2026-09-12)


### Bug Fixes

* mark purrtransport rooms with the context they were created in ([f613fed](https://github.com/PurrNet/PurrLobby/commit/f613fed6c7d302e727bf3e4f3b9162c088a72fe7))

# [1.1.0-beta.5](https://github.com/PurrNet/PurrLobby/compare/v1.1.0-beta.4...v1.1.0-beta.5) (2026-09-12)


### Bug Fixes

* enable NAT for lobby by default ([89bc31a](https://github.com/PurrNet/PurrLobby/commit/89bc31a5d19d25bc67be57a098bbe083898657cb))

# [1.1.0-beta.4](https://github.com/PurrNet/PurrLobby/compare/v1.1.0-beta.3...v1.1.0-beta.4) (2026-09-12)


### Features

* loading screen + game orchestrator p2p option ([e803f2f](https://github.com/PurrNet/PurrLobby/commit/e803f2fac1301c72a9d2f575ea0bd8dcdac65323))

# [1.1.0-beta.3](https://github.com/PurrNet/PurrLobby/compare/v1.1.0-beta.2...v1.1.0-beta.3) (2026-09-12)


### Features

* allow PurrTransportGameAllocator to use P2P ([5226137](https://github.com/PurrNet/PurrLobby/commit/52261379baad7ff7f988f1413002f5246e1a2629))

# [1.1.0-beta.2](https://github.com/PurrNet/PurrLobby/compare/v1.1.0-beta.1...v1.1.0-beta.2) (2026-09-09)


### Bug Fixes

* use themes and update PurrUI ([c936a87](https://github.com/PurrNet/PurrLobby/commit/c936a876d17826d7baf25abc4ec18818ebd231ad))

# [1.1.0-beta.1](https://github.com/PurrNet/PurrLobby/compare/v1.0.1...v1.1.0-beta.1) (2026-09-08)


### Features

* views actually use the themes ([1213498](https://github.com/PurrNet/PurrLobby/commit/1213498f4a334cf1ac33dfbb82e3650d15dcaf3d))

## [1.0.1](https://github.com/PurrNet/PurrLobby/compare/v1.0.0...v1.0.1) (2026-08-28)


### Bug Fixes

* edgegap left-overs ([881f881](https://github.com/PurrNet/PurrLobby/commit/881f8810a2a84fb154a2bf1b443fb51d02c6c510))

## [1.0.1-beta.1](https://github.com/PurrNet/PurrLobby/compare/v1.0.0...v1.0.1-beta.1) (2026-08-28)


### Bug Fixes

* edgegap left-overs ([881f881](https://github.com/PurrNet/PurrLobby/commit/881f8810a2a84fb154a2bf1b443fb51d02c6c510))

# 1.0.0 (2026-08-27)


### Bug Fixes

* auto start was broken ([27385b6](https://github.com/PurrNet/PurrLobby/commit/27385b6f5a590aec8b3df2e8778f829eb9b7548d))
* Buttons missing functionality ([63f865e](https://github.com/PurrNet/PurrLobby/commit/63f865eae242b72e7822e67fc6872557ef03b028))
* cleanup menu scene ([74910d8](https://github.com/PurrNet/PurrLobby/commit/74910d8369d1994cec6d6935594a06ac0a11e7c3))
* Create & Link ([c64b827](https://github.com/PurrNet/PurrLobby/commit/c64b8278cbaa1d86b61c2eefa65dcc173bb07c9a))
* developer errors ([0609ee1](https://github.com/PurrNet/PurrLobby/commit/0609ee1ba1b2b3427ad64e8c4971460c968a2cd6))
* don't shut down lobby when lobby view closes (since it also happens ([4aead61](https://github.com/PurrNet/PurrLobby/commit/4aead6118d80e160ce1afa622e6979e67f293ef8))
* hide visibility toggle when its not directly supported ([e3bbb1b](https://github.com/PurrNet/PurrLobby/commit/e3bbb1b4a33e2b4d8cbe7f540b7f518f119a70c9))
* include purrservices warning ([77cc9a0](https://github.com/PurrNet/PurrLobby/commit/77cc9a0d18261ed72be7e550af378047e694aa4c))
* issues ([ba4d997](https://github.com/PurrNet/PurrLobby/commit/ba4d9971bc302a27382005268970053960c679d1))
* make purrservices optional ([8eb9190](https://github.com/PurrNet/PurrLobby/commit/8eb91904c22a96039a330a88c2a589578bc00e29))
* nakama installer inspector helper ([e77ed64](https://github.com/PurrNet/PurrLobby/commit/e77ed640d18b47dc3ad9e3691e82e726c69e42d0))
* Nakama lobby browser ([d63afbe](https://github.com/PurrNet/PurrLobby/commit/d63afbeed045498058c2dcd76dd5f71415c9a81c))
* Nakama stuff + GameOver ([5234af5](https://github.com/PurrNet/PurrLobby/commit/5234af531f8a8835743f4fb3f98f8acd3e466080))
* no more "global" free tier thing ([aa2e7a3](https://github.com/PurrNet/PurrLobby/commit/aa2e7a30d1038298fab06351afcb62043bb1cf67))
* not needed global namespaces ([0bfec23](https://github.com/PurrNet/PurrLobby/commit/0bfec2378780d2140b9e4ee527d4be6d0757fe9d))
* patching bugs and completing some features ([72ff705](https://github.com/PurrNet/PurrLobby/commit/72ff705eccd71d3ecc1610c32495711a869c7406))
* refactor folder structure and steam provider ([53b9b07](https://github.com/PurrNet/PurrLobby/commit/53b9b0716b4688f299bfcdac045e54ef00ecb468))
* releaserc ([05e09bc](https://github.com/PurrNet/PurrLobby/commit/05e09bcf6486bb65f6408ad6e772bab73c419089))
* releaserc ([4c46518](https://github.com/PurrNet/PurrLobby/commit/4c465188597c33dcb47fc558d660985b25af7284))
* releaserc ([2bdf7b8](https://github.com/PurrNet/PurrLobby/commit/2bdf7b8a25da2d8dce719495a85d4df3dffe8976))
* remove meta files ([c8891d2](https://github.com/PurrNet/PurrLobby/commit/c8891d224c137f411aa6cdfb65c677bdf4913ffc))
* serializable warning ([0f7ce61](https://github.com/PurrNet/PurrLobby/commit/0f7ce615d687101e971279a602f48bbf316f528b))
* support Unity 6.3 scene handles ([f640496](https://github.com/PurrNet/PurrLobby/commit/f6404961fc949a53aafb9d44c83ac6dd25f3ae29))
* wtf ([6bf797e](https://github.com/PurrNet/PurrLobby/commit/6bf797e75ac150e8fb05a071f87468fa4e5f4ce8))


### Features

* contextmenuview ([69730b7](https://github.com/PurrNet/PurrLobby/commit/69730b7db0bb76933dfe78d9a8961312203eff16))
* edgegap matchmaking; cleanup etc ([8314235](https://github.com/PurrNet/PurrLobby/commit/831423584c8d8542612bac95a706be613879b111))
* steam provider + BIG rework ([a5a6aed](https://github.com/PurrNet/PurrLobby/commit/a5a6aed62b814d776506ca4e542d68aab2340f6c))

# [1.0.0-beta.19](https://github.com/PurrNet/PurrLobby/compare/v1.0.0-beta.18...v1.0.0-beta.19) (2026-08-26)


### Bug Fixes

* nakama installer inspector helper ([e77ed64](https://github.com/PurrNet/PurrLobby/commit/e77ed640d18b47dc3ad9e3691e82e726c69e42d0))

# [1.0.0-beta.18](https://github.com/PurrNet/PurrLobby/compare/v1.0.0-beta.17...v1.0.0-beta.18) (2026-08-16)


### Bug Fixes

* hide visibility toggle when its not directly supported ([e3bbb1b](https://github.com/PurrNet/PurrLobby/commit/e3bbb1b4a33e2b4d8cbe7f540b7f518f119a70c9))

# [1.0.0-beta.17](https://github.com/PurrNet/PurrLobby/compare/v1.0.0-beta.16...v1.0.0-beta.17) (2026-08-15)


### Bug Fixes

* Nakama lobby browser ([d63afbe](https://github.com/PurrNet/PurrLobby/commit/d63afbeed045498058c2dcd76dd5f71415c9a81c))

# [1.0.0-beta.16](https://github.com/PurrNet/PurrLobby/compare/v1.0.0-beta.15...v1.0.0-beta.16) (2026-08-14)


### Bug Fixes

* don't shut down lobby when lobby view closes (since it also happens ([4aead61](https://github.com/PurrNet/PurrLobby/commit/4aead6118d80e160ce1afa622e6979e67f293ef8))

# [1.0.0-beta.15](https://github.com/PurrNet/PurrLobby/compare/v1.0.0-beta.14...v1.0.0-beta.15) (2026-08-10)


### Bug Fixes

* Buttons missing functionality ([63f865e](https://github.com/PurrNet/PurrLobby/commit/63f865eae242b72e7822e67fc6872557ef03b028))

# [1.0.0-beta.14](https://github.com/PurrNet/PurrLobby/compare/v1.0.0-beta.13...v1.0.0-beta.14) (2026-08-02)


### Bug Fixes

* Create & Link ([c64b827](https://github.com/PurrNet/PurrLobby/commit/c64b8278cbaa1d86b61c2eefa65dcc173bb07c9a))
* issues ([ba4d997](https://github.com/PurrNet/PurrLobby/commit/ba4d9971bc302a27382005268970053960c679d1))

# [1.0.0-beta.13](https://github.com/PurrNet/PurrLobby/compare/v1.0.0-beta.12...v1.0.0-beta.13) (2026-08-02)


### Bug Fixes

* developer errors ([0609ee1](https://github.com/PurrNet/PurrLobby/commit/0609ee1ba1b2b3427ad64e8c4971460c968a2cd6))

# [1.0.0-beta.12](https://github.com/PurrNet/PurrLobby/compare/v1.0.0-beta.11...v1.0.0-beta.12) (2026-08-02)


### Bug Fixes

* cleanup menu scene ([74910d8](https://github.com/PurrNet/PurrLobby/commit/74910d8369d1994cec6d6935594a06ac0a11e7c3))

# [1.0.0-beta.11](https://github.com/PurrNet/PurrLobby/compare/v1.0.0-beta.10...v1.0.0-beta.11) (2026-08-02)


### Bug Fixes

* serializable warning ([0f7ce61](https://github.com/PurrNet/PurrLobby/commit/0f7ce615d687101e971279a602f48bbf316f528b))

# [1.0.0-beta.10](https://github.com/PurrNet/PurrLobby/compare/v1.0.0-beta.9...v1.0.0-beta.10) (2026-07-31)


### Bug Fixes

* support Unity 6.3 scene handles ([f640496](https://github.com/PurrNet/PurrLobby/commit/f6404961fc949a53aafb9d44c83ac6dd25f3ae29))

# [1.0.0-beta.9](https://github.com/PurrNet/PurrLobby/compare/v1.0.0-beta.8...v1.0.0-beta.9) (2026-07-31)


### Bug Fixes

* wtf ([6bf797e](https://github.com/PurrNet/PurrLobby/commit/6bf797e75ac150e8fb05a071f87468fa4e5f4ce8))

# [1.0.0-beta.8](https://github.com/PurrNet/PurrLobby/compare/v1.0.0-beta.7...v1.0.0-beta.8) (2026-07-31)


### Bug Fixes

* releaserc ([05e09bc](https://github.com/PurrNet/PurrLobby/commit/05e09bcf6486bb65f6408ad6e772bab73c419089))

# [1.0.0-beta.7](https://github.com/PurrNet/PurrLobby/compare/v1.0.0-beta.6...v1.0.0-beta.7) (2026-07-31)


### Bug Fixes

* releaserc ([4c46518](https://github.com/PurrNet/PurrLobby/commit/4c465188597c33dcb47fc558d660985b25af7284))

# [1.0.0-beta.6](https://github.com/PurrNet/PurrLobby/compare/v1.0.0-beta.5...v1.0.0-beta.6) (2026-07-31)


### Bug Fixes

* auto start was broken ([27385b6](https://github.com/PurrNet/PurrLobby/commit/27385b6f5a590aec8b3df2e8778f829eb9b7548d))
* include purrservices warning ([77cc9a0](https://github.com/PurrNet/PurrLobby/commit/77cc9a0d18261ed72be7e550af378047e694aa4c))
* make purrservices optional ([8eb9190](https://github.com/PurrNet/PurrLobby/commit/8eb91904c22a96039a330a88c2a589578bc00e29))
* no more "global" free tier thing ([aa2e7a3](https://github.com/PurrNet/PurrLobby/commit/aa2e7a30d1038298fab06351afcb62043bb1cf67))
* not needed global namespaces ([0bfec23](https://github.com/PurrNet/PurrLobby/commit/0bfec2378780d2140b9e4ee527d4be6d0757fe9d))
* refactor folder structure and steam provider ([53b9b07](https://github.com/PurrNet/PurrLobby/commit/53b9b0716b4688f299bfcdac045e54ef00ecb468))
* releaserc ([2bdf7b8](https://github.com/PurrNet/PurrLobby/commit/2bdf7b8a25da2d8dce719495a85d4df3dffe8976))
* remove meta files ([c8891d2](https://github.com/PurrNet/PurrLobby/commit/c8891d224c137f411aa6cdfb65c677bdf4913ffc))

# [1.0.0-beta.5](https://github.com/PurrNet/PurrLobby/compare/v1.0.0-beta.4...v1.0.0-beta.5) (2026-07-20)


### Features

* steam provider + BIG rework ([a5a6aed](https://github.com/PurrNet/PurrLobby/commit/a5a6aed62b814d776506ca4e542d68aab2340f6c))

# [1.0.0-beta.4](https://github.com/PurrNet/PurrLobby/compare/v1.0.0-beta.3...v1.0.0-beta.4) (2026-06-11)


### Bug Fixes

* patching bugs and completing some features ([72ff705](https://github.com/PurrNet/PurrLobby/commit/72ff705eccd71d3ecc1610c32495711a869c7406))

# [1.0.0-beta.3](https://github.com/PurrNet/PurrLobby/compare/v1.0.0-beta.2...v1.0.0-beta.3) (2026-05-29)


### Bug Fixes

* Nakama stuff + GameOver ([5234af5](https://github.com/PurrNet/PurrLobby/commit/5234af531f8a8835743f4fb3f98f8acd3e466080))

# [1.0.0-beta.2](https://github.com/PurrNet/PurrLobby/compare/v1.0.0-beta.1...v1.0.0-beta.2) (2026-05-17)


### Features

* edgegap matchmaking; cleanup etc ([8314235](https://github.com/PurrNet/PurrLobby/commit/831423584c8d8542612bac95a706be613879b111))

# 1.0.0-beta.1 (2026-03-18)


### Features

* contextmenuview ([69730b7](https://github.com/BlenMiner/PurrLobby/commit/69730b7db0bb76933dfe78d9a8961312203eff16))
