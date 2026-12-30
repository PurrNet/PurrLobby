#if PURR_SERVICES_MATCHMAKING
using System;
using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Threading.Tasks;
using NUnit.Framework;
using PurrNet.Lobby.PurrNet;
using PurrNet.Services;
using PurrNet.Transports;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PurrNet.Lobby.Tests
{
    /// <summary>
    /// <see cref="GameSession.TryGetTeam"/> gives the team the matchmaking service verified, on the server and on
    /// every client. Real UDP on loopback and the real match authenticator; only the service's answer is local.
    /// </summary>
    public class PlayerTeamTests
    {
        const string MatchId = "92db3997-e783-43f4-b6db-d691a8fa51d7";

        /// <summary>One machine: a manager and its game session.</summary>
        sealed class Peer
        {
            public NetworkManager manager;
            public GameSession session;
            public readonly Dictionary<PlayerID, int> assigned = new();
        }

        readonly List<Peer> _peers = new();
        NetworkRules _rules;
        ushort _port;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return new EnterPlayMode();
            _rules = ScriptableObject.CreateInstance<NetworkRules>();
            var rules = new SerializedObject(_rules);
            rules.FindProperty("_defaultSceneRules.sceneCleanupModeOnDisconnect").enumValueIndex = (int)SceneCleanupMode.Off;
            rules.ApplyModifiedPropertiesWithoutUndo();
            using var reservation = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            reservation.Bind(new IPEndPoint(IPAddress.Loopback, 0));
            _port = (ushort)((IPEndPoint)reservation.LocalEndPoint).Port;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (!Application.isPlaying)
                yield break;
            // Sessions first, so none of them tries to reconnect.
            LogAssert.ignoreFailingMessages = true;
            foreach (var peer in _peers)
                if (peer.session) Object.DestroyImmediate(peer.session.gameObject);
            foreach (var peer in _peers)
            {
                if (peer.manager.isClient) peer.manager.StopClient();
                if (peer.manager.isServer) peer.manager.StopServer();
            }
            yield return null;
            foreach (var peer in _peers)
                Object.Destroy(peer.manager.gameObject);
            _peers.Clear();
            yield return null;
            Object.Destroy(_rules);
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator Host_KnowsItsOwnTeam()
        {
            var host = CreatePeer("host", "a");
            yield return StartServer(host);
            yield return Join(host);

            yield return ExpectTeam(host, host, 0);
        }

        [UnityTest]
        public IEnumerator EveryPeer_KnowsEveryTeam_IncludingThoseWhoJoinedBefore()
        {
            var host = CreatePeer("host", "a");
            var early = CreatePeer("early", "b");
            var late = CreatePeer("late", "c");
            yield return StartServer(host);
            yield return Join(host);
            yield return Join(early);
            yield return Join(late);

            var teams = new[] { (host, 0), (early, 1), (late, 2) };
            foreach (var peer in _peers)
                foreach (var (player, team) in teams)
                    yield return ExpectTeam(peer, player, team);
        }

        /// <summary>A game may subscribe before the session exists, so the server's answer can't wait for an event.</summary>
        [UnityTest]
        public IEnumerator Server_KnowsTheTeam_InsideTheFirstJoinHandler()
        {
            var known = new List<bool>();
            Peer server = null;
            server = CreatePeer("server", null, manager => manager.onPlayerJoined += (player, _, asServer) =>
            {
                if (asServer) known.Add(server.session.TryGetTeam(player, out var team) && team == 1);
            });
            var client = CreatePeer("client", "b");
            yield return StartServer(server);
            yield return Join(client);

            CollectionAssert.AreEqual(new[] { true }, known);
        }

        [UnityTest]
        public IEnumerator Teams_SurviveAPlayerLeavingAndReconnecting()
        {
            var server = CreatePeer("server", null);
            var stays = CreatePeer("stays", "a");
            var returns = CreatePeer("returns", "b");
            yield return StartServer(server);
            yield return Join(stays);
            yield return Join(returns);
            yield return ExpectTeam(stays, returns, 1);
            var before = returns.manager.localPlayer;

            returns.manager.StopClient();
            yield return Until(() => server.manager.playerCount == 1, "The server did not see the player leave.");
            Assert.IsTrue(server.session.TryGetTeam(before, out var left) && left == 1, "The server forgot who left.");
            Assert.IsTrue(stays.session.TryGetTeam(before, out left) && left == 1, "The other player forgot who left.");

            // The session reconnects by itself.
            yield return Until(() => server.manager.playerCount == 2 && returns.manager.isLocalPlayerReady,
                "The player did not reconnect.");
            foreach (var peer in _peers)
            {
                yield return ExpectTeam(peer, stays, 0);
                yield return ExpectTeam(peer, returns, 1);
            }
        }

        [UnityTest]
        public IEnumerator WithoutAMatch_NobodyHasATeam()
        {
            var host = CreatePeer("host", null);
            Object.DestroyImmediate(host.manager.GetComponent<PurrServicesMatchAuthenticator>());
            host.manager.authenticator = null;
            yield return StartServer(host);
            yield return Join(host);

            Assert.IsFalse(host.session.TryGetTeam(host.manager.localPlayer, out _));
            Assert.IsEmpty(host.assigned);
        }

        /// <param name="playerId">"a" is on team 0, "b" on 1 and so on. Null for a server without a player.</param>
        Peer CreatePeer(string name, string playerId, Action<NetworkManager> beforeSession = null)
        {
            // Several managers in one process, and sessions without a menu, are noisy. That is not under test.
            // The setting lasts for the test it is set in, so it can't go in SetUp.
            LogAssert.ignoreFailingMessages = true;
            // The manager keeps one main instance and destroys newcomers, and a session takes the main one.
            typeof(NetworkManager).GetProperty(nameof(NetworkManager.main), BindingFlags.Static | BindingFlags.Public)!
                .SetValue(null, null);
            var root = new GameObject(name);
            root.SetActive(false);
            var transport = root.AddComponent<UDPTransport>();
            transport.address = IPAddress.Loopback.ToString();
            transport.serverPort = _port;
            Set(transport, "_useNativeSockets", p => p.boolValue = false);
            var manager = root.AddComponent<NetworkManager>();
            manager.transport = transport;
            Set(manager, "_startServerFlags", p => p.intValue = 0);
            Set(manager, "_startClientFlags", p => p.intValue = 0);
            manager.SetNetworkRules(_rules);
            var admission = root.AddComponent<PurrServicesMatchAuthenticator>();
            root.SetActive(true);
            NetworkManager.SetMainInstance(manager);
            beforeSession?.Invoke(manager);

            admission.Setup(manager, MatchId, playerId, playerId == null ? null : "token-" + playerId,
                (_, player, _, _) => Task.FromResult(new HttpResult<MatchmakingAdmission>
                {
                    success = true, statusCode = 200,
                    data = new MatchmakingAdmission { valid = true, playerId = player, team = player[0] - 'a' }
                }));

            var peer = new Peer { manager = manager, session = GameSession.EnsureInScene(SceneManager.CreateScene(name)) };
            peer.session.onTeamAssigned += (player, team) => peer.assigned[player] = team;
            _peers.Add(peer);
            return peer;
        }

        static void Set(Object target, string property, Action<SerializedProperty> set)
        {
            var settings = new SerializedObject(target);
            set(settings.FindProperty(property));
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        static IEnumerator StartServer(Peer peer)
        {
            peer.manager.StartServer();
            yield return Until(() => peer.manager.serverState == ConnectionState.Connected, "The server did not start.");
        }

        static IEnumerator Join(Peer peer)
        {
            peer.manager.StartClient();
            yield return Until(() => peer.manager.isLocalPlayerReady, "The client did not join.");
        }

        static IEnumerator ExpectTeam(Peer on, Peer of, int expected)
        {
            var player = of.manager.localPlayer;
            string who = $"'{on.manager.name}' about '{of.manager.name}'";
            yield return Until(() => on.session.TryGetTeam(player, out _), $"No team: {who}.");
            on.session.TryGetTeam(player, out var team);
            Assert.AreEqual(expected, team, who);
            Assert.IsTrue(on.assigned.TryGetValue(player, out var assigned), $"No event: {who}.");
            Assert.AreEqual(expected, assigned, who);
        }

        static IEnumerator Until(Func<bool> condition, string failure)
        {
            float deadline = Time.realtimeSinceStartup + 5;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), failure);
        }
    }
}
#endif
