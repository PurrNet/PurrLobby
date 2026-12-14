using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace PurrNet.Lobby.Tests
{
    /// <summary>Two copies of a build on one PC: a copy started with -purrlobby-account is another player with its own saved login.</summary>
    public class DeviceLoginAccountTests
    {
        private const string MachineId = "e0ded0eb-this-pc";

        // Saved logins are real PlayerPrefs and files of whoever runs the tests: every test uses names of its own.
        private string _unique;
        private SavedLogins _saved;

        [SetUp]
        public void SetUp()
        {
            _unique = "DeviceLoginAccountTests-" + Guid.NewGuid().ToString("N");
            _saved = new SavedLogins(_unique);
        }

        [Test]
        public void BuildWithoutName_KeepsThisPcsId()
        {
            var account = DeviceLogin.ParseSeparateAccount(new[] { "Game.exe", "-batchmode" });

            Assert.IsNull(account);
            Assert.AreEqual(MachineId, DeviceLogin.BuildDeviceId(MachineId, account));
        }

        [Test]
        public void BuildWithName_IsAnotherPlayer()
        {
            var account = DeviceLogin.ParseSeparateAccount(new[] { "Game.exe", DeviceLogin.AccountArgument, "second", "-batchmode" });

            Assert.AreEqual("second", account);
            var id = DeviceLogin.BuildDeviceId(MachineId, account);
            Assert.AreNotEqual(MachineId, id);
            Assert.AreEqual(id, DeviceLogin.BuildDeviceId(MachineId, "second"), "the same name is the same player next time");
            Assert.AreNotEqual(id, DeviceLogin.BuildDeviceId(MachineId, "third"));
            Assert.AreNotEqual(id, DeviceLogin.BuildDeviceId("another-pc", "second"));
        }

        [TestCase(false)]
        [TestCase(true)] // any key is allowed, also one that looks like a named login's
        public void SavedLoginOfAnOlderVersion_IsKeptAndNeverTouchedByANamedCopy(bool looksNamed)
        {
            var auth = _unique;
            var account = _unique + "-test";
            var key = looksNamed ? $"DeviceLogin_Account.{auth.Length}.{auth}.{account}" : auth;

            // Older versions wrote straight to PlayerPrefs, under the key as configured.
            PlayerPrefs.SetString(key, "old|tokens");
            try
            {
                foreach (var configured in new[] { auth, key })
                {
                    Assert.IsFalse(_saved.Has(configured, account), "restore");
                    Assert.AreEqual("", _saved.Get(configured, account));

                    _saved.Set(configured, "first", account);
                    _saved.Set(configured, "named|tokens", account);
                    Assert.AreEqual("named|tokens", _saved.Get(configured, account));
                    Assert.AreEqual("old|tokens", PlayerPrefs.GetString(key), "save");

                    _saved.Delete(configured, account);
                    Assert.IsFalse(_saved.Has(configured, account));
                    Assert.AreEqual("old|tokens", PlayerPrefs.GetString(key), "logout");
                }

                Assert.IsTrue(_saved.Has(key, null));
                Assert.AreEqual("old|tokens", _saved.Get(key, null), "the updated copy without a name is still signed in");
            }
            finally
            {
                PlayerPrefs.DeleteKey(key);
                _saved.Delete(auth, account);
                _saved.Delete(key, account);
            }
        }

        [TestCase("auth", "a_b", "auth_a", "b")]
        [TestCase("auth", "a.b", "auth.a", "b")]
        [TestCase("auth", "Test", "auth", "test")]
        public void NamedSavedLogins_NeverShareAFile(string key, string account, string otherKey, string otherAccount)
        {
            key = _unique + key;
            otherKey = _unique + otherKey;
            try
            {
                _saved.Set(key, "mine", account);
                Assert.IsFalse(_saved.Has(otherKey, otherAccount));
            }
            finally
            {
                _saved.Delete(key, account);
            }
        }

        [TestCase("test")]
        [TestCase(null)]
        public void OwnersUsingTheSameKey_NeverShareAFile(string account)
        {
            // Nakama's key is free to choose, so it can be exactly the one PurrLobby itself uses somewhere.
            var other = new SavedLogins(_unique + "-other", onlyFiles: true);
            var mine = new SavedLogins(_unique, onlyFiles: true);
            try
            {
                mine.Set("key", "mine", account);
                Assert.IsFalse(other.Has("key", account));

                other.Set("key", "other", account);
                Assert.AreEqual("mine", mine.Get("key", account));

                other.Delete("key", account);
                Assert.AreEqual("mine", mine.Get("key", account));
            }
            finally
            {
                mine.Delete("key", account);
                other.Delete("key", account);
            }
        }

        [Test]
        public void OnlyFiles_LeavesPlayerPrefsAloneForTheSharedAccountToo()
        {
            var saved = new SavedLogins(_unique, onlyFiles: true);
            PlayerPrefs.SetString(_unique, "old|tokens");
            try
            {
                Assert.IsFalse(saved.Has(_unique, null));
                saved.Set(_unique, "new", null);
                Assert.AreEqual("new", saved.Get(_unique, null));
                Assert.IsFalse(saved.Has(_unique, ""), "the shared account is no name");
                Assert.AreEqual("old|tokens", PlayerPrefs.GetString(_unique));

                saved.Delete(_unique, null);
                Assert.IsFalse(saved.Has(_unique, null));
                Assert.AreEqual("old|tokens", PlayerPrefs.GetString(_unique));
            }
            finally
            {
                PlayerPrefs.DeleteKey(_unique);
                saved.Delete(_unique, null);
            }
        }

        [Test]
        public void NamedSavedLogin_ThatCannotBeWritten_WarnsInsteadOfFailingTheSignIn()
        {
            var account = _unique;
            var saved = _unique + "-saved"; // also finds the file
            try
            {
                _saved.Set("auth", saved, account);
                var path = Directory.GetFiles(SavedLogins.folder).Single(f => File.ReadAllText(f) == saved);
                using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    LogAssert.Expect(LogType.Warning, new Regex("Couldn't save this copy's saved login"));
                    Assert.DoesNotThrow(() => _saved.Set("auth", "new", account));
                }

                Assert.AreEqual(saved, _saved.Get("auth", account));
            }
            finally
            {
                _saved.Delete("auth", account);
            }
        }

        [Test]
        public void ProviderWithoutSeparateAccounts_LeavesTheNamedLoginOfAnotherProviderAlone()
        {
            // The shared account has only these keys, so here the real ones are put back exactly as they were.
            const string nameKey = "DeviceLogin__displayName";
            const string rememberKey = "DeviceLogin__rememberMe";
            var account = _unique;
            var deviceLogin = new SavedLogins(nameof(DeviceLogin));
            var sharedName = PlayerPrefs.HasKey(nameKey) ? PlayerPrefs.GetString(nameKey) : null;
            int? sharedRemember = PlayerPrefs.HasKey(rememberKey) ? PlayerPrefs.GetInt(rememberKey) : null;
            try
            {
                deviceLogin.Set(nameKey, "Bob", account);
                deviceLogin.SetFlag(rememberKey, account);

                // What such a provider does on logout: it uses the shared account, whatever the copy was started with.
                DeviceLogin.ClearRememberedLogin(null);

                Assert.IsFalse(DeviceLogin.TryGetRememberedLogin(null, out _, out _));
                Assert.IsTrue(DeviceLogin.TryGetRememberedLogin(account, out var id, out var remembered));
                Assert.AreEqual("Bob", remembered);
                Assert.AreEqual(DeviceLogin.GetDeviceId(account), id);
                Assert.AreNotEqual(DeviceLogin.GetDeviceId(null), id);

                DeviceLogin.ClearRememberedLogin(account);
                Assert.IsFalse(DeviceLogin.TryGetRememberedLogin(account, out _, out _));
            }
            finally
            {
                DeviceLogin.ClearRememberedLogin(account);
                if (sharedName != null)
                    PlayerPrefs.SetString(nameKey, sharedName);
                if (sharedRemember.HasValue)
                    PlayerPrefs.SetInt(rememberKey, sharedRemember.Value);
                PlayerPrefs.Save();
            }
        }

        [Test]
        public void NameWithoutAValue_IsIgnored()
        {
            Assert.IsNull(DeviceLogin.ParseSeparateAccount(new[] { "Game.exe", DeviceLogin.AccountArgument }));
            Assert.IsNull(DeviceLogin.ParseSeparateAccount(new[] { "Game.exe", DeviceLogin.AccountArgument, " " }));
            Assert.IsNull(DeviceLogin.ParseSeparateAccount(new[] { "Game.exe", DeviceLogin.AccountArgument, "-batchmode" }));
        }

        [Test]
        public void GameAlreadyUsingName_KeepsItsAccountAndSavedLogin()
        {
            Assert.IsNull(DeviceLogin.ParseSeparateAccount(new[] { "Game.exe", "-name", "second" }));
        }

        [Test]
        public void EditorClone_KeepsWhateverFollowsName()
        {
            Assert.AreEqual("-clone", DeviceLogin.FindValue(new[] { "Unity.exe", "-name", "-clone" }, "-name"));
        }

        [Test]
        public void Editor_HasNoSeparateAccount()
        {
            Assert.IsNull(DeviceLogin.separateAccount);
        }
    }
}
