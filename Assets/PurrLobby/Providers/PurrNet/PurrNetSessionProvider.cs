using System;
using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using PurrNet.Lobby.UI;
using UnityEngine;
using Debug = UnityEngine.Debug;
#if PURR_SERVICES
using PurrNet.Services;
#endif

namespace PurrNet.Lobby.PurrNet
{
    [ProviderDependency("dev.purrnet.services", "PurrServices")]
    [CreateAssetMenu(menuName = "PurrLobby/PurrNet/Session Provider", order = -201)]
    public class PurrNetSessionProvider : SessionProvider
    {
#if PURR_SERVICES
        private const string WEBGL_DEVICE_ID_MIGRATION_KEY =
            nameof(PurrNetSessionProvider) + "_WebGLDeviceIdV1";

        public override bool isLoggedIn => PurrServices.instance.auth.isAuthenticated;

        public override string playerId => PurrServices.instance.auth.playerId;

        public override string playerName => PurrServices.instance.auth.displayName;

        private TaskCompletionSource<bool> _loggingIn;

        // Found by name: older PurrServices versions don't have it.
        private static readonly MethodInfo SeparateSession =
            typeof(PurrServicesSettings).GetMethod("SeparateSavedSession", new[] { typeof(string) });

        private static bool _sessionSeparated;
        private static bool _ignoredWarned;

        // The account this provider signs in, and the only one it may touch here. A PurrServices that can't keep a second
        // saved session makes this copy the same player as the others, but only for this provider: Nakama still can.
        internal static string account => _sessionSeparated ? DeviceLogin.separateAccount : null;

        private static bool accountIgnored => DeviceLogin.separateAccount != null && !_sessionSeparated;

        // Says which saved session came from a guest sign-in, so it is still known after a restart. Only a hash is kept,
        // and never in PlayerPrefs: another provider's saved login may already be under any key there.
        internal const string GuestSessionKey = "GuestSession";
        internal static readonly SavedLogins Saved = new(nameof(PurrNetSessionProvider), onlyFiles: true);

        /// <summary>
        /// A copy started with -purrlobby-account gets its own saved session, so it never reads, replaces or deletes the
        /// one of the other copies on this PC. This has to happen before PurrServices starts and loads the saved session,
        /// so before it is known which session provider the game uses: only PurrLobby's own argument may trigger it.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void SeparateSavedSession()
        {
            var requested = DeviceLogin.separateAccount;
            if (requested == null)
                return;

            _sessionSeparated = SeparateSession != null && (bool)SeparateSession.Invoke(null, new object[] { requested });
        }

        /// <summary>True when starting another copy with -purrlobby-account would make it another player than this one.</summary>
        internal static bool AccountArgumentWouldHelp()
        {
            return SeparateSession != null && !accountIgnored && IsGuestSession(PurrServices.instance.auth.sessionToken, account);
        }

        /// <summary>
        /// True when PurrLobby got this session by signing in with the device id. The player id doesn't tell: a guest who
        /// added a password or Steam keeps it. False for a session the game, or an older PurrLobby, signed in.
        /// </summary>
        internal static bool IsGuestSession(string session, string account) =>
            !string.IsNullOrEmpty(session) &&
            Saved.Get(GuestSessionKey, account) == HashSession(session);

        // Only desktop builds use it, see AccountArgumentWouldHelp; the editor is for the tests.
        [Conditional("UNITY_STANDALONE"), Conditional("UNITY_EDITOR")]
        internal static void RememberGuestSession(string session, string account)
        {
            // A handler of the sign-in event may have signed out again already: there is no session to remember.
            if (string.IsNullOrEmpty(session))
                return;

            Saved.Set(GuestSessionKey, HashSession(session), account);
        }

        private static string HashSession(string session)
        {
            using var sha = SHA256.Create();
            return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(session)));
        }

        public override async Task Login(ViewStack stack)
        {
            var services = PurrServices.instance;
            if (!PurrServicesConfiguration.IsConfigured())
            {
                Toaster.PushError("Online Services Unavailable", PurrServicesConfiguration.UserError);
                throw new InvalidOperationException(PurrServicesConfiguration.DeveloperError);
            }

            if (accountIgnored && !_ignoredWarned)
            {
                // Signing in as someone else would replace the other copies' saved session. Be a plain copy instead.
                _ignoredWarned = true;
                Debug.LogWarning($"[{name}] {DeviceLogin.AccountArgument} was ignored: this copy is the same player as the others " +
                                 "on this PC and shares their saved session, so signing out here deletes it for them too. The argument needs " +
                                 "a PurrServices with PurrServicesSettings.SeparateSavedSession, not used before AfterAssembliesLoaded.");
            }

            if (MigrateWebGlDeviceIdentity() && services.auth.isAuthenticated)
            {
                // Sessions created from Unity's shared WebGL fingerprint still
                // point at the shared account. Drop them once so the persisted
                // per-browser id is actually used for the next device login.
                services.auth.Logout();
            }

            if (services.auth.isAuthenticated)
            {
                var result = await services.auth.ValidateSessionAsync();

                if (result.success)
                    return;

                Debug.LogWarning(result.error);
            }

            // The session expired but the user asked to be remembered: the device id
            // is the credential, so log back in silently instead of prompting again.
            if (DeviceLogin.TryGetRememberedLogin(account, out var deviceId, out var rememberedName))
            {
                var result = await services.auth.LoginAsync(deviceId, rememberedName);

                if (result.success)
                {
                    RememberGuestSession(services.auth.sessionToken, account);
                    return;
                }

                Debug.LogWarning($"[{name}] Silent device login failed: {result.error}");
            }

            _loggingIn = new TaskCompletionSource<bool>();

            var deviceLogin = stack.Push<DeviceLogin>();
            deviceLogin.Setup(SetFlag, Login, account);

            await _loggingIn.Task;
        }

        private static bool MigrateWebGlDeviceIdentity()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            // Ensure the replacement id exists even when a saved auth session
            // would otherwise let startup skip the DeviceLogin view entirely.
            _ = DeviceLogin.GetDeviceId(account);

            if (PlayerPrefs.HasKey(WEBGL_DEVICE_ID_MIGRATION_KEY))
                return false;

            PlayerPrefs.SetInt(WEBGL_DEVICE_ID_MIGRATION_KEY, 1);
            PlayerPrefs.Save();
            return true;
#else
            return false;
#endif
        }

        void SetFlag()
        {
            _loggingIn.TrySetResult(true);
        }

        async Task<APIResponse> Login(string deviceId, string displayName, bool rememberMe)
        {
            var services = PurrServices.instance;
            if (!PurrServicesConfiguration.IsConfigured())
            {
                PurrServicesConfiguration.LogDeveloperError(this);
                return APIResponse.Failure(PurrServicesConfiguration.UserError);
            }

            var result = await services.auth.LoginAsync(deviceId, displayName);

            if (!result.success)
                return APIResponse.Failure(result.error);

            RememberGuestSession(services.auth.sessionToken, account);

            // The device already had an account: the server keeps its original display
            // name and ignores the typed one. Say so instead of silently swapping.
            var actualName = services.auth.displayName;
            if (!string.IsNullOrEmpty(displayName) && !string.IsNullOrEmpty(actualName) && actualName != displayName)
                Toaster.Push("Welcome back", $"This device already has an account — logged in as {actualName}.");

            return APIResponse.Success();
        }

        public override Task Logout()
        {
            // Forget the remembered device login too, otherwise the next Login()
            // silently signs straight back in and logout appears to do nothing.
            DeviceLogin.ClearRememberedLogin(account);

            var services = PurrServices.instance;
            services.auth.Logout();
            return Task.CompletedTask;
        }
#else
        public override bool isLoggedIn => false;

        public override string playerId => null;

        public override string playerName => null;

        public override Task Login(ViewStack stack)
        {
            Debug.LogError($"[{name}] PurrServices is not installed. Install it from this provider's inspector.");
            return Task.CompletedTask;
        }

        public override Task Logout() => Task.CompletedTask;
#endif
    }
}
