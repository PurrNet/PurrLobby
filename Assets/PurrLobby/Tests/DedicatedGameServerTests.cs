using System.Collections.Generic;
using NUnit.Framework;

namespace PurrNet.Lobby.Tests
{
    /// <summary>What a game build started as a lobby's server reads, says and does.</summary>
    public class DedicatedGameServerTests
    {
        static DedicatedGameServer.Settings Read(params string[] pairs)
        {
            var values = new Dictionary<string, string>();
            for (int i = 0; i < pairs.Length; i += 2) values[pairs[i]] = pairs[i + 1];
            return DedicatedGameServer.Settings.Read(name => values.TryGetValue(name, out var value) ? value : null);
        }

        [Test]
        public void AnOrdinaryGameIsNotAServer() => Assert.IsNull(Read());

        [Test]
        public void AGameThatPurrNetEndedWhileItWasOpeningDoesNotGoOn()
        {
            var ended = new DedicatedGameServer.Course();
            Assert.IsFalse(ended.TryEnd(), "it is not open yet, so there is nothing to end");
            Assert.IsFalse(ended.TryOpen(), "it heard that before");
            Assert.IsFalse(ended.isOpen);

            var played = new DedicatedGameServer.Course();
            Assert.IsTrue(played.TryOpen());
            Assert.IsTrue(played.isOpen);
            Assert.IsTrue(played.TryEnd());
            Assert.IsFalse(played.isOpen);
            Assert.IsFalse(played.TryEnd(), "it ends once");
        }

        [Test]
        public void TheStartVariablesMakeItAServer()
        {
            var settings = Read("PURR_SERVER_KEY", "gsk_1", "PURR_REPORT_URL", "https://example.com/g1",
                "PURR_SERVER_ADDRESS", "203.0.113.7", "PURR_SERVER_PORT", "30123", "PURR_LISTEN_PORT", "7777");
            Assert.AreEqual("gsk_1", settings.serverKey);
            Assert.AreEqual("https://example.com/g1", settings.reportUrl);
            Assert.AreEqual(7777, settings.listenPort);
            Assert.AreEqual("{\"state\":\"running\",\"address\":\"203.0.113.7\",\"port\":30123}", settings.RunningReport());
        }

        [Test]
        public void ItListensOnThePortPlayersUseUnlessToldOtherwise() =>
            Assert.AreEqual(30123, Read("PURR_SERVER_KEY", "k", "PURR_REPORT_URL", "u", "PURR_SERVER_ADDRESS", "a", "PURR_SERVER_PORT", "30123").listenPort);

        [Test]
        public void TheReportAddressSaysWhetherItRunsAMatch()
        {
            static DedicatedGameServer.Settings At(string url) =>
                Read("PURR_SERVER_KEY", "k", "PURR_REPORT_URL", url, "PURR_SERVER_ADDRESS", "a", "PURR_SERVER_PORT", "7777");
            var lobby = At("https://example.com/api/game-servers/g1");
            Assert.IsNull(lobby.matchId);
            Assert.AreEqual("g1", lobby.gameId);
            Assert.AreEqual("https://example.com/api/game-servers/g1/verify", lobby.ActionUrl("verify"));
            var match = At("https://example.com/api/game-servers/g1?match=g1");
            Assert.AreEqual("g1", match.matchId);
            Assert.AreEqual("g1", match.gameId);
            Assert.AreEqual("https://example.com/api/game-servers/g1/verify", match.ActionUrl("verify"));
        }

        [Test]
        public void APlayerItLetInComesBackWithoutTheLobbyOnlyWherePlayersMayLeaveIt()
        {
            var may = new DedicatedGameServer.KnownPlayers("{\"state\":\"running\",\"playersMayLeaveLobby\":true}");
            Assert.IsFalse(may.Knows("ann", "pass"));
            may.Add("ann", "pass");
            Assert.IsTrue(may.Knows("ann", "pass"));
            Assert.IsFalse(may.Knows("ann", "guess"));
            Assert.IsFalse(may.Knows("bob", "pass"));

            var mayNot = new DedicatedGameServer.KnownPlayers("{\"state\":\"running\"}");
            mayNot.Add("ann", "pass");
            Assert.IsFalse(mayNot.Knows("ann", "pass"), "PurrNet is asked each time: they may have been kicked");
        }

        [Test]
        public void EveryServerHasASocketThatShowsPurrNetItIsThere()
        {
            static DedicatedGameServer.Settings At(string url) =>
                Read("PURR_SERVER_KEY", "k", "PURR_REPORT_URL", url, "PURR_SERVER_ADDRESS", "a", "PURR_SERVER_PORT", "7777");
            Assert.AreEqual("wss://example.com/ws/game-servers/g1", At("https://example.com/api/game-servers/g1").socketUrl);
            Assert.AreEqual("ws://127.0.0.1:5173/ws/game-servers/g1", At("http://127.0.0.1:5173/api/game-servers/g1").socketUrl);
            Assert.AreEqual("wss://example.com/ws/game-servers/g1", At("https://example.com/api/game-servers/g1?match=g1").socketUrl,
                "a match's server too, or one that is killed leaves its match active");
        }

        [Test]
        public void AKickNamesWhoMustGoAndNothingElseDoes()
        {
            CollectionAssert.AreEqual(new[] { "ann", "bob" }, DedicatedGameServer.Kicked("{\"type\":\"kicked\",\"playerIds\":[\"ann\",\"bob\"]}"));
            CollectionAssert.IsEmpty(DedicatedGameServer.Kicked("{\"type\":\"ping\"}"));
            CollectionAssert.IsEmpty(DedicatedGameServer.Kicked("{\"type\":\"authenticated\"}"));
            CollectionAssert.IsEmpty(DedicatedGameServer.Kicked("not json"));
        }

        [Test]
        public void AKickedPlayerItKnewIsNoLongerLetBackIn()
        {
            var known = new DedicatedGameServer.KnownPlayers("{\"state\":\"running\",\"playersMayLeaveLobby\":true}");
            known.Add("ann", "pass");
            known.Add("bob", "pass2");
            known.Forget("ann");
            Assert.IsFalse(known.Knows("ann", "pass"));
            Assert.IsTrue(known.Knows("bob", "pass2"));
        }

        [TestCase(1, "{\"resultId\":\"m1\",\"winningTeam\":1}")]
        [TestCase(null, "{\"resultId\":\"m1\",\"winningTeam\":null}")]
        public void AResultNamesTheWinnerOrNobody(int? winner, string expected) =>
            Assert.AreEqual(expected, DedicatedGameServer.ResultReport("m1", winner));

        [TestCase("PURR_REPORT_URL")]
        [TestCase("PURR_SERVER_ADDRESS")]
        [TestCase("PURR_SERVER_PORT")]
        public void AMissingVariableIsNamed(string missing)
        {
            var pairs = new List<string>();
            foreach (var (name, value) in new[] { ("PURR_SERVER_KEY", "k"), ("PURR_REPORT_URL", "u"), ("PURR_SERVER_ADDRESS", "a"), ("PURR_SERVER_PORT", "7777") })
                if (name != missing) { pairs.Add(name); pairs.Add(value); }
            var error = Assert.Throws<System.InvalidOperationException>(() => Read(pairs.ToArray()));
            StringAssert.Contains(missing, error.Message);
        }

        [TestCase("0")]
        [TestCase("65536")]
        [TestCase("game")]
        public void APortThatIsNoneIsNamed(string port)
        {
            var error = Assert.Throws<System.InvalidOperationException>(() =>
                Read("PURR_SERVER_KEY", "k", "PURR_REPORT_URL", "u", "PURR_SERVER_ADDRESS", "a", "PURR_SERVER_PORT", port));
            StringAssert.Contains("PURR_SERVER_PORT", error.Message);
            StringAssert.Contains(port, error.Message);
        }

        const string EdgegapPorts = "{\"ports\":{\"web\":{\"name\":\"web\",\"internal\":8080,\"external\":31000,\"protocol\":\"TCP\"},"
            + "\"gameport\":{\"name\":\"gameport\",\"internal\":7777,\"external\":31504,\"protocol\":\"UDP\"}}}";

        [Test]
        public void OnGameyeItReadsItsOwnAddress()
        {
            var settings = Read("PURR_SERVER_KEY", "k", "PURR_REPORT_URL", "u", "PURR_LISTEN_PORT", "7777",
                "GAMEYE_IP", "203.0.113.42", "GAMEYE_PORT_UDP_7777", "25159");
            Assert.AreEqual("{\"state\":\"running\",\"address\":\"203.0.113.42\",\"port\":25159}", settings.RunningReport());
            Assert.AreEqual(7777, settings.listenPort);
        }

        [Test]
        public void OnEdgegapItReadsItsOwnAddress()
        {
            var settings = Read("PURR_SERVER_KEY", "k", "PURR_REPORT_URL", "u", "PURR_LISTEN_PORT", "7777",
                "ARBITRIUM_PUBLIC_IP", "203.0.113.43", "ARBITRIUM_PORTS_MAPPING", EdgegapPorts);
            Assert.AreEqual("{\"state\":\"running\",\"address\":\"203.0.113.43\",\"port\":31504}", settings.RunningReport());
            Assert.AreEqual(7777, settings.listenPort);
        }

        [Test]
        public void AnAddressYouSetWinsOverTheProviders()
        {
            var settings = Read("PURR_SERVER_KEY", "k", "PURR_REPORT_URL", "u", "PURR_LISTEN_PORT", "7777",
                "PURR_SERVER_ADDRESS", "play.example.com", "PURR_SERVER_PORT", "443",
                "GAMEYE_IP", "203.0.113.42", "GAMEYE_PORT_UDP_7777", "25159");
            Assert.AreEqual("{\"state\":\"running\",\"address\":\"play.example.com\",\"port\":443}", settings.RunningReport());
        }

        [TestCase("GAMEYE_IP", "GAMEYE_PORT_UDP_7777", "25159")]
        [TestCase("ARBITRIUM_PUBLIC_IP", "ARBITRIUM_PORTS_MAPPING", EdgegapPorts)]
        public void OnAProviderItAsksForThePortItListensOn(string ipVariable, string portVariable, string ports)
        {
            var error = Assert.Throws<System.InvalidOperationException>(() =>
                Read("PURR_SERVER_KEY", "k", "PURR_REPORT_URL", "u", ipVariable, "203.0.113.42", portVariable, ports));
            StringAssert.Contains("PURR_LISTEN_PORT", error.Message);
        }

        [TestCase("GAMEYE_IP", "GAMEYE_PORT_UDP_7777", "25159")]
        [TestCase("ARBITRIUM_PUBLIC_IP", "ARBITRIUM_PORTS_MAPPING", EdgegapPorts)]
        [TestCase("ARBITRIUM_PUBLIC_IP", "ARBITRIUM_PORTS_MAPPING", "not json")]
        public void APortTheProviderDoesNotOpenIsNamed(string ipVariable, string portVariable, string ports)
        {
            var error = Assert.Throws<System.InvalidOperationException>(() =>
                Read("PURR_SERVER_KEY", "k", "PURR_REPORT_URL", "u", "PURR_LISTEN_PORT", "5000", ipVariable, "203.0.113.42", portVariable, ports));
            StringAssert.Contains("UDP port 5000", error.Message);
        }

        [Test]
        public void ItEndsOnceEveryoneLeftAndNotBefore()
        {
            var empty = new DedicatedGameServer.EmptyClock(firstPlayerWait: 300, emptyWait: 60);
            Assert.IsFalse(empty.IsOver(0, 0));
            Assert.IsFalse(empty.IsOver(0, 299), "players are still loading");
            Assert.IsFalse(empty.IsOver(2, 299));
            Assert.IsFalse(empty.IsOver(0, 300));
            Assert.IsFalse(empty.IsOver(1, 350), "someone reconnected");
            Assert.IsFalse(empty.IsOver(0, 360));
            Assert.IsFalse(empty.IsOver(0, 419));
            Assert.IsTrue(empty.IsOver(0, 420));
        }

        [Test]
        public void ItEndsByItselfAMinuteAfterItShouldHaveBeenStopped()
        {
            var clock = new DedicatedGameServer.EmptyClock(300, 60);
            clock.EndAfter("{\"state\":\"running\",\"secondsLeft\":600}", 10);
            Assert.IsFalse(clock.IsOver(4, 669));
            Assert.IsTrue(clock.IsOver(4, 670));

            var unlimited = new DedicatedGameServer.EmptyClock(300, 60);
            unlimited.EndAfter("{\"state\":\"running\"}", 10);
            Assert.IsFalse(unlimited.IsOver(4, 1_000_000), "an answer without a limit sets none");
        }

        [Test]
        public void ItEndsWhenNobodyEverCame()
        {
            var empty = new DedicatedGameServer.EmptyClock(firstPlayerWait: 300, emptyWait: 60);
            Assert.IsFalse(empty.IsOver(0, 10));
            Assert.IsTrue(empty.IsOver(0, 310));
        }

        [TestCase(200L, "Done")]
        [TestCase(0L, "Retry")]
        [TestCase(429L, "Retry")]
        [TestCase(503L, "Retry")]
        [TestCase(409L, "Stop")]
        [TestCase(401L, "Stop")]
        public void AReportIsSentAgainOnlyWhenThatCanHelp(long status, string expected) =>
            Assert.AreEqual(expected, DedicatedGameServer.Judge(status).ToString());
    }
}
