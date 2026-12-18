using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using SnakeClub.Core;
using UnityEngine;
using UnityEngine.Networking;
#if SNAKE_DOUYIN_TTSDK && UNITY_WEBGL && !UNITY_EDITOR
using TTSDK;
using TTSDK.UNBridgeLib.LitJson;
#endif

namespace SnakeClub
{
    [Serializable] public sealed class GameConfiguration
    {
        // Missing configuration must not silently point a player at a local
        // development service. Developer builds can explicitly set URLs.
        public string serverUrl = "";
        public string apiUrl = "";
        public string rewardedAdUnitId = "";
        public bool allowDevLogin;
        public bool allowReferenceSkinPreview;
        public bool experimentalReference3D;
        public bool Reference3DPreview => allowReferenceSkinPreview && experimentalReference3D;
        public bool experimentalFixedPve;
        public bool experimentalStrengthPve;
        public bool experimentalBiteGuard;
        public bool experimentalOpportunitySpawn;
        public bool experimentalMultiOpening;
        public bool experimentalLocalGrowth;
        public bool experimentalProtectedBite;
        public bool experimentalBoostReserve;
        public bool experimentalAlignedOpening;
        public bool experimentalBoostComparison;
        public bool experimentalFixedPveServer;
        public bool experimentalStrengthPveServer;
        public bool experimentalLocalStrengthPveServer;
        public bool experimentalLocalStrengthPveV16;
        public bool experimentalLocalStrengthPveV17;
        public bool experimentalLocalStrengthPveGrowth;
        public bool experimentalComparison;
        public bool experimentalGuardComparison;
        // Platform credentials and session tokens must only go to an explicit
        // HTTPS origin; query/fragment and embedded credentials are ambiguous
        // when the API path is appended.
        public static bool SecureDouyinApiUrl(string value) => !string.IsNullOrWhiteSpace(value) && value == value.Trim() &&
            Uri.TryCreate(value, UriKind.Absolute, out var url) && url.Scheme == Uri.UriSchemeHttps &&
            !string.IsNullOrEmpty(url.Host) && string.IsNullOrEmpty(url.UserInfo) &&
            string.IsNullOrEmpty(url.Query) && string.IsNullOrEmpty(url.Fragment);
        public bool HasAccountService(bool douyin) => douyin ? SecureDouyinApiUrl(apiUrl) : !string.IsNullOrWhiteSpace(apiUrl);
        public bool AccountServiceConfigured
        {
            get
            {
#if SNAKE_DOUYIN_TTSDK && UNITY_WEBGL && !UNITY_EDITOR
                return HasAccountService(true);
#else
                return HasAccountService(false);
#endif
            }
        }
        public bool ComparisonPreview => experimentalComparison && !allowDevLogin && !experimentalFixedPve && !experimentalFixedPveServer && !experimentalStrengthPveServer && !experimentalLocalStrengthPveServer &&
            string.IsNullOrWhiteSpace(apiUrl) && string.IsNullOrWhiteSpace(serverUrl);
        // Explicit development-only loopback preview; no platform identity or remote host.
        public bool FixedPveServerPreview
        {
            get
            {
#if SNAKE_DOUYIN_TTSDK && UNITY_WEBGL && !UNITY_EDITOR
                return false;
#else
                return experimentalFixedPveServer && !experimentalStrengthPveServer && !experimentalLocalStrengthPveServer && allowDevLogin &&
                    string.IsNullOrWhiteSpace(serverUrl) && Uri.TryCreate(apiUrl, UriKind.Absolute, out var url) &&
                    url.Scheme == Uri.UriSchemeHttp && url.Host == "127.0.0.1" && string.IsNullOrEmpty(url.UserInfo) &&
                    url.AbsolutePath == "/" && string.IsNullOrEmpty(url.Query) && string.IsNullOrEmpty(url.Fragment);
#endif
            }
        }
        // The server-backed strength experiment is independently opt-in and
        // restricted to the same loopback-only, non-Douyin development context.
        public bool StrengthPveServerPreview
        {
            get
            {
#if SNAKE_DOUYIN_TTSDK && UNITY_WEBGL && !UNITY_EDITOR
                return false;
#else
                return experimentalStrengthPveServer && !experimentalLocalStrengthPveServer && !experimentalFixedPveServer && !experimentalFixedPve &&
                    !experimentalStrengthPve && !experimentalComparison && allowDevLogin &&
                    string.IsNullOrWhiteSpace(serverUrl) && Uri.TryCreate(apiUrl, UriKind.Absolute, out var url) &&
                    url.Scheme == Uri.UriSchemeHttp && url.Host == "127.0.0.1" && string.IsNullOrEmpty(url.UserInfo) &&
                    url.AbsolutePath == "/" && string.IsNullOrEmpty(url.Query) && string.IsNullOrEmpty(url.Fragment);
#endif
            }
        }
        // This separate v13 verifier is available only to an explicit local
        // development build; it must never become a Douyin/reward pathway.
        public bool LocalStrengthPveServerPreview
        {
            get
            {
#if SNAKE_DOUYIN_TTSDK && !UNITY_EDITOR
                return false;
#else
                return experimentalLocalStrengthPveServer && !(experimentalLocalStrengthPveV16 && experimentalLocalStrengthPveV17) &&
                    !(experimentalLocalStrengthPveGrowth && (experimentalLocalStrengthPveV16 || experimentalLocalStrengthPveV17)) && !experimentalStrengthPveServer && !experimentalFixedPveServer &&
                    !experimentalFixedPve && !experimentalStrengthPve && !experimentalComparison && allowDevLogin &&
                    string.IsNullOrWhiteSpace(serverUrl) && Uri.TryCreate(apiUrl, UriKind.Absolute, out var url) &&
                    url.Scheme == Uri.UriSchemeHttp && url.Host == "127.0.0.1" && string.IsNullOrEmpty(url.UserInfo) &&
                    url.AbsolutePath == "/" && string.IsNullOrEmpty(url.Query) && string.IsNullOrEmpty(url.Fragment);
#endif
            }
        }
        public bool LocalStrengthPveV16ServerPreview => LocalStrengthPveServerPreview && experimentalLocalStrengthPveV16;
        public bool LocalStrengthPveV17ServerPreview => LocalStrengthPveServerPreview && experimentalLocalStrengthPveV17;
        public bool LocalStrengthPveGrowthServerPreview => LocalStrengthPveServerPreview && experimentalLocalStrengthPveGrowth;
        // Preview is allowed only in a deliberately isolated offline build.
        public bool FixedPvePreview => experimentalFixedPve && !experimentalStrengthPveServer && !experimentalLocalStrengthPveServer && !allowDevLogin &&
            string.IsNullOrWhiteSpace(apiUrl) && string.IsNullOrWhiteSpace(serverUrl);
        public bool StrengthPvePreview => experimentalStrengthPve && FixedPvePreview && !experimentalFixedPveServer && !experimentalComparison;
        public bool BiteGuardPreview => experimentalBiteGuard && StrengthPvePreview && !experimentalLocalGrowth && !experimentalMultiOpening;
        public bool OpportunitySpawnPreview => experimentalOpportunitySpawn && StrengthPvePreview && !experimentalBiteGuard && !experimentalGuardComparison && !experimentalLocalGrowth && !experimentalMultiOpening;
        // The main match is always device-local practice, even when an account
        // service is configured or connected. Explicit experiments keep their
        // own isolated rules; this flag never authorizes account settlement.
        public bool DefaultOfflineGrowth =>
            !experimentalFixedPve && !experimentalStrengthPve && !experimentalBiteGuard && !experimentalOpportunitySpawn &&
            !experimentalMultiOpening && !experimentalLocalGrowth && !experimentalProtectedBite && !experimentalComparison && !experimentalGuardComparison &&
            !experimentalFixedPveServer && !experimentalStrengthPveServer && !experimentalLocalStrengthPveServer &&
            !experimentalLocalStrengthPveV16 && !experimentalLocalStrengthPveV17 && !experimentalLocalStrengthPveGrowth;
        // This candidate cannot run in a connected or server-verification build.
        public bool BoostReservePreview => experimentalBoostReserve && DefaultOfflineGrowth && !experimentalAlignedOpening && !allowDevLogin &&
            string.IsNullOrWhiteSpace(apiUrl) && string.IsNullOrWhiteSpace(serverUrl);
        // The aligned-opening candidate is an isolated offline-only rules version
        // that gives opponents the same first-run protection as the player. It is
        // mutually exclusive with the other DefaultOfflineGrowth candidate so a
        // world never carries two rule markers at once.
        public bool AlignedOpeningPreview => experimentalAlignedOpening && DefaultOfflineGrowth && !experimentalBoostReserve && !allowDevLogin &&
            string.IsNullOrWhiteSpace(apiUrl) && string.IsNullOrWhiteSpace(serverUrl);
        public bool BoostComparisonPreview => experimentalBoostComparison && BoostReservePreview;
        public bool LocalGrowthPreview => DefaultOfflineGrowth || (experimentalLocalGrowth && StrengthPvePreview && !experimentalBiteGuard && !experimentalOpportunitySpawn && !experimentalGuardComparison);
        public bool MultiOpeningPreview => DefaultOfflineGrowth || (experimentalMultiOpening && StrengthPvePreview && !experimentalBiteGuard && !experimentalOpportunitySpawn && !experimentalGuardComparison);
        public bool ProtectedBitePreview => DefaultOfflineGrowth || (experimentalProtectedBite && LocalGrowthPreview && MultiOpeningPreview);
        public bool GuardComparisonPreview => experimentalGuardComparison && !experimentalComparison && !experimentalFixedPve &&
            !experimentalStrengthPve && !experimentalBiteGuard && !experimentalOpportunitySpawn && !experimentalLocalGrowth && !experimentalMultiOpening && !experimentalFixedPveServer && !experimentalStrengthPveServer &&
            !experimentalLocalStrengthPveServer && !experimentalLocalStrengthPveV16 && !experimentalLocalStrengthPveV17 && !experimentalLocalStrengthPveGrowth &&
            !allowDevLogin && string.IsNullOrWhiteSpace(apiUrl) && string.IsNullOrWhiteSpace(serverUrl);
        public bool StrengthRulesPreview => StrengthPvePreview || StrengthPveServerPreview || LocalStrengthPveServerPreview;
    }

    [Serializable] public sealed class LeaderboardRow
    {
        public int rank, score;
        public string playerId = "", name = "";
    }

    // firstRunCode is sent by the server as a mandatory discriminator because
    // Unity JsonUtility cannot reliably distinguish a missing bool from false.
    [Serializable] public sealed class LocalStrengthStartConfig
    {
        public const string CurrentVersion = "local-strength-eval-setup-1";
        public const string GrowthVersion = "strength-growth-eval-setup-1";
        public string version = "";
        public bool firstRun;
        public int firstRunCode, level;
        public bool Supported => version == CurrentVersion &&
            ((firstRunCode == 1 && firstRun) || (firstRunCode == 2 && !firstRun));
        public bool GrowthSupported => version == GrowthVersion && StrengthLocalGrowth.ValidLevel(level) &&
            ((firstRunCode == 1 && firstRun) || (firstRunCode == 2 && !firstRun));
    }

    [Serializable] public sealed class ApiReply
    {
        public bool ok, verified, adEnabled, experimental;
        [NonSerialized] public long httpStatus;
        public string error = "", session = "", runId = "", token = "", date = "", mode = "", rules = "", id = "", shareToken = "";
        public int seed, score, rank, total, gap, coins, baseCoins, experience, fragments, questCoins, questExperience;
        public int ticks, kills, length, eventPoints, rewards;
        public string winner = "", stateDigest = "", stateDigestV2 = "";
        public int trialSkin = -1, unlockedSkin = -1;
        public long serverTime, expiresAt;
        public PlayerProgress profile;
        public PveStartConfig startConfig;
        public StrengthEvalStartConfig strengthStartConfig;
        public LocalStrengthStartConfig localStrengthStartConfig;
        public List<LeaderboardRow> rows;
    }

    [Serializable] public sealed class ApiRequest
    {
        public string code, anonymousCode, deviceId, runId, token, inputs, id, sourceId, kind;
        public int index, seconds, score, actions;
    }

    public sealed class GameApiClient : MonoBehaviour
    {
        public GameConfiguration Config { get; private set; } = new GameConfiguration();
        public PlayerProgress Profile { get; private set; }
        public bool Connected => Profile != null && !string.IsNullOrEmpty(session) && reachable;
        public bool AdEnabled { get; private set; }
        public string Date { get; private set; } = "";
        public int Seed { get; private set; }
        public long ServerTime { get; private set; }
        public float ServerTimeReceivedAt { get; private set; }
        public string LaunchChallengeToken { get; private set; } = "";
        public int ChallengeRevision { get; private set; }
        public event Action<bool> PlatformVisibilityChanged;
        private void NotifyPlatformVisibility(bool visible) => PlatformVisibilityChanged?.Invoke(visible);
        private string session = "";
        private readonly SessionGeneration sessionGeneration = new SessionGeneration();
        private bool reachable;
        private long requestSequence, lastReachabilityObservation;
        // A proxy error or malformed response does not prove the game API is
        // usable. Ordinary API rejections still prove that it is reachable.
        internal static bool IsUsableApiResponse(long status, ApiReply reply) =>
            status >= 200 && status < 500 && reply != null && (reply.ok || !string.IsNullOrEmpty(reply.error));
        private void ObserveApiResponse(long sequence, long status, ApiReply reply)
        {
            if (sequence <= lastReachabilityObservation) return;
            lastReachabilityObservation = sequence;
            reachable = IsUsableApiResponse(status, reply);
        }
        private static ApiReply NormalizeApiReply(long status, ApiReply reply)
        {
            if (reply == null) reply = new ApiReply { error = "网络不可用，当前为离线练习" };
            reply.httpStatus = status;
            // JsonUtility turns a null nested object into a default instance, which would
            // show every synced account without a running cave as a finished zero reward
            // expedition. The server always fills the id when a cave is dispatched.
            if (reply.profile != null && reply.profile.expedition != null && string.IsNullOrEmpty(reply.profile.expedition.id))
                reply.profile.expedition = null;
            // An error response must never be treated as a successful login,
            // purchase, or settlement merely because its body says ok=true.
            if (status < 200 || status >= 300) reply.ok = false;
            if (!reply.ok && string.IsNullOrEmpty(reply.error)) reply.error = "网络请求失败";
            return reply;
        }
#if SNAKE_DOUYIN_TTSDK && UNITY_WEBGL && !UNITY_EDITOR
        private bool platformReady;
        private TTAppLifeCycle lifecycle;
        private RewardedAdAttempt activeAd;
        private bool platformForeground = true, adWasForeground;
        private void Update()
        {
            bool foreground = platformForeground && Application.isFocused && !applicationPaused;
            // The host may suspend the entire JS runtime during a full-screen ad
            // without sending focus events. Do not count a long frozen frame as
            // foreground waiting time when it resumes.
            activeAd?.AdvanceTimeout(Time.unscaledDeltaTime, foreground && adWasForeground);
            adWasForeground = foreground;
        }
        private bool applicationPaused;
        private void OnApplicationPause(bool paused) { applicationPaused = paused; if (paused) adWasForeground = false; }
        private void OnApplicationFocus(bool focused) { if (!focused) adWasForeground = false; }
        internal void TrackAd(RewardedAdAttempt attempt)
        {
            if (activeAd != null && !activeAd.Finished) throw new InvalidOperationException("An ad is already active");
            activeAd = attempt;
        }
        internal void ReleaseAd(RewardedAdAttempt attempt)
        {
            if (ReferenceEquals(activeAd, attempt)) activeAd = null;
        }
#endif

        public void Configure(GameConfiguration config) { if (config != null) Config = config; }

        public void Login(Action<ApiReply> done)
        {
#if SNAKE_DOUYIN_TTSDK && UNITY_WEBGL && !UNITY_EDITOR
            if (platformReady) { LoginDouyin(done); return; }
            bool resolved = false;
            try
            {
                TT.InitSDK((code, env) =>
                {
                    if (resolved) return;
                    resolved = true;
                    if (code != 0) { done(new ApiReply { error = "抖音环境初始化失败" }); return; }
                    platformReady = true;
                    try
                    {
                        lifecycle = TT.GetAppLifeCycle();
                        if (lifecycle != null) { lifecycle.OnShow += OnPlatformShow; lifecycle.OnHide += OnPlatformHide; }
                    }
                    catch (Exception) { /* Cold launch still works without lifecycle callbacks. */ }
                    try
                    {
                        var launch = TT.GetLaunchOptionsSync();
                        if ((object)launch != null && launch.Query != null && launch.Query.TryGetValue("challenge", out var token)) AcceptChallenge(token);
                    }
                    catch (Exception) { /* Login can proceed without a share query. */ }
                    LoginDouyin(done);
                });
                if (!resolved) StartCoroutine(InitTimeout(() => resolved, () =>
                {
                    resolved = true; done(new ApiReply { error = "抖音环境初始化超时" });
                }));
            }
            catch (Exception)
            {
                if (!resolved) { resolved = true; done(new ApiReply { error = "抖音 SDK 初始化失败" }); }
            }
#else
            if (!Config.allowDevLogin) { done(new ApiReply { error = "当前为离线练习" }); return; }
            string device = PlayerPrefs.GetString("snake.v3.dev.device", "");
            if (string.IsNullOrEmpty(device)) { device = Guid.NewGuid().ToString("N"); PlayerPrefs.SetString("snake.v3.dev.device", device); PlayerPrefs.Save(); }
            PostRaw("auth/dev", new ApiRequest { deviceId = device }, reply => FinishLogin(reply, done));
#endif
        }

#if SNAKE_DOUYIN_TTSDK && UNITY_WEBGL && !UNITY_EDITOR
        private void AcceptChallenge(string token)
        {
            if (string.IsNullOrEmpty(token) || token.Length > 256) return;
            LaunchChallengeToken = token;
            ChallengeRevision++;
        }

        private void OnPlatformShow(Dictionary<string, object> data)
        {
            platformForeground = true;
            NotifyPlatformVisibility(true);
            try
            {
                if (data == null || !data.TryGetValue("query", out var query) || query == null) return;
                if (query is IDictionary<string, object> objects && objects.TryGetValue("challenge", out var value))
                    AcceptChallenge(value as string);
                else if (query is IDictionary<string, string> strings && strings.TryGetValue("challenge", out var token))
                    AcceptChallenge(token);
                else if (query is JsonData json && json.IsObject && json.Keys.Contains("challenge"))
                    AcceptChallenge(json["challenge"].ToString());
            }
            catch (Exception) { /* Ignore malformed platform parameters. */ }
        }

        private void OnPlatformHide() { platformForeground = false; adWasForeground = false; NotifyPlatformVisibility(false); }

        private void OnDestroy()
        {
            var attempt = activeAd; activeAd = null;
            attempt?.Cancel();
            if (lifecycle != null) { lifecycle.OnShow -= OnPlatformShow; lifecycle.OnHide -= OnPlatformHide; }
        }

        private IEnumerator InitTimeout(Func<bool> resolved, Action timeout)
        {
            yield return new WaitForSecondsRealtime(10f);
            if (!resolved()) timeout();
        }

        private IEnumerator LoginCallbackTimeout(Action timeout)
        {
            yield return new WaitForSecondsRealtime(10f);
            timeout();
        }

        private void LoginDouyin(Action<ApiReply> done)
        {
            // Offline preview still initializes TTSDK for platform features,
            // but must not request an identity without a configured backend.
            if (string.IsNullOrWhiteSpace(Config.apiUrl)) { done(new ApiReply { error = "当前为离线练习" }); return; }
            if (!GameConfiguration.SecureDouyinApiUrl(Config.apiUrl)) { done(new ApiReply { error = "账号服务地址不安全，请联系开发者" }); return; }
            int finished = 0;
            void FinishOnce(ApiReply reply)
            {
                if (System.Threading.Interlocked.CompareExchange(ref finished, 1, 0) == 0) done(reply);
            }
            PlatformLoginFlow.Start(
                (success, failure) => TT.Login((code, anonymousCode, isLogin) => success(code, anonymousCode), error => failure(), false),
                timeout => StartCoroutine(LoginCallbackTimeout(timeout)),
                (code, anonymousCode) => PostRaw("auth/douyin", new ApiRequest { code = code, anonymousCode = anonymousCode }, reply => FinishLogin(reply, FinishOnce)),
                error => FinishOnce(new ApiReply { error = error }));
        }
#endif

        private void FinishLogin(ApiReply reply, Action<ApiReply> done)
        {
            if (!reply.ok || string.IsNullOrEmpty(reply.session)) { done(reply); return; }
            session = reply.session;
            sessionGeneration.Advance();
            // A fresh login also permits recovery from a restored server backup.
            Profile = null;
            Apply(reply);
            Get("bootstrap", done);
        }

        public void Get(string path, Action<ApiReply> done) => StartCoroutine(Request("GET", path, null, done));
        public void Post(string path, ApiRequest body, Action<ApiReply> done) => StartCoroutine(Request("POST", path, body ?? new ApiRequest(), done));
        private void PostRaw(string path, ApiRequest body, Action<ApiReply> done) => StartCoroutine(Request("POST", path, body, done));

        private IEnumerator Request(string method, string path, ApiRequest body, Action<ApiReply> done)
        {
            if (string.IsNullOrWhiteSpace(Config.apiUrl)) { done(new ApiReply { error = "对战服务尚未配置" }); yield break; }
#if SNAKE_DOUYIN_TTSDK && UNITY_WEBGL && !UNITY_EDITOR
            if (!GameConfiguration.SecureDouyinApiUrl(Config.apiUrl)) { done(new ApiReply { error = "账号服务地址不安全，请联系开发者" }); yield break; }
#endif
            long requestGeneration = sessionGeneration.Capture();
            long observation = ++requestSequence;
            string url = Config.apiUrl.TrimEnd('/') + "/api/v3/" + path;
            using (var request = new UnityWebRequest(url, method))
            {
#if SNAKE_DOUYIN_TTSDK && UNITY_WEBGL && !UNITY_EDITOR
                // Do not forward platform codes or bearer tokens through a
                // redirect to an unverified destination.
                request.redirectLimit = 0;
#endif
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("X-Snake-Catalog", "2");
                request.SetRequestHeader("X-Snake-Serpent", "1");
                request.timeout = 10;
                if (method == "POST")
                {
                    request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(body)));
                    request.SetRequestHeader("Content-Type", "application/json");
                }
                if (!string.IsNullOrEmpty(session)) request.SetRequestHeader("Authorization", "Bearer " + session);
                yield return request.SendWebRequest();
                if (!sessionGeneration.IsCurrent(requestGeneration))
                {
                    // Still complete the caller so loading and retry state can recover.
                    done(new ApiReply { error = "登录状态已变化，请重试" });
                    yield break;
                }
                ApiReply reply = null;
                // A partial or undecodable response is not a successful API
                // reply even if headers arrived with a 2xx status.
                if (request.result != UnityWebRequest.Result.ConnectionError && request.result != UnityWebRequest.Result.DataProcessingError &&
                    !string.IsNullOrEmpty(request.downloadHandler.text))
                    try { reply = JsonUtility.FromJson<ApiReply>(request.downloadHandler.text); } catch (Exception) { }
                ObserveApiResponse(observation, request.responseCode, reply);
                reply = NormalizeApiReply(request.responseCode, reply);
                if (request.responseCode == 401 || (request.responseCode == 409 && reply.error == "历史账号关联需要核验，暂无法同步进度"))
                { session = ""; Profile = null; reachable = false; sessionGeneration.Advance(); }
                ApplySuccessfulResponse(reply);
                done(reply);
            }
        }

        private void ApplySuccessfulResponse(ApiReply reply)
        {
            if (reply != null && reply.ok) Apply(reply);
        }

        private void Apply(ApiReply reply)
        {
            // JsonUtility may materialize an empty nested object when a JSON
            // response does not contain a profile (for example, match/start).
            bool hasProfile = reply.profile != null && !string.IsNullOrEmpty(reply.profile.playerId);
            bool acceptProfile = ProfileSnapshot.ShouldAccept(Profile, reply.profile);
            if (acceptProfile) Profile = reply.profile;
            // Responses can arrive out of order, including across Beijing midnight.
            bool freshTime = reply.serverTime > 0 && reply.serverTime >= ServerTime;
            if (!string.IsNullOrEmpty(reply.date) && (freshTime || (reply.serverTime <= 0 && (string.IsNullOrEmpty(Date) || string.CompareOrdinal(reply.date, Date) >= 0)))) Date = reply.date;
            // Leaderboards have no seed; stale responses must not restore yesterday's seed.
            if (reply.mode != "pve" && reply.mode != "fixed-eval" && !string.IsNullOrEmpty(reply.date) && reply.date == Date && (reply.serverTime <= 0 || freshTime) &&
                (reply.seed != 0 || hasProfile || !string.IsNullOrEmpty(reply.runId))) Seed = reply.seed;
            if (freshTime) { ServerTime = reply.serverTime; ServerTimeReceivedAt = Time.realtimeSinceStartup; }
            if (!string.IsNullOrEmpty(reply.date) && acceptProfile) AdEnabled = reply.adEnabled;
        }

        public long EstimatedServerTime => ServerTime + (long)((Time.realtimeSinceStartup - ServerTimeReceivedAt) * 1000);
    }

    public static class GamePlatform
    {
#if UNITY_EDITOR
        internal static Action<string, int, Action<string>> shareOverride;
#endif
        public static bool SupportsHaptics
        {
            get
            {
#if SNAKE_DOUYIN_TTSDK && UNITY_WEBGL && !UNITY_EDITOR
                return true;
#else
                return false;
#endif
            }
        }

        public static void VibrateShort()
        {
#if SNAKE_DOUYIN_TTSDK && UNITY_WEBGL && !UNITY_EDITOR
            // An unsupported device or host must not interrupt a match.
            try { TT.VibrateShort(new VibrateShortParam()); }
            catch (Exception) { }
#endif
        }

        public static bool HasRewardedAds(GameApiClient api)
        {
#if SNAKE_DOUYIN_TTSDK && UNITY_WEBGL && !UNITY_EDITOR
            return api.AdEnabled && !string.IsNullOrEmpty(api.Config.rewardedAdUnitId);
#else
            return false;
#endif
        }

        public static void ShowRewarded(GameApiClient api, Action<bool, string> done)
        {
#if SNAKE_DOUYIN_TTSDK && UNITY_WEBGL && !UNITY_EDITOR
            if (!HasRewardedAds(api)) { done(false, "广告暂不可用"); return; }
            RewardedAdFlow.Start(
                () => new DouyinRewardedAd(TT.CreateRewardedVideoAd(new CreateRewardedVideoAdParam { AdUnitId = api.Config.rewardedAdUnitId })),
                api.TrackAd, api.ReleaseAd, done);
#else
            done(false, "广告暂不可用");
#endif
        }

#if SNAKE_DOUYIN_TTSDK && UNITY_WEBGL && !UNITY_EDITOR
        private sealed class DouyinRewardedAd : IRewardedAdAdapter
        {
            private readonly TTRewardedVideoAd ad;
            private RewardedAdClosedDelegate closed;
            private AdErrorDelegate error;
            public DouyinRewardedAd(TTRewardedVideoAd ad) { this.ad = ad ?? throw new InvalidOperationException("No rewarded ad instance"); }
            public void SubscribeClose(Action<bool> callback) { closed = (ended, count) => callback(ended); ad.OnClose += closed; }
            public void SubscribeError(Action callback) { error = (code, message) => callback(); ad.OnError += error; }
            public void UnsubscribeClose() { if (closed != null) ad.OnClose -= closed; }
            public void UnsubscribeError() { if (error != null) ad.OnError -= error; }
            public void Show() => ad.Show();
            public void Destroy() => ad.Destroy();
        }
#endif

        public static void ShareChallenge(string token, int score, Action<string> done)
        {
#if UNITY_EDITOR
            if (shareOverride != null) { shareOverride(token, score, done); return; }
#endif
#if SNAKE_DOUYIN_TTSDK && UNITY_WEBGL && !UNITY_EDITOR
            RunShare((success, failure, cancel) => {
                var share = new JsonData();
                share["channel"] = "invite"; share["title"] = "今日挑战 " + score + " 分，来比一比"; share["query"] = "challenge=" + Uri.EscapeDataString(token);
                TT.ShareAppMessage(share, result => success(), error => failure(), () => cancel());
            }, done);
#else
            done("当前平台暂不支持分享");
#endif
        }

        // Platform callbacks can arrive after a synchronous failure or more
        // than once. Complete the UI request once and isolate SDK exceptions.
        internal static void RunShare(Action<Action, Action, Action> invoke, Action<string> done)
        {
            int finished = 0;
            void Complete(string message)
            {
                if (System.Threading.Interlocked.Exchange(ref finished, 1) != 0) return;
                done?.Invoke(message);
            }
            try { invoke(() => Complete(""), () => Complete("分享暂不可用"), () => Complete("已取消分享")); }
            catch (Exception) { Complete("分享暂不可用"); }
        }
    }
}
