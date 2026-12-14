using System;
using System.Collections;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using PurrNet.UI;
using UnityEngine;
using PurrNet.UI.HeroUI;

namespace PurrNet.Lobby
{
    [DefaultExecutionOrder(-1000)]
    public class DeviceLogin : MonoView
    {
        const string KEY_PREFIX = nameof(DeviceLogin) + "_";
        const string WEBGL_DEVICE_ID_KEY = KEY_PREFIX + "WebGLDeviceId";
        const string NAME_KEY = KEY_PREFIX + nameof(_displayName);
        const string REMEMBER_KEY = KEY_PREFIX + nameof(_rememberMe);
        const string EDITOR_CLONE_ARG = "-name";

        private static readonly SavedLogins Saved = new(nameof(DeviceLogin));

        /// <summary>The argument that gives a copy of a desktop build its own account, see <see cref="separateAccount"/>.</summary>
        public const string AccountArgument = "-purrlobby-account";

        [SerializeField] private RectTransform _content;
        [SerializeField] private TMPro.TMP_InputField _displayName;
        [SerializeField] private ToggleElement _rememberMe;
        [SerializeField] private LoadingOverlay _loadingOverlay;
        [SerializeField] private CloseParentView _closeParentView;

        private string _account;
        private Action _onDone;
        private LoginCallback _onLogin;

        public delegate Task<APIResponse> LoginCallback(string deviceId, string username, bool rememberMe);

        protected override IEnumerator OnEnterTransition() => ViewTransitions.SlideFromBottom(_content);

        protected override IEnumerator OnExitTransition() => ViewTransitions.SlideToTop(_content);

        /// <summary>
        /// The stable device id used as the login credential. WebGL cannot use
        /// SystemInfo.deviceUniqueIdentifier because it is derived from browser and
        /// hardware data rather than a particular user. Store a random id in that
        /// browser profile instead. In the editor the id is salted with the project
        /// path (and the ParrelSync clone name) so clones get distinct accounts.
        /// Desktop builds started with <c>-purrlobby-account</c> get their own id too, see <see cref="separateAccount"/>.
        /// </summary>
        public static string GetDeviceId() => GetDeviceId(separateAccount);

        /// <summary>
        /// The device id of one account on this device: <see cref="separateAccount"/>, or null for the account every copy
        /// shares. A session provider that can't keep a second saved login passes null everywhere.
        /// </summary>
        public static string GetDeviceId(string account) => BuildDeviceId(GetSharedDeviceId(), account);

        private static string GetSharedDeviceId()
        {
#if UNITY_EDITOR
            var salt = Application.dataPath;
            var cloneName = FindValue(Environment.GetCommandLineArgs(), EDITOR_CLONE_ARG);
            if (cloneName != null)
                salt += "|" + cloneName;
            return HashId(salt);
#elif UNITY_WEBGL
            var persistedId = PlayerPrefs.GetString(WEBGL_DEVICE_ID_KEY, null);
            if (!string.IsNullOrEmpty(persistedId))
                return persistedId;

            var generatedId = Guid.NewGuid().ToString("N");
            PlayerPrefs.SetString(WEBGL_DEVICE_ID_KEY, generatedId);
            PlayerPrefs.Save();
            return generatedId;
#else
            return SystemInfo.deviceUniqueIdentifier;
#endif
        }

        /// <summary>
        /// The name a desktop build was started with (<c>Game.exe -purrlobby-account second</c>), or null. Every copy
        /// of the game on one PC is the same player, so give the second copy a name to play with yourself: it
        /// gets its own account and its own saved login. A value starting with <c>-</c> is the next option,
        /// not a name. Always null in the editor, which separates projects and clones by itself.
        /// The argument is PurrLobby's own: a game may already use <c>-name</c> for something else.
        /// </summary>
        public static string separateAccount
        {
            get
            {
#if UNITY_STANDALONE && !UNITY_EDITOR
                return ParseSeparateAccount(Environment.GetCommandLineArgs());
#else
                return null;
#endif
            }
        }

        internal static string ParseSeparateAccount(string[] args)
        {
            var accountName = FindValue(args, AccountArgument);
            return string.IsNullOrWhiteSpace(accountName) || accountName.StartsWith("-") ? null : accountName;
        }

        internal static string BuildDeviceId(string machineId, string account) =>
            account == null ? machineId : HashId(machineId + "|" + account);

        internal static string FindValue(string[] args, string argument)
        {
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == argument)
                    return args[i + 1];
            }

            return null;
        }

        private static string HashId(string value)
        {
            using var sha = SHA256.Create();
            var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(value));
            return BitConverter.ToString(bytes).Replace("-", "")[..32].ToLowerInvariant();
        }

        /// <summary>
        /// True when the user previously logged in here with "remember me" checked —
        /// the session provider can then log in silently instead of showing this view.
        /// </summary>
        public static bool TryGetRememberedLogin(out string deviceId, out string displayName) =>
            TryGetRememberedLogin(separateAccount, out deviceId, out displayName);

        /// <summary>The same for one account, see <see cref="GetDeviceId(string)"/>.</summary>
        public static bool TryGetRememberedLogin(string account, out string deviceId, out string displayName)
        {
            if (Saved.Has(REMEMBER_KEY, account))
            {
                deviceId = GetDeviceId(account);
                displayName = Saved.Get(NAME_KEY, account);
                return true;
            }

            deviceId = null;
            displayName = null;
            return false;
        }

        /// <summary>Forgets the remembered login so an explicit logout doesn't silently log back in.</summary>
        public static void ClearRememberedLogin() => ClearRememberedLogin(separateAccount);

        /// <summary>The same for one account, see <see cref="GetDeviceId(string)"/>.</summary>
        public static void ClearRememberedLogin(string account)
        {
            Saved.Delete(NAME_KEY, account);
            Saved.Delete(REMEMBER_KEY, account);
        }

        public void Setup(Action onDone, LoginCallback loginCallback) => Setup(onDone, loginCallback, separateAccount);

        /// <summary>The same for one account, see <see cref="GetDeviceId(string)"/>.</summary>
        public void Setup(Action onDone, LoginCallback loginCallback, string account)
        {
            _account = account;
            _onDone = onDone;
            _onLogin = loginCallback;
            // This is a required startup step. Dismissing it leaves the session
            // provider awaiting a login that can no longer be completed.
            if (_closeParentView)
                _closeParentView.canClose = false;

            _rememberMe.value = Saved.Has(REMEMBER_KEY, _account);
            if (_rememberMe.value)
                _displayName.text = Saved.Get(NAME_KEY, _account);
        }

        private void Update()
        {
            // Consume back before generic window handlers can dismiss this
            // mandatory view. Successful login still closes it explicitly.
            if (isTopMost && BackInput.WasBackPressed())
                BackInput.TryConsume();
        }

        public void Login()
        {
            if (_rememberMe.value)
            {
                Saved.Set(NAME_KEY, _displayName.text, _account);
                Saved.SetFlag(REMEMBER_KEY, _account);
            }
            else
            {
                ClearRememberedLogin(_account);
            }

            UiTask.Run(HandleLoginAsync, "Login Failed", _loadingOverlay);
        }

        private async Task HandleLoginAsync()
        {
            var response = await _onLogin(GetDeviceId(_account), _displayName.text, _rememberMe.value);

            if (!this)
                return;

            if (!response.success)
            {
                Toaster.Push("Login Failed", response.error, true);
                return;
            }

            _onDone?.Invoke();
            CloseMe();
        }
    }
}
