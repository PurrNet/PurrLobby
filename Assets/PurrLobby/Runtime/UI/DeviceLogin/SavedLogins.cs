using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace PurrNet.Lobby
{
    /// <summary>
    /// What one owner (a session provider, a login screen) saves per account on this device. Account null is the one every
    /// copy of the game shares: plain PlayerPrefs under the key as it is, where older versions saved it too. A
    /// <see cref="DeviceLogin.separateAccount"/> has its own files in <c>Application.persistentDataPath/PurrLobby/Accounts</c>.
    /// Some keys are free to choose, so any PlayerPrefs key could already hold another saved login, and two owners may use
    /// the same key: files are kept apart by owner, key and account.
    /// </summary>
    public sealed class SavedLogins
    {
        private readonly string _owner;
        private readonly bool _onlyFiles;

        /// <param name="owner">Who saves this. Another owner never sees the files, whatever its keys are.</param>
        /// <param name="onlyFiles">
        /// Use files for the shared account too. For everything older versions didn't save yet: a new PlayerPrefs key could
        /// overwrite a login saved under a key someone configured.
        /// </param>
        public SavedLogins(string owner, bool onlyFiles = false)
        {
            _owner = owner;
            _onlyFiles = onlyFiles;
        }

        // The editor has its own folder, as it has its own PlayerPrefs: it shares persistentDataPath with the builds.
        internal static string folder =>
            Path.Combine(Application.persistentDataPath, "PurrLobby", Application.isEditor ? "EditorAccounts" : "Accounts");

        private bool InPlayerPrefs(string account) => account == null && !_onlyFiles;

        public bool Has(string key, string account) =>
            InPlayerPrefs(account) ? PlayerPrefs.HasKey(key) : File.Exists(PathOf(key, account));

        /// <summary>The saved value, or an empty string.</summary>
        public string Get(string key, string account)
        {
            if (InPlayerPrefs(account))
                return PlayerPrefs.GetString(key, "");

            var value = "";
            Try("read", () =>
            {
                var path = PathOf(key, account);
                if (File.Exists(path))
                    value = File.ReadAllText(path);
            });
            return value;
        }

        public void Set(string key, string value, string account)
        {
            if (InPlayerPrefs(account))
                PlayerPrefs.SetString(key, value);
            else
                Try("save", () => Write(PathOf(key, account), value));
        }

        /// <summary>Saves that something is on; <see cref="Has"/> tells. <see cref="Delete"/> turns it off.</summary>
        public void SetFlag(string key, string account)
        {
            if (InPlayerPrefs(account))
                PlayerPrefs.SetInt(key, 1);
            else
                Set(key, "1", account);
        }

        public void Delete(string key, string account)
        {
            if (InPlayerPrefs(account))
            {
                PlayerPrefs.DeleteKey(key);
                return;
            }

            Try("delete", () =>
            {
                if (!Directory.Exists(folder))
                    return;

                var path = PathOf(key, account);
                File.Delete(path);
                File.Delete(TempOf(path));
            });
        }

        // The lengths keep every owner, key and account apart, the sign the shared account from a name; the hash makes
        // any name a valid file name.
        private string PathOf(string key, string account)
        {
            var id = $"{_owner.Length}.{_owner}.{key.Length}.{key}.{(account == null ? "-" : "+" + account)}";
            using var sha = SHA256.Create();
            var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(id));
            return Path.Combine(folder, BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant());
        }

        private static string TempOf(string path) => path + ".tmp";

        // Never leaves half a login behind when the game is closed in between.
        private static void Write(string path, string value)
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(TempOf(path), value ?? "");

            if (File.Exists(path))
                File.Replace(TempOf(path), path, null);
            else
                File.Move(TempOf(path), path);
        }

        // A full disk or a locked file must not fail the sign-in itself.
        private static void Try(string what, Action action)
        {
            try
            {
                action();
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"[{nameof(SavedLogins)}] Couldn't {what} this copy's saved login data: {e.Message}");
            }
        }
    }
}
