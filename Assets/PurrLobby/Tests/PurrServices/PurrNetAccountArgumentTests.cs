using System;
using NUnit.Framework;
using PurrNet.Lobby.PurrNet;
using UnityEngine;

namespace PurrNet.Lobby.PurrServices.Tests
{
    /// <summary>"Already in lobby" only suggests -purrlobby-account to a guest, also when the session was restored.</summary>
    public class PurrNetAccountArgumentTests
    {
        private static SavedLogins Saved => PurrNetSessionProvider.Saved;
        private const string Key = PurrNetSessionProvider.GuestSessionKey;

        private string _account;

        [SetUp]
        public void SetUp() => _account = "PurrNetAccountArgumentTests-" + Guid.NewGuid().ToString("N");

        [TearDown]
        public void TearDown() => Saved.Delete(Key, _account);

        [Test]
        public void GuestSession_IsKnownAgainAfterARestart()
        {
            PurrNetSessionProvider.RememberGuestSession("guest-session", _account);

            Assert.IsTrue(PurrNetSessionProvider.IsGuestSession("guest-session", _account));
            StringAssert.DoesNotContain("guest-session", Saved.Get(Key, _account), "the token itself isn't saved twice");
        }

        [Test]
        public void PasswordSessionOfTheSameAccount_IsNotAGuestSession()
        {
            PurrNetSessionProvider.RememberGuestSession("guest-session", _account);

            Assert.IsFalse(PurrNetSessionProvider.IsGuestSession("password-session", _account));
        }

        [TestCase(null)]
        [TestCase("")]
        public void SignedOutAgainDuringTheSignIn_IsNotRememberedAndDoesNotFail(string session)
        {
            Assert.DoesNotThrow(() => PurrNetSessionProvider.RememberGuestSession(session, _account));
            Assert.IsFalse(Saved.Has(Key, _account));
        }

        [Test]
        public void SessionOfUnknownOrigin_IsNotAGuestSession()
        {
            Assert.IsFalse(PurrNetSessionProvider.IsGuestSession("restored-session", _account));
            Assert.IsFalse(PurrNetSessionProvider.IsGuestSession("", _account));
            Assert.IsFalse(PurrNetSessionProvider.IsGuestSession(null, _account));
        }

        [TestCase("PurrNetSessionProvider_GuestSession", false)]
        [TestCase("PurrNetSessionProvider_GuestSession", true)]
        [TestCase(Key, false)]
        [TestCase(Key, true)]
        public void GuestSignIn_KeepsANakamaLoginSavedUnderAnyKey(string nakamaKey, bool named)
        {
            // Nakama's key is free to choose. The shared account has only these records, so the real ones are put back.
            var nakama = new SavedLogins("NakamaSessionProvider");
            var account = named ? _account : null;
            var oldLogin = PlayerPrefs.HasKey(nakamaKey) ? PlayerPrefs.GetString(nakamaKey) : null;
            var oldGuest = Saved.Has(Key, account) ? Saved.Get(Key, account) : null;
            try
            {
                nakama.Set(nakamaKey, "auth|refresh", account);

                PurrNetSessionProvider.RememberGuestSession("guest-session", account);

                Assert.IsTrue(PurrNetSessionProvider.IsGuestSession("guest-session", account));
                Assert.AreEqual("auth|refresh", nakama.Get(nakamaKey, account));

                nakama.Delete(nakamaKey, account);
                Assert.IsTrue(PurrNetSessionProvider.IsGuestSession("guest-session", account), "Nakama's logout");
            }
            finally
            {
                nakama.Delete(nakamaKey, account);
                Saved.Delete(Key, account);
                if (oldLogin != null)
                    PlayerPrefs.SetString(nakamaKey, oldLogin);
                if (oldGuest != null)
                    Saved.Set(Key, oldGuest, account);
                PlayerPrefs.Save();
            }
        }
    }
}
