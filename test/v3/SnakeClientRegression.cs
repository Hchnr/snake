using System;
using System.IO;
using System.Reflection;
using SnakeClub;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using SnakeClub.Core;

namespace SnakeClub.Tests.Editor
{
    public static class ClientRegression
    {
        public static void Run()
        {
            var owner = new GameObject("Client regression test");
            try
            {
                var defaults = new GameConfiguration();
                var partial = JsonUtility.FromJson<GameConfiguration>("{\"allowDevLogin\":true}");
                Require(string.IsNullOrEmpty(defaults.apiUrl) && string.IsNullOrEmpty(defaults.serverUrl) &&
                    string.IsNullOrEmpty(partial.apiUrl) && string.IsNullOrEmpty(partial.serverUrl), "missing configuration supplied development endpoints");
                var blankRoomApp = owner.AddComponent<SnakeGameApp>();
                var roomAddress = typeof(SnakeGameApp).GetField("serverInput", BindingFlags.Instance | BindingFlags.NonPublic);
                Require(roomAddress != null && string.IsNullOrEmpty((string)roomAddress.GetValue(blankRoomApp)), "offline room default points to a local service");
                UnityEngine.Object.DestroyImmediate(blankRoomApp);
                Debug.Log("PASS Unity missing endpoints default to offline");
                Require(GameConfiguration.SecureDouyinApiUrl("https://game.example.com") &&
                    GameConfiguration.SecureDouyinApiUrl("https://game.example.com/prefix") &&
                    !GameConfiguration.SecureDouyinApiUrl("http://game.example.com") &&
                    !GameConfiguration.SecureDouyinApiUrl("https://user:pass@game.example.com") &&
                    !GameConfiguration.SecureDouyinApiUrl("https://game.example.com/?x=1") &&
                    !GameConfiguration.SecureDouyinApiUrl("https://game.example.com/#fragment") &&
                    !GameConfiguration.SecureDouyinApiUrl(" https://game.example.com") &&
                    !GameConfiguration.SecureDouyinApiUrl(""), "Douyin API URL security validation failed");
                Debug.Log("PASS Unity Douyin API URL rejects insecure or ambiguous endpoints");
                var endpoint = new GameConfiguration { apiUrl = "http://127.0.0.1:2568" };
                Require(!endpoint.HasAccountService(true) && endpoint.HasAccountService(false), "insecure Douyin endpoint was shown as available or local development was disabled");
                endpoint.apiUrl = "https://game.example.com";
                Require(endpoint.HasAccountService(true), "secure Douyin account service was hidden");
                endpoint.apiUrl = "";
                Require(!endpoint.HasAccountService(true) && !endpoint.HasAccountService(false), "empty account service was shown as available");
                Debug.Log("PASS Unity account service status follows the platform endpoint policy");
                var config = new GameConfiguration { experimentalFixedPve = true, serverUrl = "", apiUrl = "", allowDevLogin = false };
                Require(config.FixedPvePreview, "offline preview gate rejected isolated configuration");
                config.apiUrl = "https://example.invalid"; Require(!config.FixedPvePreview, "preview allowed API backend");
                config.apiUrl = ""; config.serverUrl = "wss://example.invalid"; Require(!config.FixedPvePreview, "preview allowed room backend");
                config.serverUrl = ""; config.allowDevLogin = true; Require(!config.FixedPvePreview, "preview allowed developer authentication");
                config.allowDevLogin = false; config.experimentalFixedPve = false; Require(!config.FixedPvePreview, "preview enabled without explicit flag");
                Debug.Log("PASS Unity fixed PvE preview requires explicit offline configuration");
                var local = new GameConfiguration { experimentalFixedPveServer = true, serverUrl = "", apiUrl = "http://127.0.0.1:2568", allowDevLogin = true };
                Require(local.FixedPveServerPreview, "local verifier configuration rejected");
                local.apiUrl = "http://127.0.0.1.example.com:2568"; Require(!local.FixedPveServerPreview, "remote host allowed as loopback");
                local.apiUrl = "http://127.0.0.1:2568/path"; Require(!local.FixedPveServerPreview, "API path allowed in local verifier configuration");
                local.apiUrl = "http://127.0.0.1:2568"; local.allowDevLogin = false; Require(!local.FixedPveServerPreview, "local verifier allowed without development login");
                local.allowDevLogin = true; local.serverUrl = "ws://127.0.0.1:2567/ws"; Require(!local.FixedPveServerPreview, "local verifier allowed room backend");
                Debug.Log("PASS Unity fixed PvE server preview requires explicit loopback configuration");
                var strengthConfig = new GameConfiguration { experimentalFixedPve = true, experimentalStrengthPve = true,
                    serverUrl = "", apiUrl = "", allowDevLogin = false };
                Require(strengthConfig.StrengthPvePreview, "offline strength preview was rejected");
                Require(!strengthConfig.BiteGuardPreview, "guard must require explicit opt-in");
                strengthConfig.experimentalBiteGuard = true; Require(strengthConfig.BiteGuardPreview, "offline guard preview was rejected");
                strengthConfig.apiUrl = "https://example.invalid"; Require(!strengthConfig.StrengthPvePreview, "strength preview allowed an API backend");
                Require(!strengthConfig.BiteGuardPreview, "guard allowed an API backend");
                strengthConfig.apiUrl = ""; strengthConfig.allowDevLogin = true; Require(!strengthConfig.StrengthPvePreview, "strength preview allowed login");
                strengthConfig.allowDevLogin = false; strengthConfig.experimentalComparison = true; Require(!strengthConfig.StrengthPvePreview, "strength preview allowed comparison mode");
                strengthConfig.experimentalComparison = false; strengthConfig.experimentalFixedPveServer = true; Require(!strengthConfig.StrengthPvePreview, "strength preview allowed verifier mode");
                Debug.Log("PASS Unity strength preview is restricted to offline practice");
                var strengthServer = new GameConfiguration { experimentalStrengthPveServer = true,
                    apiUrl = "http://127.0.0.1:2568", serverUrl = "", allowDevLogin = true };
                Require(strengthServer.StrengthPveServerPreview && strengthServer.StrengthRulesPreview, "local strength verifier configuration rejected");
                strengthServer.apiUrl = "http://127.0.0.1.example.com:2568"; Require(!strengthServer.StrengthPveServerPreview, "remote strength verifier allowed");
                strengthServer.apiUrl = "http://127.0.0.1:2568/path"; Require(!strengthServer.StrengthPveServerPreview, "strength verifier allowed API path");
                strengthServer.apiUrl = "http://127.0.0.1:2568"; strengthServer.allowDevLogin = false; Require(!strengthServer.StrengthPveServerPreview, "strength verifier allowed without development login");
                strengthServer.allowDevLogin = true; strengthServer.experimentalFixedPveServer = true; Require(!strengthServer.StrengthPveServerPreview && !strengthServer.FixedPveServerPreview, "two verifiers enabled simultaneously");
                strengthServer.experimentalFixedPveServer = false; strengthServer.experimentalComparison = true; Require(!strengthServer.StrengthPveServerPreview, "strength verifier allowed comparison mode");
                strengthServer.experimentalComparison = false; strengthServer.serverUrl = "ws://127.0.0.1:2567/ws"; Require(!strengthServer.StrengthPveServerPreview, "strength verifier allowed room backend");
                Debug.Log("PASS Unity strength server preview requires explicit loopback configuration");
                TestLocalStrengthServerPreview();
                TestShareFailureIsolation();
                TestShareResultIsolation();
                TestIncomingFriendChallenge();
                TestMusicLoadRecovery();
                TestMusicPlaybackRecovery();
                TestMusicDucking();
                TestSoundEffectFailureIsolation();
                TestPendingStorageProtection();
                TestLocalStrengthBest();
                TestFixedPvePreviewFlow();
                TestBiteGuardPreviewFlow();
                TestFrontNoticeScopedToPage();
                TestLeaderboardRowNames();
                TestLeaderboardSelfRow();
                TestBoardPositionText();
                TestDailyRewardSummary();
                TestCaveCountdownClamp();
                TestSyncedProfileClearsEmptyExpedition();
                TestOpportunitySpawnPreviewFlow();
                TestMultiOpeningPreviewFlow();
                TestLocalGrowthPreviewFlow(false);
                TestLocalGrowthPreviewFlow(true);
                TestLocalGrowthPreviewFlow(true, true);
                TestLocalGrowthPreviewFlow(true, true, true);
                TestStrengthPracticeFirstRun();
                TestStrengthViewSimulationIsolation(false);
                TestStrengthViewSimulationIsolation(true);
                TestStrengthViewVisibility();
                TestGrowthAndShrinkCamera();
                TestScreenAlignedSteering();
                TestOfflineCosmeticTrial();
                TestConnectedStrengthCosmeticTrial();
                TestDefaultStrengthMain();
                TestGuardComparisonFlow();
                TestBoostComparisonFlow();
                TestStrengthPrivilegeBudget();
                TestGameplayComparison();
                TestPracticeTutorialAccess();
                TestDepthPracticeIsolation();
                TestRewardOfferFeedback();
                TestBackgroundSimulation();
                TestStrengthBodyCombat();
                TestProtectionWarningVisual();
                TestBiteGuardVisual();
                TestStrengthLoopSweep();
                TestStrengthImpactVisual();
                TestStrengthStreakImpactVisual();
                TestStrengthStreakSound();
                TestStrengthMultiImpactVisual();
                TestStrengthRecoveryVisual();
                TestOpeningFruitVisual();
                TestOccludedRecoveryMarkers();
                TestRecoveryContactOcclusion();
                TestRecoveryFruitMarkerCameraProjection();
                TestStrengthAppearanceVisual();
                TestWeakBodyEdgeProjection();
                TestBodyThreatEdgeProjection();
                TestFallbackOpeningBoostVisual();
                TestFallbackStrengthMarkerVisibility();
                TestArenaInlaysStayBelowFruit();
                TestAmbientFloorGlints();
                TestReferenceLayers();
                TestStrengthPickupWarningVisual();
                TestFeedbackGeneratedClipCleanup();
                TestArenaOwnedResourceCleanup();
                TestStrengthLevelVisual();
                TestFirstBiteGuidanceVisual();
                TestCharacterSegmentOrientation();
                TestCharacterBodySilhouetteProbe();
                TestReference3DPreviewLifecycle();
                TestJadeBodySurface();
                TestInstanceBatchBoundaries();
                var client = owner.AddComponent<GameApiClient>();
                var observe = typeof(GameApiClient).GetMethod("ObserveApiResponse", BindingFlags.Instance | BindingFlags.NonPublic);
                var sessionField = typeof(GameApiClient).GetField("session", BindingFlags.Instance | BindingFlags.NonPublic);
                Require(observe != null && sessionField != null, "network state hooks missing");
                sessionField.SetValue(client, "test-session");
                void Observe(long sequence, long status, ApiReply reply) => observe.Invoke(client, new object[] { sequence, status, reply });
                var apply = typeof(GameApiClient).GetMethod("Apply", BindingFlags.Instance | BindingFlags.NonPublic);
                if (apply == null) throw new Exception("Client response handler not found.");
                void Apply(string json) => apply.Invoke(client, new object[] { JsonUtility.FromJson<ApiReply>(json) });
                Apply("{\"ok\":true,\"date\":\"2026-11-16\",\"seed\":123,\"adEnabled\":true,\"profile\":{\"playerId\":\"test-player\",\"coins\":35}}");
                Require(client.Profile != null && client.Profile.playerId == "test-player" && client.Profile.coins == 35 && client.AdEnabled, "bootstrap did not load the account");
                Observe(1, 200, new ApiReply { ok = true }); Require(client.Connected, "successful API response did not connect");
                Observe(2, 502, new ApiReply { error = "gateway failed" });
                Require(!client.Connected && client.Profile.coins == 35 && (string)sessionField.GetValue(client) == "test-session", "gateway failure kept connection or erased account");
                Observe(1, 200, new ApiReply { ok = true }); Require(!client.Connected, "old success hid a newer outage");
                Observe(3, 200, new ApiReply()); Require(!client.Connected, "empty API response looked reachable");
                Observe(4, 429, new ApiReply { error = "rate limited" }); Require(client.Connected, "valid API rejection did not restore connectivity");
                Observe(5, 0, null); Require(!client.Connected, "transport failure looked reachable");
                Observe(6, 200, new ApiReply { ok = true }); Require(client.Connected, "recovery response did not restore connectivity");
                var normalize = typeof(GameApiClient).GetMethod("NormalizeApiReply", BindingFlags.Static | BindingFlags.NonPublic);
                Require(normalize != null, "HTTP response normalization missing");
                ApiReply Normalize(long status, ApiReply reply) => (ApiReply)normalize.Invoke(null, new object[] { status, reply });
                var falseSuccess = Normalize(502, new ApiReply { ok = true, profile = new PlayerProgress { playerId = "test-player", coins = 999 } });
                Require(!falseSuccess.ok && falseSuccess.httpStatus == 502 && !string.IsNullOrEmpty(falseSuccess.error) &&
                    !SettlementFailure.IsTerminal(falseSuccess.httpStatus, falseSuccess.error), "server failure would remove a retryable settlement");
                Require(!Normalize(401, new ApiReply { ok = true }).ok && !Normalize(0, new ApiReply { ok = true }).ok,
                    "HTTP error or transport failure accepted a success body");
                Require(Normalize(200, new ApiReply { ok = true }).ok, "successful API response was rejected");
                Require(!Normalize(200, new ApiReply { error = "业务失败" }).ok, "business failure became success");
                var applySuccess = typeof(GameApiClient).GetMethod("ApplySuccessfulResponse", BindingFlags.Instance | BindingFlags.NonPublic);
                Require(applySuccess != null, "successful response application hook missing");
                applySuccess.Invoke(client, new object[] { falseSuccess });
                Require(client.Profile.coins == 35, "failed HTTP response changed the account");
                sessionField.SetValue(client, "");
                Debug.Log("PASS Unity API responses distinguish outages, stale replies and retryable HTTP errors");
                Apply("{\"ok\":true,\"runId\":\"run-1\",\"date\":\"2026-11-16\",\"seed\":123,\"rules\":\"daily-1\"}");
                Require(client.Profile != null && client.Profile.playerId == "test-player" && client.Profile.coins == 35 && client.AdEnabled, "starting a match cleared the account or ad state");
                Apply("{\"ok\":true,\"date\":\"2026-11-16\",\"rules\":\"daily-2\",\"rank\":1,\"total\":1}");
                Require(client.Profile.playerId == "test-player" && client.Seed == 123 && client.AdEnabled, "leaderboard response cleared account state or daily seed");
                Apply("{\"ok\":true,\"runId\":\"run-zero\",\"date\":\"2026-11-16\",\"seed\":0,\"rules\":\"daily-2\"}");
                Require(client.Seed == 0, "a valid zero seed was not accepted from run start");
                var strengthReply = JsonUtility.FromJson<ApiReply>("{\"ok\":true,\"runId\":\"strength\",\"mode\":\"strength-eval\",\"rules\":\"strength-pve-dev-4\",\"seed\":73,\"strengthStartConfig\":{\"version\":\"strength-eval-setup-1\",\"firstRun\":true}}");
                Require(strengthReply.strengthStartConfig != null && strengthReply.strengthStartConfig.Supported && strengthReply.strengthStartConfig.firstRun,
                    "strength server snapshot did not deserialize");
                var digestReply = JsonUtility.FromJson<ApiReply>("{\"ok\":true,\"stateDigest\":\"s1-0123456789abcdef\"}");
                Require(digestReply.stateDigest == "s1-0123456789abcdef", "strength diagnostic digest did not deserialize");
                Apply("{\"ok\":true,\"runId\":\"pve\",\"mode\":\"pve\",\"date\":\"2026-11-16\",\"seed\":789}");
                Require(client.Seed == 0, "PvE seed overwrote daily challenge seed");
                Apply("{\"ok\":true,\"runId\":\"fixed\",\"mode\":\"fixed-eval\",\"date\":\"2026-11-16\",\"seed\":654}");
                Require(client.Seed == 0, "experimental PvE seed overwrote daily challenge seed");
                Apply("{\"ok\":true,\"date\":\"2026-11-17\",\"seed\":42,\"serverTime\":2000,\"profile\":{\"playerId\":\"test-player\"}}");
                Apply("{\"ok\":true,\"date\":\"2026-11-16\",\"seed\":99,\"serverTime\":1000,\"runId\":\"late\"}");
                Apply("{\"ok\":true,\"date\":\"2026-11-16\",\"rank\":1}");
                Require(client.Date == "2026-11-17" && client.Seed == 42 && client.ServerTime == 2000, "stale replies rolled back the server day or seed");
                Apply("{\"ok\":true,\"profile\":{\"playerId\":\"test-player\",\"revision\":2,\"coins\":100}}");
                Apply("{\"ok\":true,\"profile\":{\"playerId\":\"test-player\",\"revision\":1,\"coins\":35}}");
                Require(client.Profile.coins == 100 && client.Profile.revision == 2, "stale profile response rolled back rewards");
                Debug.Log("PASS Unity JSON replies preserve account, daily seed and ad availability");

                var homeMusic = Resources.Load<AudioClip>("Music/Home");
                var battleMusic = Resources.Load<AudioClip>("Music/Battle");
                Require(homeMusic != null && battleMusic != null && homeMusic != battleMusic, "prebuilt music resources failed to load");
                Require(homeMusic.channels == 1 && battleMusic.channels == 1 && Mathf.Abs(homeMusic.length - 8f) < .01f && Mathf.Abs(battleMusic.length - 8f) < .01f,
                    "music import changed channel count or duration");
                var homeImporter = AssetImporter.GetAtPath("Assets/Resources/Music/Home.wav") as AudioImporter;
                var battleImporter = AssetImporter.GetAtPath("Assets/Resources/Music/Battle.wav") as AudioImporter;
                Require(homeImporter != null && battleImporter != null && homeImporter.defaultSampleSettings.loadType == AudioClipLoadType.DecompressOnLoad &&
                    battleImporter.defaultSampleSettings.loadType == AudioClipLoadType.DecompressOnLoad, "music import is not configured for loop playback");
                Debug.Log("PASS Unity imports both prebuilt music loops");

                const string path = "Assets/Resources/MysticCave.png";
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                var background = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                Require(importer != null && importer.textureShape == TextureImporterShape.Texture2D && importer.npotScale == TextureImporterNPOTScale.None, "home background importer must preserve a 2D image and its aspect ratio");
                Require(background != null && background.width == 1024 && background.height == 1536, "home background texture failed to load at original dimensions");
                Debug.Log("PASS Unity imports the home background as a 1024x1536 2D texture");

                const string gardenPath = "Assets/Resources/HomeGarden.png";
                var gardenImporter = AssetImporter.GetAtPath(gardenPath) as TextureImporter;
                var garden = AssetDatabase.LoadAssetAtPath<Texture2D>(gardenPath);
                Require(gardenImporter != null && gardenImporter.textureShape == TextureImporterShape.Texture2D && gardenImporter.npotScale == TextureImporterNPOTScale.None,
                    "new garden must import as an undistorted 2D texture");
                Require(garden != null && garden.width == 1024 && garden.height == 1536, "new home background did not load");
                Debug.Log("PASS Unity imports the new illustrated home background");

                const string floorPath = "Assets/Resources/ArenaFloor.png";
                var floorImporter = AssetImporter.GetAtPath(floorPath) as TextureImporter;
                var floor = AssetDatabase.LoadAssetAtPath<Texture2D>(floorPath);
                Require(floorImporter != null && floorImporter.npotScale == TextureImporterNPOTScale.ToNearest && floorImporter.wrapMode == TextureWrapMode.Repeat,
                    "arena floor must be repeatable and imported as a power-of-two texture");
                Require(floor != null && floor.width == 1024 && floor.height == 1024, "arena floor did not import at its bounded size");
                Debug.Log("PASS Unity imports the repeatable arena floor texture");
                var caveWebGl = importer.GetPlatformTextureSettings("WebGL");
                var floorWebGl = floorImporter.GetPlatformTextureSettings("WebGL");
                Require(caveWebGl.overridden && caveWebGl.maxTextureSize == 512 && floorWebGl.overridden && floorWebGl.maxTextureSize == 512,
                    "fallback textures lost their WebGL size limits");
                Debug.Log("PASS Unity fallback WebGL import limits preserve desktop textures");

                foreach (string characterPath in new[] { "Assets/Resources/Characters/lanlight.png", "Assets/Resources/Characters/ember.png", "Assets/Resources/Characters/tidal.png" })
                {
                    var characterImporter = AssetImporter.GetAtPath(characterPath) as TextureImporter;
                    Require(characterImporter != null && characterImporter.npotScale == TextureImporterNPOTScale.None &&
                        characterImporter.alphaIsTransparency && !characterImporter.mipmapEnabled && characterImporter.maxTextureSize == 1024,
                        "character sprite import must preserve proportions, transparency and bounded size: " + characterPath);
                }
                Debug.Log("PASS Unity preserves character sprite proportions and transparent edges");

                var camUp = new Vector3(0f, .819f, -.574f).normalized;
                var camRight = Vector3.right;
                var framing = typeof(ArenaRenderer).GetMethod("PortraitFraming", BindingFlags.Static | BindingFlags.NonPublic);
                Require(framing != null, "portrait framing helper is missing");
                void Portrait(bool plain, Vector3 forward, out Vector3 anchor, out bool mirror, bool wasMirrored = false)
                {
                    var arguments = new object[] { plain, forward, camRight, camUp, wasMirrored, null, null };
                    framing.Invoke(null, arguments);
                    anchor = (Vector3)arguments[5]; mirror = (bool)arguments[6];
                }
                Portrait(true, new Vector3(0f, 0f, -1f), out var portraitUp, out bool portraitUpFlip);
                Portrait(true, new Vector3(0f, 0f, 1f), out var portraitDown, out bool portraitDownFlip);
                Portrait(true, new Vector3(1f, 0f, 0f), out var portraitRight, out bool portraitRightFlip);
                Portrait(true, new Vector3(-1f, 0f, 0f), out var portraitLeft, out bool portraitLeftFlip);
                Portrait(false, new Vector3(-1f, 0f, 0f), out var portraitFixed, out bool portraitFixedFlip);
                var nearVertical = new Vector3(-.03f, 0f, -1f);
                Portrait(true, nearVertical, out _, out bool nearVerticalFreshFlip);
                Portrait(true, nearVertical, out _, out bool nearVerticalHeldFlip, true);
                Portrait(true, new Vector3(.12f, 0f, -1f), out _, out bool swungRightFlip, true);
                Require(Vector3.Dot(portraitUp, camUp) > .999f && !portraitUpFlip,
                    "up-screen travel must keep the portrait straight above the collision centre");
                Require(Vector3.Dot(portraitDown, camUp) < -.999f && !portraitDownFlip,
                    "down-screen travel must move the portrait behind the trailing body");
                Require(Vector3.Dot(portraitRight, camRight) > .999f && !portraitRightFlip && portraitLeftFlip &&
                    Vector3.Dot(portraitLeft, camRight) < -.999f,
                    "horizontal travel must offset the portrait to the leading side and mirror toward screen-left");
                Require(!nearVerticalFreshFlip && nearVerticalHeldFlip && !swungRightFlip,
                    "portrait mirroring must hold its state near vertical travel instead of flickering");
                Require(Vector3.Dot(portraitFixed, camUp) > .999f && !portraitFixedFlip,
                    "layered reference art must keep its fixed upright framing");
                Require(Mathf.Abs(portraitUp.magnitude - 1f) < .001f && Mathf.Abs(portraitLeft.magnitude - 1f) < .001f,
                    "portrait framing must stay a unit offset so its distance never pops");
                // A live turn may slide the portrait but must never teleport it. Sweep
                // the travel direction through a whole circle one degree at a time and
                // bound both the anchor step and the number of mirror flips.
                var previousAnchor = Vector3.zero;
                bool sweepMirror = false;
                float widestStep = 0f;
                int mirrorFlips = 0;
                for (int degree = 0; degree <= 360; degree++)
                {
                    float radians = degree * Mathf.Deg2Rad;
                    Portrait(true, new Vector3(Mathf.Sin(radians), 0f, Mathf.Cos(radians)), out var sweepAnchor, out bool sweepFlip, sweepMirror);
                    Require(Mathf.Abs(sweepAnchor.magnitude - 1f) < .001f,
                        "turning portrait offset must stay a unit vector at " + degree + " degrees");
                    if (degree > 0)
                    {
                        widestStep = Mathf.Max(widestStep, Vector3.Angle(previousAnchor, sweepAnchor));
                        if (sweepFlip != sweepMirror) mirrorFlips++;
                    }
                    previousAnchor = sweepAnchor;
                    sweepMirror = sweepFlip;
                }
                Require(widestStep < 2.5f, "portrait offset must move smoothly through a turn, widest step " + widestStep);
                // The mirror band keeps its previous state between the two thresholds, so a
                // full circle changes it at most twice; anything more is visible flicker.
                Require(mirrorFlips <= 2, "a full turn must not flicker the portrait mirror, got " + mirrorFlips + " flips");
                Debug.Log("PASS Unity portrait framing sweeps smoothly through a turn: widest " + widestStep.ToString("0.00") + " deg, mirror flips " + mirrorFlips);
                Debug.Log("PASS Unity portrait framing follows the on-screen direction");

                // The paused rules panel is drawn in a 1080 x 1920 design space, so a 320
                // wide phone renders 32 px rules at about 7 CSS px. The compact variant has
                // to survive that without clipping and without changing how the hand-written
                // line breaks wrap, which only holds while width / font stays constant.
                var compactGuard = typeof(SnakeGameApp).GetMethod("CompactPauseGuide", BindingFlags.Static | BindingFlags.NonPublic);
                var guideLayout = typeof(SnakeGameApp).GetMethod("PauseGuideLayout", BindingFlags.Static | BindingFlags.NonPublic);
                Require(compactGuard != null && guideLayout != null, "pause guide layout helpers are missing");
                Require((bool)compactGuard.Invoke(null, new object[] { 320f / 1080f, true }),
                    "a 320 wide phone must use the compact pause guide");
                Require(!(bool)compactGuard.Invoke(null, new object[] { 393f / 1080f, true }),
                    "a 393 wide phone must keep the regular pause guide");
                Require(!(bool)compactGuard.Invoke(null, new object[] { 320f / 1080f, false }),
                    "the plain pause panel has no rules to enlarge");
                bool Inside(Rect outer, Rect inner)
                {
                    return inner.xMin >= outer.xMin && inner.xMax <= outer.xMax &&
                        inner.yMin >= outer.yMin && inner.yMax <= outer.yMax;
                }
                Rect Guide(bool compact)
                {
                    var arguments = new object[] { compact, null, null, null, null, null, null, 0, 0, 0 };
                    guideLayout.Invoke(null, arguments);
                    var panel = (Rect)arguments[1];
                    var title = (Rect)arguments[2];
                    var rules = (Rect)arguments[3];
                    var resume = (Rect)arguments[4];
                    var menu = (Rect)arguments[5];
                    Require(panel.xMin >= 0 && panel.yMin >= 0 && panel.xMax <= 1080 && panel.yMax <= 1920,
                        "pause guide panel must stay inside the design space, got " + panel);
                    Require(title.yMax <= rules.yMin && rules.yMax <= resume.yMin && resume.yMax <= menu.yMin,
                        "pause guide must stack title, rules, then buttons without overlapping");
                    Require(Inside(panel, title) && Inside(panel, rules) && Inside(panel, resume) && Inside(panel, menu),
                        "every pause guide box must stay inside its panel");
                    return rules;
                }
                Rect regularRules = Guide(false);
                Rect compactRules = Guide(true);
                var compactArguments = new object[] { true, null, null, null, null, null, null, 0, 0, 0 };
                guideLayout.Invoke(null, compactArguments);
                Require((int)compactArguments[8] == 40 && (int)compactArguments[9] == 40,
                    "the compact pause guide must enlarge its rules and buttons instead of only its panel");
                Require(Mathf.Abs(regularRules.width / 32f - compactRules.width / 40f) < .01f,
                    "the compact pause guide must keep width per font unit so the line breaks still wrap");
                Require(compactRules.height >= 8 * 40,
                    "the compact pause guide needs room for eight enlarged rules lines, got " + compactRules.height);
                var compactPanelRect = (Rect)compactArguments[1];
                foreach (string hudName in new[] { "GameMiniMap", "GamePauseButton" })
                {
                    var hudField = typeof(SnakeGameApp).GetField(hudName, BindingFlags.Static | BindingFlags.NonPublic);
                    Require(hudField != null, "HUD rect " + hudName + " is missing");
                    var hud = (Rect)hudField.GetValue(null);
                    Require(!compactPanelRect.Overlaps(hud),
                        "the compact pause guide must not cover " + hudName + ", got " + compactPanelRect);
                    var regularArguments = new object[] { false, null, null, null, null, null, null, 0, 0, 0 };
                    guideLayout.Invoke(null, regularArguments);
                    var regularPanelRect = (Rect)regularArguments[1];
                    Require(!regularPanelRect.Overlaps(hud),
                        "the regular pause guide must not cover " + hudName + ", got " + regularPanelRect);
                }
                Debug.Log("PASS Unity compact pause guide enlarges small screen rules without changing wrapping");

                var homeScreenType = typeof(HomeScreen);
                var fontFlags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
                var compactFontSize = homeScreenType.GetMethod("CompactFontSize", fontFlags);
                var floorField = homeScreenType.GetField("CompactFontFloor", fontFlags);
                Require(compactFontSize != null && floorField != null, "the front end needs a label font floor");
                int fontFloor = (int)floorField.GetValue(null);
                Require(fontFloor >= 28, "the front end font floor must clear the readable limit, got " + fontFloor);
                float narrow = 320f / 1080f, wide = 540f / 1080f;
                for (int size = 12; size <= 29; size++)
                    Require((int)compactFontSize.Invoke(null, new object[] { size }) == fontFloor,
                        "the front end floor must raise " + size + " px labels, got " +
                        (int)compactFontSize.Invoke(null, new object[] { size }));
                foreach (int size in new[] { 30, 34, 36, 46, 55 })
                    Require((int)compactFontSize.Invoke(null, new object[] { size }) == size,
                        "front end sizes at or above the floor must never change, got " + size);
                Require(fontFloor * wide >= 13f && fontFloor * narrow >= 8f,
                    "the floor must still reach 8 CSS px on a 320 wide screen, got " + fontFloor * narrow);
                Debug.Log("PASS Unity small front end labels keep a readable font floor on every screen");

                var appType = typeof(SnakeGameApp);
                var hudFont = appType.GetMethod("HudFontSize", fontFlags);
                var fits = appType.GetMethod("TextFitsAt", fontFlags);
                var hudFloorField = appType.GetField("HudFontFloor", fontFlags);
                Require(hudFont != null && fits != null && hudFloorField != null, "the HUD needs a label font floor");
                int hudFloor = (int)hudFloorField.GetValue(null);
                Require(hudFloor >= 28 && hudFloor * narrow >= 8f,
                    "the HUD floor must reach 8 CSS px on a 320 wide screen, got " + hudFloor * narrow);
                string hint = "对手危险 · 留意方向标记";
                Require((int)hudFont.Invoke(null, new object[] { 23, hint, 540f, 64f }) == hudFloor,
                    "a short HUD hint must be raised to the floor");
                Require((int)hudFont.Invoke(null, new object[] { 36, hint, 540f, 64f }) == 36,
                    "HUD text at or above the floor must never change");
                Require((int)hudFont.Invoke(null, new object[] { 23, hint, 540f, 30f }) == 23,
                    "a HUD hint without vertical room must keep its authored size");
                string longHint = new string('测', 40);
                Require((int)hudFont.Invoke(null, new object[] { 23, longHint, 540f, 64f }) == 23,
                    "a HUD hint that would wrap past its box must keep its authored size");
                Require((bool)fits.Invoke(null, new object[] { hint, hudFloor, 540f, 64f }) &&
                    !(bool)fits.Invoke(null, new object[] { longHint, hudFloor, 540f, 64f }) &&
                    !(bool)fits.Invoke(null, new object[] { "一\n二\n三", hudFloor, 540f, 80f }) &&
                    (bool)fits.Invoke(null, new object[] { "", hudFloor, 540f, 64f }),
                    "the HUD fit test must respect width, explicit line breaks and empty text");
                Debug.Log("PASS Unity HUD hints raise to the same floor only when they still fit");

                int selected = -1, equipped = -1, started = 0, retried = 0, backed = 0;
                var homeStatic = BindingFlags.Static | BindingFlags.NonPublic;
                var resolveBackground = typeof(HomeScreen).GetMethod("ResolveHomeBackground", homeStatic);
                var backgroundColor = typeof(HomeScreen).GetMethod("HomeBackgroundColor", homeStatic);
                int fallbackLoads = 0;
                Func<string, Texture2D> loadPrimary = name => { if (name == "MysticCave") fallbackLoads++; return name == "HomeGarden" ? garden : background; };
                Require((Texture2D)resolveBackground.Invoke(null, new object[] { loadPrimary }) == garden && fallbackLoads == 0,
                    "home background did not prefer its primary texture");
                Func<string, Texture2D> loadFallback = name => name == "MysticCave" ? background : null;
                Require((Texture2D)resolveBackground.Invoke(null, new object[] { loadFallback }) == background,
                    "home background did not use the existing fallback");
                Func<string, Texture2D> loadMissing = name => null;
                Require(resolveBackground.Invoke(null, new object[] { loadMissing }) == null &&
                    (Color)backgroundColor.Invoke(null, new object[] { null }) != Color.white &&
                    (Color)backgroundColor.Invoke(null, new object[] { garden }) == Color.white,
                    "missing home backgrounds must use a readable dark fill");
                Debug.Log("PASS Unity home background prefers primary and degrades safely");

                var screen = owner.AddComponent<HomeScreen>();
                var font = Resources.Load<Font>("NotoSansSC");
                Require(font != null, "UI font is missing");
                screen.Setup(font, () => started++, () => { }, () => { }, () => { }, () => { }, () => backed++,
                    index => selected = index, index => equipped = index, () => { });
                int viewChoice = 0, replayChoice = 0;
                screen.SetupPreferences(null, null, null, null, null, null, () => viewChoice = GrowthView.NextPreference(viewChoice), () => replayChoice++);
                screen.SetupResults(() => retried++, () => { }, () => { }, () => { });
                screen.Visible = true; screen.SetPage(true);
                screen.SetState(new PlayerProgress(), null, "", false, false, true, 0, 4, true, false);
                Rect WardrobeBounds(Transform item)
                {
                    var corners = new Vector3[4];
                    item.GetComponent<RectTransform>().GetWorldCorners(corners);
                    return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
                }
                Canvas.ForceUpdateCanvases();
                var wardrobeName = WardrobeBounds(FindText("Skin name").transform);
                var wardrobeDescription = WardrobeBounds(FindText("Skin description").transform);
                var wardrobeToggle = WardrobeBounds(FindButton("Skin preview toggle").transform);
                var wardrobeFirstCard = WardrobeBounds(FindButton("Skin card 0").transform);
                var wardrobeEquip = WardrobeBounds(FindButton("Equip skin").transform);
                var wardrobeTrial = WardrobeBounds(FindButton("Trial skin").transform);
                var wardrobeNotice = WardrobeBounds(FindText("Skin notice").transform);
                var wardrobePage = WardrobeBounds(FindButton("Skin back").transform.parent);
                float WardrobeCenter(Rect rect) => rect.y + rect.height * .5f;
                var wardrobeOrder = new[] { WardrobeCenter(wardrobeNotice), WardrobeCenter(wardrobeTrial),
                    WardrobeCenter(wardrobeEquip), WardrobeCenter(wardrobeFirstCard), WardrobeCenter(wardrobeDescription),
                    WardrobeCenter(wardrobeName), WardrobeCenter(wardrobeToggle) };
                // The portrait tail reaches the name band, so the notice, trial
                // button, equip button, card grid, description, name and toggle
                // must stay stacked bottom to top without touching each other.
                Require(wardrobeOrder[0] < wardrobeOrder[1] && wardrobeOrder[1] < wardrobeOrder[2] &&
                    wardrobeOrder[2] < wardrobeOrder[3] && wardrobeOrder[3] < wardrobeOrder[4] &&
                    wardrobeOrder[4] < wardrobeOrder[5] && wardrobeOrder[5] < wardrobeOrder[6] &&
                    !wardrobeEquip.Overlaps(wardrobeTrial) && !wardrobeTrial.Overlaps(wardrobeNotice) &&
                    !wardrobeDescription.Overlaps(wardrobeFirstCard) &&
                    wardrobeNotice.yMin >= wardrobePage.yMin && wardrobeNotice.yMax <= wardrobePage.yMax,
                    "wardrobe stacked the name, description, cards and controls on top of each other: " +
                    wardrobeToggle + " | " + wardrobeName + " | " + wardrobeDescription + " | " + wardrobeFirstCard + " | " +
                    wardrobeEquip + " | " + wardrobeTrial + " | " + wardrobeNotice + " | " + wardrobePage);
                Debug.Log("PASS Unity wardrobe stacks the skin name above the cards without covering controls");
                var invitationPlate = Array.Find(owner.GetComponentsInChildren<Image>(true), i => i.name == "Skin invitation plate");
                var liveCharacter = Array.Find(owner.GetComponentsInChildren<RawImage>(true), r => r.name == "Live character");
                if (invitationPlate == null || liveCharacter == null) throw new Exception("home tap hint lost its plate or the live character");
                var invitationLabel = WardrobeBounds(FindText("Skin invitation").transform);
                var invitationPlateBounds = WardrobeBounds(invitationPlate.transform);
                var startBounds = WardrobeBounds(FindButton("Start hunt").transform);
                // The tap hint used to sit straight on the character's tail, where mint
                // text on bright leaves disappeared at 320 wide. It now owns a plate that
                // must be drawn after the portrait so every skin keeps the hint readable.
                Require(invitationPlateBounds.Contains(invitationLabel.min) && invitationPlateBounds.Contains(invitationLabel.max) &&
                    !invitationPlateBounds.Overlaps(startBounds) &&
                    invitationPlate.transform.GetSiblingIndex() > liveCharacter.transform.GetSiblingIndex(),
                    "home tap hint lost its plate or slipped under the character art: plate=" + invitationPlateBounds +
                    " label=" + invitationLabel + " start=" + startBounds);
                Debug.Log("PASS Unity home tap hint keeps its own plate below the character art");
                var primaryCaption = FindText("Primary hint");
                // On the 393 wide canvas the caption line was taller than its 42 unit box
                // and Truncate dropped it entirely, so the try-mode reward note vanished.
                // Overflow keeps the one-line caption drawn even when the box is tight.
                Require(primaryCaption.verticalOverflow == VerticalWrapMode.Overflow && primaryCaption.rectTransform.rect.height > 0f,
                    "the primary caption must overflow its box instead of truncating away: " + primaryCaption.verticalOverflow);
                Debug.Log("PASS Unity primary caption overflows its box instead of truncating away");
                var pagerPrevious = FindButton("Previous skins");
                var pagerNext = FindButton("Next skins");
                var pagerLabel = FindText("Skin page number");
                var pagerPlate = Array.Find(owner.GetComponentsInChildren<Image>(true), i => i.name == "Skin page plate");
                if (pagerPlate == null) throw new Exception("the wardrobe page counter lost its plate");
                screen.SetState(new PlayerProgress(), null, "", false, false, true, 0, 4, false, false);
                // Six ownable skins fit one page, so the arrows pointed at nothing and
                // the counter was white text on the bright crystal behind it.
                Require(!pagerPlate.gameObject.activeSelf && !pagerLabel.gameObject.activeSelf &&
                    !pagerPrevious.gameObject.activeSelf && !pagerNext.gameObject.activeSelf,
                    "the wardrobe must hide the pager when every ownable skin fits one page");
                screen.SetState(new PlayerProgress(), null, "", false, false, true, 0, 4, true, false);
                Require(pagerPlate.gameObject.activeSelf && pagerLabel.gameObject.activeSelf &&
                    pagerPrevious.gameObject.activeSelf && pagerNext.gameObject.activeSelf,
                    "the wardrobe must bring the pager back once the preview skins need a second page");
                Debug.Log("PASS Unity wardrobe hides the pager on a single page and keeps its counter on a plate");
                Button FindButton(string name)
                {
                    foreach (var button in owner.GetComponentsInChildren<Button>(true)) if (button.name == name) return button;
                    throw new Exception("UI button not found: " + name);
                }
                var homeFlags = BindingFlags.Instance | BindingFlags.NonPublic;
                Text HomeText(string name) => (Text)typeof(HomeScreen).GetField(name, homeFlags).GetValue(screen);
                screen.SetLocalGrowthSummary(64, false, false, false);
                Require(HomeText("level").text == "本机成长 2级" && HomeText("coins").text == "下级 14/50", "home lost local growth progress");
                screen.SetLocalGrowthSummary(StrengthLocalGrowth.MaxExperience, false, false, false);
                Require(HomeText("level").text == "本机成长 41级" && HomeText("coins").text == "已满级", "home did not explain max growth");
                screen.SetLocalGrowthSummary(64, false, true, false);
                Require(HomeText("coins").text == "保存未确认", "home hid unsaved local growth");
                screen.SetLocalGrowthSummary(0, true, false, false);
                Require(HomeText("level").text == "本机读取失败" && HomeText("coins").text == "本局暂不保存", "home hid read failure");
                screen.SetLocalGrowthSummary(0, true, false, true);
                Require(HomeText("level").text == "本机进度异常" && HomeText("coins").text == "本局暂不保存", "home hid invalid data");
                screen.SetState(new PlayerProgress(), null, "", false, false, true, 0, 4, true, false, accountServiceAvailable: false);
                Require(HomeText("level").text == "试玩模式" && HomeText("coins").text == "不计奖励" &&
                    HomeText("caveTileSubtitle").text == "试玩暂不开放" && HomeText("moreTileSubtitle").text == "旧版玩法" && HomeText("caveText").text == "离线试玩 · 不计账号奖励" &&
                    !FindButton("Reconnect").gameObject.activeSelf, "offline-only home promised unavailable account progress");
                screen.SetState(new PlayerProgress(), null, "", false, false, true, 0, 4, true, false, accountServiceAvailable: true);
                Require(HomeText("level").text.StartsWith("等级 ") && HomeText("coins").text.StartsWith("金币") &&
                    HomeText("caveTileSubtitle").text == "派遣后离线探索" && HomeText("moreTileSubtitle").text == "排行 · 天赋" && FindButton("Reconnect").gameObject.activeSelf,
                    "configured account service lost its reconnect or normal home state");
                screen.SetState(new PlayerProgress(), null, "", false, true, true, 0, 4, true, false, accountServiceAvailable: true);
                Require(!FindButton("Reconnect").gameObject.activeSelf, "connected account showed reconnect");
                Debug.Log("PASS Unity offline-only home describes unavailable account features accurately");
                FindButton("Settings view").onClick.Invoke();
                screen.SetState(new PlayerProgress(), null, "", false, false, true, 0, 0, false, false, viewPreference: viewChoice);
                Require(viewChoice == 1 && Array.Find(owner.GetComponentsInChildren<Text>(true), t => t.name == "Settings view label").text.Contains("较远"),
                    "home view preference did not update its label");
                screen.SetState(new PlayerProgress(), null, "", false, false, true, 0, 24, false, false, offlineCosmeticPreview: true);
                var texts = owner.GetComponentsInChildren<Text>(true);
                Require(Array.Find(texts, t => t.name == "Equip label").text.Contains("离线试玩") &&
                    Array.Find(texts, t => t.name == "Skin description").text.Contains("不增加属性") &&
                    Array.Find(texts, t => t.name == "Skin notice").text.Contains("不解锁"), "offline trial was not clearly labeled");
                screen.SetState(new PlayerProgress(), null, "", false, false, true, 24, 24, false, false, offlineCosmeticPreview: true);
                Require(Array.Find(texts, t => t.name == "Equip label").text.Contains("未解锁"), "active trial appeared owned");
                screen.SetState(new PlayerProgress(), null, "", false, true, true, 0, 24, false, false, strengthTrialAvailable: true);
                Require(FindButton("Trial skin").gameObject.activeSelf && Array.Find(texts, t => t.name == "Trial label").text.Contains("免费试玩"),
                    "connected practice did not offer the temporary cosmetic trial");
                screen.SetState(new PlayerProgress(), null, "", false, true, true, 0, 24, false, false, strengthTrialAvailable: true, strengthTrialSkin: 24);
                Require(Array.Find(texts, t => t.name == "Trial label").text.Contains("恢复账号造型") && Array.Find(texts, t => t.name == "Skin notice").text.Contains("不解锁"),
                    "active connected trial did not disclose its limits and restore action");
                screen.SetState(new PlayerProgress(), null, "", false, true, true, 0, 0, false, false, strengthTrialAvailable: true, strengthTrialSkin: 24);
                Require(FindButton("Trial skin").gameObject.activeSelf && Array.Find(texts, t => t.name == "Trial label").text.Contains("恢复账号造型"),
                    "equipped account skin did not offer to end the trial");
                Require(FindButton("Skin card 24").gameObject.activeSelf && !FindButton("Skin card 4").gameObject.activeSelf,
                    "new owned skin was hidden or an internal reference was exposed");
                FindButton("Skin card 24").onClick.Invoke();
                Require(selected == 24, "new character card did not select its stable ID");
                screen.SetState(new PlayerProgress(), null, "", false, false, true, 0, 4, true, false);
                FindButton("Skin card 4").onClick.Invoke();
                FindButton("Equip skin").onClick.Invoke();
                Require(selected == 4 && equipped == 4, "skin selection or local preview action is not wired");
                var skinBack = FindButton("Skin back");
                Require(skinBack.GetComponent<RectTransform>().sizeDelta.x >= 220 && skinBack.GetComponent<RectTransform>().sizeDelta.y >= 100,
                    "skin back button did not keep the larger touch target");
                skinBack.onClick.Invoke(); Require(backed == 1, "skin back action did not fire after selecting a skin");
                FindButton("Skin preview toggle").onClick.Invoke();
                Require(screen.ArenaPreview, "arena preview toggle did not activate");
                screen.SetArenaPreview(background);
                RawImage FindRaw(string name)
                {
                    foreach (var image in owner.GetComponentsInChildren<RawImage>(true)) if (image.name == name) return image;
                    throw new Exception("UI image not found: " + name);
                }
                Require(FindRaw("Skin arena preview").enabled && !FindRaw("Skin character").enabled, "arena preview did not replace the portrait");
                screen.SetArenaPreview(null);
                Require(!FindRaw("Skin arena preview").enabled && FindRaw("Skin character").enabled, "missing preview texture did not fall back to portrait");
                Require(selected == 4 && equipped == 4, "arena preview changed the selection or ownership action");
                screen.SetPage(false); Require(!screen.ArenaPreview, "arena preview remained active after leaving the wardrobe");
                FindButton("Start hunt").onClick.Invoke();
                Require(started == 1, "main hunt action is not wired");
                screen.SetPage(false, true); screen.SetResult("挑战结束", "得分 100", "撞上对手轨迹，被淘汰", "成绩已验证 · 金币 +35", false, true, 0);
                Text FindText(string name)
                {
                    foreach (var text in owner.GetComponentsInChildren<Text>(true)) if (text.name == name) return text;
                    throw new Exception("UI text not found: " + name);
                }
                var fresh = new PlayerProgress { playerId = "fresh" };
                screen.SetState(fresh, null, "", false, true, true, 0, 0, false, false, friendChallenge: true, tutorialReady: false);
                Require(FindText("Primary label").text.Contains("先完成"), "fresh account did not show the practice requirement");
                screen.SetState(fresh, null, "", false, true, true, 0, 0, false, false, friendChallenge: true, tutorialReady: true);
                Require(FindText("Primary label").text.Contains("接受好友挑战"), "practice completion did not update the challenge entry");
                screen.SetState(fresh, null, "", false, true, true, 0, 0, false, false, friendChallenge: true, strengthPvePreview: true);
                Require(FindText("Primary label").text.Contains("吞食") && FindText("Primary hint").text.Contains("不计奖励"),
                    "strength entry did not explain its practice status");
                screen.SetState(fresh, null, "", false, false, true, 0, 0, false, false, strengthPvePreview: true, localGrowthPreview: true, multiOpeningPreview: true);
                Require(FindText("Primary hint").text == "四向开局 · 本机成长 · 不计奖励", "combined preview was not identified on home");
                screen.SetState(fresh, null, "", false, false, true, 0, 0, false, false, strengthPvePreview: true, localGrowthPreview: true, multiOpeningPreview: true, protectedBitePreview: true);
                Require(FindText("Primary hint").text == "首局保护可吃弱体 · 本机成长 · 不计奖励", "protected bite preview was not identified on home");
                Require(FindText("Settings controls label").gameObject.activeSelf, "control instructions hidden by protected replay");
                Require(FindButton("Settings protected first replay").gameObject.activeSelf && FindText("Settings protected first replay label").text.Contains("不增加经验"),
                    "protected replay option missing or did not disclose practice-only growth");
                FindButton("Settings protected first replay").onClick.Invoke(); Require(replayChoice == 1, "protected replay control not wired");
                screen.SetState(fresh, null, "", false, false, true, 0, 0, false, false, strengthPvePreview: true, localGrowthPreview: true, multiOpeningPreview: true, protectedBitePreview: true, protectedFirstReplayArmed: true);
                Require(FindText("Settings protected first replay label").text.Contains("不加经验") && FindText("Settings protected first replay label").text.Contains("取消"), "armed replay could not be identified");
                screen.SetState(fresh, null, "", false, false, true, 0, 0, false, false, strengthPvePreview: true, localGrowthPreview: true);
                Require(FindText("Primary hint").text == "本机成长试玩 · 不计奖励", "local growth preview was not identified on home");
                Require(!FindButton("Settings protected first replay").gameObject.activeSelf, "replay control leaked into another mode");
                screen.SetState(fresh, null, "", false, false, true, 0, 0, false, false, strengthPvePreview: true, multiOpeningPreview: true);
                Require(FindText("Primary hint").text == "四向开局试玩 · 不计奖励", "multi-opening preview was not identified on home");
                screen.SetState(fresh, null, "", false, true, true, 0, 0, false, false, friendChallenge: true, strengthPvePreview: true);
                Require(FindText("Cave progress").text.Contains("旧版账号对局"),
                    "skin unlock incorrectly implied strength practice awards account progression");
                Require(FindText("Result outcome").text == "撞上对手轨迹，被淘汰" && FindText("Result details").text == "成绩已验证 · 金币 +35",
                    "result outcome and reward status were not presented independently");
                screen.SetResult("吞食结束", "当前长度 16 · 淘汰 0\n最长 20", "本局已出局", "试玩不计账号奖励", false, false, 0,
                    "吃到 4 节 · 被吃 2 节");
                Require(FindText("Result highlight").text == "吃到 4 节 · 被吃 2 节", "strength bite summary was not shown");
                screen.SetResult("吞食结束", "当前长度 5 · 淘汰 0\n最长 16", "本局已出局",
                    "强弱吞食试玩 · 不计账号奖励或排行\n下局试试：留意金点，从尾部接近", false, false, 0, "吃到 0 节 · 被吃 3 节");
                Canvas.ForceUpdateCanvases();
                var coachingDetails = FindText("Result details");
                Require(coachingDetails.preferredHeight <= coachingDetails.rectTransform.rect.height &&
                    coachingDetails.text.Contains("不计账号奖励") && coachingDetails.text.Contains("留意金点"),
                    "practice coaching did not fit with the no-rewards notice");
                screen.SetResult("吞食结束", "最长 16", "本局已结束", "强弱吞食试玩 · 不计账号奖励或排行\n新纪录 · 本机普通局最高吞食 7 节", false, false, 0);
                Canvas.ForceUpdateCanvases();
                Require(coachingDetails.text.Contains("<color=#FFE28A>新纪录</color>") &&
                    coachingDetails.preferredHeight <= coachingDetails.rectTransform.rect.height, "new record was not highlighted or did not fit");
                screen.SetResult("吞食结束", "最长 16", "正面攻防较弱，被淘汰",
                    "试玩 · 不计账号奖励或排行\n本机普通局最高吞食 9 节\n下局试试：避开正面，寻找尾巴", false, false, 0);
                Canvas.ForceUpdateCanvases();
                Require(coachingDetails.preferredHeight <= coachingDetails.rectTransform.rect.height &&
                    coachingDetails.text.Contains("不计账号奖励") && coachingDetails.text.Contains("最高吞食") && coachingDetails.text.Contains("寻找尾巴"),
                    "head-loss guidance, local record, and reward notice did not fit together: preferred=" + coachingDetails.preferredHeight + " height=" + coachingDetails.rectTransform.rect.height);
                screen.SetResult("吞食结束", "最长 16", "正面攻防较弱，被淘汰",
                    "四向成长试玩 · 不计账号奖励/排行\n本机经验 +5 · 41级 满级\n新纪录 · 本机41级最高吞食 999 节\n下局试试：避开正面，寻找尾巴", false, false, 0);
                Canvas.ForceUpdateCanvases();
                Require(coachingDetails.preferredHeight <= coachingDetails.rectTransform.rect.height && coachingDetails.text.Contains("本机41级最高吞食") && coachingDetails.text.Contains("<color=#FFE28A>新纪录</color>"),
                    "growth record and coaching exceeded the result card: " + coachingDetails.preferredHeight + "/" + coachingDetails.rectTransform.rect.height);
                var headLossOutcome = FindText("Result outcome");
                Require(headLossOutcome.resizeTextForBestFit && headLossOutcome.resizeTextMaxSize >= 40 &&
                    headLossOutcome.preferredWidth <= headLossOutcome.rectTransform.rect.width,
                    "head-loss explanation was not readable or did not fit the result card");
                screen.SetResult("围猎结束", "最长 16 · 淘汰 0", "本局已出局", "离线练习 · 不计账号奖励", false, false, 0);
                Require(FindText("Result details").text.Contains("不计账号奖励") && !FindButton("Result share").gameObject.activeSelf,
                    "practice results retained verified rewards or sharing");
                screen.SetResult("吞食结束", "当前长度 80   ·   淘汰 7\n最长 80", "时间到 · 你的长度 80，第一名 80", "强弱吞食试玩 · 不计账号奖励或排行", false, false, 0);
                Canvas.ForceUpdateCanvases();
                var resultStats = FindText("Result stats"); var resultOutcome = FindText("Result outcome");
                Require(resultStats.preferredHeight <= resultStats.rectTransform.rect.height && resultOutcome.preferredWidth <= resultOutcome.rectTransform.rect.width,
                    "strength result explanation did not fit the result card");
                screen.SetResult("并列第一", "当前长度 80   ·   淘汰 7\n最长 80", "时间到 · 你并列第一", "强弱吞食试玩 · 不计账号奖励或排行", false, false, 0, "吃到 4 节 · 被吃 2 节", true);
                Canvas.ForceUpdateCanvases();
                Require(FindText("Result title").text == "并列第一" && resultOutcome.preferredWidth <= resultOutcome.rectTransform.rect.width,
                    "shared-first result title or explanation was not shown correctly");
                var winSparkles = new System.Collections.Generic.List<Image>();
                foreach (var image in owner.GetComponentsInChildren<Image>(true))
                    if (image.name == "Result sparkle") winSparkles.Add(image);
                var resultTitle = FindText("Result title");
                Require(winSparkles.Count > 0 && winSparkles.TrueForAll(s => s.gameObject.activeSelf),
                    "a won result must celebrate with active sparkles");
                Require(winSparkles.TrueForAll(s => s.transform.GetSiblingIndex() < resultTitle.transform.GetSiblingIndex()),
                    "win sparkles must stay behind the result text instead of punching holes in it");
                Debug.Log("PASS Unity win sparkles celebrate behind the result text");
                screen.SetResult("吞食结束", "当前长度 80   ·   淘汰 0\n最长 80", "时间到 · 第 8 名，第一名并列", "强弱吞食试玩 · 不计账号奖励或排行", false, false, 0);
                Canvas.ForceUpdateCanvases();
                Require(resultOutcome.preferredWidth <= resultOutcome.rectTransform.rect.width, "non-leader tie explanation did not fit the result card");
                screen.SetResult("挑战结束", "得分 100", "时间到 · 你并列第一", "成绩已验证 · 金币 +35", false, true, 35);
                Canvas.ForceUpdateCanvases();
                Rect Bounds(RectTransform element)
                {
                    var corners = new Vector3[4]; element.GetWorldCorners(corners);
                    return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
                }
                var retryBounds = Bounds(FindButton("Result retry").GetComponent<RectTransform>());
                var menuBounds = Bounds(FindButton("Result menu").GetComponent<RectTransform>());
                var shareButton = FindButton("Result share"); var adButton = FindButton("Result ad");
                var shareBounds = Bounds(shareButton.GetComponent<RectTransform>());
                var adBounds = Bounds(adButton.GetComponent<RectTransform>());
                var cardBounds = Bounds(adButton.transform.parent.GetComponent<RectTransform>());
                Require(shareButton.gameObject.activeSelf && adButton.gameObject.activeSelf &&
                    !Bounds(coachingDetails.rectTransform).Overlaps(retryBounds) && !retryBounds.Overlaps(menuBounds) &&
                    !retryBounds.Overlaps(shareBounds) && !menuBounds.Overlaps(shareBounds) &&
                    !menuBounds.Overlaps(adBounds) && !shareBounds.Overlaps(adBounds) &&
                    cardBounds.Contains(adBounds.min) && cardBounds.Contains(adBounds.max),
                    "result controls overlapped or the ad action exceeded the card");
                var resultVeilImage = Array.Find(owner.GetComponentsInChildren<Image>(true), i => i.name == "Result veil");
                if (resultVeilImage == null) throw new Exception("the result page lost its full screen veil");
                var veilRect = resultVeilImage.rectTransform;
                var veilBounds = Bounds(veilRect);
                var safeBounds = Bounds((RectTransform)veilRect.parent);
                var cardBoundsAfter = Bounds((RectTransform)FindText("Result title").transform.parent);
                // Tall phones letterbox the 1080 x 1920 portrait layout, so a veil parented
                // to the layout left strips of the live match visible above and below the
                // card. It must stretch over the safe area (the whole screen) and stay the
                // first sibling so the card, its text and the confetti still draw on top.
                Require(veilRect.parent.name == "Safe area" && veilRect.anchorMin == Vector2.zero && veilRect.anchorMax == Vector2.one &&
                    veilRect.offsetMin == Vector2.zero && veilRect.offsetMax == Vector2.zero &&
                    Mathf.Abs(veilBounds.width - safeBounds.width) <= 1f && Mathf.Abs(veilBounds.height - safeBounds.height) <= 1f &&
                    veilRect.GetSiblingIndex() == 0 && ((RectTransform)veilRect.parent).GetChild(1).name == "Portrait layout",
                    "the result veil must reach the screen edges instead of the letterboxed layout: veil=" + veilBounds +
                    " safe=" + safeBounds + " card=" + cardBoundsAfter);
                screen.SetPage(false); Require(!resultVeilImage.gameObject.activeSelf, "the result veil stayed visible on the home page");
                screen.SetPage(false, true); Require(resultVeilImage.gameObject.activeSelf, "the result veil did not come back with the result page");
                Debug.Log("PASS Unity result veil reaches the screen edges instead of the letterboxed layout");
                screen.SetResult("挑战结束", "得分 100", "", "正在结算…", false, true, 0);
                FindButton("Result retry").onClick.Invoke();
                Require(retried == 1 && FindButton("Result share").gameObject.activeSelf, "result actions are not wired");
                Debug.Log("PASS Unity home, character preview and result actions are wired");
                string stamp = Environment.GetEnvironmentVariable("SNAKE_UNITY_TEST_STAMP");
                if (!string.IsNullOrEmpty(stamp)) File.WriteAllText(stamp, "passed\n");
            }
            finally { UnityEngine.Object.DestroyImmediate(owner); }
        }

        private static void TestStrengthBodyCombat()
        {
            var attacker = new PveFixedFighter("attacker", new PveFixedMotion(-11700, 0, 0, 16));
            var defender = new PveFixedFighter("defender", new PveFixedMotion(0, 0, 0, 16));
            var power = new StrengthInputs { basePower = 100, speed = 1000, baseSpeed = 1000,
                randomFactor = 1000, operationFactor = 1000 };
            var combat = new StrengthBodyCombat();
            var bites = combat.Resolve(0, new[] { attacker, defender }, new[] { power, power });
            Require(bites.Count == 1 && bites[0].segment == 13 && bites[0].removed == 3 &&
                attacker.motion.Length == 19 && defender.motion.Length == 13 && attacker.alive && defender.alive,
                "Unity strength combat did not consume the contacted tail and grow the attacker");
            Require(combat.Resolve(1, new[] { attacker, defender }, new[] { power, power }).Count == 0,
                "Unity strength combat cooldown did not prevent a repeat bite");
            Debug.Log("PASS Unity experimental strength body combat");
        }

        private static void TestBackgroundSimulation()
        {
            var root = new GameObject("Background simulation regression");
            try
            {
                var app = root.AddComponent<SnakeGameApp>();
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var type = typeof(SnakeGameApp);
                FieldInfo Field(string name) => type.GetField(name, flags) ?? throw new Exception("Missing field: " + name);
                void Call(string name, params object[] args) => type.GetMethod(name, flags).Invoke(app, args);
                Field("api").SetValue(app, root.AddComponent<GameApiClient>());
                Field("arenaRenderer").SetValue(app, root.AddComponent<ArenaRenderer>());
                Field("connection").SetValue(app, root.AddComponent<RoomConnection>());
                var feedback = root.AddComponent<ArenaFeedback>();
                typeof(ArenaFeedback).GetMethod("Initialize", flags).Invoke(feedback, null);
                Field("feedback").SetValue(app, feedback);
                Call("BeginPve", new object[] { null });
                var arena = (Arena)Field("arena").GetValue(app);
                Field("platformVisible").SetValue(app, false); Field("paused").SetValue(app, false); Field("stepTimer").SetValue(app, .19f);
                Call("Update");
                Require(arena.State.tick == 0 && ((System.Collections.Generic.List<byte>)Field("runInputs").GetValue(app)).Count == 0,
                    "ordinary PvE advanced while platform was hidden");
                Field("platformVisible").SetValue(app, true); Call("BeginDaily", new object[] { null });
                var daily = (DailyMatch)Field("daily").GetValue(app);
                Field("adShowing").SetValue(app, true); Field("stepTimer").SetValue(app, .19f);
                Call("Update");
                Require(daily.State.tick == 0 && ((System.Collections.Generic.List<byte>)Field("runInputs").GetValue(app)).Count == 0,
                    "daily challenge advanced while ad was displayed");
                Debug.Log("PASS Unity ordinary and daily simulations stop when suspended");

                Field("adShowing").SetValue(app, false); Call("BeginPve", new object[] { null });
                arena = (Arena)Field("arena").GetValue(app);
                var own = arena.Find("you"); var opponent = arena.Find("bot-0");
                own.shield = opponent.shield = 0; own.angle = opponent.angle = 0;
                own.segments[0] = opponent.segments[0] = new Point(0, 0);
                Field("stepTimer").SetValue(app, .19f); Call("Update");
                Require(!own.alive && arena.State.phase == "ended" && arena.State.tick == 1 &&
                    ((System.Collections.Generic.List<byte>)Field("runInputs").GetValue(app)).Count == 2,
                    "local round advanced or recorded inputs after elimination during catch-up");
                Require(!(bool)type.GetMethod("CanControlPlayer", flags).Invoke(app, null), "eliminated player remained controllable");
                Call("BeginPve", new object[] { null }); arena = (Arena)Field("arena").GetValue(app);
                arena.Find("you").alive = false; Field("stepTimer").SetValue(app, .19f); Call("Update");
                Require(arena.State.phase == "ended" && arena.State.tick == 0 &&
                    ((System.Collections.Generic.List<byte>)Field("runInputs").GetValue(app)).Count == 0,
                    "an already eliminated local player advanced or recorded an input");
                Debug.Log("PASS Unity local matches stop on the elimination step");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestRewardOfferFeedback()
        {
            var root = new GameObject("Reward feedback regression");
            try
            {
                var app = root.AddComponent<SnakeGameApp>();
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var type = typeof(SnakeGameApp);
                FieldInfo Field(string name) => type.GetField(name, flags) ?? throw new Exception("Missing field: " + name);
                var outcome = type.GetMethod("ApplyRewardOfferOutcome", flags);
                var result = new ArenaState { phase = "ended" };
                Field("state").SetValue(app, result); Field("inGame").SetValue(app, true);
                Field("lastRewardId").SetValue(app, "offer-a");
                outcome.Invoke(app, new object[] { "offer-a", result, new ApiReply { error = "广告响应超时，请稍后重试" } });
                Require(((string)Field("resultNote").GetValue(app)).Contains("超时") && (string)Field("lastRewardId").GetValue(app) == "offer-a",
                    "result screen hid the failure or discarded the retryable offer");
                outcome.Invoke(app, new object[] { "offer-a", result, new ApiReply { ok = true, coins = 12 } });
                Require((string)Field("resultNote").GetValue(app) == "额外金币 +12" && (string)Field("lastRewardId").GetValue(app) == "",
                    "result screen did not show the confirmed reward");
                Field("lastRewardId").SetValue(app, "offer-b");
                outcome.Invoke(app, new object[] { "offer-a", result, new ApiReply { ok = true, coins = 99 } });
                Require((string)Field("lastRewardId").GetValue(app) == "offer-b" && (string)Field("resultNote").GetValue(app) == "额外金币 +12",
                    "stale reward callback changed a newer offer");
                Field("state").SetValue(app, new ArenaState { phase = "running" });
                outcome.Invoke(app, new object[] { "offer-b", result, new ApiReply { error = "广告暂不可用" } });
                Require((string)Field("resultNote").GetValue(app) == "额外金币 +12" && (string)Field("frontNotice").GetValue(app) == "广告暂不可用",
                    "old result callback overwrote the new match's result note");
                Debug.Log("PASS Unity reward feedback follows the originating result and offer");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestDepthPracticeIsolation()
        {
            var root = new GameObject("Depth practice isolation regression");
            try
            {
                var app = root.AddComponent<SnakeGameApp>();
                var api = root.AddComponent<GameApiClient>();
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var type = typeof(SnakeGameApp);
                FieldInfo Field(string name) => type.GetField(name, flags) ?? throw new Exception("Missing field: " + name);
                void Call(string name, params object[] args) => type.GetMethod(name, flags).Invoke(app, args);
                var profile = new PlayerProgress { playerId = "depth-account", completedMatches = 3, coins = 123 };
                typeof(GameApiClient).GetProperty("Profile").SetValue(api, profile);
                typeof(GameApiClient).GetField("session", flags).SetValue(api, "test-session");
                typeof(GameApiClient).GetField("reachable", flags).SetValue(api, true);
                Field("api").SetValue(app, api);
                Field("arenaRenderer").SetValue(app, root.AddComponent<ArenaRenderer>());
                Field("connection").SetValue(app, root.AddComponent<RoomConnection>());
                string pending = PlayerPrefs.GetString("snake.v3.pending", "");
                Call("StartDepth");
                Require((bool)Field("depthMode").GetValue(app) && Field("activeRun").GetValue(app) == null &&
                    !(bool)Field("busy").GetValue(app), "connected depth requested an ordinary PvE run");
                Call("SelectDepthBonus", 2);
                Require((int)Field("depthRoom").GetValue(app) == 2 && Field("activeRun").GetValue(app) == null,
                    "next depth room requested an ordinary PvE run");
                var depthArena = (Arena)Field("arena").GetValue(app);
                CombatBonuses Bonuses(Arena arena, string id)
                {
                    var controls = (System.Collections.IDictionary)typeof(Arena).GetField("controls", flags).GetValue(arena);
                    var control = controls[id];
                    return (CombatBonuses)control.GetType().GetField("bonuses", flags | BindingFlags.Public).GetValue(control);
                }
                Require(depthArena.Find("you").shield == Arena.SpawnShieldSeconds && depthArena.Find("bot-0").shield == Arena.SpawnShieldSeconds &&
                    Bonuses(depthArena, "you").boostCostPenalty == .25f && Bonuses(depthArena, "bot-0").boostCostPenalty == 0,
                    "growth choice did not apply the cost only to the player or altered spawn protection");
                Call("SelectDepthBonus", 2);
                depthArena = (Arena)Field("arena").GetValue(app);
                Require((int)Field("depthRoom").GetValue(app) == 3 && depthArena.Find("you").shield == Arena.SpawnShieldSeconds && Bonuses(depthArena, "you").boostCostPenalty == .5f,
                    "stacked growth choice lost its cost or altered spawn protection");
                Call("StartDepth");
                depthArena = (Arena)Field("arena").GetValue(app);
                Require(depthArena.Find("you").shield == Arena.SpawnShieldSeconds && Bonuses(depthArena, "you").boostCostPenalty == 0, "growth tradeoff leaked into a new depth run");
                // Guard against a stale or accidentally supplied ordinary run as well.
                Field("activeRun").SetValue(app, new ApiReply { runId = "stale", token = "stale" });
                Field("activePlayerId").SetValue(app, profile.playerId);
                Field("controlActions").SetValue(app, 3);
                var practice = (PlayerProgress)Field("practiceProfile").GetValue(app);
                int completed = practice.completedMatches;
                Call("RecordResult");
                Require(PlayerPrefs.GetString("snake.v3.pending", "") == pending && profile.coins == 123 &&
                    profile.completedMatches == 3 && practice.completedMatches == completed,
                    "depth result modified progress or queued an ordinary settlement");
                Require(((string)Field("resultNote").GetValue(app)).Contains("不计账号奖励"), "depth reward status was not explained");
                Debug.Log("PASS Unity depth rooms remain isolated practice even with a connected account");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestPracticeTutorialAccess()
        {
            var root = new GameObject("Practice account regression");
            try
            {
                var app = root.AddComponent<SnakeGameApp>();
                var api = root.AddComponent<GameApiClient>();
                var renderer = root.AddComponent<ArenaRenderer>();
                var connection = root.AddComponent<RoomConnection>();
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var type = typeof(SnakeGameApp);
                FieldInfo Field(string name) => type.GetField(name, flags) ?? throw new Exception("Missing field: " + name);
                void Call(string name, params object[] args) => type.GetMethod(name, flags).Invoke(app, args);
                bool Ready() => (bool)type.GetProperty("TutorialReady", flags).GetValue(app);
                var apiType = typeof(GameApiClient);
                var profileProperty = apiType.GetProperty("Profile");
                var accountA = new PlayerProgress { playerId = "account-a", coins = 123 };
                var accountB = new PlayerProgress { playerId = "account-b" };
                profileProperty.SetValue(api, accountA);
                apiType.GetField("session", flags).SetValue(api, "test-session");
                apiType.GetField("reachable", flags).SetValue(api, true);
                Field("api").SetValue(app, api); Field("arenaRenderer").SetValue(app, renderer); Field("connection").SetValue(app, connection);
                string pendingBefore = PlayerPrefs.GetString("snake.v3.pending", "");
                Require(!Ready(), "fresh account skipped practice");
                Call("BeginPve", new object[] { null }); Call("RecordResult");
                Require(!Ready(), "practice without input unlocked the challenge");
                Call("BeginPve", new object[] { null }); Field("controlActions").SetValue(app, 1);
                profileProperty.SetValue(api, accountB);
                Call("RecordResult");
                Require(!Ready(), "practice from a different account unlocked this account");
                profileProperty.SetValue(api, accountA);
                Require(Ready(), "completed practice did not unlock the challenge entry for its account");
                Require(!accountA.tutorialComplete && accountA.completedMatches == 0 && accountA.coins == 123 &&
                    PlayerPrefs.GetString("snake.v3.pending", "") == pendingBefore, "practice changed account rewards or created a settlement");
                apiType.GetField("reachable", flags).SetValue(api, false);
                profileProperty.SetValue(api, accountB);
                Require(Ready(), "offline practice progression was lost");
                apiType.GetField("reachable", flags).SetValue(api, true);
                Require(!Ready(), "offline practice or another account unlocked a fresh account");
                Debug.Log("PASS Unity practice completion unlocks only its account challenge entry");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestBiteGuardVisual()
        {
            var root = new GameObject("Bite guard marker regression");
            try
            {
                var renderer = root.AddComponent<ArenaRenderer>();
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(ArenaRenderer).GetMethod("Initialize", flags).Invoke(renderer, null);
                var state = new ArenaState { phase = "running" };
                var me = new SnakeState { id = "you", segments = new System.Collections.Generic.List<Point> { new Point(0, 0), new Point(-1, 0), new Point(-2, 0) } };
                var other = new SnakeState { id = "other", segments = new System.Collections.Generic.List<Point> { new Point(10, 0), new Point(9, 0) } };
                state.snakes.Add(me); state.snakes.Add(other);
                var diamond = (LineRenderer)typeof(ArenaRenderer).GetField("biteGuardMarker", flags).GetValue(renderer);
                renderer.StrengthBodyVisual = true; renderer.ReducedEffects = true; renderer.BiteGuardVisual = true;
                renderer.Draw(state, "you");
                Require(diamond.enabled && diamond.positionCount == 4 && diamond.loop, "active guard diamond not visible in reduced effects");
                var center = (diamond.GetPosition(0) + diamond.GetPosition(2)) * .5f;
                Require(Mathf.Abs(center.x + 2f) < .01f && Mathf.Abs(center.z) < .01f, "guard diamond does not follow player's tail");
                renderer.MotionPaused = true; renderer.Draw(state, "you");
                Require(diamond.enabled && diamond.GetPosition(0) == center + Vector3.right * .95f, "paused or reduced guard marker moved");
                renderer.BiteGuardVisual = false; renderer.Draw(state, "you"); Require(!diamond.enabled, "expired guard marker remained visible");
                renderer.BiteGuardVisual = true; me.alive = false; renderer.Draw(state, "you"); Require(!diamond.enabled, "dead player retained guard marker");
                me.alive = true; state.phase = "ended"; renderer.Draw(state, "you"); Require(!diamond.enabled, "finished round retained guard marker");
                state.phase = "running"; renderer.StrengthBodyVisual = false; renderer.Draw(state, "you"); Require(!diamond.enabled, "legacy mode showed guard marker");
                Debug.Log("PASS Unity bite guard diamond follows the live player and respects reduced effects");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestStrengthLoopSweep()
        {
            var root = new GameObject("Strength loop sweep regression");
            try
            {
                var renderer = root.AddComponent<ArenaRenderer>();
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(ArenaRenderer).GetMethod("Initialize", flags).Invoke(renderer, null);
                var sweep = (MeshRenderer)typeof(ArenaRenderer).GetField("captureSweepRenderer", flags).GetValue(renderer);
                var mesh = (Mesh)typeof(ArenaRenderer).GetField("captureSweepMesh", flags).GetValue(renderer);
                var state = new ArenaState { phase = "running", tick = 1, captureTick = 1, captureOwner = "you", captureCount = 0 };
                state.capturePolygon.Add(new Point(-3, -3)); state.capturePolygon.Add(new Point(3, -3));
                state.capturePolygon.Add(new Point(3, 3)); state.capturePolygon.Add(new Point(-3, 3));
                state.snakes.Add(new SnakeState { id = "you", alive = true,
                    segments = new System.Collections.Generic.List<Point> { new Point(0, 0), new Point(-1, 0) } });
                renderer.StrengthBodyVisual = true;
                renderer.Draw(state, "you");
                Require(mesh.vertexCount > 0 && sweep.enabled, "successful zero-elimination strength loop did not show its sweep");
                state.tick = state.captureTick = 2; renderer.ReducedEffects = true; renderer.Draw(state, "you");
                Require(mesh.vertexCount > 0 && !sweep.enabled, "reduced effects did not suppress loop sweep");
                state.tick = state.captureTick = 3; renderer.ReducedEffects = false; renderer.StrengthBodyVisual = false;
                renderer.Draw(state, "you");
                Require(mesh.vertexCount == 0 && !sweep.enabled, "legacy empty loop incorrectly showed success sweep");
                state.tick = state.captureTick = 4; state.captureCount = 1; renderer.Draw(state, "you");
                Require(mesh.vertexCount > 0 && sweep.enabled, "legacy capture lost its success sweep");
                state.tick = state.captureTick = 5; state.captureCount = 0; state.captureOwner = "missing";
                renderer.StrengthBodyVisual = true; renderer.Draw(state, "you");
                Require(mesh.vertexCount == 0 && !sweep.enabled, "unknown owner produced a success sweep");
                Debug.Log("PASS Unity strength loop success sweep and legacy empty-loop isolation");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestProtectionWarningVisual()
        {
            var root = new GameObject("Protection warning regression");
            try
            {
                var renderer = root.AddComponent<ArenaRenderer>();
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(ArenaRenderer).GetMethod("Initialize", flags).Invoke(renderer, null);
                var state = new ArenaState { phase = "running" };
                var me = new SnakeState { id = "you", shield = 2, segments = new System.Collections.Generic.List<Point> { new Point(0, 0), new Point(-1, 0), new Point(-2, 0) } };
                var other = new SnakeState { id = "other", bot = true, shield = 2, segments = new System.Collections.Generic.List<Point> { new Point(3, 0), new Point(4, 0), new Point(5, 0) } };
                state.snakes.Add(me); state.snakes.Add(other);
                var type = typeof(ArenaRenderer);
                var rings = (System.Collections.Generic.Dictionary<string, LineRenderer>)type.GetField("protectionMarkers", flags).GetValue(renderer);
                var arrow = (LineRenderer)type.GetField("dangerArrow", flags).GetValue(renderer);
                renderer.Draw(state, "you");
                Require(rings["you"].enabled && rings["you"].startColor.b > rings["you"].startColor.r && !arrow.enabled, "normal protection presentation was incorrect");
                me.shield = other.shield = .5f; renderer.ReducedEffects = true; renderer.Draw(state, "you");
                Require(rings["you"].enabled && rings["you"].startColor.r > rings["you"].startColor.b && arrow.enabled,
                    "expiring protection or nearby threat was not visible with reduced effects");
                me.shield = other.shield = 0; renderer.Draw(state, "you");
                Require(!rings["you"].enabled && arrow.enabled, "protection did not transition to current danger");
                renderer.LegacyDangerWarning = false; renderer.StrengthBodyVisual = true;
                typeof(ArenaState).GetField("strengthHeadThreat", flags).SetValue(state, "other"); renderer.Draw(state, "you");
                Require(arrow.enabled && arrow.GetPosition(1).x > arrow.GetPosition(0).x,
                    "strength warning did not point towards the actual opponent");
                renderer.MotionPaused = true; renderer.Draw(state, "you"); Require(!arrow.enabled, "paused strength warning remained visible");
                renderer.MotionPaused = false; other.alive = false; renderer.Draw(state, "you");
                Require(!arrow.enabled, "dead opponent kept strength warning");
                other.alive = true; typeof(ArenaState).GetField("strengthHeadThreat", flags).SetValue(state, ""); renderer.Draw(state, "you");
                Require(!arrow.enabled, "strength warning appeared without an eligible threat");
                state.phase = "ended"; renderer.Draw(state, "you"); Require(!arrow.enabled, "finished match kept the danger arrow");
                Debug.Log("PASS Unity protection expiry stays legible with reduced effects");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestStrengthMultiImpactVisual()
        {
            var root = new GameObject("Strength multi-impact regression");
            try
            {
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var renderer = root.AddComponent<ArenaRenderer>();
                typeof(ArenaRenderer).GetMethod("Initialize", flags).Invoke(renderer, null);
                renderer.StrengthBodyVisual = true;
                PveFixedWorld World()
                {
                    var world = new PveFixedWorld(1, false, null, true, localAdvantage: true, localOpeningFood: true,
                        localOpeningEncounter: true, localRecoverySupply: true, localSafeRecovery: true, localAlignedStart: true,
                        localCappedStart: true, localStableBlocked: true, localRecoveryPriority: true, localSqueezeEscape: true,
                        localMultiBite: true);
                    var actors = (PveFixedFighter[])typeof(PveFixedWorld).GetField("fighters", flags).GetValue(world);
                    actors[0] = new PveFixedFighter("you", new PveFixedMotion(0, 0, 0, 16));
                    actors[1] = new PveFixedFighter("bot-1", new PveFixedMotion(-4500, 400, 16384, 80));
                    actors[2] = new PveFixedFighter("bot-2", new PveFixedMotion(-11700, -400, 49152, 80));
                    for (int i = 3; i < actors.Length; i++) actors[i].alive = false;
                    return world;
                }
                var primary = (LineRenderer)typeof(ArenaRenderer).GetField("strengthDamageRing", flags).GetValue(renderer);
                var extra = (LineRenderer[])typeof(ArenaRenderer).GetField("additionalDamageRings", flags).GetValue(renderer);
                var clock = (ArenaVisualClock)typeof(ArenaRenderer).GetField("visualClock", flags).GetValue(renderer);
                var world = World(); var state = world.RenderState(); renderer.Draw(state, "you");
                Require(!primary.enabled && extra[0] == null, "additional impact ring was created before a bite");
                world.Step(0, false, true); state = world.RenderState(); renderer.Draw(state, "you");
                var impactPoints = (System.Collections.Generic.List<Point>)typeof(ArenaState).GetField("strengthDamagePoints", flags).GetValue(state);
                Require(world.LastPlayerDamageCount == 6 && impactPoints.Count == 2 && primary.enabled && extra[0].enabled && extra[1] == null,
                    "actual simultaneous damage did not produce two impact rings");
                Require(Mathf.Abs(primary.GetPosition(0).x - .85f - impactPoints[0].x) < .01f &&
                    Mathf.Abs(extra[0].GetPosition(0).x - .85f - impactPoints[1].x) < .01f &&
                    Mathf.Abs(primary.GetPosition(0).y - .32f) < .001f && Mathf.Abs(extra[0].GetPosition(0).y - .32f) < .001f,
                    "multi-impact rings did not use the actual hit locations");
                var overlay = Resources.Load<Shader>("ImpactOverlay");
                var attack = (LineRenderer)typeof(ArenaRenderer).GetField("strengthAttackRing", flags).GetValue(renderer);
                Require(overlay != null && overlay.isSupported && primary.sharedMaterial.shader == overlay &&
                    extra[0].sharedMaterial == primary.sharedMaterial && attack.sharedMaterial != primary.sharedMaterial,
                    "damage overlay missing, unshared or applied to attack");
                renderer.MotionPaused = true; var frozen = extra[0].GetPosition(0);
                clock.Advance(1f, true); renderer.Draw(state, "you");
                Require(extra[0].enabled && extra[0].GetPosition(0) == frozen, "paused multi-impact did not freeze");
                renderer.Visible = false; renderer.Visible = true; renderer.Draw(state, "you");
                Require(extra[0].enabled && extra[0].GetPosition(0) == frozen, "paused hide/restore did not preserve impact");
                renderer.MotionPaused = false; renderer.ReducedEffects = true; renderer.Draw(state, "you");
                Require(primary.enabled && extra[0].enabled && extra[0].widthMultiplier > 0, "reduced effects hid a real impact");
                clock.Advance(1f, false); renderer.Draw(state, "you");
                Require(!primary.enabled && !extra[0].enabled, "expired impact remained visible");
                world = World(); state = world.RenderState(); renderer.Draw(state, "you");
                Require(!extra[0].enabled, "new match inherited an impact");
                renderer.MotionPaused = true; world.Step(0, false, true); renderer.Draw(world.RenderState(), "you");
                renderer.MotionPaused = false; renderer.Draw(world.RenderState(), "you");
                Require(!primary.enabled && !extra[0].enabled, "impact observed during pause replayed on resume");
                renderer.StrengthBodyVisual = false; renderer.Draw(state, "you");
                Require(!primary.enabled && !extra[0].enabled, "impact leaked into another mode");
                Debug.Log("PASS Unity multi-impact rings follow simultaneous actual damage");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestStrengthImpactVisual()
        {
            var root = new GameObject("Strength impact regression");
            try
            {
                var renderer = root.AddComponent<ArenaRenderer>();
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(ArenaRenderer).GetMethod("Initialize", flags).Invoke(renderer, null);
                renderer.StrengthBodyVisual = true;
                PveFixedWorld World()
                {
                    var world = new PveFixedWorld(42, false, null, true);
                    var actors = (PveFixedFighter[])typeof(PveFixedWorld).GetField("fighters", flags).GetValue(world);
                    actors[0] = new PveFixedFighter("you", new PveFixedMotion(0, 0, 0, 16));
                    actors[1] = new PveFixedFighter("bot-1", new PveFixedMotion(-11700, 0, 32768, 16));
                    for (int i = 2; i < actors.Length; i++) actors[i].alive = false;
                    ((System.Collections.Generic.List<PveFixedFruit>)world.Fruit).Clear();
                    return world;
                }
                var attack = (LineRenderer)typeof(ArenaRenderer).GetField("strengthAttackRing", flags).GetValue(renderer);
                var damage = (LineRenderer)typeof(ArenaRenderer).GetField("strengthDamageRing", flags).GetValue(renderer);
                var match = World(); renderer.Draw(match.RenderState(), "you");
                Require(!attack.enabled && !damage.enabled, "impact displayed without a bite");
                match.Step(0, false); renderer.Draw(match.RenderState(), "you");
                Require(match.LastPlayerAttackTick == 1 && match.LastPlayerDamageTick == 1 && attack.enabled && damage.enabled,
                    "actual mutual bite did not display both impacts");
                Require(Mathf.Abs(attack.GetPosition(0).x - .35f - match.LastPlayerAttackPoint.x / 1000f) < .01f &&
                    Mathf.Abs(damage.GetPosition(0).x - .85f - match.LastPlayerDamagePoint.x / 1000f) < .01f,
                    "impact position differed from the actual bite");
                var clock = (ArenaVisualClock)typeof(ArenaRenderer).GetField("visualClock", flags).GetValue(renderer);
                clock.Advance(.2f, false); renderer.Draw(match.RenderState(), "you");
                var sprites = (System.Collections.Generic.Dictionary<string, SpriteRenderer>)typeof(ArenaRenderer).GetField("characters", flags).GetValue(renderer);
                var playerSprite = sprites["you"];
                Require(playerSprite.transform.localScale.x > playerSprite.transform.localScale.y && playerSprite.color.g < 1,
                    "mutual bite did not show the actual player's damage reaction");
                var opponentSprite = sprites["bot-1"];
                Require(opponentSprite.transform.localScale.x > opponentSprite.transform.localScale.y && opponentSprite.color.g < 1,
                    "mutual bite did not show the opponent's actual damage reaction");
                if (SkinVisual.Sprite(SkinCatalog.FirstReferenceIndex) != null)
                {
                    int priorSkin = renderer.SelectedSkin;
                    renderer.SelectedSkin = SkinCatalog.FirstReferenceIndex; renderer.Reference3DPreview = true;
                    renderer.Draw(match.RenderState(), "you");
                    var models = (System.Collections.Generic.Dictionary<string, ReferenceWenda3D>)typeof(ArenaRenderer).GetField("referenceModels", flags).GetValue(renderer);
                    var model = models["you"];
                    var mat = model.transform.Find("body").GetComponent<MeshRenderer>().sharedMaterial;
                    Require(model.gameObject.activeSelf && model.transform.localScale.x > model.transform.localScale.y && mat.color.g < .97f,
                        "actual body damage did not reach the 3D character");
                    renderer.SelectedSkin = priorSkin; renderer.Reference3DPreview = false;
                    renderer.Draw(match.RenderState(), "you");
                    // Edit-mode fixtures invoke the lifecycle callback explicitly
                    // for every spawned reference model, including opponents.
                    foreach (var reference in models.Values)
                        if (reference != null) typeof(ReferenceWenda3D).GetMethod("OnDestroy", flags).Invoke(reference, null);
                }
                renderer.MotionPaused = true; var pausedScale = playerSprite.transform.localScale;
                clock.Advance(1f, true); renderer.Draw(match.RenderState(), "you");
                Require(playerSprite.transform.localScale == pausedScale, "paused damage pose did not freeze");
                renderer.MotionPaused = false;
                renderer.ReducedEffects = true; renderer.Draw(match.RenderState(), "you");
                Require(Mathf.Abs(playerSprite.transform.localScale.x - playerSprite.transform.localScale.y) < .001f && playerSprite.color == Color.white,
                    "reduced effects retained the sprite reaction");
                Require(Mathf.Abs(opponentSprite.transform.localScale.x - opponentSprite.transform.localScale.y) < .001f && opponentSprite.color == Color.white,
                    "reduced effects retained the opponent reaction");
                Require(attack.enabled && damage.enabled && attack.widthMultiplier > 0, "reduced effects hid the impact");
                clock.Advance(1f, false); renderer.Draw(match.RenderState(), "you");
                Require(!attack.enabled && !damage.enabled, "an expired event replayed on a later frame");
                renderer.StrengthBodyVisual = false; renderer.Draw(match.RenderState(), "you");
                Require(!attack.enabled && !damage.enabled, "impact leaked into another mode");
                renderer.StrengthBodyVisual = true; renderer.MotionPaused = true;
                var pausedMatch = World(); pausedMatch.Step(0, false); renderer.Draw(pausedMatch.RenderState(), "you");
                renderer.MotionPaused = false; renderer.Draw(pausedMatch.RenderState(), "you");
                Require(!attack.enabled && !damage.enabled, "suspension replayed an old impact");
                Debug.Log("PASS Unity strength impacts follow real bite positions");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestStrengthStreakImpactVisual()
        {
            var root = new GameObject("Strength streak impact regression");
            try
            {
                var renderer = root.AddComponent<ArenaRenderer>();
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(ArenaRenderer).GetMethod("Initialize", flags).Invoke(renderer, null);
                renderer.StrengthBodyVisual = true;
                var world = new PveFixedWorld(5, false, null, true, null, true, true, true, true, true, true, true, true,
                    true, true, true, true, true, true, true, true);
                var streak = new StrengthBiteStreak();
                void Step()
                {
                    int tick = world.Tick;
                    world.Step(tick % 200 < 100 ? (byte)128 : (byte)64, tick % 120 >= 90, true);
                    streak.Observe(world.Tick, world.LastPlayerAttackTick, world.LastPlayerDamageTick, world.Fighters[0].alive);
                }
                while (world.Tick < 233) Step();
                Require(world.LastPlayerAttackTick == 233, "streak visual fixture missed its first real bite");
                renderer.Draw(world.RenderState(), "you");
                var ring = (LineRenderer)typeof(ArenaRenderer).GetField("strengthAttackRing", flags).GetValue(renderer);
                Require(ring.enabled && Mathf.Abs(ring.widthMultiplier - .20f) < .001f, "ordinary bite did not use normal impact");
                Step();
                Require(world.LastPlayerAttackTick == 234 && streak.VisibleCount(234, 234) == 2, "streak visual fixture missed its second real bite");
                renderer.BiteStreakAttackTick = world.LastPlayerAttackTick;
                renderer.Draw(world.RenderState(), "you");
                Require(ring.enabled && Mathf.Abs(ring.widthMultiplier - .26f) < .001f &&
                    Mathf.Abs(ring.GetPosition(0).x - world.LastPlayerAttackPoint.x / 1000f - .55f) < .01f,
                    "streak impact did not grow at the real bite position");
                var clock = (ArenaVisualClock)typeof(ArenaRenderer).GetField("visualClock", flags).GetValue(renderer);
                renderer.MotionPaused = true; Vector3 frozen = ring.GetPosition(0); float width = ring.widthMultiplier;
                clock.Advance(1f, true); renderer.Draw(world.RenderState(), "you");
                Require(ring.GetPosition(0) == frozen && ring.widthMultiplier == width, "streak impact did not freeze on pause");
                renderer.ReducedEffects = true; renderer.Draw(world.RenderState(), "you");
                Require(ring.enabled && Mathf.Abs(ring.widthMultiplier - .16f) < .001f &&
                    Mathf.Abs(ring.GetPosition(0).x - world.LastPlayerAttackPoint.x / 1000f - .85f) < .01f,
                    "reduced effects did not retain the ordinary static impact");
                renderer.MotionPaused = false; clock.Advance(1f, false); renderer.Draw(world.RenderState(), "you");
                Require(!ring.enabled, "expired streak impact replayed");
                var next = new PveFixedWorld(6, false, null, true); renderer.Draw(next.RenderState(), "you");
                Require(!ring.enabled, "streak impact leaked into a new match");
                Debug.Log("PASS Unity real bite streak has bounded, pause-safe impact");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestStrengthStreakSound()
        {
            const string soundKey = "snake.v3.sound";
            bool hadSound = PlayerPrefs.HasKey(soundKey); int savedSound = PlayerPrefs.GetInt(soundKey, 1);
            var root = new GameObject("Strength streak sound regression");
            try
            {
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var feedback = root.AddComponent<ArenaFeedback>(); feedback.Enabled = true;
                typeof(ArenaFeedback).GetMethod("Initialize", flags).Invoke(feedback, null);
                var played = new System.Collections.Generic.List<AudioClip>();
                typeof(ArenaFeedback).GetField("soundPlayerOverride", flags).SetValue(feedback, new Action<AudioClip>(clip => played.Add(clip)));
                var world = new PveFixedWorld(5, false, null, true, null, true, true, true, true, true, true, true, true,
                    true, true, true, true, true, true, true, true);
                var streak = new StrengthBiteStreak();
                feedback.Observe(world.RenderState(), "you", world);
                for (int tick = 1; tick <= 234; tick++)
                {
                    int previous = world.Tick;
                    world.Step(previous % 200 < 100 ? (byte)128 : (byte)64, previous % 120 >= 90, true);
                    streak.Observe(world.Tick, world.LastPlayerAttackTick, world.LastPlayerDamageTick, world.Fighters[0].alive);
                    played.Clear();
                    feedback.Observe(world.RenderState(), "you", world, streak.VisibleCount(world.Tick, world.LastPlayerAttackTick));
                    if (tick == 233) Require(played.Count == 1 && played[0].name == "Body bite", "first real bite did not play ordinary bite sound");
                    if (tick == 234)
                    {
                        Require(played.Count == 1 && played[0].name == "Body combo", "real second consecutive bite did not play combo sound");
                        feedback.Observe(world.RenderState(), "you", world, streak.VisibleCount(world.Tick, world.LastPlayerAttackTick));
                        Require(played.Count == 1, "combo sound repeated for the same event");
                    }
                }
                feedback.SuspendAudio(); played.Clear(); feedback.RebaselineAfterSuspend(world.RenderState(), "you");
                Require(played.Count == 0, "combo sound replayed after suspension");
                feedback.Enabled = false; played.Clear();
                var silent = new PveFixedWorld(5, false, null, true, null, true, true, true, true, true, true, true, true,
                    true, true, true, true, true, true, true, true);
                var silentStreak = new StrengthBiteStreak(); feedback.Observe(silent.RenderState(), "you", silent);
                for (int tick = 0; tick < 234; tick++)
                {
                    int previous = silent.Tick; silent.Step(previous % 200 < 100 ? (byte)128 : (byte)64, previous % 120 >= 90, true);
                    silentStreak.Observe(silent.Tick, silent.LastPlayerAttackTick, silent.LastPlayerDamageTick, silent.Fighters[0].alive);
                    feedback.Observe(silent.RenderState(), "you", silent, silentStreak.VisibleCount(silent.Tick, silent.LastPlayerAttackTick));
                }
                Require(played.Count == 0, "muted sound setting did not suppress the combo effect");
                Debug.Log("PASS Unity combo sound follows real consecutive bites and sound settings");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                if (hadSound) PlayerPrefs.SetInt(soundKey, savedSound); else PlayerPrefs.DeleteKey(soundKey);
                PlayerPrefs.Save();
            }
        }

        private static void TestOpeningFruitVisual()
        {
            var root = new GameObject("Opening fruit visual regression");
            try
            {
                var renderer = root.AddComponent<ArenaRenderer>();
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(ArenaRenderer).GetMethod("Initialize", flags).Invoke(renderer, null);
                renderer.StrengthBodyVisual = true; renderer.ReducedEffects = true;
                var world = new PveFixedWorld(1, false, null, true, localAdvantage: true, localOpeningFood: true,
                    localOpeningEncounter: true, localRecoverySupply: true, localSafeRecovery: true, localAlignedStart: true,
                    localCappedStart: true, localStableBlocked: true, localRecoveryPriority: true, localSqueezeEscape: true,
                    localMultiBite: true, localHeadTieAfterBite: true, localOpeningBoost: true, localFreeBoost: true,
                    localOpeningDefense: true, localOpeningFruit: true);
                var actors = (PveFixedFighter[])world.Fighters;
                actors[0] = new PveFixedFighter("you", new PveFixedMotion(0, 0, 0, 16)) { shieldTicks = 10000 };
                actors[1] = new PveFixedFighter("bot-1", new PveFixedMotion(70000, 70000, 0, 16)) { shieldTicks = 10000 };
                for (int i = 2; i < actors.Length; i++) actors[i].alive = false;
                var fruit = (System.Collections.Generic.List<PveFixedFruit>)world.Fruit;
                for (int i = 0; i < fruit.Count; i++) fruit[i] = new PveFixedFruit(new CapturePoint(90000, 90000), i % 4);
                fruit[0] = new PveFixedFruit(new CapturePoint(2300, 0), 1);
                var rings = (LineRenderer[])typeof(ArenaRenderer).GetField("openingFruitRings", flags).GetValue(renderer);
                renderer.Draw(world.RenderState(), "you"); Require(!rings[0].enabled, "fruit ring appeared before attraction");
                world.Step(0, false, true); renderer.Draw(world.RenderState(), "you");
                Require(world.IsOpeningFruitAttracted(0) && rings[0].enabled && Mathf.Abs(rings[0].GetPosition(0).x - 2.47f) < .001f,
                    "ring did not follow actual attracted fruit");
                renderer.MotionPaused = true; renderer.Draw(world.RenderState(), "you");
                Require(rings[0].enabled, "pause removed the actual fruit ring");
                renderer.StrengthBodyVisual = false; renderer.Draw(world.RenderState(), "you");
                Require(!rings[0].enabled, "opening fruit ring leaked into another mode");
                renderer.StrengthBodyVisual = true; renderer.MotionPaused = false;
                var recovery = (bool[])typeof(PveFixedWorld).GetField("recoveryFruit", flags).GetValue(world); recovery[0] = true;
                renderer.Draw(world.RenderState(), "you");
                Require(!rings[0].enabled, "fruit displayed both attraction and recovery rings");
                recovery[0] = false; world.Step(0, false, true); renderer.Draw(world.RenderState(), "you");
                Require(!world.IsOpeningFruitAttracted(0) && !rings[0].enabled, "respawned fruit retained the attraction ring");
                Debug.Log("PASS Unity opening fruit ring follows actual movement");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestStrengthRecoveryVisual()
        {
            var root = new GameObject("Strength recovery supply regression");
            try
            {
                var renderer = root.AddComponent<ArenaRenderer>();
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(ArenaRenderer).GetMethod("Initialize", flags).Invoke(renderer, null);
                renderer.StrengthBodyVisual = true; renderer.ReducedEffects = true;
                var world = new PveFixedWorld(42, false, null, true, localAdvantage: true, localOpeningFood: true,
                    localOpeningEncounter: true, localRecoverySupply: true);
                var actors = (PveFixedFighter[])typeof(PveFixedWorld).GetField("fighters", flags).GetValue(world);
                actors[0] = new PveFixedFighter("you", new PveFixedMotion(0, 0, 0, 16));
                actors[1] = new PveFixedFighter("bot-1", new PveFixedMotion(-11700, 0, 0, 16));
                for (int i = 2; i < actors.Length; i++) actors[i].alive = false;
                var fruit = (System.Collections.Generic.List<PveFixedFruit>)world.Fruit;
                for (int i = 0; i < fruit.Count; i++) fruit[i] = new PveFixedFruit(new CapturePoint(90000, 90000), i % 4);
                var rings = (LineRenderer[])typeof(ArenaRenderer).GetField("recoverySupplyRings", flags).GetValue(renderer);
                var markerSelection = typeof(SnakeGameApp).GetMethod("SelectOccludedRecoveryMarkers", BindingFlags.Static | BindingFlags.NonPublic);
                var projectedMarkers = new System.Collections.Generic.List<Vector2>();
                Func<Point, Vector3> overlappingProjection = p => new Vector3(5, 5, 1);
                int MarkedCount()
                {
                    markerSelection.Invoke(null, new object[] { world.RenderState(), true, false, new Rect(0, 0, 10, 10), new Rect(0, 0, 10, 10), new Point(0, 0), overlappingProjection, null, projectedMarkers });
                    return projectedMarkers.Count;
                }
                renderer.Draw(world.RenderState(), "you");
                var addCharacters = typeof(SnakeGameApp).GetMethod("AppendRecoveryCharacterObstacles", BindingFlags.Static | BindingFlags.NonPublic);
                var characterObstacles = new System.Collections.Generic.List<Rect>();
                addCharacters.Invoke(null, new object[] { characterObstacles, renderer, world.RenderState(), "you", 1f });
                Require(characterObstacles.Count == 1, "real living opponent was not used as a recovery obstruction");
                actors[1].alive = false; characterObstacles.Clear();
                addCharacters.Invoke(null, new object[] { characterObstacles, renderer, world.RenderState(), "you", 1f });
                Require(characterObstacles.Count == 0, "dead opponent or player incorrectly obstructed recovery selection");
                actors[1].alive = true;
                for (int i = 0; i < rings.Length; i++) Require(!rings[i].enabled, "supply marker appeared before a real bite");
                Require(MarkedCount() == 0, "overlay appeared before a real bite");
                world.Step(0, false); renderer.Draw(world.RenderState(), "you");
                Require(world.RecoverySuppliesUsed == 1, "fixture did not trigger real recovery supplies");
                Require(MarkedCount() == 1, "overlay did not identify one real spawned fruit");
                // Simulate unavailable character art; the procedural head
                // must still provide bounds for an obscured real supply.
                var characters = (System.Collections.Generic.Dictionary<string, SpriteRenderer>)typeof(ArenaRenderer).GetField("characters", flags).GetValue(renderer);
                characters.TryGetValue("you", out var ownSprite);
                bool wasEnabled = ownSprite != null && ownSprite.enabled;
                if (ownSprite != null) ownSprite.enabled = false;
                var recoveryBounds = typeof(SnakeGameApp).GetMethod("TryRecoveryPlayerBounds", BindingFlags.Static | BindingFlags.NonPublic);
                var projection = world.RenderState();
                var player = projection.snakes.Find(s => s.id == "you");
                var boundsArgs = new object[] { renderer, player, "you", default(Rect) };
                Require(!renderer.TryCharacterScreenBounds("you", out _) && (bool)recoveryBounds.Invoke(null, boundsArgs),
                    "procedural player head did not provide recovery bounds");
                Rect fallbackBounds = (Rect)boundsArgs[3];
                Func<Point, Vector3> hiddenByHead = p => new Vector3(fallbackBounds.center.x, fallbackBounds.center.y, 1);
                var fallbackMarkers = new System.Collections.Generic.List<Vector2>();
                markerSelection.Invoke(null, new object[] { projection, true, false, fallbackBounds,
                    new Rect(fallbackBounds.xMin - 10, fallbackBounds.yMin - 10, fallbackBounds.width + 20, fallbackBounds.height + 20),
                    player.segments[0], hiddenByHead, null, fallbackMarkers });
                Require(fallbackMarkers.Count == 1 && fallbackBounds.Contains(fallbackMarkers[0]),
                    "a real recovery supply hidden by the fallback head lost its marker");
                player.alive = false;
                Require(!(bool)recoveryBounds.Invoke(null, new object[] { renderer, player, "you", default(Rect) }),
                    "dead player retained recovery bounds");
                player.alive = true;
                if (ownSprite != null) ownSprite.enabled = wasEnabled;
                int visible = 0, sideIndex = -1;
                for (int i = 0; i < fruit.Count; i++) if (world.IsRecoveryFruit(i))
                {
                    var point = fruit[i].position; var ring = rings[visible++];
                    if (Math.Abs(point.y - world.Fighters[0].motion.Y) > 1000) sideIndex = i;
                    Require(ring.enabled && Mathf.Abs(ring.GetPosition(0).x - .85f - point.x / 1000f) < .01f &&
                        Mathf.Abs(ring.GetPosition(0).z - point.y / 1000f) < .01f, "recovery marker did not follow its real fruit");
                }
                Require(visible == PveFixedWorld.RecoverySupplyCount && sideIndex >= 0, "actual supplies did not receive their visible markers");
                actors[1] = new PveFixedFighter("bot-1", new PveFixedMotion(-80000, -80000, 0, 16)) { shieldTicks = 2000 };
                for (int i = 0; i < 25; i++) world.Step(0, false);
                renderer.MotionPaused = true; renderer.Draw(world.RenderState(), "you");
                Require(world.RecoverySupplyCollectedByPlayer == 3 && world.IsRecoveryFruit(sideIndex) && rings[0].enabled && !rings[1].enabled,
                    "collected forward fruit or remaining side marker was wrong");
                Require(MarkedCount() == 1, "overlay did not remove the three actually collected fruit");
                var side = fruit[sideIndex].position;
                actors[0] = new PveFixedFighter("you", new PveFixedMotion(side.x - 1500, side.y, 0, world.Fighters[0].motion.Length)) { shieldTicks = 2000 };
                world.Step(0, false); renderer.Draw(world.RenderState(), "you");
                Require(world.RecoverySupplyCollectedByPlayer == 4, "fixture did not actually collect the side fruit");
                Require(MarkedCount() == 0, "overlay remained after all fruit were actually collected");
                for (int i = 0; i < rings.Length; i++) Require(!rings[i].enabled, "collected supply kept its marker");
                renderer.StrengthBodyVisual = false; renderer.Draw(world.RenderState(), "you");
                for (int i = 0; i < rings.Length; i++) Require(!rings[i].enabled, "supply markers leaked into another mode");
                Debug.Log("PASS Unity recovery markers follow actual supply fruit");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestOccludedRecoveryMarkers()
        {
            var select = typeof(SnakeGameApp).GetMethod("SelectOccludedRecoveryMarkers", BindingFlags.Static | BindingFlags.NonPublic);
            var mark = typeof(FruitState).GetField("recoverySupply", BindingFlags.Instance | BindingFlags.NonPublic);
            Require(select != null && mark != null, "recovery marker selection fixture missing");
            var world = new ArenaState { phase = "running" };
            var hidden = new FruitState { position = new Point(2, 3) };
            var tied = new FruitState { position = new Point(3, 2) };
            var farther = new FruitState { position = new Point(4, 5) };
            var exposed = new FruitState { position = new Point(20, 30) };
            var ordinary = new FruitState { position = new Point(4, 5) };
            var behind = new FruitState { position = new Point(-1, -1) };
            mark.SetValue(hidden, true); mark.SetValue(tied, true); mark.SetValue(farther, true);
            mark.SetValue(exposed, true); mark.SetValue(behind, true);
            world.fruits.Add(hidden); world.fruits.Add(tied); world.fruits.Add(farther);
            world.fruits.Add(exposed); world.fruits.Add(ordinary); world.fruits.Add(behind);
            var markers = new System.Collections.Generic.List<Vector2>();
            Func<Point, Vector3> project = p => new Vector3(p.x * 10, p.y * 10, p.x < 0 ? -1 : 1);
            Rect bounds = new Rect(0, 0, 100, 100);
            Rect screen = new Rect(0, 0, 400, 400);
            var obstacles = new System.Collections.Generic.List<Rect>();
            void Select(bool enabled, bool suspended) => select.Invoke(null, new object[] { world, enabled, suspended, bounds, screen, new Point(0, 0), project, obstacles, markers });
            Select(true, false);
            Require(markers.Count == 0, "a separate on-screen supply should suppress the character marker");
            screen = new Rect(0, 0, 100, 100); Select(true, false);
            Require(markers.Count == 1 && markers[0] == new Vector2(20, 30), "nearest occluded fruit or stable tie selection was wrong");
            Select(false, false); Require(markers.Count == 0, "markers leaked into a disabled mode");
            Select(true, true); Require(markers.Count == 0, "markers remained during suspension");
            world.phase = "ended"; Select(true, false); Require(markers.Count == 0, "markers remained after the round");
            world.phase = "running";
            project = p => new Vector3(p.x * 20, p.y * 20, p.x < 0 ? -1 : 1);
            Select(true, false);
            Require(markers.Count == 1 && markers[0] == new Vector2(40, 60), "marker did not follow the changed projection");
            bounds = new Rect(0, 0, 35, 50); Select(true, false);
            Require(markers.Count == 0, "a fruit outside resized character bounds did not suppress the marker");
            bounds = new Rect(0, 0, 100, 100); mark.SetValue(hidden, false); Select(true, false);
            Require(markers.Count == 1 && markers[0] == new Vector2(60, 40), "marker did not switch to the next actual fruit after collection");
            mark.SetValue(tied, false); Select(true, false);
            Require(markers.Count == 0, "fruit outside the screen should not have an overlay");
            // The same virtual rectangles used for the actual HUD must map to
            // the same screen pixels used by the selection. Include insets,
            // the half-size clearance around the on-screen marker and a bot.
            var uiRect = typeof(SnakeGameApp).GetMethod("GameUiScreenRect", BindingFlags.Static | BindingFlags.NonPublic);
            Rect Ui(string field, Rect safe, float width, float height)
            {
                var value = (Rect)typeof(SnakeGameApp).GetField(field, BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
                return (Rect)uiRect.Invoke(null, new object[] { value, safe, width, height });
            }
            Rect map = Ui("GameMiniMap", new Rect(0, 0, 540, 960), 540, 960);
            Rect top = Ui("GameTopBar", new Rect(0, 0, 540, 960), 540, 960);
            Rect button = Ui("GamePauseButton", new Rect(0, 0, 540, 960), 540, 960);
            Require(map == new Rect(395, 697.5f, 120, 120) && top == new Rect(24, 841, 492, 94) &&
                button == new Rect(27.5f, 779.5f, 107.5f, 38), "game HUD screen projection did not match its drawing coordinates");
            Rect inset = new Rect(30, 60, 480, 800);
            Rect insetMap = Ui("GameMiniMap", inset, 540, 960);
            Require(Mathf.Abs(insetMap.x - 374.1667f) < .01f && Mathf.Abs(insetMap.y - 641.25f) < .01f &&
                Mathf.Abs(insetMap.width - 100f) < .01f && Mathf.Abs(insetMap.height - 100f) < .01f,
                "inset HUD projection failed to use the same letterbox and inverted Y as the actual UI");
            Require(Ui("GameMiniMap", new Rect(), 540, 960) == map, "invalid safe area did not fall back to the screen");
            var hudWorld = new ArenaState { phase = "running" };
            var underPlayer = new FruitState { position = new Point(270, 500) };
            var alternate = new FruitState { position = new Point(445, 740) };
            mark.SetValue(underPlayer, true); mark.SetValue(alternate, true);
            hudWorld.fruits.Add(underPlayer); hudWorld.fruits.Add(alternate);
            Func<Point, Vector3> identity = p => new Vector3(p.x, p.y, 1);
            var blockers = new System.Collections.Generic.List<Rect>();
            var prepare = typeof(SnakeGameApp).GetMethod("PrepareRecoveryHudObstacles", BindingFlags.Static | BindingFlags.NonPublic);
            var safeArea = typeof(SnakeGameApp).GetMethod("RecoveryMarkerSafeArea", BindingFlags.Static | BindingFlags.NonPublic);
            var addObstacle = typeof(SnakeGameApp).GetMethod("AddRecoveryObstacle", BindingFlags.Static | BindingFlags.NonPublic);
            var fullScreen = new Rect(0, 0, 540, 960);
            prepare.Invoke(null, new object[] { blockers, fullScreen, 540f, 960f });
            Rect safeMarker = (Rect)safeArea.Invoke(null, new object[] { fullScreen, 540f, 960f });
            Require(safeMarker == new Rect(11.5f, 11.5f, 517, 937) && blockers.Count == 3,
                "actual HUD obstacle preparation or safe area clearance changed");
            Require((Rect)safeArea.Invoke(null, new object[] { new Rect(), 540f, 960f }) == safeMarker,
                "invalid safe area did not preserve marker clearance");
            Rect insetMarker = (Rect)safeArea.Invoke(null, new object[] { inset, 540f, 960f });
            Require(Mathf.Abs(insetMarker.xMin - (30 + 23f * 800 / 1920)) < .01f &&
                Mathf.Abs(insetMarker.yMax - (860 - 23f * 800 / 1920)) < .01f,
                "inset safe area did not leave room for the full marker");
            Rect hudPlayer = new Rect(240, 450, 60, 100);
            void HudSelect() => select.Invoke(null, new object[] { hudWorld, true, false, hudPlayer,
                safeMarker, new Point(270, 500), identity, blockers, markers });
            HudSelect(); Require(markers.Count == 1 && markers[0] == new Vector2(270, 500), "map-hidden fruit wrongly suppressed the player marker");
            alternate.position = new Point(350, 600); HudSelect(); Require(markers.Count == 0, "an exposed fruit did not suppress the player marker");
            addObstacle.Invoke(null, new object[] { blockers, new Rect(340, 590, 20, 20), 11.5f }); HudSelect();
            Require(markers.Count == 1 && markers[0] == new Vector2(270, 500), "opponent-hidden fruit wrongly suppressed the player marker");
            blockers.RemoveAt(blockers.Count - 1); HudSelect(); Require(markers.Count == 0, "indicator failed to hide when the opponent moved away");
            alternate.position = new Point(270, 900); HudSelect(); Require(markers.Count == 1, "top-bar-hidden fruit wrongly suppressed the player marker");
            alternate.position = new Point(385, 740); HudSelect(); Require(markers.Count == 1, "partial HUD overlap ignored marker clearance");
            alternate.position = new Point(3, 300); HudSelect(); Require(markers.Count == 1, "fruit outside the safe marker area suppressed the player marker");
            hudPlayer = new Rect(390, 720, 60, 60); underPlayer.position = new Point(405, 740); HudSelect();
            Require(markers.Count == 0, "player marker was drawn under the HUD");
            hudPlayer = new Rect(240, 450, 60, 100); underPlayer.position = new Point(270, 500);
            addObstacle.Invoke(null, new object[] { blockers, new Rect(260, 490, 20, 20), 11.5f }); HudSelect();
            Require(markers.Count == 0, "player marker was drawn over an overlapping opponent");
            blockers.RemoveAt(blockers.Count - 1);
            mark.SetValue(underPlayer, false); HudSelect(); Require(markers.Count == 0, "collected hidden fruit retained its marker");
            Debug.Log("PASS Unity occluded recovery markers follow live fruit and projection");
        }

        private static void TestRecoveryContactOcclusion()
        {
            var flags = BindingFlags.Static | BindingFlags.NonPublic;
            var select = typeof(SnakeGameApp).GetMethod("SelectOccludedRecoveryMarkers", flags);
            var prepare = typeof(SnakeGameApp).GetMethod("PrepareRecoveryHudObstacles", flags);
            var addContact = typeof(SnakeGameApp).GetMethod("AppendRecoveryContactObstacle", flags);
            var safeArea = typeof(SnakeGameApp).GetMethod("RecoveryMarkerSafeArea", flags);
            var uiRect = typeof(SnakeGameApp).GetMethod("GameUiScreenRect", flags);
            Require(select != null && prepare != null && addContact != null && safeArea != null && uiRect != null,
                "contact obstruction fixture missing");
            var world = new PveFixedWorld(42, false, null, true, localAdvantage: true, localOpeningFood: true,
                localOpeningEncounter: true, localRecoverySupply: true);
            var actors = (PveFixedFighter[])typeof(PveFixedWorld).GetField("fighters", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(world);
            actors[0] = new PveFixedFighter("you", new PveFixedMotion(0, 0, 0, 16));
            actors[1] = new PveFixedFighter("bot-1", new PveFixedMotion(-11700, 0, 0, 16));
            for (int i = 2; i < actors.Length; i++) actors[i].alive = false;
            Require(string.IsNullOrEmpty(StrengthContactNotice.Text(world, world.Tick, out _)), "contact panel appeared before damage");
            world.Step(0, false);
            bool visible = !string.IsNullOrEmpty(StrengthContactNotice.Text(world, world.Tick, out bool warning));
            Require(world.RecoverySuppliesUsed == 1 && warning && visible && ContactNoticeLayout.TryGetArea(visible, false, out _),
                "real bite did not produce recovery and a contact panel together");
            ContactNoticeLayout.TryGetArea(visible, false, out var area);
            var projected = world.RenderState();
            Point first = default, second = default; int marked = 0;
            for (int i = 0; i < projected.fruits.Count; i++) if (world.IsRecoveryFruit(i))
            {
                var item = projected.fruits[i];
                if (marked == 0) first = item.position;
                if (marked == 1) second = item.position;
                marked++;
            }
            Require(marked >= 2 && (first.x != second.x || first.y != second.y), "recovery fixture has no distinct targets");
            Vector2 firstScreen = new Vector2(270, 500), secondScreen = new Vector2(270, 675);
            Func<Point, Vector3> project = p => p.x == first.x && p.y == first.y ? new Vector3(firstScreen.x, firstScreen.y, 1) :
                p.x == second.x && p.y == second.y ? new Vector3(secondScreen.x, secondScreen.y, 1) : new Vector3(-100, -100, 1);
            var obstacles = new System.Collections.Generic.List<Rect>();
            var markers = new System.Collections.Generic.List<Vector2>();
            Rect safe = new Rect(0, 0, 540, 960), bounds = new Rect(240, 450, 60, 100);
            Rect markerArea = (Rect)safeArea.Invoke(null, new object[] { safe, 540f, 960f });
            void Prepare(bool panel)
            {
                prepare.Invoke(null, new object[] { obstacles, safe, 540f, 960f });
                addContact.Invoke(null, new object[] { obstacles, panel, area, safe, 540f, 960f });
            }
            void Select(bool suspended) => select.Invoke(null, new object[] { projected, true, suspended, bounds, markerArea,
                new Point(0, 0), project, obstacles, markers });
            var addPower = typeof(SnakeGameApp).GetMethod("AppendRecoveryPowerObstacle", flags);
            Require(addPower != null, "power obstruction fixture missing");
            secondScreen = new Vector2(270, 793.5f);
            Prepare(false); addPower.Invoke(null, new object[] { obstacles, false, safe, 540f, 960f }); Select(false);
            Require(markers.Count == 0, "hidden power panel changed fruit visibility");
            Prepare(false); addPower.Invoke(null, new object[] { obstacles, true, safe, 540f, 960f }); Select(false);
            Require(markers.Count == 1 && markers[0] == firstScreen, "power-panel-hidden fruit suppressed the real recovery marker");
            secondScreen = new Vector2(350, 600); Select(false);
            Require(markers.Count == 0, "exposed fruit failed to suppress the power-panel marker");
            secondScreen = new Vector2(270, 675);
            Prepare(false); Select(false);
            Require(markers.Count == 0, "negative control did not reproduce the hidden-panel suppression");
            Prepare(visible); Select(false);
            Require(markers.Count == 1 && markers[0] == firstScreen, "contact-hidden fruit suppressed the real recovery marker");
            secondScreen = new Vector2(90, 675); Select(false);
            Require(markers.Count == 1, "marker edge touching the contact panel was not considered obstructed");
            secondScreen = new Vector2(350, 600); Select(false);
            Require(markers.Count == 0, "exposed fruit failed to suppress the extra marker");
            secondScreen = new Vector2(270, 675); Select(true);
            Require(markers.Count == 0, "recovery marker remained while suspended");
            bool expired = !string.IsNullOrEmpty(StrengthContactNotice.Text(world, world.Tick + PveFixedWorld.TickRate, out _));
            Require(!expired, "contact panel fixture did not expire");
            Prepare(expired); Select(false);
            Require(markers.Count == 0, "expired panel continued to hide the alternative fruit");
            firstScreen = new Vector2(270, 675); secondScreen = new Vector2(-100, -100);
            bounds = new Rect(240, 645, 60, 60); Prepare(visible); Select(false);
            Require(markers.Count == 0, "recovery marker itself was drawn below the contact panel");
            Rect inset = new Rect(30, 60, 480, 800);
            Rect projectedPower = (Rect)uiRect.Invoke(null, new object[] { new Rect(275, 285, 490, 96), inset, 540f, 960f });
            obstacles.Clear(); addPower.Invoke(null, new object[] { obstacles, true, inset, 540f, 960f });
            Require(obstacles.Count == 1 && obstacles[0].Contains(projectedPower.center) &&
                obstacles[0].xMin < projectedPower.xMin && obstacles[0].yMax > projectedPower.yMax,
                "power panel did not use inset UI projection and full marker clearance");
            Rect projectedContact = (Rect)uiRect.Invoke(null, new object[] { new Rect(area.x, area.y, area.width, area.height), inset, 540f, 960f });
            obstacles.Clear(); addContact.Invoke(null, new object[] { obstacles, true, area, inset, 540f, 960f });
            Require(obstacles.Count == 1 && obstacles[0].Contains(projectedContact.center) &&
                obstacles[0].xMin < projectedContact.xMin && obstacles[0].yMax > projectedContact.yMax,
                "contact panel did not use the inset UI projection and full marker clearance");
            var addGuidance = typeof(SnakeGameApp).GetMethod("AppendRecoveryGuidanceObstacle", flags);
            var guidanceChoice = typeof(SnakeGameApp).GetMethod("ResolveStrengthGuidance", flags);
            Require(addGuidance != null && guidanceChoice != null, "guidance obstruction fixture missing");
            var firstBiteCoach = typeof(SnakeGameApp).GetMethod("FirstBiteCoachVisible", flags);
            Require(firstBiteCoach != null, "first-bite coaching choice missing");
            bool Coach(bool protection, bool recovery, string contact, string capture, string target) =>
                (bool)firstBiteCoach.Invoke(null, new object[] { protection, recovery, contact, capture, target });
            Require(Coach(false, false, "", "", "bot-1") && !Coach(false, false, "", "", "") &&
                !Coach(true, false, "", "", "bot-1") && !Coach(false, true, "", "", "bot-1") &&
                !Coach(false, false, "受伤", "", "bot-1") && !Coach(false, false, "", "围猎", "bot-1"),
                "first-bite coaching ignored target or higher-priority feedback");
            var recentChoice = typeof(SnakeGameApp).GetMethod("ShowRecentHeadWarning", flags);
            Require(recentChoice != null, "recent head-threat presentation choice missing");
            bool Recent(bool recent, bool protection, bool recovery, bool contact, bool capture, bool body) =>
                (bool)recentChoice.Invoke(null, new object[] { recent, protection, recovery, contact, capture, body });
            Require(Recent(true, false, false, false, false, false) && !Recent(false, false, false, false, false, false) &&
                !Recent(true, true, false, false, false, false) && !Recent(true, false, true, false, false, false) &&
                !Recent(true, false, false, true, false, false) && !Recent(true, false, false, false, true, false) &&
                !Recent(true, false, false, false, false, true), "past head warning competed with urgent guidance");
            var headDirection = typeof(SnakeGameApp).GetMethod("TryHeadThreatScreenDirection", flags);
            Require(headDirection != null, "head-threat screen direction helper missing");
            bool Direction(Vector3 from, Vector3 to, out Vector2 value)
            {
                object[] args = { from, to, Vector2.zero };
                bool valid = (bool)headDirection.Invoke(null, args); value = (Vector2)args[2]; return valid;
            }
            var origin = new Vector3(100, 100, 1);
            Require(Direction(origin, new Vector3(140, 130, 1), out var projectedDirection) && projectedDirection.x == 40 && projectedDirection.y == -30 &&
                Direction(origin, new Vector3(80, 100, 1), out var leftDirection) && leftDirection.x < 0 && leftDirection.y == 0 &&
                Direction(origin, new Vector3(120, 100, 1), out var rightDirection) && rightDirection.x > 0 && rightDirection.y == 0 &&
                Direction(origin, new Vector3(100, 120, 1), out var upDirection) && upDirection.x == 0 && upDirection.y < 0 &&
                Direction(origin, new Vector3(100, 80, 1), out var downDirection) && downDirection.x == 0 && downDirection.y > 0 &&
                !Direction(origin, origin, out _) && !Direction(origin, new Vector3(100, 100, -1), out _) &&
                !Direction(origin, new Vector3(float.NaN, 100, 1), out _) &&
                !Direction(origin, new Vector3(float.MaxValue, 100, 1), out _), "head-threat GUI direction invalid");
            bool[] Choose(string protection, string contact, string capture, string recovery, bool intro, bool parallelExpiry = false)
            {
                object[] args = { protection, contact, capture, recovery, intro, parallelExpiry, false, false, false };
                guidanceChoice.Invoke(null, args);
                return new[] { (bool)args[6], (bool)args[7], (bool)args[8] };
            }
            string realRecovery = RecoverySupplyNotice.Text(world, world.Tick, false);
            Require(!string.IsNullOrEmpty(realRecovery), "real recovery guidance missing after bite");
            // Real v13 seed 11 eats three segments on the birth-shield expiry tick.
            // Contact and the spatially separate expiry cue must both be chosen.
            var live = new PveFixedWorld(11, false, null, true, localAdvantage: true, localOpeningFood: true,
                localOpeningEncounter: true, localRecoverySupply: true, localSafeRecovery: true, localAlignedStart: true,
                localCappedStart: true, localStableBlocked: true, localRecoveryPriority: true, localSqueezeEscape: true,
                localMultiBite: true, localHeadTieAfterBite: true, localOpeningBoost: true);
            var liveNotice = new StrengthProtectionNotice();
            liveNotice.Observe(live, live.RenderState(), "you");
            for (int i = 0; i < 60; i++) { live.Step(0, false, true); liveNotice.Observe(live, live.RenderState(), "you"); }
            var liveState = live.RenderState();
            string expiry = liveNotice.Text(live, liveState, "you", false);
            string contact = StrengthContactNotice.Text(live, live.Tick, out _);
            Require(expiry == StrengthProtectionNotice.EndedText && contact.Contains("吃掉身体 3 节") &&
                Choose(expiry, contact, "", "", true, true)[0], "real expiry and body-bite cues were not both selected");
            Require(!Choose(expiry, contact, "", realRecovery, true, true)[0] && Choose(expiry, contact, "", realRecovery, true, true)[1],
                "expiry cue displaced urgent recovery guidance");
            Require(liveNotice.Text(live, liveState, "you", true) == "" && live.Tick == 60,
                "expiry cue remained visible or advanced while paused");
            for (int i = 0; i < 20; i++) { live.Step(0, false, true); liveNotice.Observe(live, live.RenderState(), "you"); }
            Require(liveNotice.Text(live, live.RenderState(), "you", false) == "", "expiry cue outlived its actual time window");
            Require(!Choose(expiry, contact, "", "", true)[0], "older rule presentation lost event priority");
            // Natural first-run seed 29 is damaged on the actual expiry step,
            // generating recovery. Recovery must take the shared guidance slot.
            var hurt = new PveFixedWorld(29, true, null, true, localAdvantage: true, localOpeningFood: true,
                localOpeningEncounter: true, localRecoverySupply: true, localSafeRecovery: true, localAlignedStart: true,
                localCappedStart: true, localStableBlocked: true, localRecoveryPriority: true, localSqueezeEscape: true,
                localMultiBite: true, localHeadTieAfterBite: true, localOpeningBoost: true);
            var hurtNotice = new StrengthProtectionNotice();
            hurtNotice.Observe(hurt, hurt.RenderState(), "you");
            for (int i = 0; i < 80; i++) { hurt.Step(0, false, true); hurtNotice.Observe(hurt, hurt.RenderState(), "you"); }
            string hurtExpiry = hurtNotice.Text(hurt, hurt.RenderState(), "you", false);
            string hurtContact = StrengthContactNotice.Text(hurt, hurt.Tick, out _);
            string hurtRecovery = RecoverySupplyNotice.Text(hurt, hurt.Tick, false);
            var hurtChoice = Choose(hurtExpiry, hurtContact, "", hurtRecovery, true, true);
            Require(hurt.LastPlayerDamageTick == 80 && hurt.RecoverySuppliesUsed > 0 &&
                hurtNotice.IsExpiryActive(hurt, hurt.RenderState(), "you", false) && !string.IsNullOrEmpty(hurtRecovery) &&
                !hurtChoice[0] && hurtChoice[1], "actual recovery did not take priority on shield expiry");
            var combineExpiry = typeof(SnakeGameApp).GetMethod("RecoveryWithBirthExpiry", flags);
            Require(combineExpiry != null, "combined birth expiry guidance missing");
            string CombineExpiry(string recovery, string squeeze, bool active) =>
                (string)combineExpiry.Invoke(null, new object[] { recovery, squeeze, active });
            Require(CombineExpiry(hurtRecovery, "", true) == "出生保护结束\n" + hurtRecovery,
                "actual simultaneous recovery omitted birth protection expiry");
            Require(CombineExpiry(hurtRecovery, "", false) == hurtRecovery && CombineExpiry("", "", true) == "" &&
                CombineExpiry("脱困保护", "脱困保护", true) == "脱困保护",
                "combined expiry guidance changed non-expiry or active escape messages");
            var guidancePanel = (Rect)typeof(SnakeGameApp).GetField("StrengthGuidancePanel", flags).GetValue(null);
            var contactRect = new Rect(area.x, area.y, area.width, area.height);
            Require(!guidancePanel.Overlaps(contactRect), "simultaneous notices overlap in virtual layout");
            Require(guidancePanel.yMin >= 1785 && guidancePanel.yMax <= 1900 &&
                !guidancePanel.Overlaps(new Rect(220, 1715, 640, 70)), "guidance obscured the boost notice or left the bottom safe margin");
            foreach (var screenSafe in new[] { safe, new Rect(30, 60, 480, 800) })
            {
                var guidancePixels = (Rect)uiRect.Invoke(null, new object[] { guidancePanel, screenSafe, 540f, 960f });
                var contactPixels = (Rect)uiRect.Invoke(null, new object[] { contactRect, screenSafe, 540f, 960f });
                Require(!guidancePixels.Overlaps(contactPixels) && screenSafe.Contains(guidancePixels.min) && screenSafe.Contains(guidancePixels.max),
                    "guidance overlapped contact feedback or left the safe area");
            }
            var protectedWorld = new PveFixedWorld(42, false, null, true);
            var protectionNotice = new StrengthProtectionNotice();
            protectionNotice.Observe(protectedWorld, protectedWorld.RenderState(), "you");
            string realProtection = protectionNotice.Text(protectedWorld, protectedWorld.RenderState(), "you", false);
            Require(!string.IsNullOrEmpty(realProtection) &&
                string.IsNullOrEmpty(protectionNotice.Text(protectedWorld, protectedWorld.RenderState(), "you", true)),
                "real shield guidance missing or visible while suspended");
            var squeezeWorld = new PveFixedWorld(1, false, null, true, localAdvantage: true, localOpeningFood: true,
                localOpeningEncounter: true, localRecoverySupply: true, localSafeRecovery: true, localAlignedStart: true,
                localCappedStart: true, localStableBlocked: true, localRecoveryPriority: true, localSqueezeEscape: true);
            var squeezeActors = (PveFixedFighter[])typeof(PveFixedWorld).GetField("fighters", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(squeezeWorld);
            var escapeTicks = typeof(PveFixedFighter).GetField("squeezeEscapeTicks", BindingFlags.Instance | BindingFlags.NonPublic);
            Require(escapeTicks != null, "squeeze escape timer fixture missing");
            squeezeActors[0].shieldTicks = 0;
            escapeTicks.SetValue(squeezeActors[0], 40);
            var squeezeState = squeezeWorld.RenderState();
            var birthOnly = new StrengthProtectionNotice(); birthOnly.Observe(squeezeWorld, squeezeState, "you");
            Require(birthOnly.Text(squeezeWorld, squeezeState, "you", false) == "", "escape misidentified as birth protection");
            string squeeze = StrengthSqueezeEscapeNotice.Text(squeezeWorld, squeezeState, "you", false);
            Require(squeeze.Contains("脱困保护 2 秒") && squeeze.Contains("可穿过对手") && squeeze.Contains("暂不能互吃"), "escape text omitted actual semantics");
            // Actual same-step damage + fourth blocked contact creates both
            // escape and priority fruit; both independent timers must be visible.
            var comboWorld = new PveFixedWorld(1, false, null, true, localAdvantage: true, localOpeningFood: true,
                localOpeningEncounter: true, localRecoverySupply: true, localSafeRecovery: true, localAlignedStart: true,
                localCappedStart: true, localStableBlocked: true, localRecoveryPriority: true, localSqueezeEscape: true);
            var comboActors = (PveFixedFighter[])typeof(PveFixedWorld).GetField("fighters", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(comboWorld);
            comboActors[0] = new PveFixedFighter("you", new PveFixedMotion(-300, 0, 0, 16));
            comboActors[1] = new PveFixedFighter("bot-1", new PveFixedMotion(0, 1800, 16384, 80));
            comboActors[2] = new PveFixedFighter("bot-2", new PveFixedMotion(-12000, 0, 0, 16));
            for (int i = 3; i < comboActors.Length; i++) comboActors[i].alive = false;
            typeof(PveFixedWorld).GetField("squeezeBlockedStreak", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(comboWorld, 3);
            typeof(PveFixedWorld).GetField("squeezeBlockedDefender", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(comboWorld, "bot-1");
            comboWorld.Step(0, false, true);
            Require(comboWorld.SqueezeEscapeTicks == 40 && comboWorld.LastPlayerDamageCount == 3 && comboWorld.RecoverySuppliesUsed == 1,
                "same-step damage, block and recovery fixture failed");
            var comboState = comboWorld.RenderState();
            string comboText = StrengthSqueezeEscapeNotice.Text(comboWorld, comboState, "you", false);
            Require(comboText.Contains("脱困保护 2 秒") && comboText.Contains("暂不能互吃") && comboText.Contains("可穿过对手") &&
                comboText.Contains("部分亮圈你优先 2 秒"), "simultaneous escape and recovery lost an explanation");
            Require(StrengthSqueezeEscapeNotice.Text(comboWorld, comboState, "you", true) == "", "combined cue appeared while paused");
            string combinedGuidance = comboText;
            var markedFruit = (bool[])typeof(PveFixedWorld).GetField("recoveryFruit", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(comboWorld);
            var priorityExpiry = (int[])typeof(PveFixedWorld).GetField("recoveryPriorityExpiry", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(comboWorld);
            for (int i = 0; i < markedFruit.Length; i++) if (markedFruit[i]) priorityExpiry[i] = comboWorld.Tick + 1;
            comboText = StrengthSqueezeEscapeNotice.Text(comboWorld, comboState, "you", false);
            Require(comboText.Contains("脱困保护 2 秒") && comboText.Contains("部分亮圈你优先 1 秒"), "different timers were conflated");
            for (int i = 0; i < markedFruit.Length; i++) if (markedFruit[i]) priorityExpiry[i] = comboWorld.Tick;
            comboText = StrengthSqueezeEscapeNotice.Text(comboWorld, comboState, "you", false);
            Require(!comboText.Contains("部分亮圈你优先") && comboText.Contains("脱困保护 2 秒"), "expired priority remained in escape cue");
            for (int i = 0; i < markedFruit.Length; i++) if (markedFruit[i]) { priorityExpiry[i] = comboWorld.Tick + 30; markedFruit[i] = false; }
            comboText = StrengthSqueezeEscapeNotice.Text(comboWorld, comboState, "you", false);
            Require(!comboText.Contains("部分亮圈你优先"), "consumed fruit retained priority cue");
            // If the escape ends first, normal recovery guidance becomes visible again.
            markedFruit[0] = true; priorityExpiry[0] = comboWorld.Tick + 30;
            escapeTicks.SetValue(comboActors[0], 0);
            Require(StrengthSqueezeEscapeNotice.Text(comboWorld, comboWorld.RenderState(), "you", false) == "" &&
                RecoverySupplyNotice.Text(comboWorld, comboWorld.Tick, false).Contains("优先吃 2 秒"), "recovery cue did not return after escape");
            var suffix = typeof(SnakeGameApp).GetMethod("ProtectionNameplateSuffix", flags);
            string Suffix(bool strength, bool own, bool escaping) => (string)suffix.Invoke(null, new object[] { strength, own, escaping });
            Require(Suffix(true, true, true) == " 脱困" && Suffix(true, true, false) == " 保护" &&
                Suffix(true, false, true) == " 保护" && Suffix(false, true, true) == " · 保护", "nameplate confused escape with birth protection or changed legacy");
            Require(StrengthSqueezeEscapeNotice.Text(squeezeWorld, squeezeState, "you", true) == "", "paused escape notice remained visible");
            Require(StrengthSqueezeEscapeNotice.Text(squeezeWorld, squeezeState, "bot-1", false) == "", "escape notice leaked to an opponent");
            var escapeHeadlineActive = typeof(SnakeGameApp).GetMethod("EscapeHeadlineActive", flags);
            Require(escapeHeadlineActive != null && (bool)escapeHeadlineActive.Invoke(null, new object[] { squeezeWorld, squeezeState }),
                "active escape did not keep headline layout during paused rendering");
            var guardHeadline = typeof(SnakeGameApp).GetMethod("GuardHeadlineArea", flags);
            var guarded = (Rect)guardHeadline.Invoke(null, new object[] { false, false, true });
            Require(!guarded.Overlaps(new Rect(275, 390, 490, 80)) && !guarded.Overlaps(new Rect(190, 520, 700, 90)),
                "guard status, headline and contact notice overlap");
            var escapeGuarded = (Rect)guardHeadline.Invoke(null, new object[] { true, true, true });
            Require(escapeGuarded.y == 1160, "guard displaced escape kill headline");
            var headlineMethod = typeof(SnakeGameApp).GetMethod("HeadlineNoticeArea", flags);
            var addHeadline = typeof(SnakeGameApp).GetMethod("AppendRecoveryHeadlineObstacle", flags);
            Require(headlineMethod != null && addHeadline != null, "headline layout helpers missing");
            Rect Headline(bool active, bool kill) => (Rect)headlineMethod.Invoke(null, new object[] { active, kill });
            Rect topHeadline = Headline(false, true), escapeHeadline = Headline(true, true);
            Require(topHeadline == Headline(false, false) && topHeadline == Headline(true, false) && escapeHeadline.y == 1160,
                "kill or level headline moved outside the intended escape state");
            Require(!escapeHeadline.Overlaps(new Rect(300, 1080, 480, 72)) && !escapeHeadline.Overlaps(guidancePanel),
                "escape headline covers elimination or escape guidance");
            var namesWithHeadline = new NameplateLayout(); var ownAnchor = new Point(540, 666);
            namesWithHeadline.BeginFrame(1); namesWithHeadline.AddAnchor(ownAnchor);
            namesWithHeadline.Reserve(413, 666, 254, 297); namesWithHeadline.Reserve(190, 520, 700, 90);
            namesWithHeadline.Reserve(escapeHeadline.x, escapeHeadline.y, escapeHeadline.width, escapeHeadline.height);
            Require(namesWithHeadline.TryPlace("you", ownAnchor, out var ownLabel) &&
                !new Rect(ownLabel.x, ownLabel.y, NameplateLayout.Width, NameplateLayout.Height).Overlaps(escapeHeadline),
                "escape kill headline hid or covered the player's label");
            var areaSafe = new Rect(30, 60, 480, 800); var headingPixels = (Rect)uiRect.Invoke(null, new object[] { escapeHeadline, areaSafe, 540f, 960f });
            obstacles.Clear(); addHeadline.Invoke(null, new object[] { obstacles, true, escapeHeadline, areaSafe, 540f, 960f });
            Require(obstacles.Count == 1 && obstacles[0].Contains(headingPixels.center) && obstacles[0].xMin < headingPixels.xMin,
                "recovery marker did not avoid the actual escape headline and full marker margin");
            obstacles.Clear(); addHeadline.Invoke(null, new object[] { obstacles, false, escapeHeadline, areaSafe, 540f, 960f });
            Require(obstacles.Count == 0, "hidden headline continued to block recovery markers");
            var prioritize = typeof(SnakeGameApp).GetMethod("PrioritizeSqueezeGuidance", flags);
            var combinedArgs = new object[] { combinedGuidance, realProtection, realRecovery };
            prioritize.Invoke(null, combinedArgs);
            var combinedChoice = Choose((string)combinedArgs[1], "actual damage and rebound", "", (string)combinedArgs[2], true);
            Require(!combinedChoice[0] && combinedChoice[1] && ((string)combinedArgs[2]).Contains("部分亮圈你优先 2 秒"),
                "combined recovery guidance was hidden by real contact feedback");
            var choiceArgs = new object[] { squeeze, realProtection, realRecovery };
            prioritize.Invoke(null, choiceArgs);
            var squeezeChoice = Choose((string)choiceArgs[1], "actual damage and rebound", "", (string)choiceArgs[2], true);
            Require(!squeezeChoice[0] && squeezeChoice[1] && !squeezeChoice[2] && (string)choiceArgs[2] == squeeze,
                "escape guidance did not remain alongside real contact feedback");
            var squeezeWithExpiry = Choose((string)choiceArgs[1], "actual damage and rebound", "", (string)choiceArgs[2], true, true);
            Require(!squeezeWithExpiry[0] && squeezeWithExpiry[1], "parallel expiry displaced actual escape guidance");
            escapeTicks.SetValue(squeezeActors[0], 1);
            Require(StrengthSqueezeEscapeNotice.Text(squeezeWorld, squeezeState, "you", false).Contains("1 秒"), "escape countdown rounded incorrectly");
            escapeTicks.SetValue(squeezeActors[0], 0);
            Require(!(bool)escapeHeadlineActive.Invoke(null, new object[] { squeezeWorld, squeezeState }), "expired escape retained special headline layout");
            typeof(PveFixedWorld).GetProperty("Tick").SetValue(squeezeWorld, 1);
            squeezeState = squeezeWorld.RenderState(); birthOnly.Observe(squeezeWorld, squeezeState, "you");
            Require(birthOnly.Text(squeezeWorld, squeezeState, "you", false) == "", "escape expiry impersonated birth protection expiry");
            Require(StrengthSqueezeEscapeNotice.Text(squeezeWorld, squeezeState, "you", false) == "", "escape notice survived expiry");
            escapeTicks.SetValue(squeezeActors[0], 10); squeezeActors[0].alive = false;
            Require(StrengthSqueezeEscapeNotice.Text(squeezeWorld, squeezeState, "you", false) == "", "escape notice survived death");
            squeezeActors[0].alive = true; typeof(PveFixedWorld).GetProperty("Finished").SetValue(squeezeWorld, true);
            Require(StrengthSqueezeEscapeNotice.Text(squeezeWorld, squeezeState, "you", false) == "", "escape notice survived match end");
            Require(!(bool)escapeHeadlineActive.Invoke(null, new object[] { squeezeWorld, squeezeState }), "finished match retained escape headline layout");
            var choice = Choose(realProtection, "", "", realRecovery, true);
            Require(choice[0] && !choice[1] && !choice[2], "protection did not win guidance priority");
            choice = Choose("shield", "damage", "", realRecovery, true);
            Require(!choice[0] && choice[1] && !choice[2], "real recovery did not win when damage hid protection");
            choice = Choose("shield", "", "capture", "", true);
            Require(!choice[0] && !choice[1] && choice[2], "capture did not suppress protection before tutorial fallback");
            choice = Choose("", "", "", "", false);
            Require(!choice[0] && !choice[1] && !choice[2], "empty guidance unexpectedly appeared");
            Rect guidanceScreen = (Rect)uiRect.Invoke(null, new object[] { guidancePanel, safe, 540f, 960f });
            firstScreen = new Vector2(270, 500); secondScreen = guidanceScreen.center;
            bounds = new Rect(240, 450, 60, 100);
            prepare.Invoke(null, new object[] { obstacles, safe, 540f, 960f });
            addGuidance.Invoke(null, new object[] { obstacles, false, safe, 540f, 960f }); Select(false);
            Require(markers.Count == 0, "negative control did not expose guidance-panel suppression");
            addGuidance.Invoke(null, new object[] { obstacles, true, safe, 540f, 960f }); Select(false);
            Require(markers.Count == 1 && markers[0] == firstScreen, "guidance-hidden fruit suppressed recovery marker");
            secondScreen = new Vector2(guidanceScreen.xMin - 5, guidanceScreen.center.y); Select(false);
            Require(markers.Count == 1, "guidance panel did not reserve full marker edge");
            secondScreen = new Vector2(350, 600); Select(false);
            Require(markers.Count == 0, "visible fruit failed to suppress marker while guidance was visible");
            Select(true); Require(markers.Count == 0, "guidance marker remained while suspended");
            Require(string.IsNullOrEmpty(RecoverySupplyNotice.Text(world, world.Tick + 4 * PveFixedWorld.TickRate, false)),
                "recovery guidance did not expire");
            secondScreen = guidanceScreen.center;
            prepare.Invoke(null, new object[] { obstacles, safe, 540f, 960f });
            addGuidance.Invoke(null, new object[] { obstacles, false, safe, 540f, 960f }); Select(false);
            Require(markers.Count == 0, "expired guidance continued to obstruct selection");
            Rect guidance = (Rect)typeof(SnakeGameApp).GetField("StrengthGuidancePanel", flags).GetValue(null);
            Rect projectedGuidance = (Rect)uiRect.Invoke(null, new object[] { guidance, inset, 540f, 960f });
            obstacles.Clear(); addGuidance.Invoke(null, new object[] { obstacles, true, inset, 540f, 960f });
            Require(obstacles.Count == 1 && obstacles[0].Contains(projectedGuidance.center) &&
                obstacles[0].xMin < projectedGuidance.xMin && obstacles[0].yMax > projectedGuidance.yMax,
                "guidance panel ignored inset or marker clearance");
            var legacy = new PveFixedWorld(42, false, null);
            Require(string.IsNullOrEmpty(StrengthContactNotice.Text(legacy, 0, out _)), "contact panel leaked into legacy mode");
            Debug.Log("PASS Unity recovery guidance respects actual contact notice lifetime and layout");
        }

        private static void TestRecoveryFruitMarkerCameraProjection()
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var root = new GameObject("Recovery fruit marker camera projection regression");
            try
            {
                var renderer = root.AddComponent<ArenaRenderer>();
                typeof(ArenaRenderer).GetMethod("Initialize", flags).Invoke(renderer, null);
                var camera = (Camera)typeof(ArenaRenderer).GetField("view", flags).GetValue(renderer);
                Require(camera != null && camera.orthographic, "fruit marker projection needs the real camera");
                renderer.StrengthBodyVisual = true;
                var fruit = new FruitState { position = new Point(3.5f, -2.25f), color = 1 };
                typeof(FruitState).GetField("recoverySupply", flags).SetValue(fruit, true);
                // The recovery marker must point at the drawn fruit. The camera
                // zooms with growth and the view preference, so the projected
                // pixel must stay on the same world-space fruit at every size
                // instead of drifting (P0#2 item 5). Each combination builds a
                // fresh strength world (as a real match does) so the camera
                // focuses and evaluates the real target size for that length.
                var batches = (System.Collections.Generic.List<Matrix4x4>[])typeof(ArenaRenderer).GetField("fruits", flags).GetValue(renderer);
                foreach (int preference in new[] { -1, 0, 1 })
                foreach (int length in new[] { 16, 48, 80 })
                {
                    var world = new ArenaState { phase = "running" };
                    var player = new SnakeState { id = "you", alive = true };
                    for (int i = 0; i < length; i++) player.segments.Add(new Point(0, -i));
                    world.snakes.Add(player);
                    world.fruits.Add(fruit);
                    renderer.ViewPreference = preference;
                    renderer.Draw(world, "you");
                    Require(Mathf.Abs(camera.orthographicSize - GrowthView.CameraSize(length, false, preference)) < .01f,
                        "strength camera did not reach its target size at view " + preference + " length " + length);
                    Matrix4x4? drawn = null;
                    foreach (var batch in batches)
                        foreach (var matrix in batch)
                            if (Mathf.Abs(matrix.m03 - fruit.position.x) < .001f && Mathf.Abs(matrix.m23 - fruit.position.y) < .001f)
                                drawn = matrix;
                    Require(drawn.HasValue, "drawn fruit batch missed the fixture fruit at view " + preference + " length " + length);
                    Vector3 drawnPosition = new Vector3(drawn.Value.m03, drawn.Value.m13, drawn.Value.m23);
                    Require(Mathf.Abs(drawnPosition.y - ArenaRenderer.FruitHeight) < .001f,
                        "drawn fruit height diverged from the shared marker height");
                    Vector3 pixel = renderer.FruitToScreen(fruit.position);
                    Vector3 drawnPixel = camera.WorldToScreenPoint(drawnPosition);
                    Require(pixel.z > 0 && Mathf.Abs(pixel.x - drawnPixel.x) < .001f && Mathf.Abs(pixel.y - drawnPixel.y) < .001f,
                        "recovery fruit marker drifted off the drawn fruit at view " + preference + " length " + length);
                }
                Debug.Log("PASS Unity recovery fruit marker tracks the drawn fruit at every camera size");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestBodyThreatEdgeProjection()
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var root = new GameObject("Body threat edge projection regression");
            try
            {
                var renderer = root.AddComponent<ArenaRenderer>(); typeof(ArenaRenderer).GetMethod("Initialize", flags).Invoke(renderer, null);
                renderer.StrengthBodyVisual = true;
                var world = new PveFixedWorld(1, false, null, true, localAdvantage: true, localOpeningFood: true,
                    localOpeningEncounter: true, localRecoverySupply: true, localSafeRecovery: true, localAlignedStart: true,
                    localCappedStart: true, localStableBlocked: true, localRecoveryPriority: true, localSqueezeEscape: true,
                    localMultiBite: true, localHeadTieAfterBite: true, localOpeningBoost: true, localFreeBoost: true,
                    localOpeningDefense: true, localOpeningFruit: true);
                var actors = (PveFixedFighter[])world.Fighters;
                actors[0] = new PveFixedFighter("you", new PveFixedMotion(0, 0, 0, 60));
                actors[1] = new PveFixedFighter("bot-1", new PveFixedMotion(-53100, -400, 49152, 80));
                for (int i = 2; i < actors.Length; i++) actors[i].alive = false;
                var state = world.RenderState(); renderer.Draw(state, "you");
                var app = root.AddComponent<SnakeGameApp>(); var type = typeof(SnakeGameApp);
                FieldInfo Field(string name) => type.GetField(name, flags) ?? throw new Exception("Missing " + name);
                Field("arenaRenderer").SetValue(app, renderer); Field("fixedPve").SetValue(app, world); Field("playerId").SetValue(app, "you");
                var update = type.GetMethod("UpdateBodyThreatEdge", flags);
                update.Invoke(app, new object[] { state });
                Require((bool)Field("bodyThreatOffscreen").GetValue(app) && (bool)Field("bodyThreatEdgeAvailable").GetValue(app),
                    "actual offscreen threatened player body did not produce a pointer");
                var target = (BodyThreatEdgeTarget)Field("bodyThreatEdgeTarget").GetValue(app);
                var threatMarks = (System.Collections.Generic.List<bool>)typeof(SnakeState).GetField("strengthThreatSegments", flags).GetValue(state.snakes[0]);
                Require(target.segment > 0 && threatMarks[target.segment] &&
                    target.position.x == state.snakes[0].segments[target.segment].x, "pointer did not use the actual marked segment");
                var obstacles = (System.Collections.Generic.List<EdgeObstacle>)Field("edgeObstacles").GetValue(app);
                type.GetMethod("AddPlayerBodyEdgeObstacles", flags).Invoke(app, new object[] { state });
                Require(obstacles.Count > 0, "visible player body did not reserve any space");
                bool edgeFound = EventTargetIndicator.TryEdge(target.screen, 110, 410, 970, 1450, out Point edge);
                bool placed = EdgeIndicatorLayout.TryPlace(edge, obstacles, out Point origin, EdgeIndicatorLayout.ObjectiveWidth);
                Require(edgeFound && placed, "body warning could not avoid visible player body");
                foreach (var item in obstacles)
                    Require(!(origin.x < item.x + item.width && origin.x + EdgeIndicatorLayout.ObjectiveWidth > item.x &&
                        origin.y < item.y + item.height && origin.y + 54 > item.y), "body warning covered a visible body segment");
                Field("paused").SetValue(app, true); update.Invoke(app, new object[] { state });
                Require(!(bool)Field("bodyThreatOffscreen").GetValue(app) && !(bool)Field("bodyThreatEdgeAvailable").GetValue(app),
                    "paused game retained an edge warning");
                Field("paused").SetValue(app, false); actors[1].shieldTicks = 1; state = world.RenderState();
                update.Invoke(app, new object[] { state });
                Require(!(bool)Field("bodyThreatOffscreen").GetValue(app) && !(bool)Field("bodyThreatEdgeAvailable").GetValue(app),
                    "a protected attacker retained an edge warning");
                // The camera zooms with growth and the view preference, so the
                // offscreen body-danger arrow must keep pointing at a real marked
                // player segment at every size instead of drifting to a stale or
                // unmarked one (P0#2 item 5).
                actors[1].shieldTicks = 0; state = world.RenderState();
                var bodyCamera = (Camera)typeof(ArenaRenderer).GetField("view", flags).GetValue(renderer);
                float priorBodySize = bodyCamera.orthographicSize;
                foreach (int bodyPreference in new[] { -1, 0, 1 })
                {
                    bodyCamera.orthographicSize = GrowthView.CameraSize(60, false, bodyPreference);
                    update.Invoke(app, new object[] { state });
                    var zoomTarget = (BodyThreatEdgeTarget)Field("bodyThreatEdgeTarget").GetValue(app);
                    if ((bool)Field("bodyThreatOffscreen").GetValue(app))
                        Require(zoomTarget.segment > 0 && threatMarks[zoomTarget.segment] &&
                            zoomTarget.position.x == state.snakes[0].segments[zoomTarget.segment].x,
                            "body danger pointer drifted off a marked segment at preference " + bodyPreference);
                }
                bodyCamera.orthographicSize = priorBodySize;
                Debug.Log("PASS Unity offscreen body danger uses actual camera and player segment");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestWeakBodyEdgeProjection()
        {
            const BindingFlags staticFlags = BindingFlags.Static | BindingFlags.NonPublic;
            const BindingFlags instanceFlags = BindingFlags.Instance | BindingFlags.NonPublic;
            var viewportMethod = typeof(SnakeGameApp).GetMethod("WeakBodySafeViewport", staticFlags);
            WeakBodyViewport View(Rect safe, float width, float height)
            {
                object[] args = { safe, width, height, 0f, 0f, 0f };
                return (WeakBodyViewport)viewportMethod.Invoke(null, args);
            }
            var normal = View(new Rect(0, 0, 540, 960), 540, 960);
            Require(Mathf.Abs(normal.left) < .01f && Mathf.Abs(normal.top) < .01f &&
                Mathf.Abs(normal.right - 1080) < .01f && Mathf.Abs(normal.bottom - 1920) < .01f, "standard weak-edge viewport was wrong");
            var tall = View(new Rect(0, 0, 390, 844), 390, 844);
            Require(Mathf.Abs(tall.left) < .01f && tall.top < -200 && tall.bottom > 2120,
                "tall screen's visible top and bottom were excluded");
            var wide = View(new Rect(0, 0, 1000, 600), 1000, 600);
            Require(wide.left < -1000 && wide.right > 2000 && Mathf.Abs(wide.top) < .01f && Mathf.Abs(wide.bottom - 1920) < .01f,
                "wide screen's visible sides were excluded");
            var inset = View(new Rect(10, 47, 370, 750), 390, 844);
            Require(Mathf.Abs(inset.left) < .01f && Mathf.Abs(inset.right - 1080) < .01f && inset.top < -100 && inset.bottom > 2020,
                "safe-area inset was not mapped into the viewport");
            var invalid = View(Rect.zero, 0, 0);
            Require(invalid.right == invalid.left && invalid.bottom == invalid.top, "invalid screen produced a usable viewport");
            var fallback = View(Rect.zero, 540, 960);
            Require(Mathf.Abs(fallback.right - 1080) < .01f && Mathf.Abs(fallback.bottom - 1920) < .01f,
                "missing safe area did not fall back to the screen");

            var root = new GameObject("Weak body screen projection regression");
            try
            {
                var renderer = root.AddComponent<ArenaRenderer>(); typeof(ArenaRenderer).GetMethod("Initialize", instanceFlags).Invoke(renderer, null);
                renderer.StrengthBodyVisual = true;
                var world = new PveFixedWorld(11, false, null, true);
                renderer.Draw(world.RenderState(), "you");
                var app = root.AddComponent<SnakeGameApp>(); var type = typeof(SnakeGameApp);
                FieldInfo Field(string name) => type.GetField(name, instanceFlags) ?? throw new Exception("Missing " + name);
                Field("arenaRenderer").SetValue(app, renderer);
                object[] args = { Screen.safeArea, (float)Screen.width, (float)Screen.height, 0f, 0f, 0f };
                viewportMethod.Invoke(null, args);
                Field("weakProjectionScale").SetValue(app, (float)args[3]);
                Field("weakProjectionLeft").SetValue(app, (float)args[4]);
                Field("weakProjectionTop").SetValue(app, (float)args[5]);
                Field("weakProjectionHeight").SetValue(app, (float)Screen.height);
                var project = type.GetMethod("ProjectWeakBodyEdge", instanceFlags);
                var toVirtual = type.GetMethod("ToVirtual", instanceFlags);
                var camera = (Camera)typeof(ArenaRenderer).GetField("view", instanceFlags).GetValue(renderer);
                Point own = world.RenderState().snakes[0].segments[0];
                foreach (int preference in new[] { -1, 0, 1 })
                {
                    camera.orthographicSize = GrowthView.CameraSize(16, false, preference);
                    Point point = own + new Point(7, 4);
                    Vector3 pixel = renderer.HeadToScreen(point);
                    Require(pixel.z > 0, "projection fixture fell behind camera");
                    var expected = (Vector2)toVirtual.Invoke(app, new object[] { new Vector2(pixel.x, pixel.y) });
                    var actual = (Point)project.Invoke(app, new object[] { point });
                    Require(Mathf.Abs(expected.x - actual.x) < .01f && Mathf.Abs(expected.y - actual.y) < .01f,
                        "weak-body projection differs from the actual UI coordinates at view " + preference);
                }
                Field("weakProjectionScale").SetValue(app, 0f);
                var invalidPoint = (Point)project.Invoke(app, new object[] { own });
                Require(float.IsNaN(invalidPoint.x) && float.IsNaN(invalidPoint.y), "invalid scale produced a projected target");
                Debug.Log("PASS Unity weak-body pointer uses the real camera and safe viewport");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestArenaInlaysStayBelowFruit()
        {
            var root = new GameObject("Arena inlay visibility regression");
            try
            {
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var renderer = root.AddComponent<ArenaRenderer>();
                typeof(ArenaRenderer).GetMethod("Initialize", flags).Invoke(renderer, null);
                var inlays = (System.Collections.Generic.List<Transform>)typeof(ArenaRenderer).GetField("crystals", flags).GetValue(renderer);
                Require(inlays.Count == 32, "arena inlays were not created");
                foreach (var inlay in inlays)
                {
                    var geometry = inlay.GetComponent<Renderer>();
                    // Fruit centers are at .52; their largest animated radius is .365.
                    Require(geometry != null && geometry.bounds.max.y < .52f - .365f,
                        "arena decoration rises into collectible fruit geometry");
                }
                Debug.Log("PASS Unity arena inlays stay below collectible fruit");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestStrengthAppearanceVisual()
        {
            var root = new GameObject("Strength appearance regression");
            try
            {
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var renderer = root.AddComponent<ArenaRenderer>(); typeof(ArenaRenderer).GetMethod("Initialize", flags).Invoke(renderer, null);
                renderer.StrengthBodyVisual = true;
                var world = new PveFixedWorld(42, false, null, true);
                var actors = (PveFixedFighter[])typeof(PveFixedWorld).GetField("fighters", flags).GetValue(world);
                actors[0] = new PveFixedFighter("you", new PveFixedMotion(0, 0, 0, 16));
                actors[1] = new PveFixedFighter("bot-1", new PveFixedMotion(20000, 0, 0, 40));
                for (int i = 2; i < actors.Length; i++) actors[i].alive = false;
                renderer.Draw(world.RenderState(), "you");
                var priorityCoverage = typeof(SnakeGameApp).GetMethod("TopBarCoversPriorityCharacter", BindingFlags.Static | BindingFlags.NonPublic);
                Require(priorityCoverage != null, "priority HUD coverage fixture missing");
                if (renderer.TryCharacterScreenBounds("bot-1", out Rect priorityBounds) ||
                    renderer.TryFallbackHeadScreenBounds(world.RenderState().snakes.Find(s => s.id == "bot-1").segments[0], out priorityBounds))
                {
                    var snapshot = world.RenderState();
                    bool Priority(Rect panel, string weakId, string threatId) => (bool)priorityCoverage.Invoke(null, new object[] { snapshot, renderer, panel, weakId, threatId, "you" });
                    Require(Priority(priorityBounds, "bot-1", "") && Priority(priorityBounds, "", "bot-1") &&
                        !Priority(priorityBounds, "unknown", "") && !Priority(new Rect(-100000, -100000, 10, 10), "bot-1", ""),
                        "top HUD did not isolate covered weak or dangerous opponents");
                    var bot = snapshot.snakes.Find(s => s.id == "bot-1");
                    var player = snapshot.snakes.Find(s => s.id == "you");
                    Point playerHead = player.segments[0]; player.segments[0] = bot.segments[0] + new Point(1f, 0f);
                    Require(Priority(priorityBounds, "unknown", ""), "nearby opponent under top HUD did not reveal its position");
                    player.segments[0] = playerHead;
                    bot.alive = false; Require(!Priority(priorityBounds, "bot-1", ""), "dead opponent faded the top HUD");
                    bot.alive = true;
                }
                // Controlled projection: the head is outside the map but an
                // actual marked body segment is under the map's opaque panel.
                var markedState = new ArenaState();
                var markedSnake = new SnakeState { id = "bot-marker" };
                markedSnake.segments.Add(new Point(20, 0)); markedSnake.segments.Add(new Point(0, 0));
                var weak = (System.Collections.Generic.List<bool>)typeof(SnakeState).GetField("strengthWeakSegments", flags).GetValue(markedSnake);
                var threat = (System.Collections.Generic.List<bool>)typeof(SnakeState).GetField("strengthThreatSegments", flags).GetValue(markedSnake);
                weak.Add(false); weak.Add(true);
                markedState.snakes.Add(markedSnake);
                Vector3 markedPixel = renderer.HeadToScreen(markedSnake.segments[1]);
                Vector3 headPixel = renderer.HeadToScreen(markedSnake.segments[0]);
                Rect coveredMap = new Rect(markedPixel.x - 3, markedPixel.y - 3, 6, 6);
                Require(markedPixel.z > 0 && !coveredMap.Contains(new Vector2(headPixel.x, headPixel.y)),
                    "controlled minimap fixture did not separate head and marked segment");
                var covers = typeof(SnakeGameApp).GetMethod("MinimapCoversStrengthMarkers", BindingFlags.Static | BindingFlags.NonPublic);
                bool Covers(bool strength) => (bool)covers.Invoke(null, new object[] { markedState, renderer, coveredMap, strength });
                Require(Covers(true) && !Covers(false), "covered weak marker was not detected or leaked to old mode");
                var camera = (Camera)typeof(ArenaRenderer).GetField("view", flags).GetValue(renderer);
                float priorSize = camera.orthographicSize;
                foreach (int preference in new[] { -1, 0, 1 })
                {
                    camera.orthographicSize = GrowthView.CameraSize(16, false, preference);
                    markedPixel = renderer.HeadToScreen(markedSnake.segments[1]);
                    Vector2 padding = renderer.StrengthMarkerScreenPadding();
                    // A tiny panel over a conservative marker corner at the
                    // heights of sprite and procedural-head markers.
                    foreach (float height in new[] { .45f, .58f, 1.65f, 2.70f })
                    {
                        Vector3 corner = camera.WorldToScreenPoint(new Vector3(.5f, height, .5f));
                        coveredMap = new Rect(corner.x - 1, corner.y - 1, 2, 2);
                        Require(!coveredMap.Contains(new Vector2(markedPixel.x, markedPixel.y)) && Covers(true),
                            "marker edge or rendered height was missed at preference " + preference);
                    }
                    coveredMap = new Rect(markedPixel.x + padding.x + 5, markedPixel.y, 2, 2);
                    Require(!Covers(true), "distant marker falsely faded minimap at preference " + preference);
                }
                camera.orthographicSize = priorSize;
                markedPixel = renderer.HeadToScreen(markedSnake.segments[1]);
                coveredMap = new Rect(markedPixel.x - 3, markedPixel.y - 3, 6, 6);
                weak[1] = false;
                Require(!Covers(true), "unmarked body faded the minimap");
                threat.Add(false); threat.Add(true);
                Require(Covers(true), "covered danger marker was not detected");
                markedSnake.alive = false; Require(!Covers(true), "dead snake faded the minimap");
                markedSnake.alive = true; markedSnake.segments[1] = new Point(-20, 0);
                Require(!Covers(true), "marker outside map did not release body coverage");
                if (Environment.GetEnvironmentVariable("SNAKE_MINIMAP_BENCH") == "1")
                {
                    var crowded = new ArenaState();
                    for (int n = 0; n < 8; n++)
                    {
                        var snake = new SnakeState { id = "bench-" + n };
                        var marks = (System.Collections.Generic.List<bool>)typeof(SnakeState).GetField("strengthWeakSegments", flags).GetValue(snake);
                        for (int j = 0; j < 80; j++) { snake.segments.Add(new Point(j, n)); marks.Add(true); }
                        crowded.snakes.Add(snake);
                    }
                    var outside = new Rect(-100000, -100000, 10, 10);
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    for (int repeat = 0; repeat < 1000; repeat++)
                        Require(!(bool)covers.Invoke(null, new object[] { crowded, renderer, outside, true }), "benchmark map unexpectedly covered");
                    watch.Stop();
                    Debug.Log("PASS Unity minimap worst-case benchmark 8 x 79 marked segments, 1000 scans: " + watch.Elapsed.TotalMilliseconds.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " ms");
                }
                if (Screen.width > 0 && Screen.height > 0)
                    Require(renderer.TryCharacterScreenBounds("you", out Rect spriteBounds) && spriteBounds.width > 0 && spriteBounds.height > 0,
                        "rendered sprite did not expose screen bounds for minimap avoidance");
                if (Screen.width > 0 && Screen.height > 0 && renderer.TryCharacterScreenBounds("you", out Rect labelBounds))
                {
                    var labelAnchor = renderer.NameplateAnchor("you", new Point(0, 0));
                    Require(Mathf.Abs(labelAnchor.x - labelBounds.center.x) < .01f && Mathf.Abs(labelAnchor.y - labelBounds.yMax) < .01f,
                        "nameplate anchor did not follow the actual sprite bounds");
                    // The camera zoom changes with growth and the view preference,
                    // so the nameplate must still track the drawn sprite bounds at
                    // every size instead of drifting off the character (P0#2 item 5).
                    var labelCamera = (Camera)typeof(ArenaRenderer).GetField("view", flags).GetValue(renderer);
                    float priorLabelSize = labelCamera.orthographicSize;
                    foreach (int labelPreference in new[] { -1, 0, 1 })
                    foreach (int labelLength in new[] { 16, 48, 80 })
                    {
                        labelCamera.orthographicSize = GrowthView.CameraSize(labelLength, false, labelPreference);
                        renderer.Draw(world.RenderState(), "you");
                        Require(renderer.TryCharacterScreenBounds("you", out Rect zoomedBounds),
                            "sprite bounds missing at view " + labelPreference + " length " + labelLength);
                        Vector3 zoomedAnchor = renderer.NameplateAnchor("you", new Point(0, 0));
                        Require(Mathf.Abs(zoomedAnchor.x - zoomedBounds.center.x) < .01f && Mathf.Abs(zoomedAnchor.y - zoomedBounds.yMax) < .01f,
                            "nameplate drifted off the sprite at view " + labelPreference + " length " + labelLength);
                    }
                    labelCamera.orthographicSize = priorLabelSize;
                    renderer.Draw(world.RenderState(), "you");
                    Require(renderer.NameplateAnchor("absent", new Point(0, 0)) == renderer.WorldToScreen(new Point(0, 0)),
                        "missing sprite did not fall back to the procedural head anchor");
                    var reservePlayer = typeof(SnakeGameApp).GetMethod("ReservePlayerNameplateBounds", BindingFlags.Static | BindingFlags.NonPublic);
                    var toVirtual = typeof(SnakeGameApp).GetMethod("NameplateVirtualBounds", BindingFlags.Static | BindingFlags.NonPublic);
                    var toScreen = typeof(SnakeGameApp).GetMethod("GameUiScreenRect", BindingFlags.Static | BindingFlags.NonPublic);
                    Require(reservePlayer != null && toVirtual != null && toScreen != null, "player nameplate reservation helpers missing");
                    var inset = new Rect(30, 60, 480, 800); var pixels = new Rect(220, 300, 80, 120);
                    var virtualBounds = (Rect)toVirtual.Invoke(null, new object[] { pixels, inset, 540f, 960f });
                    var roundTrip = (Rect)toScreen.Invoke(null, new object[] { virtualBounds, inset, 540f, 960f });
                    Require(Mathf.Abs(roundTrip.x - pixels.x) < .01f && Mathf.Abs(roundTrip.y - pixels.y) < .01f &&
                        Mathf.Abs(roundTrip.width - pixels.width) < .01f && Mathf.Abs(roundTrip.height - pixels.height) < .01f,
                        "player bounds did not round-trip through inset UI coordinates");
                    var reservedNames = new NameplateLayout();
                    bool Reserve(ArenaState current, string id) => (bool)reservePlayer.Invoke(null, new object[] {
                        reservedNames, renderer, current, id, Screen.safeArea, (float)Screen.width, (float)Screen.height });
                    Require(Reserve(world.RenderState(), "you"), "strength practice did not reserve the real player sprite");
                    renderer.StrengthBodyVisual = false; renderer.Draw(world.RenderState(), "you");
                    Require(Reserve(world.RenderState(), "you"), "legacy mode lost the player sprite reservation");
                    Require(!Reserve(world.RenderState(), "absent"), "a missing player reserved unrelated geometry");
                    actors[0].alive = false;
                    Require(!Reserve(world.RenderState(), "you"), "an eliminated player reserved a stale sprite");
                    actors[0].alive = true; renderer.StrengthBodyVisual = true; renderer.Draw(world.RenderState(), "you");
                }
                if (Screen.width > 0 && Screen.height > 0)
                    Require(renderer.TryFallbackHeadScreenBounds(new Point(0, 0), out Rect fallbackBounds) && fallbackBounds.width > 0 && fallbackBounds.height > 0,
                        "procedural fallback did not expose approximate screen bounds");
                Require(!renderer.TryCharacterScreenBounds("absent", out _), "nonexistent character exposed bounds");
                var trails = (System.Collections.Generic.Dictionary<string, LineRenderer[]>)typeof(ArenaRenderer).GetField("characterTrails", flags).GetValue(renderer);
                Require(trails["bot-1"][0].widthMultiplier > trails["you"][0].widthMultiplier &&
                    trails["you"][0].widthCurve.Evaluate(1) < trails["you"][0].widthCurve.Evaluate(0),
                    "stronger body width or weaker tail taper missing");
                var buffers = (System.Collections.Generic.Dictionary<string, Vector3[][]>)typeof(ArenaRenderer).GetField("characterTrailVertices", flags).GetValue(renderer);
                var projected = world.RenderState();
                void CheckTrail(int first)
                {
                    var segments = projected.snakes.Find(s => s.id == "you").segments;
                    for (int layer = 0; layer < 2; layer++)
                    {
                        var line = trails["you"][layer];
                        Require(line.positionCount == segments.Count - first, "trail vertex count did not follow body length");
                        for (int i = 0; i < line.positionCount; i++)
                        {
                            var actual = line.GetPosition(i); var expected = segments[i + first];
                            Require(Mathf.Abs(actual.x - expected.x) < .001f && Mathf.Abs(actual.z - expected.y) < .001f &&
                                Mathf.Abs(actual.y - (.23f + .02f * layer)) < .001f, "trail vertex did not match the body segment");
                        }
                    }
                }
                CheckTrail(1);
                var cached = buffers["you"]; renderer.Draw(projected, "you");
                Require(ReferenceEquals(cached, buffers["you"]), "unchanged trail allocated new vertex buffers");
                var ownSegments = projected.snakes.Find(s => s.id == "you").segments;
                var growthSprites = (System.Collections.Generic.Dictionary<string, SpriteRenderer>)typeof(ArenaRenderer).GetField("characters", flags).GetValue(renderer);
                renderer.ReducedEffects = true; renderer.Draw(projected, "you");
                float beforeGrowthScale = growthSprites["you"].transform.localScale.x, beforeGrowthWidth = trails["you"][0].widthMultiplier;
                while (ownSegments.Count < 48) ownSegments.Add(new Point(-ownSegments.Count, 4));
                renderer.Draw(projected, "you");
                Require(Mathf.Abs(growthSprites["you"].transform.localScale.x - beforeGrowthScale * 1.4f) < .002f &&
                    Mathf.Abs(trails["you"][0].widthMultiplier - beforeGrowthWidth * 1.25f) < .002f,
                    "actual body growth did not apply the separate avatar and trail scales");
                ownSegments.RemoveRange(16, ownSegments.Count - 16); renderer.Draw(projected, "you");
                Require(Mathf.Abs(growthSprites["you"].transform.localScale.x - beforeGrowthScale) < .001f &&
                    Mathf.Abs(trails["you"][0].widthMultiplier - beforeGrowthWidth) < .001f && world.Fighters[0].motion.Length == 16,
                    "body loss did not restore the visual or rendering changed the simulation");
                foreach (int skin in new[] { 0, 1, 2, 3, 24 })
                {
                    renderer.SelectedSkin = skin; renderer.Draw(projected, "you");
                    Require(growthSprites["you"].sprite != null, "owned character did not load for growth check: " + skin);
                    float smallAvatar = growthSprites["you"].transform.localScale.x;
                    float smallBody = trails["you"][0].widthMultiplier;
                    while (ownSegments.Count < 80) ownSegments.Add(new Point(-ownSegments.Count, 4));
                    renderer.Draw(projected, "you");
                    Require(Mathf.Abs(growthSprites["you"].transform.localScale.x - smallAvatar * 1.8f) < .002f &&
                        Mathf.Abs(trails["you"][0].widthMultiplier - smallBody * 1.5f) < .002f,
                        "growth scales differed for owned character " + skin);
                    ownSegments.RemoveRange(16, ownSegments.Count - 16); renderer.Draw(projected, "you");
                    Require(Mathf.Abs(growthSprites["you"].transform.localScale.x - smallAvatar) < .002f,
                        "character did not shrink after body loss: " + skin);
                }
                renderer.SelectedSkin = 0;
                renderer.ReducedEffects = false;
                ownSegments.Add(new Point(-30, 4)); renderer.Draw(projected, "you"); CheckTrail(1);
                Require(ReferenceEquals(cached, buffers["you"]), "growth within capacity allocated new trail buffers");
                ownSegments.RemoveRange(ownSegments.Count - 4, 4); renderer.Draw(projected, "you"); CheckTrail(1);
                Require(ReferenceEquals(cached, buffers["you"]), "body loss allocated new trail buffers");
                renderer.StrengthBodyVisual = false; renderer.Draw(projected, "you"); CheckTrail(2);
                Require(ReferenceEquals(cached, buffers["you"]), "mode change allocated new trail buffers");
                renderer.StrengthBodyVisual = true;
                var playerVisual = projected.snakes.Find(s => s.id == "you");
                renderer.ReducedEffects = true;
                void VisualField(string name, int value) => typeof(SnakeState).GetField(name, flags).SetValue(playerVisual, value);
                VisualField("strengthHeadDefense", 100); VisualField("strengthTailDefense", 55); VisualField("strengthEffectFactor", 1000);
                renderer.Draw(projected, "you"); var neutralTrail = trails["you"][0].startColor;
                VisualField("strengthHeadDefense", 200); VisualField("strengthTailDefense", 110);
                renderer.Draw(projected, "you"); var strongerTrail = trails["you"][0].startColor;
                Require(strongerTrail.r > neutralTrail.r || strongerTrail.g > neutralTrail.g || strongerTrail.b > neutralTrail.b,
                    "stronger defense did not brighten the actual trail in reduced effects");
                VisualField("strengthEffectFactor", 1120);
                renderer.Draw(projected, "you"); var buffedTrail = trails["you"][0].startColor;
                Require(buffedTrail.r > strongerTrail.r || buffedTrail.g > strongerTrail.g || buffedTrail.b > strongerTrail.b,
                    "temporary effect did not add brightness independently");
                renderer.ReducedEffects = false;
                while (ownSegments.Count <= Arena.MaximumLength + 1) ownSegments.Add(new Point(-ownSegments.Count, 2));
                renderer.Draw(projected, "you"); CheckTrail(1);
                Require(!ReferenceEquals(cached, buffers["you"]) && buffers["you"][0].Length >= ownSegments.Count - 1,
                    "oversize trail did not grow its buffers");
                cached = buffers["you"]; ownSegments.RemoveRange(20, ownSegments.Count - 20); renderer.Draw(projected, "you"); CheckTrail(1);
                Require(ReferenceEquals(cached, buffers["you"]), "shrinking an oversize trail allocated new buffers");
                var clock = (ArenaVisualClock)typeof(ArenaRenderer).GetField("visualClock", flags).GetValue(renderer);
                clock.Advance(.7f, false); renderer.Draw(world.RenderState(), "you");
                var characters = (System.Collections.Generic.Dictionary<string, SpriteRenderer>)typeof(ArenaRenderer).GetField("characters", flags).GetValue(renderer);
                Require(OriginalIdleMotion.TrySample(0, clock.Time, false, out var idle) &&
                    Mathf.Abs(characters["you"].transform.localScale.x - 1.35f * idle.ScaleX) < .005f,
                    "original idle pose was not applied in the arena");
                var before = trails["bot-1"][0].startColor;
                ((int[])typeof(PveFixedWorld).GetField("strengthBuffTicks", flags).GetValue(world))[1] = 120;
                renderer.ReducedEffects = true; renderer.Draw(world.RenderState(), "you");
                var after = trails["bot-1"][0].startColor;
                Require(after.r > before.r || after.g > before.g || after.b > before.b, "actual buff did not brighten the body");
                renderer.StrengthBodyVisual = false; renderer.Draw(world.RenderState(), "you");
                Require(Mathf.Abs(trails["you"][0].widthMultiplier - .8f) < .001f && Mathf.Abs(trails["you"][0].widthCurve.Evaluate(1) - 1f) < .001f,
                    "strength visuals leaked into legacy mode");
                Debug.Log("PASS Unity strength appearance follows actual body defense and effects");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestReferenceLayers()
        {
            int[] ids = { SkinCatalog.FirstReferenceIndex, SkinCatalog.FirstReferenceIndex + 1 };
            string[] names = { "wenda", "raddy" };
            var bodies = new Sprite[2]; var headSprites = new Sprite[2]; var necks = new float[2]; var available = new bool[2];
            Require(!SkinVisual.TryReferenceLayers(0, out _, out _, out _), "original character used reference layers");
            for (int i = 0; i < ids.Length; i++)
            {
                string path = "Assets/Editor/ReferenceSkins/" + names[i] + "_layers/";
                bool local = File.Exists(path + "body.png") && File.Exists(path + "head.png");
                available[i] = SkinVisual.TryReferenceLayers(ids[i], out bodies[i], out headSprites[i], out necks[i]);
                Require(available[i] == local, "reference layers did not load or fall back: " + names[i]);
                if (local) Require(bodies[i] != null && headSprites[i] != null && bodies[i] != headSprites[i] &&
                    Mathf.Abs(bodies[i].bounds.size.x - headSprites[i].bounds.size.x) < .013f &&
                    Mathf.Abs(bodies[i].bounds.size.y - headSprites[i].bounds.size.y) < .001f, "reference layers did not align: " + names[i]);
            }
            const string staging = "Assets/Resources/ReferenceSkins";
            if ((available[0] || available[1]) && !AssetDatabase.IsValidFolder(staging))
            {
                try
                {
                    Require(!string.IsNullOrEmpty(AssetDatabase.CreateFolder("Assets/Resources", "ReferenceSkins")), "could not create reference staging");
                    SnakeClub.Editor.SnakeBuilder.StageOptionalReferenceLayers(staging);
                    for (int i = 0; i < ids.Length; i++) if (available[i])
                    {
                        string path = "ReferenceSkins/" + names[i] + "_layers/";
                        var stagedHead = Resources.Load<Texture2D>(path + "head"); var stagedBody = Resources.Load<Texture2D>(path + "body");
                        var headImporter = AssetImporter.GetAtPath("Assets/Resources/" + path + "head.png") as TextureImporter;
                        var bodyImporter = AssetImporter.GetAtPath("Assets/Resources/" + path + "body.png") as TextureImporter;
                        Require(stagedHead != null && stagedBody != null && headImporter != null && bodyImporter != null &&
                            !headImporter.mipmapEnabled && !bodyImporter.mipmapEnabled && headImporter.maxTextureSize == 1024 && bodyImporter.maxTextureSize == (names[i] == "raddy" ? 512 : 1024) &&
                            headImporter.npotScale == TextureImporterNPOTScale.None && bodyImporter.npotScale == TextureImporterNPOTScale.None &&
                            stagedHead.height <= 1024 && stagedBody.height <= (names[i] == "raddy" ? 512 : 1024) &&
                            Mathf.Abs((float)stagedHead.width / stagedHead.height - (float)stagedBody.width / stagedBody.height) < .003f,
                            "reference layers not staged with bounded aligned sizes: " + names[i]);
                    }
                }
                finally { if (AssetDatabase.IsValidFolder(staging)) AssetDatabase.DeleteAsset(staging); }
            }
            var root = new GameObject("Layered reference regression");
            try
            {
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var avatar = root.AddComponent<HomeAvatar>(); typeof(HomeAvatar).GetMethod("Initialize", flags).Invoke(avatar, null);
                var avatarBody = (SpriteRenderer)typeof(HomeAvatar).GetField("referenceCharacter", flags).GetValue(avatar);
                var avatarHead = (SpriteRenderer)typeof(HomeAvatar).GetField("referenceHead", flags).GetValue(avatar);
                var renderer = root.AddComponent<ArenaRenderer>(); typeof(ArenaRenderer).GetMethod("Initialize", flags).Invoke(renderer, null);
                renderer.StrengthBodyVisual = true;
                var state = new ArenaState { phase = "running" }; var me = new SnakeState { id = "you", alive = true };
                me.segments.Add(new Point(0, 0)); state.snakes.Add(me);
                var sprites = (System.Collections.Generic.Dictionary<string, SpriteRenderer>)typeof(ArenaRenderer).GetField("characters", flags).GetValue(renderer);
                var heads = (System.Collections.Generic.Dictionary<string, SpriteRenderer>)typeof(ArenaRenderer).GetField("referenceHeads", flags).GetValue(renderer);
                var clock = (ArenaVisualClock)typeof(ArenaRenderer).GetField("visualClock", flags).GetValue(renderer);
                var tidal = SkinVisual.Sprite(24);
                Require(tidal != null && SkinCatalog.Get(24).Id == "tidal", "original tidal sprite failed to load");
                avatar.Skin = 24; renderer.SelectedSkin = 24; renderer.Draw(state, "you");
                Require(avatarBody.enabled && avatarBody.sprite == tidal && sprites["you"].sprite == tidal,
                    "new original character did not appear in both home and arena");
                var jade = SkinVisual.Sprite(SkinCatalog.JadeSerpentIndex);
                var jadeImporter = AssetImporter.GetAtPath("Assets/Resources/Characters/jade-serpent.png") as TextureImporter;
                Require(jade != null && jadeImporter != null && jadeImporter.maxTextureSize == 512 && !jadeImporter.mipmapEnabled,
                    "jade snake artwork missing or texture size unbounded");
                avatar.Skin = SkinCatalog.JadeSerpentIndex; renderer.SelectedSkin = SkinCatalog.JadeSerpentIndex;
                renderer.ReducedEffects = true; me.angle = 0; renderer.Draw(state, "you");
                Require(avatarBody.sprite == jade && sprites["you"].sprite == jade, "jade snake missing from home or arena");
                Color jadeColor = renderer.TrailColor(me, "you");
                Require(jadeColor == new Color(.06f, .62f, .43f), "jade body color does not match the head palette");
                var materials = (Material[])typeof(ArenaRenderer).GetField("bodyMaterials", flags).GetValue(renderer);
                Require(Mathf.Abs(materials[10].GetFloat("_Glossiness") - .32f) < .001f &&
                    Mathf.Abs(materials[0].GetFloat("_Glossiness") - .55f) < .001f, "jade finish leaked to the original character");
                renderer.SelectedSkin = 0;
                Require(renderer.TrailColor(me, "you") == new Color(.24f, .65f, .32f) &&
                    Mathf.Abs(materials[11].GetFloat("_Glossiness") - .25f) < .001f &&
                    Mathf.Abs(materials[11].GetFloat("_Metallic") - .08f) < .001f,
                    "lanlight body and trail did not use their softer shared palette");
                var paletteIndex = typeof(ArenaRenderer).GetMethod("PaletteIndex", flags);
                Require((int)paletteIndex.Invoke(renderer, new object[] { me, "you", 0, false }) == 0,
                    "character material leaked to the fallback body");
                renderer.SelectedSkin = SkinCatalog.JadeSerpentIndex;
                var view = (Camera)typeof(ArenaRenderer).GetField("view", flags).GetValue(renderer);
                Require(Quaternion.Angle(sprites["you"].transform.rotation, view.transform.rotation * Quaternion.Euler(0, 0, -90)) < .01f,
                    "jade head did not face its movement direction");
                me.angle = Mathf.PI / 2; renderer.Draw(state, "you");
                Require(Quaternion.Angle(sprites["you"].transform.rotation, view.transform.rotation) < .01f,
                    "jade head did not rotate with a changed direction");
                renderer.ReducedEffects = false; avatar.Skin = 24; renderer.SelectedSkin = 24; renderer.Draw(state, "you");
                Require(sprites["you"].sprite == tidal, "jade artwork leaked to another skin");
                Require(renderer.TrailColor(me, "you") == ArenaRenderer.Palette[5], "switching skins retained jade body color");
                avatar.Visible = true; avatar.ReducedEffects = true;
                typeof(HomeAvatar).GetMethod("Update", flags).Invoke(avatar, null);
                Require(avatarBody.transform.localScale == Vector3.one, "reduced home mode retained original idle motion");
                avatar.ReducedEffects = false;
                OriginalIdleMotion.TrySample(24, Time.unscaledTime, false, out var homePose);
                typeof(HomeAvatar).GetMethod("Update", flags).Invoke(avatar, null);
                Require(Mathf.Abs(avatarBody.transform.localScale.x - homePose.ScaleX) < .005f &&
                    Mathf.Abs(avatarBody.transform.localScale.y - homePose.ScaleY) < .005f, "original idle pose was not applied at home");
                for (int i = 0; i < ids.Length; i++) if (available[i])
                {
                    avatar.Skin = ids[i]; renderer.SelectedSkin = ids[i]; renderer.Draw(state, "you");
                    Require(avatarBody.sprite == bodies[i] && avatarHead.sprite == headSprites[i] && avatarHead.enabled &&
                        Mathf.Abs(avatarHead.transform.parent.localPosition.y - necks[i]) < .001f, "home reference layers or pivot incorrect: " + names[i]);
                    Require(sprites["you"].sprite == bodies[i] && heads["you"].sprite == headSprites[i] && heads["you"].enabled &&
                        heads["you"].sortingOrder > sprites["you"].sortingOrder && Mathf.Abs(heads["you"].transform.parent.localPosition.y - necks[i]) < .001f,
                        "arena reference layers or pivot incorrect: " + names[i]);
                    clock.Advance(.5f, false); renderer.Draw(state, "you"); var animated = heads["you"].transform.parent.localRotation;
                    Require(animated != Quaternion.identity, "reference head did not move independently");
                    renderer.MotionPaused = true; clock.Advance(1f, true); renderer.Draw(state, "you");
                    Require(heads["you"].transform.parent.localRotation == animated, "reference head did not freeze while paused");
                    renderer.MotionPaused = false; renderer.ReducedEffects = true; renderer.Draw(state, "you");
                    Require(heads["you"].transform.parent.localRotation == Quaternion.identity, "reduced effects did not stop head motion");
                    renderer.ReducedEffects = false;
                }
                if (available[0] && available[1]) Require(bodies[0] != bodies[1] && headSprites[0] != headSprites[1] && necks[0] != necks[1], "reference identities shared layers or pivot");
                if (available[0] || available[1])
                {
                    avatar.Skin = 0; renderer.SelectedSkin = 0; renderer.Draw(state, "you");
                    Require(!avatarHead.enabled && !heads["you"].enabled && heads["you"].sprite == null, "reference head leaked to another skin");
                    int chosen = available[1] ? 1 : 0; renderer.SelectedSkin = ids[chosen]; renderer.Draw(state, "you");
                    me.alive = false; renderer.Draw(state, "you");
                    Require(heads["you"].enabled && heads["you"].color.a == sprites["you"].color.a, "reference head missed elimination transition");
                }
                Debug.Log("PASS Unity reference layers, identity switching and fallback");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestStrengthPracticeFirstRun()
        {
            const string key = "snake.v033.strengthPracticeTutorial", hintKey = "snake.v031.tutorialHints", viewKey = "snake.v034.viewPreference";
            bool hadKey = PlayerPrefs.HasKey(key), hadHintKey = PlayerPrefs.HasKey(hintKey), hadViewKey = PlayerPrefs.HasKey(viewKey);
            int original = PlayerPrefs.GetInt(key, 0), originalHint = PlayerPrefs.GetInt(hintKey, 1), originalView = PlayerPrefs.GetInt(viewKey, 0);
            var root = new GameObject("Strength practice progression regression");
            try
            {
                PlayerPrefs.DeleteKey(key); PlayerPrefs.SetInt(viewKey, 99);
                var app = root.AddComponent<SnakeGameApp>();
                var api = root.AddComponent<GameApiClient>();
                api.Configure(new GameConfiguration { experimentalFixedPve = true, experimentalStrengthPve = true,
                    apiUrl = "", serverUrl = "", allowDevLogin = false });
                var renderer = root.AddComponent<ArenaRenderer>();
                var connection = root.AddComponent<RoomConnection>();
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var type = typeof(SnakeGameApp);
                FieldInfo Field(string name) => type.GetField(name, flags) ?? throw new Exception("Missing field: " + name);
                void Call(string name, params object[] args) => type.GetMethod(name, flags).Invoke(app, args);
                Field("api").SetValue(app, api); Field("arenaRenderer").SetValue(app, renderer); Field("connection").SetValue(app, connection);
                Call("LoadPreferences"); Call("StartMain");
                Require((int)Field("viewPreference").GetValue(app) == 0, "invalid view preference did not fall back to default");
                Call("CycleViewPreference"); Call("LoadPreferences");
                Require((int)Field("viewPreference").GetValue(app) == 1 && PlayerPrefs.GetInt(viewKey) == 1,
                    "view preference did not persist across reload");
                var world = (PveFixedWorld)Field("fixedPve").GetValue(app);
                var practice = (PlayerProgress)Field("practiceProfile").GetValue(app);
                Require((bool)Field("firstRun").GetValue(app) && world.RenderState().remaining == 60, "first strength match was not a tutorial");
                bool IntroVisible() => (bool)type.GetMethod("StrengthIntroVisible", flags).Invoke(app, null);
                var protection = (StrengthProtectionNotice)Field("strengthProtectionNotice").GetValue(app);
                string ProtectionText(bool suspended = false) => protection.Text(world, (ArenaState)Field("state").GetValue(app), "you", suspended);
                Field("tutorialHints").SetValue(app, true);
                Require(IntroVisible(), "first strength match did not show the enabled tutorial");
                Call("SetTutorialHints", false); Call("LoadPreferences");
                Require(!(bool)Field("tutorialHints").GetValue(app) && !IntroVisible() && ProtectionText().Contains("不能与对手互吃"),
                    "strength tutorial preference or essential protection cue was wrong");
                Call("SetTutorialHints", true);
                Field("paused").SetValue(app, true); Require(!IntroVisible() && ProtectionText(true) == "", "strength cue remained visible while paused");
                Field("paused").SetValue(app, false); Require(IntroVisible(), "strength tutorial did not return after resuming");
                Field("controlActions").SetValue(app, 1); // Simulate an intentional boost to start this countdown fixture.
                for (int i = 1; i < world.Fighters.Count; i++) world.Fighters[i].shieldTicks = 2000;
                for (int i = 0; i < 20; i++) Call("AdvanceFixedPve", .2f);
                Require(world.Tick == 80 && world.Fighters[0].shieldTicks == 0 && ProtectionText().Contains("保护结束"),
                    "actual fixed-step protection expiry did not reach the presentation cue");
                var projected = (ArenaState)Field("state").GetValue(app);
                projected.captureOwner = (string)Field("playerId").GetValue(app);
                projected.captureTick = projected.tick;
                Require(!IntroVisible(), "strength tutorial overlapped the player's capture notice");
                projected.captureTick = projected.tick - 12;
                Require(IntroVisible(), "strength tutorial did not return after the capture notice expired");
                projected.captureTick = -1;
                Field("controlActions").SetValue(app, 1); Call("RecordResult");
                Require(PlayerPrefs.GetInt(key, 0) == 0, "unfinished match completed the tutorial");
                Call("StartMain"); world = (PveFixedWorld)Field("fixedPve").GetValue(app);
                world.Fighters[0].alive = false; world.Step(0, false);
                Require(world.Finished, "fixture did not finish after player elimination");
                Call("RecordResult");
                Require(PlayerPrefs.GetInt(key, 0) == 0, "unattended match completed the tutorial");
                Call("StartMain"); world = (PveFixedWorld)Field("fixedPve").GetValue(app);
                world.Fighters[0].alive = false; world.Step(0, false);
                Require(world.Finished, "fixture did not finish after player elimination");
                Field("controlActions").SetValue(app, 1); Call("RecordResult");
                Require(PlayerPrefs.GetInt(key, 0) == 1 && !practice.tutorialComplete && practice.completedMatches == 0,
                    "completed strength practice changed other progression or did not persist locally");
                Call("LoadPreferences"); Call("StartMain");
                world = (PveFixedWorld)Field("fixedPve").GetValue(app);
                Require(!(bool)Field("firstRun").GetValue(app) && world.RenderState().remaining == 90,
                    "later strength match did not use normal duration after reload");
                Field("tutorialHints").SetValue(app, true);
                Require(!IntroVisible() && ProtectionText().Contains("保护 3 秒"),
                    "later match repeated the tutorial or lost its protection cue");
                api.Configure(new GameConfiguration { experimentalFixedPve = true, apiUrl = "", serverUrl = "", allowDevLogin = false });
                Call("StartMain");
                Require((bool)Field("firstRun").GetValue(app), "strength tutorial changed the separate fixed PvE tutorial");
                Debug.Log("PASS Unity strength practice remembers only completed active tutorials");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                if (hadKey) PlayerPrefs.SetInt(key, original); else PlayerPrefs.DeleteKey(key);
                if (hadHintKey) PlayerPrefs.SetInt(hintKey, originalHint); else PlayerPrefs.DeleteKey(hintKey);
                if (hadViewKey) PlayerPrefs.SetInt(viewKey, originalView); else PlayerPrefs.DeleteKey(viewKey);
                PlayerPrefs.Save();
            }
        }

        private static void TestMusicDucking()
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            string[] keys = { "snake.v3.music", "snake.v3.musicVolume", "snake.v3.sound", "snake.v3.effectsVolume" };
            var existed = new bool[keys.Length]; var saved = new int[keys.Length];
            for (int i = 0; i < keys.Length; i++) { existed[i] = PlayerPrefs.HasKey(keys[i]); saved[i] = PlayerPrefs.GetInt(keys[i], 0); }
            var root = new GameObject("Music ducking regression");
            try
            {
                var feedback = root.AddComponent<ArenaFeedback>();
                feedback.MusicEnabled = true; feedback.MusicVolume = 100; feedback.Enabled = true; feedback.EffectsVolume = 100;
                var type = typeof(ArenaFeedback); type.GetMethod("Initialize", flags).Invoke(feedback, null);
                var music = (AudioSource)type.GetField("musicOutput", flags).GetValue(feedback);
                var transition = (MusicTransition)type.GetField("musicTransition", flags).GetValue(feedback);
                var ducking = (MusicDucking)type.GetField("musicDucking", flags).GetValue(feedback);
                var clip = (AudioClip)type.GetField("strengthDamage", flags).GetValue(feedback);
                Require(clip != null, "damage audio fixture missing");
                music.clip = clip; transition.Advance(true, 0); transition.Advance(true, .1f); transition.Advance(true, .1f);
                int sounds = 0; type.GetField("soundPlayerOverride", flags).SetValue(feedback, new Action<AudioClip>(_ => sounds++));
                var play = type.GetMethod("PlayEffect", flags);
                play.Invoke(feedback, new object[] { clip, false });
                Require(sounds == 1 && ducking.Gain == 1f, "ordinary effects ducked music");
                play.Invoke(feedback, new object[] { clip, true });
                Require(sounds == 2 && Mathf.Abs(ducking.Gain - .62f) < .001f && Mathf.Abs(music.volume - .155f) < .001f, "audible important cue did not attenuate music");
                feedback.MusicVolume = 40; Require(Mathf.Abs(music.volume - .062f) < .001f, "volume setting bypassed current ducking gain");
                feedback.EffectsVolume = 0; Require(ducking.Gain == 1f && Mathf.Abs(music.volume - .1f) < .001f, "muting effects did not restore music");
                play.Invoke(feedback, new object[] { clip, true }); Require(ducking.Gain == 1f, "silent effects ducked music");
                feedback.EffectsVolume = 100; feedback.MusicVolume = 0;
                play.Invoke(feedback, new object[] { clip, true }); Require(ducking.Gain == 1f, "muted music acquired stale ducking");
                feedback.MusicVolume = 100; play.Invoke(feedback, new object[] { null, true }); Require(ducking.Gain == 1f, "missing cue ducked music");
                type.GetField("soundPlayerOverride", flags).SetValue(feedback, new Action<AudioClip>(_ => throw new Exception("audio failure")));
                play.Invoke(feedback, new object[] { clip, true }); Require(ducking.Gain == 1f, "failed cue ducked music");
                type.GetField("soundPlayerOverride", flags).SetValue(feedback, new Action<AudioClip>(_ => sounds++));
                play.Invoke(feedback, new object[] { clip, true }); feedback.SuspendAudio();
                Require(ducking.Gain == 1f, "suspended music retained stale ducking");
                play.Invoke(feedback, new object[] { clip, true }); feedback.Enabled = false;
                Require(ducking.Gain == 1f && Mathf.Abs(music.volume - .25f) < .001f, "disabling effects did not restore music");
                feedback.Enabled = true;
                AudioClip last = null; type.GetField("soundPlayerOverride", flags).SetValue(feedback, new Action<AudioClip>(value => last = value));
                var world = new PveFixedWorld(1, false, null, true, localAdvantage: true, localOpeningFood: true,
                    localOpeningEncounter: true, localRecoverySupply: true, localSafeRecovery: true, localAlignedStart: true,
                    localCappedStart: true, localStableBlocked: true, localRecoveryPriority: true, localSqueezeEscape: true,
                    localMultiBite: true, localHeadTieAfterBite: true, localOpeningBoost: true, localFreeBoost: true,
                    localOpeningDefense: true, localOpeningFruit: true, localBiteGuard: true);
                var actors = (PveFixedFighter[])world.Fighters;
                actors[0] = new PveFixedFighter("you", new PveFixedMotion(0, 0, 0, 16));
                actors[1] = new PveFixedFighter("bot-1", new PveFixedMotion(-4500, 400, 16384, 80));
                actors[2] = new PveFixedFighter("bot-2", new PveFixedMotion(-11700, -400, 49152, 80));
                for (int i = 3; i < actors.Length; i++) actors[i].alive = false;
                typeof(PveFixedWorld).GetProperty("LastBiteGuardAwardTick").GetSetMethod(true).Invoke(world, new object[] { 0 });
                typeof(PveFixedWorld).GetProperty("BiteGuardUntilTick").GetSetMethod(true).Invoke(world, new object[] { 60 });
                feedback.Observe(world.RenderState(), "you", world); world.Step(0, false, true); feedback.Observe(world.RenderState(), "you", world);
                Require(world.LastPlayerDamageCount == 2 && last == clip && Mathf.Abs(ducking.Gain - .62f) < .001f,
                    "real guarded damage did not play damage cue and duck music");
                var loopWorld = new PveFixedWorld(3, false, null, strengthPreview: true);
                var setTick = typeof(PveFixedWorld).GetProperty("Tick").GetSetMethod(true);
                var loopTicks = (int[])typeof(PveFixedWorld).GetField("strengthLoopTicks", flags).GetValue(loopWorld);
                feedback.SuspendAudio(); setTick.Invoke(loopWorld, new object[] { 10 });
                feedback.Observe(loopWorld.RenderState(), "you", loopWorld);
                setTick.Invoke(loopWorld, new object[] { 12 }); loopTicks[0] = 79;
                var loopState = loopWorld.RenderState(); loopState.captureOwner = "bot-1"; loopState.captureTick = 12;
                last = null; feedback.Observe(loopState, "you", loopWorld);
                Require(last == (AudioClip)type.GetField("capture", flags).GetValue(feedback), "opponent event hid player loop sound");
                last = null; feedback.Observe(loopState, "you", loopWorld); Require(last == null, "loop sound repeated without a new tick");
                feedback.SuspendAudio(); setTick.Invoke(loopWorld, new object[] { 13 }); loopTicks[0] = 78;
                feedback.RebaselineAfterSuspend(loopWorld.RenderState(), "you");
                setTick.Invoke(loopWorld, new object[] { 14 }); loopTicks[0] = 77;
                feedback.Observe(loopWorld.RenderState(), "you", loopWorld);
                Require(last == null, "old loop sound replayed after suspension");
                feedback.SuspendAudio(); last = null;
                var timer = new ArenaState { tick = 1, phase = "running", remaining = 3.1f };
                var player = new SnakeState { id = "you" }; player.segments.Add(new Point()); timer.snakes.Add(player);
                feedback.Observe(timer, "you");
                timer.tick++; timer.remaining = 3; feedback.Observe(timer, "you");
                var countdownClip = (AudioClip)type.GetField("countdown", flags).GetValue(feedback);
                Require(countdownClip != null && last == countdownClip, "last-three-second boundary did not play countdown");
                last = null; feedback.Observe(timer, "you"); Require(last == null, "unchanged countdown repeated");
                timer.tick++; timer.remaining = 2; player.kills++; feedback.Observe(timer, "you");
                Require(last == (AudioClip)type.GetField("elimination", flags).GetValue(feedback), "countdown overrode elimination");
                feedback.Enabled = false; last = null; timer.tick++; timer.remaining = 1; feedback.Observe(timer, "you");
                feedback.Enabled = true; feedback.Observe(timer, "you"); Require(last == null, "muted countdown replayed on enable");
                feedback.SuspendAudio(); timer.tick++; timer.remaining = .5f; feedback.RebaselineAfterSuspend(timer, "you");
                Require(last == null, "countdown replayed after suspension");
                timer.phase = "ended"; timer.tick++; timer.remaining = 0; feedback.Observe(timer, "you");
                Require(last == (AudioClip)type.GetField("finish", flags).GetValue(feedback), "countdown overrode finish");
                Debug.Log("PASS Unity countdown sound respects actual timer, combat priority and mute");
                Debug.Log("PASS Unity important sound cues briefly duck music and respect independent preferences");
            }
            finally
            {
                for (int i = 0; i < keys.Length; i++) if (existed[i]) PlayerPrefs.SetInt(keys[i], saved[i]); else PlayerPrefs.DeleteKey(keys[i]);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void TestMusicLoadRecovery()
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            int previous = PlayerPrefs.GetInt("snake.v3.music", 1);
            var root = new GameObject("Music load recovery");
            try
            {
                PlayerPrefs.SetInt("snake.v3.music", 1);
                var feedback = root.AddComponent<ArenaFeedback>();
                typeof(ArenaFeedback).GetMethod("Initialize", flags).Invoke(feedback, null);
                var loader = typeof(ArenaFeedback).GetField("musicClipLoaderOverride", flags);
                var home = (MusicLoadRetry)typeof(ArenaFeedback).GetField("homeRetry", flags).GetValue(feedback);
                var battle = (MusicLoadRetry)typeof(ArenaFeedback).GetField("battleRetry", flags).GetValue(feedback);
                int homeCalls = 0, battleCalls = 0;
                loader.SetValue(feedback, new Func<bool, AudioClip>(isBattle => {
                    if (isBattle) { battleCalls++; throw new Exception("persistent failure"); }
                    if (++homeCalls == 1) throw new Exception("transient failure");
                    return Resources.Load<AudioClip>("Music/Home");
                }));
                void Update(bool isBattle, bool focused = true, bool paused = false) => feedback.UpdateMusic(isBattle, focused, paused, false, true);
                void Elapse(MusicLoadRetry retry) { for (int i = 0; i < 21; i++) retry.Advance(.1f); }
                Update(false); Require(homeCalls == 1, "initial music failure not exercised");
                for (int i = 0; i < 10; i++) Update(false);
                Require(homeCalls == 1, "failed music retried every frame");
                Update(false, false); Update(false, true, true);
                Require(homeCalls == 1 && !home.Ready, "background or pause consumed retry");
                Elapse(home); Update(false);
                var loaded = typeof(ArenaFeedback).GetField("homeMusic", flags).GetValue(feedback) as AudioClip;
                Require(homeCalls == 2 && loaded != null, "transient failure did not recover loaded music");
                Update(true); Require(battleCalls == 1, "independent battle attempt was not made");
                for (int n = 0; n < 2; n++) { Elapse(battle); Update(true); }
                Require(battleCalls == 3, "persistent failure retry limit not reached");
                Elapse(battle); Update(true); Require(battleCalls == 3, "persistent failure exceeded retry limit");
                Update(false); Update(true); Require(battleCalls == 4, "returning to a scene did not restore its retry budget");
                feedback.MusicEnabled = false; Update(true); feedback.MusicEnabled = true; Update(true);
                Require(battleCalls == 5, "re-enabling music did not restore retry budget");
                feedback.MusicEnabled = false; feedback.MusicEnabled = true; Update(true);
                Require(battleCalls == 6, "same-frame music toggle did not restore retry budget");
                Debug.Log("PASS Unity music recovers transient errors with bounded independent retries");
            }
            finally { PlayerPrefs.SetInt("snake.v3.music", previous); UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestIncomingFriendChallenge()
        {
            var incoming = new IncomingFriendChallenge();
            Require(!incoming.Pending, "empty incoming challenge is pending");
            incoming.Offer("");
            incoming.Offer(null);
            incoming.Offer(new string('x', 257));
            Require(!incoming.Pending && !incoming.Begin(0, out _, out _), "malformed or oversized challenge token was accepted");
            incoming.Offer(new string('x', 256));
            bool startedLongest = incoming.Begin(1, out string longest, out int longestVersion);
            Require(startedLongest && longest.Length == 256, "maximum-length challenge token was rejected");
            Require(incoming.Complete(longestVersion, false, 1) && !incoming.Pending, "accepted challenge token was not cleared");

            incoming.Offer("tok-a");
            bool startedFirst = incoming.Begin(10, out string first, out int firstVersion);
            Require(startedFirst && first == "tok-a", "fresh challenge token did not start");
            Require(!incoming.Begin(11, out _, out _), "in-flight challenge token started twice");
            incoming.Offer("tok-a");
            Require(!incoming.Complete(firstVersion + 1, false, 11), "stale callback cleared a newer challenge generation");
            Require(incoming.Complete(firstVersion, true, 12) && incoming.Pending,
                "retryable failure discarded the pending challenge");
            Require(!incoming.Begin(13, out _, out _), "retryable failure did not delay the next attempt");
            Require(incoming.Begin(14, out string retried, out int retryVersion) && retried == "tok-a",
                "challenge token did not retry once the backoff elapsed");
            incoming.Offer("tok-b");
            bool startedNewest = incoming.Begin(14, out string newest, out int newestVersion);
            Require(startedNewest && newest == "tok-b" && newestVersion != retryVersion,
                "newer incoming challenge did not supersede the old in-flight request");
            Require(!incoming.Complete(retryVersion, false, 15), "old in-flight callback completed after a newer challenge arrived");
            Require(incoming.Complete(newestVersion, false, 15) && !incoming.Pending,
                "newest challenge was not cleared after a final failure");
            Debug.Log("PASS Unity incoming friend challenge keeps newest token and retries after backoff");
        }

        private static void TestShareResultIsolation()
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var root = new GameObject("Share result isolation");
            var platformHook = typeof(GamePlatform).GetField("shareOverride", BindingFlags.Static | BindingFlags.NonPublic);
            var savedHook = platformHook.GetValue(null);
            try
            {
                var app = root.AddComponent<SnakeGameApp>(); var api = root.AddComponent<GameApiClient>();
                var type = typeof(SnakeGameApp);
                FieldInfo Field(string name) => type.GetField(name, flags) ?? throw new Exception("Missing field: " + name);
                typeof(GameApiClient).GetProperty("Profile").SetValue(api, new PlayerProgress { playerId = "you" });
                typeof(GameApiClient).GetField("session", flags).SetValue(api, "session");
                typeof(GameApiClient).GetField("reachable", flags).SetValue(api, true);
                Field("api").SetValue(app, api); Field("inGame").SetValue(app, true); Field("verifiedDaily").SetValue(app, true);
                Field("activeRun").SetValue(app, new ApiReply { runId = "run-1" });
                Field("verifiedShareToken").SetValue(app, "signed-token"); Field("state").SetValue(app, new ArenaState { phase = "ended" });
                Field("resultNote").SetValue(app, "成绩已验证 · 奖励 35");
                var callbacks = new System.Collections.Generic.List<Action<string>>();
                platformHook.SetValue(null, new Action<string, int, Action<string>>((token, score, callback) => callbacks.Add(callback)));
                var share = type.GetMethod("ShareCurrentChallenge", flags);
                share.Invoke(app, null); callbacks[0]("分享暂不可用");
                Require((string)Field("shareNotice").GetValue(app) == "分享暂不可用" && (string)Field("resultNote").GetValue(app) == "成绩已验证 · 奖励 35",
                    "share failure overwrote settlement details");
                share.Invoke(app, null); callbacks[1](""); callbacks[0]("已取消分享");
                Require((string)Field("shareNotice").GetValue(app) == "", "successful retry retained an old share error");
                share.Invoke(app, null); Field("state").SetValue(app, new ArenaState { phase = "ended" }); callbacks[2]("分享暂不可用");
                Require((string)Field("shareNotice").GetValue(app) == "", "late share callback changed another match");
                Debug.Log("PASS Unity share retries preserve settlement and ignore stale callbacks");
            }
            finally { platformHook.SetValue(null, savedHook); UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestShareFailureIsolation()
        {
            var run = typeof(GamePlatform).GetMethod("RunShare", BindingFlags.Static | BindingFlags.NonPublic);
            Require(run != null, "missing platform share wrapper");
            var messages = new System.Collections.Generic.List<string>();
            void Start(Action<Action, Action, Action> action) => run.Invoke(null, new object[] { action, new Action<string>(messages.Add) });
            Action late = null;
            Start((success, failure, cancel) => { late = success; throw new Exception("simulated SDK error"); });
            Require(messages.Count == 1 && messages[0] == "分享暂不可用", "SDK exception was not reported");
            late(); Require(messages.Count == 1, "late SDK callback completed share twice");
            messages.Clear(); Start((success, failure, cancel) => { success(); failure(); cancel(); });
            Require(messages.Count == 1 && messages[0] == "", "duplicate callbacks changed successful share");
            messages.Clear(); Start((success, failure, cancel) => cancel());
            Require(messages.Count == 1 && messages[0] == "已取消分享", "share cancellation not reported");
            messages.Clear(); Start((success, failure, cancel) => failure());
            Require(messages.Count == 1 && messages[0] == "分享暂不可用", "share failure not reported");
            Debug.Log("PASS Unity platform share handles SDK errors and duplicate callbacks");
        }

        private static void TestMusicPlaybackRecovery()
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            int previous = PlayerPrefs.GetInt("snake.v3.music", 1);
            var root = new GameObject("Music playback recovery");
            try
            {
                PlayerPrefs.SetInt("snake.v3.music", 1);
                var feedback = root.AddComponent<ArenaFeedback>();
                var type = typeof(ArenaFeedback);
                type.GetMethod("Initialize", flags).Invoke(feedback, null);
                var retry = (MusicLoadRetry)type.GetField("playbackRetry", flags).GetValue(feedback);
                var player = type.GetField("musicPlayerOverride", flags);
                int calls = 0;
                player.SetValue(feedback, new Action(() => { calls++; throw new Exception("simulated playback failure"); }));
                void Update(bool battle = false, bool focused = true) => feedback.UpdateMusic(battle, focused, false, false, true);
                void Elapse() { for (int i = 0; i < 21; i++) retry.Advance(.1f); }
                Update(); Require(calls == 1, "playback failure not exercised");
                for (int i = 0; i < 10; i++) Update();
                Update(false, false);
                Require(calls == 1 && !retry.Ready, "playback retried without delay or in background");
                for (int i = 0; i < 2; i++) { Elapse(); Update(); }
                Elapse(); Update(); Require(calls == 3, "playback exceeded retry limit");
                Update(true); Require(calls == 4, "scene change did not restore playback retry");
                feedback.MusicEnabled = false; feedback.MusicEnabled = true;
                player.SetValue(feedback, new Action(() => calls++));
                Update(true);
                Require(calls == 5 && !(bool)type.GetField("playbackFailed", flags).GetValue(feedback), "playback did not recover after enabling music");
                Debug.Log("PASS Unity music playback failures are isolated and retried with a limit");
            }
            finally { PlayerPrefs.SetInt("snake.v3.music", previous); UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestSoundEffectFailureIsolation()
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var root = new GameObject("Sound effect failure isolation");
            try
            {
                var feedback = root.AddComponent<ArenaFeedback>();
                var type = typeof(ArenaFeedback);
                int calls = 0;
                type.GetField("soundClipLoaderOverride", flags).SetValue(feedback,
                    new Func<string, float, float, float, AudioClip>((name, from, to, seconds) => {
                        calls++;
                        if (name == "Growth") throw new Exception("simulated unavailable clip");
                        if (name == "Rebound") return null;
                        return AudioClip.Create(name, 128, 1, 22050, false);
                    }));
                type.GetMethod("Initialize", flags).Invoke(feedback, null);
                Require(calls == 12 && (bool)type.GetField("initialized", flags).GetValue(feedback),
                    "a failed effect interrupted initialization or caused a retry loop");
                Require(type.GetField("growth", flags).GetValue(feedback) == null && type.GetField("rebound", flags).GetValue(feedback) == null &&
                    type.GetField("strengthBite", flags).GetValue(feedback) != null && type.GetField("strengthPickup", flags).GetValue(feedback) != null &&
                    type.GetField("musicOutput", flags).GetValue(feedback) != null, "failed effect suppressed another sound or music source");
                type.GetMethod("PlayEffect", flags).Invoke(feedback, new object[] { null, false });
                Debug.Log("PASS Unity failed sound effects do not interrupt other audio setup");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestStrengthViewVisibility()
        {
            var root = new GameObject("Strength view hide and resume");
            try
            {
                var renderer = root.AddComponent<ArenaRenderer>();
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(ArenaRenderer).GetMethod("Initialize", flags).Invoke(renderer, null);
                var camera = (Camera)typeof(ArenaRenderer).GetField("view", flags).GetValue(renderer);
                var adjusting = typeof(ArenaRenderer).GetField("adjustingPausedView", flags);
                var ready = typeof(ArenaRenderer).GetField("cameraReady", flags);
                var advanceZoom = typeof(ArenaRenderer).GetMethod("AdvanceCameraZoom", flags);
                var world = new PveFixedWorld(58, false, null, true, localAdvantage: true);
                var state = world.RenderState();
                renderer.StrengthBodyVisual = true; renderer.Visible = true;
                renderer.ViewPreference = 0; renderer.MotionPaused = true; renderer.Draw(state, "you");
                renderer.ViewPreference = 1; renderer.Draw(state, "you");
                Require((bool)adjusting.GetValue(renderer), "fixture did not start paused zoom");
                float target = GrowthView.CameraSize(state.snakes.Find(s => s.id == "you").segments.Count, false, 1);
                camera.orthographicSize = (camera.orthographicSize + target) * .5f;
                float intermediateZoom = camera.orthographicSize;
                camera.transform.position += new Vector3(5f, 0, 0);
                var before = camera.transform.position;
                renderer.Visible = false; renderer.Visible = true; renderer.Draw(state, "you");
                Require((bool)adjusting.GetValue(renderer), "hiding canceled an unfinished paused view change");
                Require(Vector3.Distance(before, camera.transform.position) < .001f, "paused camera jumped on visibility restoration");
                for (int i = 0; i < 120; i++) advanceZoom.Invoke(renderer, new object[] { target, false, .016f });
                Require(camera.orthographicSize > intermediateZoom && Mathf.Abs(camera.orthographicSize - target) < .011f && !(bool)adjusting.GetValue(renderer),
                    "paused zoom did not continue to the selected view");
                state.phase = "ended";
                renderer.Visible = false; renderer.Visible = true; renderer.Draw(state, "you");
                Require(Vector3.Distance(before, camera.transform.position) < .001f, "settlement visibility caused a paused camera jump");
                renderer.SetPreviewMode(true);
                Require(!(bool)ready.GetValue(renderer), "wardrobe target switch retained match camera");
                renderer.SetPreviewMode(false);
                var next = new PveFixedWorld(59, false, null, true, localAdvantage: true).RenderState();
                renderer.Draw(next, "you");
                Point head = next.snakes.Find(s => s.id == "you").segments[0];
                Require(Vector3.Distance(camera.transform.position, new Vector3(head.x, 29, head.y - 29f / Mathf.Tan(camera.transform.eulerAngles.x * Mathf.Deg2Rad))) < .001f &&
                    Mathf.Abs(camera.orthographicSize - GrowthView.CameraSize(next.snakes.Find(s => s.id == "you").segments.Count, false, 1)) < .01f,
                    "new strength match did not reset camera");
                renderer.StrengthBodyVisual = false;
                var legacyPaused = camera.transform.position;
                renderer.Draw(state, "you");
                Require(Vector3.Distance(camera.transform.position, legacyPaused) < .001f, "legacy paused camera behavior changed");
                renderer.StrengthBodyVisual = true; renderer.Draw(next, "you");
                renderer.Visible = false; renderer.Visible = true; renderer.StrengthBodyVisual = false;
                Require(!(bool)ready.GetValue(renderer), "hidden strength to legacy switch retained stale camera");
                Debug.Log("PASS Unity paused view survives hide and resets for new worlds");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestGrowthAndShrinkCamera()
        {
            var root = new GameObject("Growth and shrink camera regression");
            try
            {
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var renderer = root.AddComponent<ArenaRenderer>();
                var type = typeof(ArenaRenderer);
                type.GetMethod("Initialize", flags).Invoke(renderer, null);
                var view = (Camera)type.GetField("view", flags).GetValue(renderer);
                var advance = type.GetMethod("AdvanceCameraZoom", flags);
                var remove = typeof(PveFixedMotion).GetMethod("RemoveBodySegments", flags);
                renderer.StrengthBodyVisual = true; renderer.Visible = true; renderer.MotionPaused = false;
                // Each 16 ms frame may only move the zoom by a bounded fraction
                // of the remaining distance: growth and loss must never jump.
                void Settle(float target, bool outward)
                {
                    float start = view.orthographicSize, largest = 0f;
                    for (int i = 0; i < 120; i++)
                    {
                        float before = view.orthographicSize;
                        advance.Invoke(renderer, new object[] { target, false, .016f });
                        float step = view.orthographicSize - before;
                        Require(outward ? step >= -1e-4f : step <= 1e-4f, "camera zoom reversed direction");
                        Require(outward ? view.orthographicSize <= target + 1e-4f : view.orthographicSize >= target - 1e-4f,
                            "camera zoom overshot its target");
                        largest = Mathf.Max(largest, Mathf.Abs(step));
                    }
                    Require(largest > 0f && largest <= Mathf.Abs(target - start) * .12f,
                        "camera zoom stepped " + largest + " in one frame");
                }
                foreach (int preference in new[] { -1, 0, 1 })
                {
                    var world = new PveFixedWorld(58, false, null, true, localAdvantage: true);
                    var player = world.Fighters[0].motion;
                    renderer.ViewPreference = preference; renderer.Draw(world.RenderState(), "you");
                    float original = view.orthographicSize;
                    Require(Mathf.Abs(original - GrowthView.CameraSize(player.Length, false, preference)) < .01f, "initial growth camera was incorrect");
                    player.Grow(Arena.MaximumLength); renderer.Draw(world.RenderState(), "you");
                    Require(player.Length == Arena.MaximumLength, "growth fixture did not reach maximum length");
                    float expandedTarget = GrowthView.CameraSize(player.Length, false, preference);
                    Settle(expandedTarget, true);
                    Require(view.orthographicSize > original && Mathf.Abs(view.orthographicSize - expandedTarget) < .1f, "grown camera did not zoom out");
                    float expanded = view.orthographicSize;
                    remove.Invoke(player, new object[] { 1, Arena.MaximumLength }); renderer.Draw(world.RenderState(), "you");
                    Require(player.Length == PveFixedMotion.MinimumLength, "damage fixture did not shrink the body");
                    float reducedTarget = GrowthView.CameraSize(player.Length, false, preference);
                    Settle(reducedTarget, false);
                    Require(view.orthographicSize < expanded && Mathf.Abs(view.orthographicSize - reducedTarget) < .1f, "shrunk camera did not zoom back in");
                }
                Debug.Log("PASS Unity camera adapts to controlled growth and loss at all view preferences");
                // Acceptance item 1 also names the boost overlay and the camera
                // bounds. Confirm boosting zooms out relative to the same body,
                // the size grows monotonically with length, and every value
                // stays inside the documented 16..34 orthographic range.
                foreach (int preference in new[] { -1, 0, 1 })
                {
                    var shortBody = new PveFixedWorld(58, false, null, true, localAdvantage: true);
                    shortBody.Fighters[0].motion.Grow(-64);
                    int minLen = shortBody.Fighters[0].motion.Length;
                    Require(GrowthView.CameraSize(minLen, false, preference) >= 16f,
                        "camera size below floor for short body at preference " + preference);
                    Require(GrowthView.CameraSize(80, false, preference) < GrowthView.CameraSize(80, true, preference),
                        "boost did not zoom out at maximum length for preference " + preference);
                    Require(GrowthView.CameraSize(80, true, preference) <= 34f,
                        "boosted maximum exceeded the camera ceiling for preference " + preference);
                    float prev = 0f;
                    for (int length = 5; length <= 80; length += 5)
                    {
                        float size = GrowthView.CameraSize(length, false, preference);
                        Require(size >= prev && size >= 16f && size <= 34f, "camera size not monotonic/bounded at length " + length);
                        prev = size;
                    }
                }
                Debug.Log("PASS Unity camera boost overlay and bounds hold at every view preference");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestStrengthViewSimulationIsolation(bool currentRules)
        {
            // Exercise the client stepping path with exactly the same injected controls;
            // this is not a real-device touch test.
            const string tutorialKey = "snake.v033.strengthPracticeTutorial", viewKey = "snake.v034.viewPreference";
            bool hadTutorial = PlayerPrefs.HasKey(tutorialKey), hadView = PlayerPrefs.HasKey(viewKey);
            int oldTutorial = PlayerPrefs.GetInt(tutorialKey, 0), oldView = PlayerPrefs.GetInt(viewKey, 0);
            var roots = new GameObject[3]; var apps = new SnakeGameApp[3];
            var worlds = new PveFixedWorld[3]; var renderers = new ArenaRenderer[3];
            int seed = currentRules ? 5 : 58;
            var flags = BindingFlags.Instance | BindingFlags.NonPublic; var type = typeof(SnakeGameApp);
            FieldInfo Field(string name) => type.GetField(name, flags) ?? throw new Exception("Missing field: " + name);
            void Call(SnakeGameApp app, string name, params object[] args) => type.GetMethod(name, flags).Invoke(app, args);
            var rendererType = typeof(ArenaRenderer);
            var append = typeof(PveFixedWorld).GetMethod("AppendReplayDiagnostics", flags);
            string Diagnostic(PveFixedWorld world)
            {
                ulong hash = 14695981039346656037UL;
                Action<int> add = value => { unchecked { for (int i = 0; i < 4; i++) { hash ^= (byte)(value >> (i * 8)); hash *= 1099511628211UL; } } };
                append.Invoke(world, new object[] { add });
                add(world.Tick); add(world.Finished ? 1 : 0);
                add(world.LastPlayerAttackTick); add(world.LastPlayerAttackCount); add(world.LastPlayerDamageTick); add(world.LastPlayerDamageCount);
                add(world.LastPlayerBlockedTick); add(world.LastPlayerHeadTieTick); add(world.PlayerSegmentsEaten); add(world.PlayerSegmentsLostToBites);
                foreach (var fighter in world.Fighters)
                {
                    add(fighter.alive ? 1 : 0); add(fighter.shieldTicks); add(fighter.kills); add(fighter.motion.Angle); add(fighter.motion.Length);
                    add(fighter.motion.ReboundTicks); add(fighter.motion.ReboundCooldown); add(fighter.motion.Boosting ? 1 : 0);
                    add(world.StrengthBuffTicks(fighter.id)); add(world.StrengthLoopTicks(fighter.id));
                    world.TryGetStrengthLevelProgress(fighter.id, out int level, out int xp, out int required); add(level); add(xp); add(required);
                    foreach (var part in fighter.motion.Segments) { add(part.x); add(part.y); }
                }
                foreach (var fruit in world.Fruit) { add(fruit.position.x); add(fruit.position.y); add(fruit.color); }
                return hash.ToString("x16") + (world.Finished ? ":" + StrengthStateDigest.Compute(world) : "");
            }
            try
            {
                PlayerPrefs.SetInt(tutorialKey, 1);
                float[] zoom = new float[3];
                for (int i = 0; i < 3; i++)
                {
                    roots[i] = new GameObject("View simulation isolation " + i);
                    apps[i] = roots[i].AddComponent<SnakeGameApp>();
                    var api = roots[i].AddComponent<GameApiClient>();
                    api.Configure(new GameConfiguration { experimentalFixedPve = true, experimentalStrengthPve = true, apiUrl = "", serverUrl = "", allowDevLogin = false });
                    renderers[i] = roots[i].AddComponent<ArenaRenderer>();
                    Field("api").SetValue(apps[i], api); Field("arenaRenderer").SetValue(apps[i], renderers[i]);
                    Field("connection").SetValue(apps[i], roots[i].AddComponent<RoomConnection>());
                    Field("feedback").SetValue(apps[i], roots[i].AddComponent<ArenaFeedback>());
                    Call(apps[i], "LoadPreferences"); Call(apps[i], "StartMain");
                    worlds[i] = new PveFixedWorld(seed, false, null, strengthPreview: true, localAdvantage: true,
                        localOpeningFood: true, localOpeningEncounter: true, localRecoverySupply: true, localSafeRecovery: true,
                        localAlignedStart: true, localCappedStart: true, localStableBlocked: true,
                        localRecoveryPriority: currentRules, localSqueezeEscape: currentRules, localMultiBite: currentRules,
                        localHeadTieAfterBite: currentRules, localOpeningBoost: currentRules, localFreeBoost: currentRules,
                        localOpeningDefense: currentRules, localOpeningFruit: currentRules);
                    Field("fixedPve").SetValue(apps[i], worlds[i]); Field("state").SetValue(apps[i], worlds[i].RenderState());
                    Field("viewPreference").SetValue(apps[i], i - 1);
                    rendererType.GetMethod("Initialize", flags).Invoke(renderers[i], null);
                    Field("paused").SetValue(apps[i], true); Call(apps[i], "Update");
                    Require(renderers[i].ViewPreference == i - 1 && renderers[i].StrengthBodyVisual, "client did not forward view setting to renderer");
                    Field("paused").SetValue(apps[i], false);
                    zoom[i] = ((Camera)rendererType.GetField("view", flags).GetValue(renderers[i])).orthographicSize;
                }
                Require(zoom[0] < zoom[1] && zoom[1] < zoom[2], "three view preferences did not change actual camera size");
                bool sawBoost = false, sawSteering = false, sawLeft = false, sawUp = false, sawStreak = false; int attacks = 0, damage = 0, blocks = 0;
                while (!worlds[0].Finished)
                {
                    int tick = worlds[0].Tick;
                    if (tick == 100)
                    {
                        for (int i = 0; i < 3; i++)
                        {
                            Field("paused").SetValue(apps[i], true); string before = Diagnostic(worlds[i]);
                            int previousView = (int)Field("viewPreference").GetValue(apps[i]);
                            Call(apps[i], "CycleViewPreference"); Call(apps[i], "Update");
                            Require(renderers[i].ViewPreference != previousView && renderers[i].ViewPreference == (int)Field("viewPreference").GetValue(apps[i]) && renderers[i].MotionPaused,
                                "paused view change did not reach the renderer");
                            Call(apps[i], "AdvanceFixedPve", .2f);
                            Require(worlds[i].Tick == tick && Diagnostic(worlds[i]) == before, "pause or view change advanced simulation");
                            Field("paused").SetValue(apps[i], false); renderers[i].MotionPaused = false;
                        }
                    }
                    var direction = tick % 200 < 100 ? new Point(-1, 0) : new Point(0, 1);
                    bool boost = tick % 120 >= 90;
                    for (int i = 0; i < 3; i++)
                    {
                        Require(!worlds[i].Finished && worlds[i].Tick == tick, "view runs ended at different ticks");
                        Field("direction").SetValue(apps[i], direction); Field("pointerBoost").SetValue(apps[i], boost); Field("hasSteered").SetValue(apps[i], true);
                        Call(apps[i], "AdvanceFixedPve", .05f);
                        Require(worlds[i].Tick == tick + 1, "client failed to advance one simulation step");
                    }
                    var inputs0 = (System.Collections.Generic.List<byte>)Field("runInputs").GetValue(apps[0]);
                    for (int i = 1; i < 3; i++)
                    {
                        var inputs = (System.Collections.Generic.List<byte>)Field("runInputs").GetValue(apps[i]);
                        Require(inputs.Count == inputs0.Count && inputs[inputs.Count - 1] == inputs0[inputs0.Count - 1] && inputs[inputs.Count - 2] == inputs0[inputs0.Count - 2], "view changed recorded controls");
                        Require(Diagnostic(worlds[i]) == Diagnostic(worlds[0]), "view changed simulation at tick " + worlds[0].Tick);
                    }
                    if (tick % 100 == 50)
                    {
                        for (int i = 0; i < 3; i++)
                        {
                            Field("paused").SetValue(apps[i], true); Call(apps[i], "Update");
                            Require(renderers[i].ViewPreference == (int)Field("viewPreference").GetValue(apps[i]), "client view stopped reaching renderer");
                            Field("paused").SetValue(apps[i], false);
                        }
                    }
                    sawBoost |= (inputs0[inputs0.Count - 1] & 1) != 0; sawSteering |= (inputs0[inputs0.Count - 1] & 2) != 0;
                    sawLeft |= inputs0[inputs0.Count - 2] == 128; sawUp |= inputs0[inputs0.Count - 2] == 64;
                    if (worlds[0].LastPlayerAttackTick == worlds[0].Tick) attacks++;
                    if (worlds[0].LastPlayerDamageTick == worlds[0].Tick) damage++;
                    if (worlds[0].LastPlayerBlockedTick == worlds[0].Tick) blocks++;
                    if (currentRules)
                    {
                        var streak = (StrengthBiteStreak)Field("biteStreak").GetValue(apps[0]);
                        int visible = streak.VisibleCount(worlds[0].Tick, worlds[0].LastPlayerAttackTick);
                        if (visible == 2) sawStreak = true;
                        if (worlds[0].Tick == 234)
                        {
                            Require(visible == 2, "fixture did not reach its real two-bite milestone");
                            Field("paused").SetValue(apps[0], true);
                            for (int pauseFrame = 0; pauseFrame < 20; pauseFrame++) Call(apps[0], "AdvanceFixedPve", .2f);
                            Require(worlds[0].Tick == 234 && streak.VisibleCount(234, worlds[0].LastPlayerAttackTick) == 2,
                                "paused streak expired or simulation advanced");
                            Field("paused").SetValue(apps[0], false);
                        }
                        if (worlds[0].LastPlayerDamageTick == worlds[0].Tick) Require(visible == 0, "actual damage did not clear bite streak");
                        for (int i = 1; i < 3; i++)
                            Require(((StrengthBiteStreak)Field("biteStreak").GetValue(apps[i])).VisibleCount(worlds[i].Tick, worlds[i].LastPlayerAttackTick) == visible,
                                "view setting changed streak presentation");
                    }
                }
                Require(worlds[0].Tick > 100 && sawBoost && sawSteering && sawLeft && sawUp && attacks + damage + blocks > 0,
                    "fixture missed pause, directions, boost or contact: " + worlds[0].Tick + "/" + sawBoost + "/" + sawSteering + "/" + sawLeft + "/" + sawUp + "/" + attacks + "/" + damage + "/" + blocks);
                Require(!currentRules || sawStreak, "current fixture missed a real two-bite streak");
                for (int i = 0; i < 3; i++)
                {
                    var inputs = (System.Collections.Generic.List<byte>)Field("runInputs").GetValue(apps[i]);
                    string rules = currentRules ? PveFixedRecording.LocalStrengthOpeningFruitRules : PveFixedRecording.LocalStrengthStableBlockedRules;
                    Require(PveFixedRecording.TryReplayLocalStrength(rules, seed, false, inputs.ToArray(), out var replay), "view recording could not replay " + rules);
                    Require(replay.Finished && Diagnostic(replay) == Diagnostic(worlds[i]), "view recording replay ended with a different state");
                }
                if (currentRules)
                {
                    Call(apps[0], "BeginFixedPve");
                    var resetStreak = (StrengthBiteStreak)Field("biteStreak").GetValue(apps[0]);
                    Require(resetStreak.VisibleCount(234, 234) == 0, "restarting carried over a prior streak");
                }
                Debug.Log("PASS Unity " + (currentRules ? "v16" : "v8") + " seed " + seed + " view settings preserve scripted client inputs, per-step state and replay through " + worlds[0].Tick + " ticks; attack/damage/block ticks=" + attacks + "/" + damage + "/" + blocks);
            }
            finally
            {
                foreach (var root in roots) if (root != null) UnityEngine.Object.DestroyImmediate(root);
                if (hadTutorial) PlayerPrefs.SetInt(tutorialKey, oldTutorial); else PlayerPrefs.DeleteKey(tutorialKey);
                if (hadView) PlayerPrefs.SetInt(viewKey, oldView); else PlayerPrefs.DeleteKey(viewKey);
                PlayerPrefs.Save();
            }
        }

        private static void TestOfflineCosmeticTrial()
        {
            const string key = "snake.v031.previewSkin";
            const string offlineKey = "snake.v034.offlineCosmeticSkin";
            bool hadKey = PlayerPrefs.HasKey(key); int original = PlayerPrefs.GetInt(key, 0);
            bool hadOfflineKey = PlayerPrefs.HasKey(offlineKey); int originalOffline = PlayerPrefs.GetInt(offlineKey, -1);
            string[] priorKeys = { "snake.v034.localGrowthXp", "snake.v034.localGrowthTutorial", "snake.v034.protectedBiteTutorial", "snake.v033.strengthPracticeTutorial" };
            bool[] priorExists = new bool[priorKeys.Length]; int[] priorValues = new int[priorKeys.Length];
            for (int i = 0; i < priorKeys.Length; i++) { priorExists[i] = PlayerPrefs.HasKey(priorKeys[i]); priorValues[i] = PlayerPrefs.GetInt(priorKeys[i], 0); }
            var root = new GameObject("Offline cosmetic trial regression");
            try
            {
                var app = root.AddComponent<SnakeGameApp>();
                var api = root.AddComponent<GameApiClient>();
                api.Configure(new GameConfiguration { apiUrl = "", serverUrl = "", allowDevLogin = false });
                var renderer = root.AddComponent<ArenaRenderer>(); var connection = root.AddComponent<RoomConnection>();
                var flags = BindingFlags.Instance | BindingFlags.NonPublic; var type = typeof(SnakeGameApp);
                FieldInfo Field(string name) => type.GetField(name, flags) ?? throw new Exception("Missing field: " + name);
                void Call(string name, params object[] args) => type.GetMethod(name, flags).Invoke(app, args);
                int Effective() => (int)type.GetProperty("EffectiveSkin", flags).GetValue(app);
                Field("api").SetValue(app, api); Field("arenaRenderer").SetValue(app, renderer); Field("connection").SetValue(app, connection);
                var practice = (PlayerProgress)Field("practiceProfile").GetValue(app);
                Field("localGrowthRead").SetValue(app, new Func<string, int, int>((key, fallback) => 0));
                PlayerPrefs.DeleteKey(offlineKey);
                foreach (string priorKey in priorKeys) PlayerPrefs.DeleteKey(priorKey);
                Call("LoadPreferences");
                Require(Effective() == 0 && !PlayerPrefs.HasKey(offlineKey) && practice.selectedSkin == 0,
                    "fresh offline default did not retain the character visual");
                PlayerPrefs.SetInt(offlineKey, SkinCatalog.JadeSerpentIndex); Call("LoadPreferences");
                Require(Effective() == SkinCatalog.JadeSerpentIndex, "saved jade choice was not preserved");
                Call("EquipPreviewSkin", 0); Call("LoadPreferences");
                Require(Effective() == 0 && PlayerPrefs.GetInt(offlineKey, -1) == 0, "explicit original choice was not preserved");
                PlayerPrefs.DeleteKey(offlineKey); PlayerPrefs.SetInt(priorKeys[0], 10); Call("LoadPreferences");
                Require(Effective() == 0 && !PlayerPrefs.HasKey(offlineKey), "existing player without a skin choice was migrated");
                PlayerPrefs.DeleteKey(priorKeys[0]);
                Call("EquipPreviewSkin", 24);
                Require(Effective() == 24 && practice.selectedSkin == 0 && !practice.ownedSkins.Contains(24),
                    "offline cosmetic trial changed ownership or did not select the visual");
                Field("offlineVisualSkin").SetValue(app, -1); Call("LoadPreferences");
                Require(Effective() == 24 && !practice.ownedSkins.Contains(24), "offline cosmetic did not survive reload without ownership");
                Call("BeginDefaultStrengthPractice");
                var world = (PveFixedWorld)Field("fixedPve").GetValue(app);
                Require(renderer.SelectedSkin == 24 && world.LocalStrengthAdvantage && world.StrengthBasePower == 120 && world.StrengthHardness == 80 && practice.selectedSkin == 0,
                    "offline visual was not used in practice or changed strength");
                Call("BeginPve", new object[] { null });
                Require(renderer.SelectedSkin == 24 && practice.selectedSkin == 0 && !practice.ownedSkins.Contains(24),
                    "offline cosmetic trial affected legacy practice profile or was not shown");
                api.Configure(new GameConfiguration { apiUrl = "https://example.invalid", serverUrl = "", allowDevLogin = false });
                Require(Effective() == 0, "temporary offline visual leaked to configured account mode");
                Call("EquipPreviewSkin", 24);
                Require(Effective() == 0 && !practice.ownedSkins.Contains(24), "disconnected account mode allowed free selection");
                Call("LoadPreferences"); Require(Effective() == 0, "saved offline cosmetic leaked into configured account mode");
                api.Configure(new GameConfiguration { apiUrl = "", serverUrl = "", allowDevLogin = false });
                PlayerPrefs.SetInt(offlineKey, 4); Call("LoadPreferences");
                Require(Effective() == 0, "reference-only skin was restored as an offline cosmetic");
                PlayerPrefs.SetInt(offlineKey, int.MaxValue); Call("LoadPreferences");
                Require(Effective() == 0, "invalid saved cosmetic was restored");
                Call("EquipPreviewSkin", 24); Call("EquipPreviewSkin", 0); Call("LoadPreferences");
                Require(Effective() == 0 && PlayerPrefs.GetInt(offlineKey, -1) == 0, "restoring original cosmetic did not persist");
                Debug.Log("PASS Unity offline cosmetic trial is visual-only and isolated");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                if (hadKey) PlayerPrefs.SetInt(key, original); else PlayerPrefs.DeleteKey(key);
                if (hadOfflineKey) PlayerPrefs.SetInt(offlineKey, originalOffline); else PlayerPrefs.DeleteKey(offlineKey);
                for (int i = 0; i < priorKeys.Length; i++) { if (priorExists[i]) PlayerPrefs.SetInt(priorKeys[i], priorValues[i]); else PlayerPrefs.DeleteKey(priorKeys[i]); }
                PlayerPrefs.Save();
            }
        }

        private static void TestConnectedStrengthCosmeticTrial()
        {
            var root = new GameObject("Connected strength cosmetic trial regression");
            try
            {
                var app = root.AddComponent<SnakeGameApp>(); var api = root.AddComponent<GameApiClient>();
                api.Configure(new GameConfiguration { apiUrl = "https://example.invalid", serverUrl = "", allowDevLogin = false });
                var renderer = root.AddComponent<ArenaRenderer>(); var connection = root.AddComponent<RoomConnection>();
                var flags = BindingFlags.Instance | BindingFlags.NonPublic; var type = typeof(SnakeGameApp);
                FieldInfo Field(string name) => type.GetField(name, flags) ?? throw new Exception("Missing field: " + name);
                void Call(string name, params object[] args) => type.GetMethod(name, flags).Invoke(app, args);
                int Visual() => (int)type.GetProperty("StrengthPracticeVisualSkin", flags).GetValue(app);
                Field("api").SetValue(app, api); Field("arenaRenderer").SetValue(app, renderer); Field("connection").SetValue(app, connection);
                var account = new PlayerProgress { playerId = "cosmetic-account", coins = 123, experience = 200 };
                typeof(GameApiClient).GetProperty("Profile").SetValue(api, account);
                typeof(GameApiClient).GetField("session", flags).SetValue(api, "session");
                typeof(GameApiClient).GetField("reachable", flags).SetValue(api, true);
                Field("previewSkin").SetValue(app, 24); Call("TrialPreviewSkin");
                Require(Visual() == 24 && account.selectedSkin == 0 && !account.ownedSkins.Contains(24) && account.coins == 123 && account.experience == 200,
                    "connected cosmetic trial changed account or failed to select visual");
                Call("BeginDefaultStrengthPractice");
                var world = (PveFixedWorld)Field("fixedPve").GetValue(app);
                Require(renderer.SelectedSkin == 24 && world.LocalGrowthLevel > 0 &&
                    world.StrengthBasePower == StrengthLocalGrowth.BasePower(world.LocalGrowthLevel) && world.StrengthHardness == StrengthLocalGrowth.Hardness(world.LocalGrowthLevel),
                    "connected cosmetic trial did not render in strength practice or changed strength");
                Call("BeginPve", new object[] { null });
                Require(renderer.SelectedSkin == 0, "connected cosmetic trial leaked into legacy practice");
                typeof(GameApiClient).GetProperty("Profile").SetValue(api, new PlayerProgress { playerId = "different-account" });
                Require(Visual() == 0, "cosmetic trial leaked across accounts");
                typeof(GameApiClient).GetProperty("Profile").SetValue(api, account);
                Require(Visual() == 24, "same account lost session cosmetic trial");
                Call("TrialPreviewSkin");
                Require(Visual() == 0 && !account.ownedSkins.Contains(24), "ending trial did not restore account visual");
                Debug.Log("PASS Unity connected strength cosmetic trial is account-bound and visual-only");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestDefaultStrengthMain()
        {
            const string key = "snake.v033.strengthPracticeTutorial";
            bool hadKey = PlayerPrefs.HasKey(key); int original = PlayerPrefs.GetInt(key, 0);
            string[] growthKeys = { "snake.v034.localGrowthXp", "snake.v034.protectedBiteTutorial" };
            bool[] growthPresent = Array.ConvertAll(growthKeys, PlayerPrefs.HasKey);
            int[] growthSaved = Array.ConvertAll(growthKeys, k => PlayerPrefs.GetInt(k, 0));
            var root = new GameObject("Default strength main regression");
            try
            {
                PlayerPrefs.DeleteKey(key);
                foreach (string growthKey in growthKeys) PlayerPrefs.DeleteKey(growthKey);
                var app = root.AddComponent<SnakeGameApp>();
                var api = root.AddComponent<GameApiClient>();
                api.Configure(new GameConfiguration { apiUrl = "https://example.invalid", serverUrl = "", allowDevLogin = false });
                Require(api.Config.DefaultOfflineGrowth && api.Config.ProtectedBitePreview, "connected-capable default lost protected local growth");
                api.Config.experimentalBoostReserve = true;
                Require(!api.Config.BoostReservePreview, "configured account service enabled isolated boost candidate");
                api.Config.experimentalBoostReserve = false;
                var reserveConfig = new GameConfiguration { experimentalBoostReserve = true };
                Require(reserveConfig.BoostReservePreview, "offline boost candidate did not honor opt-in");
                reserveConfig.allowDevLogin = true; Require(!reserveConfig.BoostReservePreview, "boost candidate allowed dev login");
                reserveConfig.allowDevLogin = false; reserveConfig.experimentalFixedPve = true;
                Require(!reserveConfig.BoostReservePreview, "boost candidate combined with a different experiment");
                api.Config.experimentalAlignedOpening = true;
                Require(!api.Config.AlignedOpeningPreview, "configured account service enabled isolated aligned-opening candidate");
                api.Config.experimentalAlignedOpening = false;
                var alignedConfig = new GameConfiguration { experimentalAlignedOpening = true };
                Require(alignedConfig.AlignedOpeningPreview, "offline aligned-opening candidate did not honor opt-in");
                alignedConfig.allowDevLogin = true; Require(!alignedConfig.AlignedOpeningPreview, "aligned-opening candidate allowed dev login");
                alignedConfig.allowDevLogin = false; alignedConfig.experimentalFixedPve = true;
                Require(!alignedConfig.AlignedOpeningPreview, "aligned-opening candidate combined with a different experiment");
                var bothConfig = new GameConfiguration { experimentalAlignedOpening = true, experimentalBoostReserve = true };
                Require(!bothConfig.AlignedOpeningPreview && !bothConfig.BoostReservePreview, "two offline candidates were allowed at once");
                var renderer = root.AddComponent<ArenaRenderer>(); var connection = root.AddComponent<RoomConnection>();
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var type = typeof(SnakeGameApp);
                FieldInfo Field(string name) => type.GetField(name, flags) ?? throw new Exception("Missing field: " + name);
                void Call(string name, params object[] args) => type.GetMethod(name, flags).Invoke(app, args);
                Field("api").SetValue(app, api); Field("arenaRenderer").SetValue(app, renderer); Field("connection").SetValue(app, connection);
                var account = new PlayerProgress { playerId = "account", coins = 123, experience = 200, tutorialComplete = true };
                typeof(GameApiClient).GetProperty("Profile").SetValue(api, account);
                typeof(GameApiClient).GetField("session", flags).SetValue(api, "session");
                typeof(GameApiClient).GetField("reachable", flags).SetValue(api, true);
                string pending = PlayerPrefs.GetString("snake.v3.pending", "");
                Call("LoadPreferences"); Call("StartMain");
                var world = (PveFixedWorld)Field("fixedPve").GetValue(app);
                Require(world != null && world.StrengthPreview && world.LocalStrengthAdvantage && world.LocalOpeningFood && world.LocalOpeningEncounter && world.LocalRecoverySupply && world.LocalSafeRecovery && world.LocalAlignedStart && world.LocalCappedStart && world.LocalStableBlocked && world.LocalRecoveryPriority && world.LocalSqueezeEscape && world.LocalMultiBite && world.LocalHeadTieAfterBite && world.LocalOpeningBoost && world.LocalFreeBoost && world.LocalOpeningDefense && world.LocalOpeningFruit && world.RulesVersion == PveFixedRecording.LocalStrengthProtectedBiteRules && world.LocalMultiOpening && world.LocalProtectedBite && world.LocalGrowthLevel == 1 && Field("activeRun").GetValue(app) == null &&
                    (bool)Field("defaultStrengthPractice").GetValue(app), "default entry did not start local strength rules");
                Require((bool)Field("firstRun").GetValue(app) && world.RenderState().remaining == 60 && world.OpeningBoostRemaining == 300, "account tutorial changed local first run or opening boost");
                var tape = (System.Collections.Generic.List<byte>)Field("runInputs").GetValue(app);
                int initialX = world.Fighters[0].motion.X, initialY = world.Fighters[0].motion.Y;
                for (int i = 0; i < 100; i++) Call("AdvanceFixedPve", .2f);
                Require(world.Tick == 0 && tape.Count == 0 && world.Fighters[0].motion.X == initialX && world.Fighters[0].motion.Y == initialY &&
                    world.OpeningBoostRemaining == 300 && world.FreeBoostRemaining == 160,
                    "waiting for first input consumed movement, opening protection or recording time");
                Field("tutorialHints").SetValue(app, false);
                var waiting = type.GetProperty("WaitingForInitialControl", flags);
                Require(waiting != null && (bool)waiting.GetValue(app), "disabling tutorial hints removed the first-input gate");
                foreach (var lifecycle in new[] { "OnApplicationPause", "OnApplicationFocus", "OnPlatformVisibilityChanged" })
                {
                    var recent = (RecentHeadThreatNotice)Field("recentHeadThreat").GetValue(app);
                    recent.Observe(10, true, true);
                    bool hiddenValue = lifecycle == "OnApplicationPause";
                    Call(lifecycle, hiddenValue); Call("AdvanceFixedPve", .2f);
                    Call(lifecycle, !hiddenValue); Call("AdvanceFixedPve", .2f);
                    Require(!recent.Observe(11, false, true), lifecycle + " retained a pre-suspension threat notice");
                    Require(world.Tick == 0 && tape.Count == 0 && (bool)Field("paused").GetValue(app) && (bool)waiting.GetValue(app),
                        lifecycle + " advanced or dismissed the waiting first practice");
                    Field("paused").SetValue(app, false);
                }
                Field("hasSteered").SetValue(app, true); Field("direction").SetValue(app, new Point(-1, 0));
                Field("paused").SetValue(app, true); Call("AdvanceFixedPve", 1f);
                Require(world.Tick == 0 && tape.Count == 0 && !world.OpeningSteeringSeen && world.OpeningBoostRemaining == 300 && world.FreeBoostRemaining == 160, "pause consumed an opening window or boost time");
                var motion = world.Fighters[0].motion; int beforeX = motion.X, beforeY = motion.Y;
                Field("paused").SetValue(app, false); Call("AdvanceFixedPve", .05f);
                const int cappedLeftAngle = 65536 - 16384 - 1982;
                Require(world.Tick == 1 && tape.Count == 2 && tape[1] == 2 && world.OpeningSteeringSeen && world.OpeningTurnAssistUsed &&
                    motion.Angle == cappedLeftAngle && motion.X < beforeX && motion.Y < beforeY && world.OpeningBoostRemaining == 300,
                    "resumed steering did not record input and turn left with the bounded assist");
                Field("pointerBoost").SetValue(app, true); Call("AdvanceFixedPve", .05f);
                Require(world.Tick == 2 && tape.Count == 4 && tape[3] == 3 && motion.Angle == cappedLeftAngle - 1982 && world.FreeBoostRemaining == 159,
                    "boost, steering recording or one-time capped turn was wrong");
                // A browser tab can hitch for seconds without ever firing a pause (throttled
                // timers, a long GC, a stalled main thread). The simulation clamps the frame
                // delta to .2s, so one hitch must not fast forward the whole match.
                int ticksBeforeHitch = world.Tick;
                Field("paused").SetValue(app, false); Call("AdvanceFixedPve", 5f);
                Require(world.Tick - ticksBeforeHitch >= 1 && world.Tick - ticksBeforeHitch <= 5,
                    "a five second frame hitch advanced " + (world.Tick - ticksBeforeHitch) + " ticks instead of clamping the frame delta");
                Debug.Log("PASS Unity a five second frame hitch advances at most a clamped handful of ticks");
                world.Fighters[0].alive = false; world.Step(0, false); Field("controlActions").SetValue(app, 1); Call("RecordResult");
                Require(account.coins == 123 && account.experience == 200 && account.completedMatches == 0 &&
                    PlayerPrefs.GetString("snake.v3.pending", "") == pending && PlayerPrefs.GetInt(growthKeys[0], 0) == 5 && PlayerPrefs.GetInt(growthKeys[1], 0) == 1,
                    "default practice changed account or failed to retain local tutorial");
                Require(((string)Field("resultNote").GetValue(app)).Contains("不计账号奖励"), "practice reward status was unclear");
                Field("busy").SetValue(app, true); Call("RetryMatch");
                Require(ReferenceEquals(world, Field("fixedPve").GetValue(app)), "busy retry started a new match");
                // Losing the account service must not silently switch the local rules.
                typeof(GameApiClient).GetField("reachable", flags).SetValue(api, false);
                Field("busy").SetValue(app, false); Call("RetryMatch"); world = (PveFixedWorld)Field("fixedPve").GetValue(app);
                Require(world.StrengthPreview && world.LocalStrengthAdvantage && world.LocalOpeningFood && world.LocalOpeningEncounter && world.LocalRecoverySupply && world.LocalSafeRecovery && world.LocalAlignedStart && world.LocalCappedStart && world.LocalStableBlocked && world.LocalRecoveryPriority && world.LocalSqueezeEscape && world.LocalMultiBite && world.LocalHeadTieAfterBite && world.LocalOpeningBoost && world.LocalFreeBoost && world.LocalOpeningDefense && world.LocalOpeningFruit && world.FreeBoostRemaining == 160 && world.RulesVersion == PveFixedRecording.LocalStrengthProtectedBiteRules && world.LocalMultiOpening && world.LocalProtectedBite && world.LocalGrowthLevel == 1 && Field("activeRun").GetValue(app) == null && !(bool)Field("firstRun").GetValue(app) &&
                    world.RenderState().remaining == 90, "retry did not remain in local strength practice");
                Call("AdvanceFixedPve", 1f);
                Require(world.Tick == 0 && (bool)waiting.GetValue(app) && world.OpeningBoostRemaining == 300 && world.FreeBoostRemaining == 160,
                    "ordinary retry consumed the opening before intentional input");
                Field("hasSteered").SetValue(app, true); Field("direction").SetValue(app, new Point(0, 1));
                Call("AdvanceFixedPve", .05f);
                Require(world.Tick == 1 && world.OpeningSteeringSeen, "ordinary retry did not start on steering");
                Require(account.coins == 123 && account.experience == 200 && account.completedMatches == 0 &&
                    PlayerPrefs.GetString("snake.v3.pending", "") == pending, "local growth changed an account or queued a reward");
                typeof(GameApiClient).GetField("reachable", flags).SetValue(api, true);
                Call("BackToMenu"); Require(!(bool)Field("defaultStrengthPractice").GetValue(app), "main mode leaked after returning home");
                Field("localGrowthTutorialComplete").SetValue(app, false); Call("StartMain");
                world = (PveFixedWorld)Field("fixedPve").GetValue(app);
                Field("controlActions").SetValue(app, 1); Field("pointerBoost").SetValue(app, true);
                Call("AdvanceFixedPve", .05f);
                var boostTape = (System.Collections.Generic.List<byte>)Field("runInputs").GetValue(app);
                Require(world.Tick == 1 && boostTape.Count == 2 && boostTape[1] == 1 && world.FreeBoostRemaining == 159,
                    "intentional boost did not start the first practice or preserve recorded input");
                Call("BackToMenu");
                Debug.Log("PASS Unity default entry and retry use isolated strength rules");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                if (hadKey) PlayerPrefs.SetInt(key, original); else PlayerPrefs.DeleteKey(key);
                for (int i = 0; i < growthKeys.Length; i++)
                    if (growthPresent[i]) PlayerPrefs.SetInt(growthKeys[i], growthSaved[i]); else PlayerPrefs.DeleteKey(growthKeys[i]);
                PlayerPrefs.Save();
            }
        }

        private static void TestGuardComparisonFlow()
        {
            const string tutorial = "snake.v033.strengthPracticeTutorial", best16 = "snake.v3.bestBites.v16", best17 = "snake.v3.bestBites.v17";
            string[] keys = { tutorial, best16, best17 };
            bool[] present = Array.ConvertAll(keys, PlayerPrefs.HasKey);
            int[] saved = Array.ConvertAll(keys, key => PlayerPrefs.GetInt(key, 0));
            var root = new GameObject("Guard comparison regression");
            try
            {
                foreach (var key in keys) PlayerPrefs.DeleteKey(key);
                var config = new GameConfiguration { experimentalGuardComparison = true };
                Require(config.GuardComparisonPreview, "isolated comparison was not available");
                config.apiUrl = "https://example.invalid"; Require(!config.GuardComparisonPreview, "comparison allowed account backend");
                config.apiUrl = ""; config.allowDevLogin = true; Require(!config.GuardComparisonPreview, "comparison allowed development login");
                config.allowDevLogin = false; config.experimentalLocalStrengthPveV17 = true;
                Require(!config.GuardComparisonPreview, "comparison allowed a server experiment flag");
                config.experimentalLocalStrengthPveV17 = false;
                var app = root.AddComponent<SnakeGameApp>(); var api = root.AddComponent<GameApiClient>(); api.Configure(config);
                var flags = BindingFlags.Instance | BindingFlags.NonPublic; var type = typeof(SnakeGameApp);
                FieldInfo Field(string name) => type.GetField(name, flags) ?? throw new Exception("Missing field: " + name);
                void Call(string name, params object[] args) => type.GetMethod(name, flags).Invoke(app, args);
                string InitialWorld(PveFixedWorld world)
                {
                    var result = new System.Text.StringBuilder();
                    foreach (var actor in world.Fighters)
                    {
                        result.Append(actor.id).Append(':').Append(actor.motion.Angle).Append(':').Append(actor.shieldTicks).Append(';');
                        foreach (var part in actor.motion.Segments) result.Append(part.x).Append(',').Append(part.y).Append(';');
                    }
                    foreach (var item in world.Fruit) result.Append(item.position.x).Append(',').Append(item.position.y).Append(',').Append(item.color).Append(';');
                    return result.ToString();
                }
                Field("api").SetValue(app, api); Field("arenaRenderer").SetValue(app, root.AddComponent<ArenaRenderer>());
                Field("connection").SetValue(app, root.AddComponent<RoomConnection>());
                Call("LoadPreferences"); Call("StartMain");
                Require((string)Field("frontPage").GetValue(app) == "guard-comparison", "comparison chooser did not open");
                Call("BeginGuardComparison", 0);
                var a = (PveFixedWorld)Field("fixedPve").GetValue(app);
                Require(a.RulesVersion == PveFixedRecording.LocalStrengthOpeningFruitRules && !a.LocalBiteGuard && (bool)Field("firstRun").GetValue(app), "A did not start v16 first practice");
                string initialWorld = InitialWorld(a);
                int x = a.Fighters[0].motion.X, y = a.Fighters[0].motion.Y;
                var fruit = a.Fruit[0].position;
                a.Fighters[0].alive = false; a.Step(0, false);
                typeof(PveFixedWorld).GetProperty("PlayerSegmentsEaten").SetValue(a, 7);
                typeof(PveFixedWorld).GetProperty("PlayerSegmentsLostToBites").SetValue(a, 3);
                Field("controlActions").SetValue(app, 1); Call("RecordResult");
                var results = (string[])Field("guardComparisonResults").GetValue(app);
                Require(!PlayerPrefs.HasKey(tutorial) && !PlayerPrefs.HasKey(best16) && !PlayerPrefs.HasKey(best17) &&
                    ((string)Field("resultNote").GetValue(app)).Contains("不计账号奖励") &&
                    results[0] == "吃 " + a.PlayerSegmentsEaten + " 节 · 失 " + a.PlayerSegmentsLostToBites + " 节 · 存活 " + (a.Tick / PveFixedWorld.TickRate) + " 秒" && string.IsNullOrEmpty(results[1]),
                    "comparison wrote progression, invented a result, or did not disclose its status: finished=" + a.Finished + " result=" + results[0]);
                Call("BackToMenu"); Require((string)Field("frontPage").GetValue(app) == "guard-comparison", "return did not reopen comparison");
                Call("BeginGuardComparison", 1);
                var b = (PveFixedWorld)Field("fixedPve").GetValue(app);
                Require(b.RulesVersion == PveFixedRecording.LocalStrengthBiteGuardRules && b.LocalBiteGuard && (bool)Field("firstRun").GetValue(app) &&
                    b.Fighters[0].motion.X == x && b.Fighters[0].motion.Y == y && b.Fruit[0].position.x == fruit.x && b.Fruit[0].position.y == fruit.y && InitialWorld(b) == initialWorld,
                    "B did not retain the same initial setup with v17 guard");
                b.Fighters[0].alive = false; b.Step(0, false); Field("controlActions").SetValue(app, 0); Call("RecordResult");
                Require(string.IsNullOrEmpty(results[1]), "unattended match produced a comparison result");
                Call("RetryMatch"); var retry = (PveFixedWorld)Field("fixedPve").GetValue(app);
                Require(retry != b && retry.LocalBiteGuard && retry.Fighters[0].motion.X == x && retry.Fruit[0].position.x == fruit.x,
                    "retry did not retain the selected variant and initial setup");
                retry.Fighters[0].alive = false; retry.Step(0, false); Field("controlActions").SetValue(app, 1); Call("RecordResult");
                Require(!PlayerPrefs.HasKey(tutorial) && !PlayerPrefs.HasKey(best16) && !PlayerPrefs.HasKey(best17) &&
                    results[1] == "吃 " + retry.PlayerSegmentsEaten + " 节 · 失 " + retry.PlayerSegmentsLostToBites + " 节 · 存活 " + (retry.Tick / PveFixedWorld.TickRate) + " 秒",
                    "B comparison wrote local progression or reported incorrect totals");
                Call("BackToMenu"); Call("StartMain");
                Require(string.IsNullOrEmpty(results[0]) && string.IsNullOrEmpty(results[1]), "new comparison session retained stale results");
                Debug.Log("PASS Unity guard comparison isolates v16/v17 with a shared initial setup");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                for (int i = 0; i < keys.Length; i++) if (present[i]) PlayerPrefs.SetInt(keys[i], saved[i]); else PlayerPrefs.DeleteKey(keys[i]);
                PlayerPrefs.Save();
            }
        }

        private static void TestBoostComparisonFlow()
        {
            var root = new GameObject("Boost comparison regression");
            try
            {
                var config = new GameConfiguration { experimentalBoostReserve = true, experimentalBoostComparison = true };
                Require(config.BoostComparisonPreview, "offline boost comparison unavailable");
                config.apiUrl = "https://example.invalid"; Require(!config.BoostComparisonPreview, "comparison allowed account service");
                config.apiUrl = ""; config.allowDevLogin = true; Require(!config.BoostComparisonPreview, "comparison allowed developer login");
                config.allowDevLogin = false;
                var app = root.AddComponent<SnakeGameApp>(); var api = root.AddComponent<GameApiClient>(); api.Configure(config);
                var flags = BindingFlags.Instance | BindingFlags.NonPublic; var type = typeof(SnakeGameApp);
                FieldInfo Field(string name) => type.GetField(name, flags) ?? throw new Exception("Missing field: " + name);
                void Call(string name, params object[] args) => type.GetMethod(name, flags).Invoke(app, args);
                Field("api").SetValue(app, api); Field("arenaRenderer").SetValue(app, root.AddComponent<ArenaRenderer>());
                Field("connection").SetValue(app, root.AddComponent<RoomConnection>());
                int writes = 0;
                Field("localGrowthRead").SetValue(app, new Func<string, int, int>((key, fallback) => key.EndsWith("Xp") ? 525 : 1));
                Field("localGrowthWrite").SetValue(app, new Action<string, int>((key, value) => writes++));
                Field("localGrowthSave").SetValue(app, new Action(() => writes++));
                Call("StartMain"); Require((string)Field("frontPage").GetValue(app) == "guard-comparison", "boost chooser did not open");
                Call("BeginGuardComparison", 0); var a = (PveFixedWorld)Field("fixedPve").GetValue(app);
                Require(a.RulesVersion == PveFixedRecording.LocalStrengthProtectedBiteRules && a.LocalGrowthLevel == 11 && !a.LocalBoostReserve && !(bool)Field("firstRun").GetValue(app), "boost A used wrong rules or snapshot");
                var setup = new System.Text.StringBuilder();
                foreach (var actor in a.Fighters) { setup.Append(actor.motion.Angle).Append(':').Append(actor.shieldTicks); foreach (var part in actor.motion.Segments) setup.Append(':').Append(part.x).Append(',').Append(part.y); }
                foreach (var fruit in a.Fruit) setup.Append(':').Append(fruit.position.x).Append(',').Append(fruit.position.y).Append(',').Append(fruit.color);
                a.Fighters[0].alive = false; a.Step(0, false); Field("controlActions").SetValue(app, 1); Call("RecordResult");
                var results = (string[])Field("guardComparisonResults").GetValue(app);
                Require(writes == 0 && !string.IsNullOrEmpty(results[0]) && ((string)Field("resultNote").GetValue(app)).Contains("不计账号奖励"), "comparison awarded local growth or failed to record result");
                Call("BackToMenu"); Require((string)Field("frontPage").GetValue(app) == "guard-comparison", "comparison did not reopen");
                Field("localGrowthXp").SetValue(app, 1000); Call("BeginGuardComparison", 1);
                var b = (PveFixedWorld)Field("fixedPve").GetValue(app);
                var actual = new System.Text.StringBuilder();
                foreach (var actor in b.Fighters) { actual.Append(actor.motion.Angle).Append(':').Append(actor.shieldTicks); foreach (var part in actor.motion.Segments) actual.Append(':').Append(part.x).Append(',').Append(part.y); }
                foreach (var fruit in b.Fruit) actual.Append(':').Append(fruit.position.x).Append(',').Append(fruit.position.y).Append(',').Append(fruit.color);
                Require(b.LocalGrowthLevel == 11 && b.LocalBoostReserve && b.RulesVersion == PveFixedRecording.LocalStrengthBoostReserveRules && setup.ToString() == actual.ToString(), "boost B changed frozen starting setup");
                b.Fighters[0].alive = false; b.Step(0, false); Field("controlActions").SetValue(app, 1); Call("RecordResult");
                Require(writes == 0 && !string.IsNullOrEmpty(results[1]), "boost B wrote growth or omitted result");
                Call("RetryMatch"); var retry = (PveFixedWorld)Field("fixedPve").GetValue(app);
                Require(retry.LocalGrowthLevel == 11 && retry.LocalBoostReserve, "retry did not preserve boost comparison");
                Debug.Log("PASS Unity boost comparison preserves setup and excludes progression");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestScreenAlignedSteering()
        {
            var root = new GameObject("Screen-aligned steering regression");
            try
            {
                var renderer = root.AddComponent<ArenaRenderer>();
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var input = new Point(1, 1).Normalized;
                Require(Point.Distance(renderer.ScreenDirectionToArena(input), input) < .001f, "missing camera did not preserve input");
                typeof(ArenaRenderer).GetMethod("Initialize", flags).Invoke(renderer, null);
                var camera = (Camera)typeof(ArenaRenderer).GetField("view", flags).GetValue(renderer);
                foreach (float pitch in new[] { 35f, 45f, 60f }) foreach (float yaw in new[] { 0f, 30f })
                foreach (var screen in new[] { new Point(1, 1), new Point(-1, 1), new Point(1, -1), new Point(-1, -1), new Point(0, 1), new Point(1, 0) })
                {
                    camera.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
                    var world = renderer.ScreenDirectionToArena(screen);
                    Vector3 origin = camera.transform.position + camera.transform.forward * 40f;
                    Vector3 a = camera.WorldToScreenPoint(origin), b = camera.WorldToScreenPoint(origin + new Vector3(world.x, 0, world.y));
                    Vector2 projected = new Vector2(b.x - a.x, b.y - a.y).normalized;
                    Vector2 expected = new Vector2(screen.x, screen.y).normalized;
                    Require(Vector2.Distance(projected, expected) < .002f, "diagonal screen drag did not match camera projection");
                }
                camera.transform.rotation = Quaternion.identity;
                Require(Point.Distance(renderer.ScreenDirectionToArena(input), input) < .001f, "edge-on camera did not fall back safely");
                // View preference only changes orthographicSize, so zooming
                // must not rotate the touch-to-direction mapping; a drift here
                // would make short and long bodies steer differently.
                foreach (int preference in new[] { -1, 0, 1 })
                foreach (float length in new[] { 16f, 48f, 80f })
                {
                    camera.orthographicSize = GrowthView.CameraSize((int)length, false, preference);
                    foreach (var screen in new[] { new Point(1, 1), new Point(-1, 1), new Point(1, 0), new Point(0, -1) })
                        Require(Point.Distance(renderer.ScreenDirectionToArena(screen), screen.Normalized) < .001f,
                            "view preference or growth rotated screen steering at preference " + preference + " length " + length);
                }
                camera.orthographicSize = 20f;
                camera.orthographic = false;
                Require(Point.Distance(renderer.ScreenDirectionToArena(input), input) < .001f, "unsupported camera did not fall back safely");
                Debug.Log("PASS Unity steering aligns with the projected screen direction");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestStrengthPrivilegeBudget()
        {
            PveFixedWorld World(bool reserve = false) => new PveFixedWorld(5, false, null, true, localAdvantage: true,
                localOpeningFood: true, localOpeningEncounter: true, localRecoverySupply: true, localSafeRecovery: true,
                localAlignedStart: true, localCappedStart: true, localStableBlocked: true, localRecoveryPriority: true,
                localSqueezeEscape: true, localMultiBite: true, localHeadTieAfterBite: true, localOpeningBoost: true,
                localFreeBoost: true, localOpeningDefense: true, localOpeningFruit: true, localBiteGuard: false,
                localGrowthLevel: 2, localMultiOpening: true, localProtectedBite: true, localBoostReserve: reserve);
            var free = World();
            Require(free.LocalFreeBoost && !free.LocalBoostReserve && !free.Finished &&
                free.FreeBoostTicksUsed == 0 && free.LastFreeBoostTick == -1 &&
                free.FreeBoostRemaining == PveFixedWorld.FreeBoostDurationTicks, "free boost allowance did not start full");
            for (int i = 0; i < 5 && !free.Finished; i++) free.Step(0, false);
            Require(free.FreeBoostTicksUsed == 0 && free.LastFreeBoostTick == -1 &&
                free.FreeBoostRemaining == PveFixedWorld.FreeBoostDurationTicks,
                "steps without boosting consumed the free allowance");
            for (int i = 0; i < 4 && !free.Finished; i++)
            {
                int before = free.FreeBoostTicksUsed;
                free.Step(0, true);
                // A boost request only spends when the snake actually moved
                // with enough body, so both outcomes must stay bounded.
                Require(free.FreeBoostTicksUsed == before || free.FreeBoostTicksUsed == before + 1,
                    "one boost step spent more than one tick of the allowance");
                Require(free.FreeBoostTicksUsed == before ||
                    (free.LastFreeBoostTick == free.Tick && free.FreeBoostRemaining ==
                        PveFixedWorld.FreeBoostDurationTicks - free.FreeBoostTicksUsed),
                    "spent free boost was not reported with its real remaining time");
            }
            var shortWorld = World();
            Require(!shortWorld.Finished, "short body setup finished before it started");
            var shortPlayer = shortWorld.Fighters[0];
            typeof(PveFixedMotion).GetMethod("RemoveBodySegments", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(shortPlayer.motion, new object[] { 1, shortPlayer.motion.Length });
            Require(shortPlayer.motion.Length == PveFixedMotion.MinimumLength, "minimum length was not reached");
            shortPlayer.alive = true;
            shortWorld.Step(0, true);
            Require(shortWorld.FreeBoostTicksUsed == 0 && shortWorld.LastFreeBoostTick == -1 &&
                shortWorld.FreeBoostRemaining == PveFixedWorld.FreeBoostDurationTicks,
                "a minimum-length snake spent the free allowance");
            var drained = World();
            int guard = 0;
            while (drained.FreeBoostRemaining > 0 && !drained.Finished && guard++ < PveFixedWorld.FreeBoostDurationTicks * 3 &&
                drained.Fighters[0].motion.Length > PveFixedMotion.MinimumLength)
            {
                drained.Fighters[0].alive = true;
                drained.Step(0, true);
            }
            Require(drained.FreeBoostRemaining == 0 &&
                drained.FreeBoostTicksUsed == PveFixedWorld.FreeBoostDurationTicks,
                "free allowance drained to " + drained.FreeBoostRemaining + " after " + drained.FreeBoostTicksUsed + " ticks");
            int spent = drained.FreeBoostTicksUsed;
            drained.Fighters[0].alive = true;
            drained.Step(0, true);
            Require(drained.FreeBoostTicksUsed == spent && drained.FreeBoostRemaining == 0,
                "empty allowance kept spending or went negative");
            var reserve = new StrengthBoostReserve();
            reserve.Award(0, false, false, true);
            reserve.Award(0, true, true, true);
            reserve.Award(0, true, false, false);
            Require(reserve.Granted == 0 && reserve.Banked == 0 && reserve.LastAwardTick == -1,
                "reserve banked an award without a surviving, non-damaging attack");
            reserve.Award(0, true, false, true);
            Require(reserve.Granted == StrengthBoostReserve.GrantTicks &&
                reserve.Banked == StrengthBoostReserve.GrantTicks && reserve.LastAwardTick == 0,
                "reserve did not bank the first eligible award");
            reserve.Award(StrengthBoostReserve.CooldownTicks - 1, true, false, true);
            Require(reserve.Granted == StrengthBoostReserve.GrantTicks, "reserve ignored its cooldown");
            reserve.Award(StrengthBoostReserve.CooldownTicks, true, false, true);
            Require(reserve.Granted == StrengthBoostReserve.GrantTicks * 2, "reserve did not award again after its cooldown");
            for (int i = 2; i < 10; i++) reserve.Award(StrengthBoostReserve.CooldownTicks * i, true, false, true);
            Require(reserve.Granted == StrengthBoostReserve.MaximumTicks && reserve.Banked == StrengthBoostReserve.MaximumTicks,
                "reserve exceeded its stacking cap: " + reserve.Granted);
            int banked = reserve.Banked;
            reserve.Release(PveFixedWorld.FreeBoostDurationTicks);
            Require(reserve.Banked == banked, "reserve released stored time while the allowance was still full");
            reserve.Release(0);
            Require(reserve.Banked == Mathf.Max(0, banked - PveFixedWorld.FreeBoostDurationTicks),
                "reserve release did not follow the actual spent allowance");
            reserve.Release(-5);
            Require(reserve.Banked >= 0 && reserve.Granted == StrengthBoostReserve.MaximumTicks,
                "reserve overdraw or cap drift after release");
            var backed = World(true);
            Require(backed.LocalBoostReserve && backed.BoostReserveGranted == 0 && backed.BoostReserveBanked == 0 &&
                backed.LastBoostReserveAwardTick == -1 && backed.FreeBoostRemaining == PveFixedWorld.FreeBoostDurationTicks,
                "reserve practice disturbed the starting allowance");
            Debug.Log("PASS Unity free boost allowance spends only actual boosted steps and stops at its cap");
            Debug.Log("PASS Unity boost reserve caps stacking, respects cooldown and never overdraws");
        }

        private static void TestFallbackOpeningBoostVisual()
        {
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var cache = (System.Collections.Generic.Dictionary<int, Texture2D>)typeof(SkinVisual)
                .GetField("Textures", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            var saved = new System.Collections.Generic.Dictionary<int, Texture2D>(cache);
            var root = new GameObject("Fallback opening boost regression");
            try
            {
                for (int i = 0; i < SkinCatalog.All.Length; i++) cache[i] = null;
                var renderer = root.AddComponent<ArenaRenderer>();
                typeof(ArenaRenderer).GetMethod("Initialize", flags).Invoke(renderer, null);
                renderer.StrengthBodyVisual = true; renderer.OpeningBoostVisual = true;
                var state = new ArenaState { phase = "running" };
                var player = new SnakeState { id = "you", alive = true,
                    segments = new System.Collections.Generic.List<Point> { new Point(0, 0), new Point(-.9f, 0), new Point(-1.8f, 0), new Point(-2.7f, 0), new Point(-3.6f, 0) } };
                typeof(SnakeState).GetField("strengthHeadDefense", flags).SetValue(player, 156);
                typeof(SnakeState).GetField("strengthTailDefense", flags).SetValue(player, 93);
                var opponent = new SnakeState { id = "bot-1", alive = true, segments = new System.Collections.Generic.List<Point> { new Point(3, 0), new Point(3.9f, 0), new Point(4.8f, 0) } };
                state.snakes.Add(player); state.snakes.Add(opponent);
                renderer.Draw(state, "you");
                var line = (LineRenderer)typeof(ArenaRenderer).GetField("fallbackOpeningBoostLine", flags).GetValue(renderer);
                Require(line != null && line.enabled && line.positionCount == 4, "fallback stripe missing or attached to another body");
                for (int i = 0; i < line.positionCount; i++)
                {
                    var point = line.GetPosition(i); var segment = player.segments[i + 1];
                    Require(Mathf.Abs(point.x - segment.x) < .001f && Mathf.Abs(point.z - segment.y) < .001f && point.y > 1.1f,
                        "fallback stripe did not follow or clear player body");
                }
                renderer.ReducedEffects = true; renderer.MotionPaused = true; renderer.Draw(state, "you");
                Require(line.enabled && line.positionCount == 4, "fallback stripe missing during pause or reduced effects");
                renderer.OpeningBoostVisual = false; renderer.Draw(state, "you"); Require(!line.enabled, "expired fallback stripe remained");
                renderer.OpeningBoostVisual = true; player.alive = false; renderer.Draw(state, "you"); Require(!line.enabled, "dead player retained fallback stripe");
                player.alive = true; renderer.StrengthBodyVisual = false; renderer.Draw(state, "you"); Require(!line.enabled, "legacy mode displayed fallback stripe");
                renderer.StrengthBodyVisual = true; renderer.Draw(state, "you"); Require(line.enabled, "restarting boost did not restore fallback stripe");
                state.snakes.Clear(); renderer.Draw(state, "you"); Require(!line.enabled, "missing player retained fallback stripe");
                cache.Clear(); foreach (var item in saved) cache.Add(item.Key, item.Value);
                state.snakes.Add(player); renderer.Draw(state, "you");
                var characters = (System.Collections.Generic.Dictionary<string, SpriteRenderer>)typeof(ArenaRenderer).GetField("characters", flags).GetValue(renderer);
                Require(characters.TryGetValue("you", out var normal) && normal.enabled && !line.enabled,
                    "normal player sprite path received fallback stripe");
                Debug.Log("PASS Unity fallback opening boost follows only live player and clears");
            }
            finally
            {
                cache.Clear(); foreach (var item in saved) cache.Add(item.Key, item.Value);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void TestFallbackStrengthMarkerVisibility()
        {
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var cache = (System.Collections.Generic.Dictionary<int, Texture2D>)typeof(SkinVisual)
                .GetField("Textures", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            var saved = new System.Collections.Generic.Dictionary<int, Texture2D>(cache);
            var root = new GameObject("Fallback strength marker regression");
            try
            {
                for (int i = 0; i < SkinCatalog.All.Length; i++) cache[i] = null;
                var renderer = root.AddComponent<ArenaRenderer>();
                typeof(ArenaRenderer).GetMethod("Initialize", flags).Invoke(renderer, null);
                renderer.StrengthBodyVisual = true;
                var bodies = (System.Collections.Generic.List<Matrix4x4>[])typeof(ArenaRenderer).GetField("bodies", flags).GetValue(renderer);
                var weakPoints = (System.Collections.Generic.List<Matrix4x4>)typeof(ArenaRenderer).GetField("weakPoints", flags).GetValue(renderer);
                var threatMarks = (System.Collections.Generic.List<Matrix4x4>)typeof(ArenaRenderer).GetField("threatMarks", flags).GetValue(renderer);
                System.Collections.Generic.List<bool> Marks(SnakeState snake, string name) =>
                    (System.Collections.Generic.List<bool>)typeof(SnakeState).GetField(name, flags).GetValue(snake);
                Matrix4x4 At(System.Collections.Generic.List<Matrix4x4> matrices, Point point)
                {
                    foreach (var matrix in matrices)
                    {
                        Vector3 position = matrix.GetColumn(3);
                        if (Mathf.Abs(position.x - point.x) < .001f && Mathf.Abs(position.z - point.y) < .001f) return matrix;
                    }
                    throw new Exception("Missing marker or body at the real segment");
                }
                void ClearOfBody(Matrix4x4 body, Matrix4x4 marker, string description)
                {
                    float top = body.GetColumn(3).y + body.lossyScale.x * .5f;
                    Require(marker.GetColumn(3).y >= top + .10f, description + " is buried in the enlarged body");
                }

                var world = new PveFixedWorld(7, false, null, true, localAdvantage: true, localOpeningFood: true,
                    localOpeningEncounter: true, localRecoverySupply: true, localSafeRecovery: true, localAlignedStart: true,
                    localCappedStart: true, localStableBlocked: true, localRecoveryPriority: true, localSqueezeEscape: true,
                    localMultiBite: true, localHeadTieAfterBite: true, localOpeningBoost: true, localFreeBoost: true);
                var fighters = (PveFixedFighter[])typeof(PveFixedWorld).GetField("fighters", flags).GetValue(world);
                fighters[0] = new PveFixedFighter("you", new PveFixedMotion(0, 0, 0, 80));
                fighters[1] = new PveFixedFighter("bot-1", new PveFixedMotion(20000, 0, 0, 80));
                for (int i = 2; i < fighters.Length; i++) fighters[i].alive = false;
                var state = world.RenderState(); var target = state.snakes[1];
                Require(Marks(target, "strengthWeakSegments")[1], "fixture did not produce a genuinely edible large-body segment");
                foreach (bool reduced in new[] { true, false })
                {
                    renderer.ReducedEffects = reduced; renderer.Draw(state, "you");
                    ClearOfBody(At(bodies[1], target.segments[1]), At(weakPoints, target.segments[1]), "actual weak point");
                }

                var danger = new PveFixedWorld(7, false, null, true);
                fighters = (PveFixedFighter[])typeof(PveFixedWorld).GetField("fighters", flags).GetValue(danger);
                fighters[0] = new PveFixedFighter("you", new PveFixedMotion(0, 0, 0, 80));
                fighters[1] = new PveFixedFighter("bot-1", new PveFixedMotion(-18000, 0, 0, 80));
                for (int i = 2; i < fighters.Length; i++) fighters[i].alive = false;
                state = danger.RenderState(); var own = state.snakes[0];
                int part = Marks(own, "strengthThreatSegments").FindIndex(value => value);
                Require(part > 0, "fixture did not produce a genuine body threat");
                foreach (bool reduced in new[] { true, false })
                {
                    renderer.ReducedEffects = reduced; renderer.Draw(state, "you");
                    ClearOfBody(At(bodies[0], own.segments[part]), At(threatMarks, own.segments[part]), "actual danger marker");
                }
                renderer.StrengthBodyVisual = false; renderer.Draw(state, "you");
                Require(weakPoints.Count == 0 && threatMarks.Count == 0, "strength markers leaked into legacy mode");
                Debug.Log("PASS Unity enlarged fallback body leaves real weak and danger markers visible");
            }
            finally
            {
                cache.Clear(); foreach (var item in saved) cache.Add(item.Key, item.Value);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void TestStrengthPickupWarningVisual()
        {
            var root = new GameObject("Strength pickup warning regression");
            try
            {
                var renderer = root.AddComponent<ArenaRenderer>();
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(ArenaRenderer).GetMethod("Initialize", flags).Invoke(renderer, null);
                var state = new ArenaState { phase = "running", strengthPickupPending = true,
                    strengthPickupPendingSeconds = 2, strengthPickupPosition = new Point(4, -6) };
                state.snakes.Add(new SnakeState { id = "you", segments = new System.Collections.Generic.List<Point> { new Point(0, 0), new Point(-1, 0), new Point(-2, 0) } });
                var ring = (LineRenderer)typeof(ArenaRenderer).GetField("strengthPickupPendingRing", flags).GetValue(renderer);
                var orb = (GameObject)typeof(ArenaRenderer).GetField("starObject", flags).GetValue(renderer);
                renderer.ReducedEffects = true; renderer.Draw(state, "you");
                Require(ring.enabled && !orb.activeSelf && Mathf.Abs(ring.GetPosition(0).x - 5f) < .001f &&
                    Mathf.Abs(ring.GetPosition(0).z + 6f) < .001f, "warning did not appear at the announced location");
                state.strengthPickupPending = false; state.strengthPickupVisible = true; renderer.Draw(state, "you");
                Require(!ring.enabled && orb.activeSelf && Mathf.Abs(orb.transform.position.x - 4f) < .001f &&
                    Mathf.Abs(orb.transform.position.z + 6f) < .001f, "active pickup did not replace the warning in place");
                state.strengthPickupVisible = false; renderer.Draw(state, "you");
                Require(!ring.enabled && !orb.activeSelf, "expired pickup remained visible");
                Debug.Log("PASS Unity pickup warning and collectible use the same location");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestAmbientFloorGlints()
        {
            var root = new GameObject("Ambient floor glints regression");
            try
            {
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var renderer = root.AddComponent<ArenaRenderer>();
                typeof(ArenaRenderer).GetMethod("Initialize", flags).Invoke(renderer, null);
                renderer.StrengthBodyVisual = true;
                var world = new PveFixedWorld(7, false, null, true); var state = world.RenderState();
                string Snapshot()
                {
                    var values = new System.Collections.Generic.List<int>();
                    typeof(PveFixedWorld).GetMethod("AppendReplayDiagnostics", flags).Invoke(world, new object[] { new Action<int>(values.Add) });
                    return string.Join(",", values);
                }
                string before = Snapshot();
                renderer.Draw(state, "you");
                var type = typeof(ArenaRenderer);
                var mesh = (Mesh)type.GetField("ambientMesh", flags).GetValue(renderer);
                var clock = (ArenaVisualClock)type.GetField("visualClock", flags).GetValue(renderer);
                Require((bool)type.GetField("ambientVisible", flags).GetValue(renderer) && mesh.vertexCount == 392,
                    "ambient effect did not use its bounded shared mesh");
                var initial = mesh.vertices;
                Require(Array.TrueForAll(initial, v => v.y >= 0 && v.y < .1f), "ambient glints rose into fruit or body geometry");
                clock.Advance(1f, false); renderer.Draw(state, "you");
                var animated = mesh.vertices; bool changed = false;
                for (int i = 0; i < initial.Length; i++) if ((animated[i] - initial[i]).sqrMagnitude > .000001f) { changed = true; break; }
                Require(changed, "ambient glints did not animate");
                renderer.MotionPaused = true; clock.Advance(2f, true); renderer.Draw(state, "you");
                var frozen = mesh.vertices;
                for (int i = 0; i < animated.Length; i++) Require((animated[i] - frozen[i]).sqrMagnitude < .000001f, "ambient animation did not freeze on pause");
                renderer.ReducedEffects = true; renderer.Draw(state, "you");
                Require(!(bool)type.GetField("ambientVisible", flags).GetValue(renderer), "reduced effects retained ambient decoration");
                renderer.ReducedEffects = false; renderer.Draw(state, "you");
                var restored = mesh.vertices;
                for (int i = 0; i < animated.Length; i++) Require((animated[i] - restored[i]).sqrMagnitude < .000001f, "restored ambient pattern changed while paused");
                state.snakes[0].segments[0] = new Point(-109, -109); renderer.Draw(state, "you");
                var edge = mesh.vertices;
                for (int i = 0; i < edge.Length; i += 4)
                {
                    var center = (edge[i] + edge[i + 2]) * .5f;
                    if ((edge[i] - edge[i + 2]).sqrMagnitude > .000001f)
                        Require(Mathf.Abs(center.x) < Arena.WorldHalfSize && Mathf.Abs(center.z) < Arena.WorldHalfSize,
                            "ambient glint appeared outside the playable floor");
                }
                Require(before == Snapshot(), "ambient rendering changed simulation diagnostics");
                Debug.Log("PASS Unity ambient floor glints are bounded, pause-safe and visual-only");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestFeedbackGeneratedClipCleanup()
        {
            var root = new GameObject("Feedback clip cleanup");
            try
            {
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var feedback = root.AddComponent<ArenaFeedback>();
                var type = typeof(ArenaFeedback);
                var clips = new System.Collections.Generic.List<AudioClip>();
                type.GetField("soundClipLoaderOverride", flags).SetValue(feedback,
                    new Func<string, float, float, float, AudioClip>((name, from, to, seconds) =>
                    {
                        var clip = AudioClip.Create(name, 128, 1, 22050, false);
                        clips.Add(clip); return clip;
                    }));
                type.GetMethod("Initialize", flags).Invoke(feedback, null);
                var shared = Resources.Load<AudioClip>("Music/Home");
                type.GetField("homeMusic", flags).SetValue(feedback, shared);
                Require(clips.Count == 12 && type.GetField("countdown", flags).GetValue(feedback) != null,
                    "generated sound fixture did not include countdown");
                // The edit-mode fixture invokes lifecycle cleanup directly;
                // no audio source is played.
                type.GetMethod("OnDestroy", flags).Invoke(feedback, null);
                Require(clips.TrueForAll(clip => clip == null), "a generated feedback clip was not released");
                if (shared != null) Require(Resources.Load<AudioClip>("Music/Home") == shared, "shared background music was destroyed");
                Debug.Log("PASS Unity generated feedback clips are released without destroying shared music");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestArenaOwnedResourceCleanup()
        {
            var sharedGround = Resources.Load<Texture2D>("ArenaStage");
            for (int cycle = 0; cycle < 3; cycle++)
            {
                var root = new GameObject("Arena owned resource cleanup");
                var renderer = root.AddComponent<ArenaRenderer>();
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(ArenaRenderer).GetMethod("Initialize", flags).Invoke(renderer, null);
                var owned = (System.Collections.Generic.List<UnityEngine.Object>)typeof(ArenaRenderer).GetField("ownedResources", flags).GetValue(renderer);
                var captured = owned.ToArray();
                Require(captured.Length >= 20 && Array.TrueForAll(captured, value => value != null), "runtime resources were not tracked");
                var sharedSphere = (Mesh)typeof(ArenaRenderer).GetField("sphere", flags).GetValue(renderer);
                var sharedMaterial = Resources.Load<Material>("ArenaMaterial");
                Require(Array.IndexOf(captured, sharedGround) < 0 && Array.IndexOf(captured, sharedSphere) < 0 &&
                    Array.IndexOf(captured, sharedMaterial) < 0, "shared assets or built-in mesh were incorrectly owned");
                // Edit-mode fixtures are not guaranteed to receive OnDestroy;
                // invoke it explicitly, then verify all owned native objects.
                typeof(ArenaRenderer).GetMethod("OnDestroy", flags).Invoke(renderer, null);
                Require(Array.TrueForAll(captured, value => value == null), "renderer left a runtime material, mesh or texture alive");
                UnityEngine.Object.DestroyImmediate(root);
                if (sharedGround != null) Require(Resources.Load<Texture2D>("ArenaStage") == sharedGround, "renderer destroyed a shared ground asset");
                Require(sharedSphere != null && (sharedMaterial == null || Resources.Load<Material>("ArenaMaterial") == sharedMaterial),
                    "renderer destroyed a shared primitive or material");
            }
            Debug.Log("PASS Unity arena runtime-owned resources are released without destroying shared assets");
        }

        private static void TestStrengthLevelVisual()
        {
            var root = new GameObject("Strength level feedback regression");
            try
            {
                var renderer = root.AddComponent<ArenaRenderer>(); var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(ArenaRenderer).GetMethod("Initialize", flags).Invoke(renderer, null);
                renderer.StrengthBodyVisual = true;
                PveFixedWorld World()
                {
                    var world = new PveFixedWorld(42, false, null, true);
                    var actors = (PveFixedFighter[])typeof(PveFixedWorld).GetField("fighters", flags).GetValue(world);
                    actors[0] = new PveFixedFighter("you", new PveFixedMotion(0, 0, 0, 16));
                    actors[1] = new PveFixedFighter("bot-1", new PveFixedMotion(50000, 0, 0, 16));
                    for (int i = 2; i < actors.Length; i++) actors[i].alive = false;
                    var fruit = (System.Collections.Generic.List<PveFixedFruit>)world.Fruit; fruit.Clear();
                    for (int i = 0; i < 5; i++) fruit.Add(new PveFixedFruit(new CapturePoint(100 + i * 100, 0), 0));
                    return world;
                }
                var ring = (LineRenderer)typeof(ArenaRenderer).GetField("strengthLevelRing", flags).GetValue(renderer);
                var fruitRing = (LineRenderer)typeof(ArenaRenderer).GetField("strengthFruitRing", flags).GetValue(renderer);
                var match = World(); renderer.Draw(match.RenderState(), "you");
                Require(!ring.enabled && !fruitRing.enabled, "level or fruit effect appeared without an event");
                match.Step(0, false); renderer.Draw(match.RenderState(), "you");
                Require(match.LastPlayerLevelUpTick == 1 && ring.enabled &&
                    Mathf.Abs(ring.GetPosition(0).x - match.Fighters[0].motion.X / 1000f - 1.1f) < .01f,
                    "level effect did not follow a real upgrade at the player");
                Require(match.LastPlayerFruitTick == 1 && fruitRing.enabled &&
                    Mathf.Abs(fruitRing.GetPosition(0).x - .85f) < .01f && Mathf.Abs(fruitRing.GetPosition(0).z) < .01f,
                    "fruit feedback did not follow the actual consumed fruit position");
                var fruitRings = (LineRenderer[])typeof(ArenaRenderer).GetField("additionalFruitRings", flags).GetValue(renderer);
                Require(match.LastPlayerFruitPoints.Count == 3 && fruitRings[0] != null && fruitRings[1] != null &&
                    fruitRings[0].enabled && fruitRings[1].enabled && Mathf.Abs(fruitRings[0].GetPosition(0).x - .65f) < .01f &&
                    Mathf.Abs(fruitRings[1].GetPosition(0).x - .75f) < .01f, "simultaneous pickup cues missed actual positions or their bound");
                var fruitSparks = (System.Collections.Generic.List<Matrix4x4>)typeof(ArenaRenderer).GetField("sparks", flags).GetValue(renderer);
                Require(fruitSparks.Count == 18, "simultaneous pickups and level-up did not produce bounded sparks");
                Vector3 levelCenter = new Vector3(match.Fighters[0].motion.X / 1000f, .55f, match.Fighters[0].motion.Y / 1000f);
                for (int i = 12; i < 18; i++)
                {
                    Vector3 spark = fruitSparks[i].GetColumn(3);
                    Require(Mathf.Abs(Vector2.Distance(new Vector2(spark.x, spark.z), new Vector2(levelCenter.x, levelCenter.z)) - .7f) < .01f &&
                        Mathf.Abs(spark.y - levelCenter.y) < .01f, "level-up spark was not at the actual player");
                }
                foreach (var fruitPoint in match.LastPlayerFruitPoints)
                {
                    int nearby = 0;
                    foreach (var spark in fruitSparks)
                    {
                        Vector3 position = spark.GetColumn(3);
                        if (Mathf.Abs(Vector2.Distance(new Vector2(position.x, position.z), new Vector2(fruitPoint.x / 1000f, fruitPoint.y / 1000f)) - .28f) < .01f) nearby++;
                    }
                    Require(nearby >= 4, "fruit sparks missed a real pickup position");
                }
                var clock = (ArenaVisualClock)typeof(ArenaRenderer).GetField("visualClock", flags).GetValue(renderer);
                Vector3 firstLevelSpark = fruitSparks[12].GetColumn(3);
                clock.Advance(.2f, false); renderer.Draw(match.RenderState(), "you");
                Vector3 movingLevelSpark = fruitSparks[12].GetColumn(3);
                Require(movingLevelSpark.y > firstLevelSpark.y && (movingLevelSpark - firstLevelSpark).sqrMagnitude > .01f,
                    "level-up sparks did not rise and move over time");
                renderer.MotionPaused = true; clock.Advance(.3f, true); renderer.Draw(match.RenderState(), "you");
                Require(((Vector3)fruitSparks[12].GetColumn(3) - movingLevelSpark).sqrMagnitude < .000001f,
                    "paused level-up sparks continued moving");
                renderer.MotionPaused = false;
                renderer.ReducedEffects = true; renderer.Draw(match.RenderState(), "you");
                Require(fruitSparks.Count == 0, "reduced effects retained pickup or level-up sparks");
                Require(ring.enabled && ring.widthMultiplier > 0 && fruitRing.enabled && fruitRing.widthMultiplier > 0, "reduced effects hid a pickup or level cue");
                var nextFruit = (System.Collections.Generic.List<PveFixedFruit>)match.Fruit;
                nextFruit.Clear(); nextFruit.Add(new PveFixedFruit(new CapturePoint(600, 0), 0));
                match.Step(0, false); renderer.Draw(match.RenderState(), "you");
                Require(match.LastPlayerFruitPoints.Count == 1 && fruitRing.enabled && !fruitRings[0].enabled && !fruitRings[1].enabled,
                    "a later single pickup retained stale burst positions");
                clock.Advance(1f, false); renderer.Draw(match.RenderState(), "you");
                Require(!ring.enabled && !fruitRing.enabled && !fruitRings[0].enabled && !fruitRings[1].enabled, "an expired level or pickup effect replayed");
                renderer.MotionPaused = true;
                var pausedMatch = World(); pausedMatch.Step(0, false); renderer.Draw(pausedMatch.RenderState(), "you");
                renderer.MotionPaused = false; renderer.Draw(pausedMatch.RenderState(), "you");
                Require(!ring.enabled && !fruitRing.enabled && !fruitRings[0].enabled && !fruitRings[1].enabled, "an event observed during suspension replayed");
                var aiMatch = World();
                var actors = (PveFixedFighter[])typeof(PveFixedWorld).GetField("fighters", flags).GetValue(aiMatch);
                actors[0] = new PveFixedFighter("you", new PveFixedMotion(-50000, 0, 0, 16));
                actors[1] = new PveFixedFighter("bot-1", new PveFixedMotion(0, 0, 0, 16));
                aiMatch.Step(0, false); renderer.Draw(aiMatch.RenderState(), "you");
                Require(aiMatch.LastPlayerFruitTick == -1 && !fruitRing.enabled, "AI fruit pickup produced player feedback");
                Debug.Log("PASS Unity level and fruit effects follow real events and suspension");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestReference3DPreviewLifecycle()
        {
            var config = new GameConfiguration { experimentalReference3D = true };
            Require(!config.Reference3DPreview, "3D reference preview enabled without reference preview");
            config.allowReferenceSkinPreview = true;
            Require(config.Reference3DPreview, "3D reference preview did not honor explicit opt-in");
            var canSweep = typeof(ArenaRenderer).GetMethod("CanSweepBody", BindingFlags.Static | BindingFlags.NonPublic);
            var path = new System.Collections.Generic.List<Vector3> { Vector3.zero, Vector3.right, Vector3.right + Vector3.forward };
            Require((bool)canSweep.Invoke(null, new object[] { path, false }), "ordinary body curve should remain continuous");
            path[2] = Vector3.zero;
            Require(!(bool)canSweep.Invoke(null, new object[] { path, false }), "body reversal should not sweep a twisted mesh");
            path[2] = Vector3.right;
            Require(!(bool)canSweep.Invoke(null, new object[] { path, false }), "coincident body rings should not sweep a mesh");
            path[2] = new Vector3(.6f, 0f, .916515f);
            Require((bool)canSweep.Invoke(null, new object[] { path, false }) && !(bool)canSweep.Invoke(null, new object[] { path, true }),
                "body fallback should not flicker near the reversal threshold");
            path[2] = Vector3.right + Vector3.forward;
            Require((bool)canSweep.Invoke(null, new object[] { path, true }), "body did not recover when the bend opened");
            var sampleBody = typeof(ArenaRenderer).GetMethod("SampleReferenceBody", BindingFlags.Static | BindingFlags.NonPublic);
            var samples = new System.Collections.Generic.List<Vector3>();
            var curve = new System.Collections.Generic.List<Vector3> { Vector3.zero, Vector3.right, Vector3.right + Vector3.forward };
            sampleBody.Invoke(null, new object[] { curve, samples });
            Require(samples.Count == 5 && samples[0] == curve[0] && samples[2] == curve[1] && samples[4] == curve[2] &&
                samples[1].z < 0f && Vector3.Distance(samples[1], (curve[0] + curve[1]) * .5f) <= .121f,
                "reference curve did not preserve centres and bound midpoint correction");
            var body = (Mesh)typeof(ReferenceWenda3D).GetMethod("BodySurface", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
            try
            {
                var vertices = body.vertices; var normals = body.normals;
                Require(vertices.Length > 200 && body.bounds.max.y > 1.4f, "3D torso does not overlap the head");
                Require(vertices[2 * 33].x > vertices[7 * 33].x && vertices[3 * 33].x > vertices[0].x,
                    "3D torso silhouette lost its rounded shoulder or base");
                for (int ring = 0; ring < 9; ring++)
                    Require(Vector3.Distance(normals[ring * 33], normals[ring * 33 + 32]) < .001f,
                        "3D torso has a lighting seam");
            }
            finally { UnityEngine.Object.DestroyImmediate(body); }
            if (SkinVisual.Sprite(SkinCatalog.FirstReferenceIndex) == null) return;
            var root = new GameObject("3D reference preview lifecycle regression");
            try
            {
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var renderer = root.AddComponent<ArenaRenderer>();
                typeof(ArenaRenderer).GetMethod("Initialize", flags).Invoke(renderer, null);
                renderer.StrengthBodyVisual = true; renderer.ReducedEffects = true;
                renderer.SelectedSkin = SkinCatalog.FirstReferenceIndex;
                var world = new PveFixedWorld(7, false, null, true);
                var fighters = (PveFixedFighter[])typeof(PveFixedWorld).GetField("fighters", flags).GetValue(world);
                for (int i = 1; i < fighters.Length; i++) fighters[i].alive = false;
                var state = world.RenderState();
                var models = (System.Collections.Generic.Dictionary<string, ReferenceWenda3D>)typeof(ArenaRenderer).GetField("referenceModels", flags).GetValue(renderer);
                var sprites = (System.Collections.Generic.Dictionary<string, SpriteRenderer>)typeof(ArenaRenderer).GetField("characters", flags).GetValue(renderer);
                var referenceVertices = (System.Collections.Generic.List<Vector3>)typeof(ArenaRenderer).GetField("referenceBodyVertices", flags).GetValue(renderer);
                renderer.Draw(state, "you");
                Require(models.Count == 0 && sprites["you"].enabled && referenceVertices.Count == 0, "3D reference appeared without opt-in");
                var safeReference = typeof(ArenaRenderer).GetMethod("CanSweepReference", flags);
                var straightPath = new System.Collections.Generic.List<Vector3> { Vector3.zero, Vector3.right, Vector3.right * 2f };
                var narrow = new StrengthAppearanceValues(.3f, 1f, 1f, 0f);
                var wide = new StrengthAppearanceValues(3f, 1f, 1f, 0f);
                Require((bool)safeReference.Invoke(renderer, new object[] { straightPath, narrow, false }) &&
                    (bool)safeReference.Invoke(renderer, new object[] { straightPath, wide, true }),
                    "straight reference body should sweep at either width");
                Require((bool)safeReference.Invoke(renderer, new object[] { curve, narrow, false }) &&
                    !(bool)safeReference.Invoke(renderer, new object[] { curve, wide, false }),
                    "reference body did not fall back when the inner edge folds");
                var surface = typeof(ArenaRenderer).GetMethod("AddBodySurface", flags);
                var checkVertices = new System.Collections.Generic.List<Vector3>();
                var checkNormals = new System.Collections.Generic.List<Vector3>();
                var checkTriangles = new System.Collections.Generic.List<int>();
                // A different live snake may have populated the scratch buffer
                // before an eliminated snake's stored path is drawn.
                var shiftedPath = new System.Collections.Generic.List<Vector3> { Vector3.forward * 10f, Vector3.forward * 10f + Vector3.right, Vector3.forward * 10f + Vector3.right * 2f };
                Require((bool)safeReference.Invoke(renderer, new object[] { shiftedPath, narrow, false }), "shifted path should sweep");
                surface.Invoke(renderer, new object[] { straightPath, narrow, checkVertices, checkNormals, checkTriangles, false, false });
                Vector3 exitStart = (checkVertices[0] + checkVertices[6]) * .5f;
                Require(Mathf.Abs(exitStart.x) < .001f && Mathf.Abs(exitStart.z) < .001f,
                    "exit body reused another snake's sampled path");
                checkVertices.Clear(); checkNormals.Clear(); checkTriangles.Clear();
                Require((bool)safeReference.Invoke(renderer, new object[] { shiftedPath, narrow, false }), "live path should sweep");
                surface.Invoke(renderer, new object[] { shiftedPath, narrow, checkVertices, checkNormals, checkTriangles, false, true });
                Vector3 liveStart = (checkVertices[0] + checkVertices[6]) * .5f;
                Require(Mathf.Abs(liveStart.z - 10f) < .001f && checkVertices.Count == 60,
                    "live body did not use its own checked path");
                renderer.Reference3DPreview = true; renderer.Draw(state, "you");
                Require(models.TryGetValue("you", out var model) && model != null && model.gameObject.activeSelf && !sprites["you"].enabled &&
                    renderer.TryCharacterScreenBounds("you", out var bounds) && bounds.width > 0 && bounds.height > 0,
                    "3D reference was not displayed with usable bounds");
                var sibling = new GameObject("second 3D reference"); sibling.transform.SetParent(root.transform, false);
                var otherModel = sibling.AddComponent<ReferenceWenda3D>(); otherModel.Initialize();
                var firstMesh = model.transform.Find("body").GetComponent<MeshFilter>().sharedMesh;
                var secondMesh = otherModel.transform.Find("body").GetComponent<MeshFilter>().sharedMesh;
                Require(ReferenceEquals(firstMesh, secondMesh), "reference characters did not share immutable geometry");
                otherModel.Show(Vector3.zero, 1f, 0f, 1f, false);
                otherModel.Show(Vector3.zero, 1f, .4f, 1.05f, false);
                Require(otherModel.TryPose(out float turnTilt, out _) && turnTilt < ReferenceWenda3D.HeadTilt(1.05f, false) - .1f,
                    "3D head did not lean into a turn");
                otherModel.Show(Vector3.zero, 1f, .8f, 1.05f, false);
                Require(otherModel.TryPose(out float pausedTilt, out _) && Mathf.Abs(pausedTilt - turnTilt) < .001f,
                    "3D head lean changed while visual time was paused");
                otherModel.Show(Vector3.zero, 2f, .8f, 1.05f, false, 1.1f, .88f, .25f);
                var bodyMaterial = otherModel.transform.Find("body").GetComponent<MeshRenderer>().sharedMaterial;
                var torsoTransform = otherModel.transform.Find("body");
                otherModel.Show(Vector3.zero, 1f, 0f, 1.05f, true, bodyDirection: Vector3.right);
                Require(torsoTransform.localPosition.x > .25f &&
                    Vector3.Distance(torsoTransform.localPosition + torsoTransform.localRotation * new Vector3(0f, 1.18f, 0f), new Vector3(0f, 1.18f, 0f)) < .001f,
                    "3D torso did not lean toward the actual body while keeping its shoulder anchored");
                otherModel.Show(Vector3.zero, 2f, .8f, 1.05f, false, 1.1f, .88f, .25f);
                Require(Mathf.Abs(otherModel.transform.localScale.x - 2.2f) < .001f &&
                    Mathf.Abs(otherModel.transform.localScale.y - 1.76f) < .001f && bodyMaterial.color.g < .97f,
                    "3D character did not show actual reaction scale and damage tint");
                otherModel.Show(Vector3.zero, 1f, .8f, 1.1f, true);
                Require(otherModel.TryPose(out float reducedTilt, out _) && Mathf.Abs(reducedTilt) < .001f,
                    "reduced effects retained animated turn lean");
                Require(otherModel.transform.localScale == Vector3.one && Mathf.Abs(bodyMaterial.color.g - .97f) < .001f,
                    "3D character retained damage feedback after reset");
                int childCount = sibling.transform.childCount; otherModel.Initialize();
                Require(sibling.transform.childCount == childCount, "reinitializing a reference character duplicated its parts");
                typeof(ReferenceWenda3D).GetMethod("OnDestroy", flags).Invoke(otherModel, null);
                UnityEngine.Object.DestroyImmediate(sibling);
                Require(firstMesh != null && model.transform.Find("body").GetComponent<MeshFilter>().sharedMesh == firstMesh,
                    "destroying one character destroyed another character's shared mesh");
                Require(referenceVertices.Count == (state.snakes[0].segments.Count * 2 - 1) * 12, "3D reference body was not continuous");
                Vector3 neck = (referenceVertices[0] + referenceVertices[6]) * .5f;
                Require(Mathf.Abs(neck.x - state.snakes[0].segments[0].x) < .001f &&
                    Mathf.Abs(neck.z - state.snakes[0].segments[0].y) < .001f, "3D body did not begin at the head");
                Vector3 fourth = (referenceVertices[96] + referenceVertices[102]) * .5f;
                Require(neck.y > fourth.y + .20f && referenceVertices[3].y > referenceVertices[99].y + .25f,
                    "3D neck did not smoothly rise and thicken towards the character");
                renderer.Draw(state, "you");
                Require(ReferenceEquals(model, models["you"]), "3D reference was recreated between frames");
                var parts = state.snakes[0].segments;
                Point previousSegment = parts[1]; parts[1] = parts[0];
                var smoothed = (System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<Vector3>>)typeof(ArenaRenderer).GetField("smoothed", flags).GetValue(renderer);
                smoothed.Clear(); renderer.Draw(state, "you");
                var bodies = (System.Collections.Generic.List<Matrix4x4>[])typeof(ArenaRenderer).GetField("bodies", flags).GetValue(renderer);
                Require(referenceVertices.Count == 0 && bodies[8].Count > 0 && model.gameObject.activeSelf,
                    "overlapping rings did not fall back to visible body segments");
                int fallbackCount = bodies[8].Count;
                state.snakes[0].alive = false; renderer.ReducedEffects = false; renderer.Draw(state, "you");
                Require(model.gameObject.activeSelf && referenceVertices.Count == 0 && bodies[8].Count == fallbackCount,
                    "3D elimination dropped the segmented body");
                float fallbackWidth = bodies[8][0].MultiplyVector(Vector3.right).magnitude;
                var fallbackClock = (ArenaVisualClock)typeof(ArenaRenderer).GetField("visualClock", flags).GetValue(renderer);
                fallbackClock.Advance(.12f, false); renderer.Draw(state, "you");
                Require(bodies[8].Count == fallbackCount && bodies[8][0].MultiplyVector(Vector3.right).magnitude < fallbackWidth,
                    "segmented body did not shrink during elimination");
                fallbackClock.Advance(.4f, false); renderer.Draw(state, "you");
                Require(bodies[8].Count == 0 && !model.gameObject.activeSelf, "segmented elimination did not clear");
                state.snakes[0].alive = true; renderer.ReducedEffects = true;
                parts[1] = previousSegment; smoothed.Clear(); renderer.Draw(state, "you");
                Require(referenceVertices.Count == (parts.Count * 2 - 1) * 12, "continuous body did not recover after overlap");
                renderer.SelectedSkin = 0; renderer.Draw(state, "you");
                Require(!model.gameObject.activeSelf && sprites["you"].enabled && referenceVertices.Count == 0, "switching skin retained the 3D model or body");
                renderer.ReducedEffects = false; state.snakes[0].alive = false; renderer.Draw(state, "you");
                Require(sprites["you"].enabled, "inactive 3D model suppressed another skin's elimination visual");
                state.snakes[0].alive = true; renderer.ReducedEffects = true;
                renderer.SelectedSkin = SkinCatalog.FirstReferenceIndex; renderer.Draw(state, "you");
                Require(model.gameObject.activeSelf, "3D reference did not return after switching back");
                var camera = (Camera)typeof(ArenaRenderer).GetField("view", flags).GetValue(renderer);
                Vector3 exitCamera = camera.transform.position;
                state.snakes[1].alive = true; state.snakes[1].segments[0] = new Point(100f, 100f);
                state.snakes[0].alive = false; renderer.ReducedEffects = false; renderer.Draw(state, "you");
                Require(Vector3.Distance(camera.transform.position, exitCamera) < .001f,
                    "camera abandoned the 3D exit for a surviving opponent");
                Vector3 exitScale = model.transform.localScale;
                Require(model.gameObject.activeSelf && !sprites["you"].enabled && referenceVertices.Count == (parts.Count * 2 - 1) * 12,
                    "3D elimination did not preserve the body without the 2D sprite");
                float exitBodyWidth = Vector3.Distance(referenceVertices[0], referenceVertices[6]);
                var exitClock = (ArenaVisualClock)typeof(ArenaRenderer).GetField("visualClock", flags).GetValue(renderer);
                exitClock.Advance(.12f, false); renderer.Draw(state, "you");
                Require(model.gameObject.activeSelf && model.transform.localScale.x < exitScale.x &&
                    Vector3.Distance(referenceVertices[0], referenceVertices[6]) < exitBodyWidth,
                    "3D elimination did not shrink the character and body with the visual clock");
                Vector3 pausedExit = model.transform.localScale;
                float pausedBodyWidth = Vector3.Distance(referenceVertices[0], referenceVertices[6]);
                renderer.MotionPaused = true; exitClock.Advance(1f, true); renderer.Draw(state, "you");
                Require(model.transform.localScale == pausedExit &&
                    Mathf.Abs(Vector3.Distance(referenceVertices[0], referenceVertices[6]) - pausedBodyWidth) < .001f,
                    "3D elimination advanced while paused");
                renderer.MotionPaused = false; exitClock.Advance(.4f, false); renderer.Draw(state, "you");
                Require(!model.gameObject.activeSelf && !sprites["you"].enabled && referenceVertices.Count == 0, "finished 3D elimination remained visible");
                state.snakes[1].alive = false;
                state.snakes[0].alive = true; renderer.ReducedEffects = true; renderer.Draw(state, "you");
                state.snakes[0].alive = false; renderer.Draw(state, "you");
                Require(!model.gameObject.activeSelf && !sprites["you"].enabled, "reduced effects retained 3D elimination motion");
                // Other reference skins may have created inactive 3D models;
                // release those owners before checking final shared-mesh cleanup.
                foreach (var pair in models)
                    if (pair.Key != "you" && pair.Value != null)
                    {
                        typeof(ReferenceWenda3D).GetMethod("OnDestroy", flags).Invoke(pair.Value, null);
                        UnityEngine.Object.DestroyImmediate(pair.Value.gameObject);
                    }
                var owned = (System.Collections.Generic.List<UnityEngine.Object>)typeof(ReferenceWenda3D).GetField("owned", flags).GetValue(model);
                var resource = owned[0]; typeof(ReferenceWenda3D).GetMethod("OnDestroy", flags).Invoke(model, null);
                Require(resource == null && owned.Count == 0 && firstMesh == null, "3D reference resources were not released");
                if (SkinVisual.Sprite(SkinCatalog.FirstReferenceIndex + 1) != null)
                {
                    state.snakes[0].alive = true; renderer.ReducedEffects = true;
                    renderer.SelectedSkin = SkinCatalog.FirstReferenceIndex + 1; renderer.Draw(state, "you");
                    var raddy = models["you"];
                    var redVertices = (System.Collections.Generic.List<Vector3>)typeof(ArenaRenderer).GetField("raddyBodyVertices", flags).GetValue(renderer);
                    Require(raddy != null && raddy.SkinIndex == SkinCatalog.FirstReferenceIndex + 1 && raddy.gameObject.activeSelf &&
                        !sprites["you"].enabled && redVertices.Count == (parts.Count * 2 - 1) * 12 && referenceVertices.Count == 0,
                        "Raddy 3D did not use its own model and continuous body");
                    Require(raddy.transform.Find("head pivot/head parts/spike 0") != null &&
                        raddy.transform.Find("body").GetComponent<MeshRenderer>().sharedMaterial.color.r > .8f,
                        "Raddy lost its red silhouette or spikes");
                    Require(renderer.TrailColor(state.snakes[0], "you") == ArenaRenderer.Palette[15],
                        "Raddy body color does not match its 3D head");
                    renderer.ReducedEffects = false; state.snakes[0].alive = false; renderer.Draw(state, "you");
                    Require(raddy.gameObject.activeSelf && redVertices.Count == (parts.Count * 2 - 1) * 12 && referenceVertices.Count == 0,
                        "Raddy elimination lost its red continuous body");
                    state.snakes[0].alive = true; renderer.ReducedEffects = true;
                    renderer.SelectedSkin = SkinCatalog.FirstReferenceIndex; renderer.Draw(state, "you");
                    Require(models["you"].SkinIndex == SkinCatalog.FirstReferenceIndex && models["you"].gameObject.activeSelf && (raddy == null || !raddy.gameObject.activeSelf),
                        "switching reference identities retained the wrong model");
                }
                if (SkinVisual.Sprite(SkinCatalog.FirstReferenceIndex + 2) != null)
                {
                    state.snakes[0].alive = true; renderer.ReducedEffects = true;
                    renderer.SelectedSkin = SkinCatalog.FirstReferenceIndex + 2; renderer.Draw(state, "you");
                    var oren = models["you"];
                    var orangeVertices = (System.Collections.Generic.List<Vector3>)typeof(ArenaRenderer).GetField("orenBodyVertices", flags).GetValue(renderer);
                    Require(oren != null && oren.SkinIndex == SkinCatalog.FirstReferenceIndex + 2 && oren.gameObject.activeSelf &&
                        !sprites["you"].enabled && orangeVertices.Count == (parts.Count * 2 - 1) * 12 && referenceVertices.Count == 0,
                        "Oren 3D did not show its own model and continuous body");
                    Require(oren.transform.Find("head pivot/head parts/headphone band") != null &&
                        oren.transform.Find("head pivot/head parts/earcup -1") != null &&
                        oren.transform.Find("head pivot/head parts/antenna tip 1") != null,
                        "Oren lost its headphones or antennae");
                    Require(renderer.TrailColor(state.snakes[0], "you") == ArenaRenderer.Palette[16],
                        "Oren body color does not match its 3D head");
                    renderer.ReducedEffects = false; state.snakes[0].alive = false; renderer.Draw(state, "you");
                    Require(oren.gameObject.activeSelf && orangeVertices.Count == (parts.Count * 2 - 1) * 12 && referenceVertices.Count == 0,
                        "Oren elimination lost its orange continuous body");
                    state.snakes[0].alive = true; renderer.ReducedEffects = true;
                    renderer.SelectedSkin = SkinCatalog.FirstReferenceIndex + 1; renderer.Draw(state, "you");
                    Require(models["you"].SkinIndex == SkinCatalog.FirstReferenceIndex + 1 && models["you"].gameObject.activeSelf &&
                        (oren == null || !oren.gameObject.activeSelf), "Oren-to-Raddy switch retained the wrong model");
                }
                if (SkinVisual.Sprite(ReferenceWenda3D.PinkiIndex) != null)
                {
                    state.snakes[0].alive = true; renderer.ReducedEffects = true;
                    renderer.SelectedSkin = ReferenceWenda3D.PinkiIndex; renderer.Draw(state, "you");
                    var pinki = models["you"];
                    var pinkVertices = (System.Collections.Generic.List<Vector3>)typeof(ArenaRenderer).GetField("pinkiBodyVertices", flags).GetValue(renderer);
                    Require(pinki != null && pinki.SkinIndex == ReferenceWenda3D.PinkiIndex && pinki.gameObject.activeSelf &&
                        !sprites["you"].enabled && pinkVertices.Count == (parts.Count * 2 - 1) * 12 && referenceVertices.Count == 0,
                        "Pinki 3D did not show its own model and continuous body");
                    Require(pinki.transform.Find("head pivot/head parts/rabbit ear -1") != null &&
                        pinki.transform.Find("head pivot/head parts/bow knot") != null,
                        "Pinki lost its ears or bow");
                    Require(renderer.TrailColor(state.snakes[0], "you") == ArenaRenderer.Palette[17],
                        "Pinki body color does not match its 3D head");
                    renderer.ReducedEffects = false; state.snakes[0].alive = false; renderer.Draw(state, "you");
                    Require(pinki.gameObject.activeSelf && pinkVertices.Count == (parts.Count * 2 - 1) * 12 && referenceVertices.Count == 0,
                        "Pinki elimination lost its pink body");
                    state.snakes[0].alive = true; renderer.ReducedEffects = true;
                    renderer.SelectedSkin = SkinCatalog.FirstReferenceIndex + 2; renderer.Draw(state, "you");
                    Require(models["you"].SkinIndex == SkinCatalog.FirstReferenceIndex + 2 && models["you"].gameObject.activeSelf &&
                        (pinki == null || !pinki.gameObject.activeSelf), "Pinki-to-Oren switch retained the wrong model");
                }
                if (SkinVisual.Sprite(ReferenceWenda3D.GrayIndex) != null)
                {
                    state.snakes[0].alive = true; renderer.ReducedEffects = true;
                    renderer.SelectedSkin = ReferenceWenda3D.GrayIndex; renderer.Draw(state, "you");
                    var gray = models["you"];
                    var grayVertices = (System.Collections.Generic.List<Vector3>)typeof(ArenaRenderer).GetField("grayBodyVertices", flags).GetValue(renderer);
                    Require(gray != null && gray.SkinIndex == ReferenceWenda3D.GrayIndex && gray.gameObject.activeSelf &&
                        !sprites["you"].enabled && grayVertices.Count == (parts.Count * 2 - 1) * 12 && referenceVertices.Count == 0,
                        "Gray 3D did not show its own model and continuous body");
                    Require(gray.transform.Find("head pivot/head parts/cat ear -1") != null &&
                        gray.transform.Find("head pivot/head parts/cat ear 1") != null &&
                        renderer.TrailColor(state.snakes[0], "you") == ArenaRenderer.Palette[12],
                        "Gray lost its cat ears or gray color");
                    renderer.ReducedEffects = false; state.snakes[0].alive = false; renderer.Draw(state, "you");
                    Require(gray.gameObject.activeSelf && grayVertices.Count == (parts.Count * 2 - 1) * 12 && referenceVertices.Count == 0,
                        "Gray elimination lost its continuous body");
                    state.snakes[0].alive = true; renderer.ReducedEffects = true;
                    renderer.SelectedSkin = ReferenceWenda3D.PinkiIndex; renderer.Draw(state, "you");
                    var grayBody = (System.Collections.Generic.List<Vector3>)typeof(ArenaRenderer).GetField("grayBodyVertices", flags).GetValue(renderer);
                    Require(models["you"].SkinIndex == ReferenceWenda3D.PinkiIndex && models["you"].gameObject.activeSelf &&
                        (gray == null || !gray.gameObject.activeSelf), "Gray-to-Pinki switch retained the wrong model");
                }
                if (SkinVisual.Sprite(ReferenceWenda3D.ClukrIndex) != null)
                {
                    state.snakes[0].alive = true; renderer.ReducedEffects = true;
                    renderer.SelectedSkin = ReferenceWenda3D.ClukrIndex; renderer.Draw(state, "you");
                    var clukr = models["you"];
                    var clukrVertices = (System.Collections.Generic.List<Vector3>)typeof(ArenaRenderer).GetField("clukrBodyVertices", flags).GetValue(renderer);
                    Require(clukr != null && clukr.SkinIndex == ReferenceWenda3D.ClukrIndex && clukr.gameObject.activeSelf &&
                        !sprites["you"].enabled && clukrVertices.Count == (parts.Count * 2 - 1) * 12 && referenceVertices.Count == 0,
                        "Clukr 3D did not show its own model and continuous body");
                    Require(clukr.transform.Find("head pivot/head parts/cymbal top") != null &&
                        clukr.transform.Find("head pivot/head parts/cymbal post") != null &&
                        clukr.transform.Find("head pivot/head parts/post fork 1") != null &&
                        renderer.TrailColor(state.snakes[0], "you") == ArenaRenderer.Palette[14],
                        "Clukr lost its 3D cymbal and post or silver-gray body color");
                    renderer.ReducedEffects = false; state.snakes[0].alive = false; renderer.Draw(state, "you");
                    Require(clukr.gameObject.activeSelf && clukrVertices.Count == (parts.Count * 2 - 1) * 12,
                        "Clukr elimination lost its continuous body");
                    state.snakes[0].alive = true; renderer.ReducedEffects = true;
                    renderer.SelectedSkin = ReferenceWenda3D.PinkiIndex; renderer.Draw(state, "you");
                    Require(models["you"].SkinIndex == ReferenceWenda3D.PinkiIndex && (clukr == null || !clukr.gameObject.activeSelf),
                        "Clukr-to-Pinki switch retained the wrong model");
                }
                if (SkinVisual.Sprite(ReferenceWenda3D.SimonIndex) != null)
                {
                    state.snakes[0].alive = true; renderer.ReducedEffects = true;
                    renderer.SelectedSkin = ReferenceWenda3D.SimonIndex; renderer.Draw(state, "you");
                    var simon = models["you"];
                    var yellowVertices = (System.Collections.Generic.List<Vector3>)typeof(ArenaRenderer).GetField("simonBodyVertices", flags).GetValue(renderer);
                    Require(simon != null && simon.SkinIndex == ReferenceWenda3D.SimonIndex && simon.gameObject.activeSelf &&
                        !sprites["you"].enabled && yellowVertices.Count == (parts.Count * 2 - 1) * 12 && referenceVertices.Count == 0,
                        "Simon 3D did not show its own continuous body");
                    Require(simon.transform.Find("head pivot/head parts/antenna tip -1") != null &&
                        simon.transform.Find("head pivot/head parts/pointed ear 1") != null &&
                        renderer.TrailColor(state.snakes[0], "you") == ArenaRenderer.Palette[13],
                        "Simon lost its antennae, pointed ears or yellow color");
                    renderer.ReducedEffects = false; state.snakes[0].alive = false; renderer.Draw(state, "you");
                    Require(simon.gameObject.activeSelf && yellowVertices.Count == (parts.Count * 2 - 1) * 12,
                        "Simon elimination lost its yellow body");
                    state.snakes[0].alive = true; renderer.ReducedEffects = true;
                    renderer.SelectedSkin = ReferenceWenda3D.PinkiIndex; renderer.Draw(state, "you");
                    Require(models["you"].SkinIndex == ReferenceWenda3D.PinkiIndex && (simon == null || !simon.gameObject.activeSelf),
                        "Simon-to-Pinki switch retained the wrong model");
                }
                if (SkinVisual.Sprite(ReferenceWenda3D.PinkiIndex) != null && SkinVisual.Sprite(ReferenceWenda3D.GrayIndex) != null &&
                    SkinVisual.Sprite(SkinCatalog.FirstReferenceIndex + 1) != null && SkinVisual.Sprite(SkinCatalog.FirstReferenceIndex + 2) != null)
                {
                    var ensemble = new PveFixedWorld(17, false, null, true).RenderState();
                    for (int i = 0; i < ensemble.snakes.Count; i++) ensemble.snakes[i].alive = i < 5;
                    ensemble.snakes[1].color = 0; ensemble.snakes[2].color = 1; ensemble.snakes[3].color = 2; ensemble.snakes[4].color = 6;
                    renderer.SelectedSkin = ReferenceWenda3D.PinkiIndex; renderer.ReducedEffects = true;
                    renderer.Draw(ensemble, "you");
                    var pink = (System.Collections.Generic.List<Vector3>)typeof(ArenaRenderer).GetField("pinkiBodyVertices", flags).GetValue(renderer);
                    var red = (System.Collections.Generic.List<Vector3>)typeof(ArenaRenderer).GetField("raddyBodyVertices", flags).GetValue(renderer);
                    var orange = (System.Collections.Generic.List<Vector3>)typeof(ArenaRenderer).GetField("orenBodyVertices", flags).GetValue(renderer);
                    var grayBody = (System.Collections.Generic.List<Vector3>)typeof(ArenaRenderer).GetField("grayBodyVertices", flags).GetValue(renderer);
                    Require(models["you"].SkinIndex == ReferenceWenda3D.PinkiIndex &&
                        models[ensemble.snakes[1].id].SkinIndex == SkinCatalog.FirstReferenceIndex &&
                        models[ensemble.snakes[2].id].SkinIndex == SkinCatalog.FirstReferenceIndex + 1 &&
                        models[ensemble.snakes[3].id].SkinIndex == SkinCatalog.FirstReferenceIndex + 2 &&
                        models[ensemble.snakes[4].id].SkinIndex == ReferenceWenda3D.GrayIndex &&
                        pink.Count > 0 && referenceVertices.Count > 0 && red.Count > 0 && orange.Count > 0 && grayBody.Count > 0,
                        "simultaneous 3D characters mixed identities or body colors");
                }
                Debug.Log("PASS Unity 3D reference preview respects opt-in, switching, elimination and cleanup");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestInstanceBatchBoundaries()
        {
            var copy = typeof(ArenaRenderer).GetMethod("CopyInstanceBatch", BindingFlags.Static | BindingFlags.NonPublic);
            var matrices = new System.Collections.Generic.List<Matrix4x4>();
            for (int i = 0; i < 2047; i++) matrices.Add(Matrix4x4.Translate(new Vector3(i, 0, 0)));
            var buffer = new Matrix4x4[1023];
            int offset = 0;
            foreach (int expected in new[] { 1023, 1023, 1 })
            {
                int count = (int)copy.Invoke(null, new object[] { matrices, buffer, offset });
                Require(count == expected, "instance batch had an incorrect size");
                for (int i = 0; i < count; i++)
                    Require(Mathf.Abs(buffer[i].m03 - (offset + i)) < .001f, "instance batch lost or reordered an object");
                offset += count;
            }
            Require(offset == matrices.Count, "instance batches did not cover all objects");
            Debug.Log("PASS Unity instance batches preserve every object across the 1023 limit");
        }

        private static void TestJadeBodySurface()
        {
            var root = new GameObject("Jade continuous body regression");
            Mesh mesh = null;
            try
            {
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var renderer = root.AddComponent<ArenaRenderer>();
                typeof(ArenaRenderer).GetMethod("Initialize", flags).Invoke(renderer, null);
                renderer.StrengthBodyVisual = true; renderer.ReducedEffects = true;
                renderer.SelectedSkin = SkinCatalog.JadeSerpentIndex;
                var world = new PveFixedWorld(7, false, null, true);
                var fighters = (PveFixedFighter[])typeof(PveFixedWorld).GetField("fighters", flags).GetValue(world);
                for (int i = 1; i < fighters.Length; i++) fighters[i].alive = false;
                var state = world.RenderState(); var parts = state.snakes[0].segments;
                Require(SkinVisual.Sprite(SkinCatalog.JadeSerpentIndex) != null && parts.Count > 3, "jade surface fixture requires body art");
                for (int i = 0; i < parts.Count; i++) parts[i] = new Point(0, -i);
                renderer.Draw(state, "you");
                var vertices = (System.Collections.Generic.List<Vector3>)typeof(ArenaRenderer).GetField("jadeVertices", flags).GetValue(renderer);
                var triangles = (System.Collections.Generic.List<int>)typeof(ArenaRenderer).GetField("jadeTriangles", flags).GetValue(renderer);
                var scales = (System.Collections.Generic.List<Matrix4x4>)typeof(ArenaRenderer).GetField("jadeScales", flags).GetValue(renderer);
                Require(vertices.Count == parts.Count * 12 && triangles.Count == (parts.Count - 1) * 12 * 6,
                    "jade surface did not connect each body ring");
                Require(scales.Count > 0 && scales.Count < parts.Count, "jade body detail should remain sparse");
                // The raised ovals are the only surface detail on the jade tube,
                // so they must actually read against the body colour (plan's
                // repeated "身体仍偏光滑、鳞片细节较简单"). Every other skin
                // tints its scales toward white; mirror that contrast here.
                var jadeScaleMat = (Material)typeof(ArenaRenderer).GetField("jadeScaleMaterial", flags).GetValue(renderer);
                var jadeBodyMat = ((Material[])typeof(ArenaRenderer).GetField("bodyMaterials", flags).GetValue(renderer))[10];
                Vector3 scaleRgb = new Vector3(jadeScaleMat.color.r, jadeScaleMat.color.g, jadeScaleMat.color.b);
                Vector3 bodyRgb = new Vector3(jadeBodyMat.color.r, jadeBodyMat.color.g, jadeBodyMat.color.b);
                Require((scaleRgb - bodyRgb).magnitude >= .35f && jadeScaleMat.IsKeywordEnabled("_EMISSION"),
                    "jade raised scales blend into the body tube and read as a smooth surface");
                for (int i = 0; i < parts.Count; i++)
                {
                    Vector3 center = (vertices[i * 12] + vertices[i * 12 + 6]) * .5f;
                    Require(Mathf.Abs(center.x - parts[i].x) < .001f && Mathf.Abs(center.z - parts[i].y) < .001f,
                        "jade ring departed from its body centre");
                }
                // The continuous tube must nest under the head art: its leading
                // ring has to be narrower than the neck behind it, otherwise the
                // widest ring sits at the head and shows a flat transverse cut
                // beside the character on sharp turns. Half-extent is the
                // distance from the ring centre to its first surface vertex
                // (the ring is built with cos(0)==1 on the side axis).
                float RingHalf(int i) => (vertices[i * 12] - (vertices[i * 12] + vertices[i * 12 + 6]) * .5f).magnitude;
                Require(RingHalf(0) < RingHalf(1) && RingHalf(1) < RingHalf(2) && RingHalf(2) <= RingHalf(3) + .001f,
                    "jade head junction did not taper the leading ring into the neck");
                // Edible/danger markers must follow the tapered surface too, not
                // float above it at the full-width height (plan P0#2 item 5). A
                // weak segment on the shrunken neck ring must place its marker
                // just above that ring's own top vertex.
                var weakSegments = (System.Collections.Generic.List<bool>)typeof(SnakeState).GetField("strengthWeakSegments", flags).GetValue(state.snakes[0]);
                Require(weakSegments.Count > 5, "jade marker fixture needs enough segments");
                weakSegments[1] = true; weakSegments[5] = true;
                renderer.Draw(state, "you");
                var weakPoints = (System.Collections.Generic.List<Matrix4x4>)typeof(ArenaRenderer).GetField("weakPoints", flags).GetValue(renderer);
                float RingTop(int i)
                {
                    float top = float.NegativeInfinity;
                    for (int j = 0; j < 12; j++) top = Mathf.Max(top, vertices[i * 12 + j].y);
                    return top;
                }
                int neckMarker = weakPoints.FindIndex(m => Mathf.Abs(m.m03 - parts[1].x) < .001f && Mathf.Abs(m.m23 - parts[1].y) < .001f);
                Require(neckMarker >= 0, "neck weak marker was not rendered");
                Require(Mathf.Abs(weakPoints[neckMarker].m13 - (RingTop(1) + .20f)) < .01f,
                    "neck weak marker floated above the tapered jade surface");
                weakSegments[1] = false; weakSegments[5] = false;
                Vector3 a = vertices[triangles[0]], b = vertices[triangles[1]], c = vertices[triangles[2]];
                Require(Vector3.Dot(Vector3.Cross(b - a, c - a), vertices[0] - new Vector3(0, .30f, 0)) > 0f,
                    "jade surface faces inward");
                var curved = new PveFixedWorld(8, false, null, true);
                var curvedFighters = (PveFixedFighter[])typeof(PveFixedWorld).GetField("fighters", flags).GetValue(curved);
                for (int i = 1; i < curvedFighters.Length; i++) curvedFighters[i].alive = false;
                var curvedState = curved.RenderState(); var curvedParts = curvedState.snakes[0].segments;
                curvedParts.Clear();
                for (int i = 0; i < 52; i++)
                    curvedParts.Add(new Point(12f * Mathf.Sin(i * .08f), 12f * (1f - Mathf.Cos(i * .08f))));
                renderer.Draw(curvedState, "you");
                for (int i = 0; i < curvedParts.Count; i++)
                {
                    Vector3 center = (vertices[i * 12] + vertices[i * 12 + 6]) * .5f;
                    Require(Mathf.Abs(center.x - curvedParts[i].x) < .001f && Mathf.Abs(center.z - curvedParts[i].y) < .001f,
                        "curved jade ring departed from its body centre");
                }
                mesh = (Mesh)typeof(ArenaRenderer).GetField("jadeBodyMesh", flags).GetValue(renderer);
                Require(mesh != null && mesh.vertexCount == vertices.Count, "jade mesh was not drawn");
                curvedState.snakes[0].alive = false; renderer.Draw(curvedState, "you");
                Require(vertices.Count == 0 && triangles.Count == 0 && scales.Count == 0, "dead snake retained stale jade geometry");
                typeof(ArenaRenderer).GetMethod("OnDestroy", flags).Invoke(renderer, null);
                Debug.Log("PASS Unity jade body surface follows centres and clears after death");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
            Require(mesh == null, "jade body mesh leaked after renderer destruction");
        }

        private static void TestCharacterSegmentOrientation()
        {
            var root = new GameObject("Character segment orientation regression");
            try
            {
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var renderer = root.AddComponent<ArenaRenderer>();
                typeof(ArenaRenderer).GetMethod("Initialize", flags).Invoke(renderer, null);
                renderer.StrengthBodyVisual = true; renderer.ReducedEffects = true; renderer.SelectedSkin = 0;
                var world = new PveFixedWorld(7, false, null, true);
                var fighters = (PveFixedFighter[])typeof(PveFixedWorld).GetField("fighters", flags).GetValue(world);
                for (int i = 1; i < fighters.Length; i++) fighters[i].alive = false;
                var state = world.RenderState(); var parts = state.snakes[0].segments;
                Require(parts.Count > 2 && SkinVisual.Sprite(0) != null, "orientation fixture requires a character and body");
                for (int i = 2; i < parts.Count; i++) parts[i] = new Point(-100 - i, -100);
                parts[0] = new Point(3, 5); parts[1] = new Point(3, 4); renderer.Draw(state, "you");
                // Both neighbours change on the same frame; the prior head
                // is deliberately on the opposite side of the new segment.
                parts[0] = new Point(6, 6); parts[1] = new Point(5, 6); renderer.Draw(state, "you");
                var bodies = (System.Collections.Generic.List<Matrix4x4>[])typeof(ArenaRenderer).GetField("bodies", flags).GetValue(renderer);
                bool found = false;
                foreach (var body in bodies[11])
                {
                    Vector3 p = body.GetColumn(3);
                    if (Mathf.Abs(p.x - 5f) > .001f || Mathf.Abs(p.z - 6f) > .001f) continue;
                    Vector3 direction = body.MultiplyVector(Vector3.forward).normalized;
                    Require(direction.x > .999f && Mathf.Abs(direction.z) < .001f,
                        "character segment faced a previous-frame neighbour after a turn");
                    found = true;
                }
                Require(found, "turned character segment was not rendered");
                Debug.Log("PASS Unity character body segments use current-frame neighbours");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        // Diagnostic probe: quantify how strongly the default character body
        // silhouette scallops between separately lit body primitives.
        private static void TestCharacterBodySilhouetteProbe()
        {
            var root = new GameObject("Character body silhouette probe");
            try
            {
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var renderer = root.AddComponent<ArenaRenderer>();
                typeof(ArenaRenderer).GetMethod("Initialize", flags).Invoke(renderer, null);
                renderer.StrengthBodyVisual = true; renderer.ReducedEffects = true; renderer.SelectedSkin = 0; renderer.MotionPaused = true;
                var world = new PveFixedWorld(7, false, null, true);
                var fighters = (PveFixedFighter[])typeof(PveFixedWorld).GetField("fighters", flags).GetValue(world);
                for (int i = 1; i < fighters.Length; i++) fighters[i].alive = false;
                var state = world.RenderState();
                var parts = state.snakes[0].segments;
                parts.Clear();
                for (int i = 0; i < 24; i++) parts.Add(new Point(i, 0));
                renderer.Draw(state, "you"); renderer.Draw(state, "you");
                var bodyBatches = (System.Collections.Generic.List<Matrix4x4>[])typeof(ArenaRenderer).GetField("bodies", flags).GetValue(renderer);
                var linkBatches = (System.Collections.Generic.List<Matrix4x4>[])typeof(ArenaRenderer).GetField("links", flags).GetValue(renderer);
                // The sprite path skips the head ellipsoid (i == 0), so there
                // are segmentCount-1 ellipsoids; the rest of bodies[color] are
                // the inter-segment bridges. Split exactly so the scallop metric
                // reads bead centres against bead midpoints, not bridge centres.
                int segmentCount = parts.Count;
                int ellipsoidCount = segmentCount - 1;
                var prims = new System.Collections.Generic.List<Matrix4x4>();
                for (int i = 0; i < ellipsoidCount && i < bodyBatches[11].Count; i++) prims.Add(bodyBatches[11][i]);
                for (int i = ellipsoidCount; i < bodyBatches[11].Count; i++) prims.Add(bodyBatches[11][i]);
                foreach (var batch in linkBatches) prims.AddRange(batch);
                float Width(float x)
                {
                    float best = 0f;
                    foreach (var m in prims)
                    {
                        Vector3 c = m.GetColumn(3);
                        float halfA = m.MultiplyVector(Vector3.forward).magnitude * .5f;
                        float halfL = m.MultiplyVector(Vector3.right).magnitude * .5f;
                        if (halfA < 1e-4f) continue;
                        float dx = x - c.x;
                        if (Mathf.Abs(dx) >= halfA) continue;
                        best = Mathf.Max(best, halfL * Mathf.Sqrt(1f - (dx / halfA) * (dx / halfA)));
                    }
                    return best;
                }
                // Vertical top silhouette: at a query x, the highest point any
                // body primitive rises to. Beading shows as a periodic ridge.
                float Top(float x)
                {
                    float best = float.NegativeInfinity;
                    foreach (var m in prims)
                    {
                        Vector3 c = m.GetColumn(3);
                        float halfA = m.MultiplyVector(Vector3.forward).magnitude * .5f;
                        float halfV = m.MultiplyVector(Vector3.up).magnitude * .5f;
                        if (halfA < 1e-4f) continue;
                        float dx = x - c.x;
                        if (Mathf.Abs(dx) >= halfA) continue;
                        best = Mathf.Max(best, c.y + halfV * Mathf.Sqrt(1f - (dx / halfA) * (dx / halfA)));
                    }
                    return best;
                }
                var centers = new System.Collections.Generic.List<float>();
                for (int i = 0; i < ellipsoidCount; i++) centers.Add(bodyBatches[11][i].GetColumn(3).x);
                centers.Sort();
                float mean = 0f, max = 0f; int n = 0;
                float vMean = 0f, vMax = 0f; int vn = 0;
                for (int i = 0; i + 1 < centers.Count; i++)
                {
                    if (centers[i] < 4f || centers[i] > 16f) continue;
                    float peak = Width(centers[i]);
                    float valley = Width((centers[i] + centers[i + 1]) * .5f);
                    if (peak < 1e-4f) continue;
                    float s = 1f - valley / peak;
                    mean += s; max = Mathf.Max(max, s); n++;
                    float tp = Top(centers[i]);
                    float tv = Top((centers[i] + centers[i + 1]) * .5f);
                    if (tp > -1e8f && tv > -1e8f && tp > 1e-4f)
                    {
                        float vs = (tp - tv) / tp;
                        vMean += vs; vMax = Mathf.Max(vMax, vs); vn++;
                    }
                }
                if (n > 0) mean /= n;
                if (vn > 0) vMean /= vn;
                int linkTotal = 0, bodyTotal = 0;
                foreach (var batch in bodyBatches) bodyTotal += batch.Count;
                foreach (var batch in linkBatches) linkTotal += batch.Count;
                Debug.Log("PROBE body silhouette beading mean=" + mean.ToString("F4") + " max=" + max.ToString("F4") +
                    " topMean=" + vMean.ToString("F4") + " topMax=" + vMax.ToString("F4") +
                    " bodies=" + bodyTotal + " links=" + linkTotal + " b11=" + bodyBatches[11].Count + " l11=" + linkBatches[11].Count);
                Require(n > 0 && mean < .01f, "body silhouette shows bead scallops (mean=" + mean.ToString("F4") + ")");
                Require(max < .02f, "body silhouette bead valley too deep (max=" + max.ToString("F4") + ")");
                Require(vn > 0 && vMax < .01f, "body silhouette shows a periodic top ridge (topMax=" + vMax.ToString("F4") + ")");
                Debug.Log("PASS Unity default body silhouette is a smooth tube with bridged segments");

                // Turning check: the plan requires validating the join on a
                // curved body, where a bead/bridge mismatch can open an outer
                // gap the straight test never sees. Rebuild the same 24-centre
                // body along a ~172-degree arc and measure the necking with a
                // direction-independent perpendicular half-extent.
                parts.Clear();
                const float radius = 8f;
                for (int i = 0; i < 24; i++)
                {
                    float a = i / radius;
                    parts.Add(new Point(radius * Mathf.Sin(a), radius * (1f - Mathf.Cos(a))));
                }
                renderer.Draw(state, "you"); renderer.Draw(state, "you");
                prims.Clear();
                for (int i = 0; i < ellipsoidCount && i < bodyBatches[11].Count; i++) prims.Add(bodyBatches[11][i]);
                for (int i = ellipsoidCount; i < bodyBatches[11].Count; i++) prims.Add(bodyBatches[11][i]);
                foreach (var batch in linkBatches) prims.AddRange(batch);
                // Half-extent of the union from p along in-plane unit direction u,
                // solved against each rotated ellipsoid's quadratic.
                float Extent(Vector3 p, Vector3 u)
                {
                    float best = 0f;
                    foreach (var m in prims)
                    {
                        Vector3 c = m.GetColumn(3);
                        Vector3 ax = m.MultiplyVector(Vector3.right), ay = m.MultiplyVector(Vector3.up), az = m.MultiplyVector(Vector3.forward);
                        float sa = ax.magnitude * .5f, sb = ay.magnitude * .5f, sd = az.magnitude * .5f;
                        if (sa < 1e-4f || sd < 1e-4f) continue;
                        Vector3 e1 = ax / (sa * 2f), e2 = ay / (sb * 2f), e3 = az / (sd * 2f);
                        Vector3 dp = p - c;
                        float A = Mathf.Pow(Vector3.Dot(u, e1) / sa, 2f) + Mathf.Pow(Vector3.Dot(u, e2) / sb, 2f) + Mathf.Pow(Vector3.Dot(u, e3) / sd, 2f);
                        float B = 2f * (Vector3.Dot(dp, e1) * Vector3.Dot(u, e1) / (sa * sa) + Vector3.Dot(dp, e2) * Vector3.Dot(u, e2) / (sb * sb) + Vector3.Dot(dp, e3) * Vector3.Dot(u, e3) / (sd * sd));
                        float C = Mathf.Pow(Vector3.Dot(dp, e1) / sa, 2f) + Mathf.Pow(Vector3.Dot(dp, e2) / sb, 2f) + Mathf.Pow(Vector3.Dot(dp, e3) / sd, 2f) - 1f;
                        if (A < 1e-8f) continue;
                        float disc = B * B - 4f * A * C;
                        if (disc < 0f) continue;
                        float t = (-B + Mathf.Sqrt(disc)) / (2f * A);
                        if (t > 0f) best = Mathf.Max(best, t);
                    }
                    return best;
                }
                float cMean = 0f, cMax = 0f; int cn = 0; int cWorst = -1;
                // Skip the head-adjacent neck (intentional widening) and the
                // tapered tail, matching the straight test's mid-body window.
                for (int i = 5; i + 1 < ellipsoidCount - 5; i++)
                {
                    Vector3 a0 = bodyBatches[11][i].GetColumn(3), a1 = bodyBatches[11][i + 1].GetColumn(3);
                    Vector3 chord = a1 - a0; chord.y = 0f;
                    if (chord.sqrMagnitude < 1e-4f) continue;
                    chord.Normalize();
                    Vector3 perp = new Vector3(-chord.z, 0f, chord.x);
                    float peak = Mathf.Max(Extent(a0, perp), Extent(a1, perp));
                    float valley = Extent((a0 + a1) * .5f, perp);
                    if (peak < 1e-4f) continue;
                    float s = 1f - valley / peak;
                    if (s > cMax) cWorst = i;
                    cMean += s; cMax = Mathf.Max(cMax, s); cn++;
                }
                if (cn > 0) cMean /= cn;
                Debug.Log("PROBE curved body silhouette beading mean=" + cMean.ToString("F4") + " max=" + cMax.ToString("F4") + " n=" + cn + " worst=" + cWorst);
                Require(cn > 0 && cMean < .01f, "curved body silhouette shows bead scallops (mean=" + cMean.ToString("F4") + ")");
                Require(cMax < .02f, "curved body silhouette bead valley too deep (max=" + cMax.ToString("F4") + ")");
                Debug.Log("PASS Unity curved body silhouette stays a smooth tube");

                // Body-size sweep: the plan requires the join to hold across
                // different body sizes. GrowthView.BodyScale raises the body
                // width with segment count, so rebuilding straight bodies of
                // several lengths exercises the small/medium/large silhouettes.
                float sizeWorst = 0f; string sizeLog = "";
                foreach (int count in new[] { 12, 24, 48 })
                {
                    parts.Clear();
                    for (int i = 0; i < count; i++) parts.Add(new Point(i, 0));
                    renderer.Draw(state, "you"); renderer.Draw(state, "you");
                    prims.Clear();
                    int ell = count - 1;
                    for (int i = 0; i < ell && i < bodyBatches[11].Count; i++) prims.Add(bodyBatches[11][i]);
                    for (int i = ell; i < bodyBatches[11].Count; i++) prims.Add(bodyBatches[11][i]);
                    foreach (var batch in linkBatches) prims.AddRange(batch);
                    var cs = new System.Collections.Generic.List<float>();
                    for (int i = 0; i < ell; i++) cs.Add(bodyBatches[11][i].GetColumn(3).x);
                    cs.Sort();
                    // Taper-canceled beading: compare each mid-gap width to the
                    // average of the two bead centres it sits between. A smooth
                    // body taper leaves that ratio ~1, so any dip reported here
                    // is real scalloping, not the intended tail narrowing.
                    float m = 0f; int mn = 0;
                    for (int i = 0; i + 1 < cs.Count; i++)
                    {
                        if (cs[i] < 6f || cs[i] > count - 3f) continue;
                        float w0 = Width(cs[i]), w1 = Width(cs[i + 1]);
                        float valley = Width((cs[i] + cs[i + 1]) * .5f);
                        float expected = (w0 + w1) * .5f;
                        if (expected < 1e-4f) continue;
                        m += 1f - valley / expected; mn++;
                    }
                    if (mn > 0) m /= mn;
                    sizeWorst = Mathf.Max(sizeWorst, m);
                    sizeLog += " n" + count + "=" + m.ToString("F4");
                }
                Debug.Log("PROBE body size sweep beading" + sizeLog + " worst=" + sizeWorst.ToString("F4"));
                Require(sizeWorst < .01f, "body silhouette beading grows with body size (worst=" + sizeWorst.ToString("F4") + ")");
                Debug.Log("PASS Unity body silhouette stays smooth across body sizes");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestFirstBiteGuidanceVisual()
        {
            var root = new GameObject("Nearby first bite guidance regression");
            try
            {
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var renderer = root.AddComponent<ArenaRenderer>();
                typeof(ArenaRenderer).GetMethod("Initialize", flags).Invoke(renderer, null);
                renderer.StrengthBodyVisual = true; renderer.GuideFirstBite = true; renderer.ReducedEffects = true;
                var world = new PveFixedWorld(7, false, null, true, localAdvantage: true, localOpeningFood: true,
                    localOpeningEncounter: true, localRecoverySupply: true, localSafeRecovery: true, localAlignedStart: true,
                    localCappedStart: true, localStableBlocked: true, localRecoveryPriority: true, localSqueezeEscape: true,
                    localMultiBite: true, localHeadTieAfterBite: true, localOpeningBoost: true, localFreeBoost: true);
                var fighters = (PveFixedFighter[])typeof(PveFixedWorld).GetField("fighters", flags).GetValue(world);
                fighters[0] = new PveFixedFighter("you", new PveFixedMotion(0, 0, 0, 16));
                fighters[1] = new PveFixedFighter("bot-1", new PveFixedMotion(5000, 0, 0, 16));
                for (int i = 2; i < fighters.Length; i++) fighters[i].alive = false;
                var state = world.RenderState(); renderer.Draw(state, "you");
                var ring = (LineRenderer)typeof(ArenaRenderer).GetField("firstBiteRing", flags).GetValue(renderer);
                Require(ring.enabled, "nearby actual weak body was not highlighted");
                Vector3 center = (ring.GetPosition(0) + ring.GetPosition(ring.positionCount / 2)) * .5f;
                var target = state.snakes[1];
                var marks = (System.Collections.Generic.List<bool>)typeof(SnakeState).GetField("strengthWeakSegments", flags).GetValue(target);
                bool marked = false; float closest = 100f;
                for (int i = 1; i < target.segments.Count && i < marks.Count; i++)
                {
                    if (!marks[i]) continue;
                    var point = target.segments[i]; float distance = point.x * point.x + point.y * point.y;
                    if (distance >= 4f) closest = Mathf.Min(closest, distance);
                    if (Mathf.Abs(point.x - center.x) < .01f && Mathf.Abs(point.y - center.z) < .01f) marked = true;
                }
                Require(marked && Mathf.Abs(center.x * center.x + center.z * center.z - closest) < .01f,
                    "guidance did not follow the nearest currently eligible body segment");
                var bodyBatches = (System.Collections.Generic.List<Matrix4x4>[])typeof(ArenaRenderer).GetField("bodies", flags).GetValue(renderer);
                bool visibleBody = false;
                foreach (var batch in bodyBatches)
                    foreach (var body in batch)
                    {
                        Vector3 position = body.GetColumn(3);
                        if (Mathf.Abs(position.x - center.x) > .01f || Mathf.Abs(position.z - center.z) > .01f || Mathf.Abs(position.y - .30f) > .01f) continue;
                        float bodyTop = position.y + body.lossyScale.y * .5f;
                        Require(center.y > bodyTop + .10f, "first-bite guide is buried inside the character body");
                        visibleBody = true;
                    }
                Require(visibleBody, "eligible character body segment was not rendered at its real location");
                var player = state.snakes[0];
                var head = player.segments[0]; var first = player.segments[1];
                float neckX = (head.x + first.x) * .5f, neckZ = (head.y + first.y) * .5f;
                bool neckConnected = false;
                foreach (var batch in bodyBatches)
                    foreach (var link in batch)
                    {
                        Vector3 position = link.GetColumn(3);
                        if (Mathf.Abs(position.x - neckX) < .01f && Mathf.Abs(position.z - neckZ) < .01f && Mathf.Abs(position.y - .30f) < .01f)
                            neckConnected = true;
                    }
                Require(neckConnected, "character head and first body segment are not connected");
                float NeckHeight()
                {
                    foreach (var batch in bodyBatches)
                        foreach (var body in batch)
                        {
                            Vector3 p = body.GetColumn(3);
                            if (Mathf.Abs(p.x - neckX) < .01f && Mathf.Abs(p.z - neckZ) < .01f) return p.y;
                        }
                    throw new Exception("Missing character neck");
                }
                var visualClock = (ArenaVisualClock)typeof(ArenaRenderer).GetField("visualClock", flags).GetValue(renderer);
                renderer.ReducedEffects = false; visualClock.Advance(.12f, false); renderer.Draw(state, "you");
                float movingNeck = NeckHeight();
                renderer.MotionPaused = true; visualClock.Advance(2f, true); renderer.Draw(state, "you");
                Require(Mathf.Abs(NeckHeight() - movingNeck) < .0001f, "paused character neck kept moving");
                renderer.MotionPaused = false; renderer.ReducedEffects = true; renderer.Draw(state, "you");
                Require(renderer.FirstBiteTarget(state) == "bot-1" && renderer.FirstBiteTarget(new ArenaState()) == "",
                    "guide ownership leaked to a different world");
                var candidates = new System.Collections.Generic.List<int>();
                for (int i = 1; i < marks.Count; i++) if (marks[i]) { candidates.Add(i); target.segments[i] = new Point(20, 20); }
                Require(candidates.Count >= 2, "weak body fixture needs two eligible segments");
                int a = candidates[0], b = candidates[1];
                target.segments[a] = new Point(4f, 0); target.segments[b] = new Point(4.1f, 0);
                renderer.GuideFirstBite = false; renderer.Draw(state, "you");
                renderer.GuideFirstBite = true; renderer.Draw(state, "you");
                var selected = typeof(ArenaRenderer).GetField("firstBiteSegment", flags);
                Require((int)selected.GetValue(renderer) == a, "guide did not initially select closest segment");
                target.segments[a] = new Point(4.1f, 0); target.segments[b] = new Point(4f, 0); renderer.Draw(state, "you");
                Require((int)selected.GetValue(renderer) == a, "guide flickered when similar targets exchanged distance order");
                // The deliberate 2-unit close-range floor must never black out
                // guidance: when the nearest edible segment is inside that
                // excluded band, a farther in-band segment keeps the ring lit.
                // (Measurement over 3200 scripted rounds found the floor never
                // makes the guide globally absent while edible body exists,
                // because eligible body segments are contiguous-spaced.)
                target.segments[a] = new Point(1.5f, 0); target.segments[b] = new Point(3f, 0);
                renderer.GuideFirstBite = false; renderer.Draw(state, "you");
                renderer.GuideFirstBite = true; renderer.Draw(state, "you");
                Require(ring.enabled && (int)selected.GetValue(renderer) == b,
                    "close-range floor blacked out guidance while an in-band weak segment existed");
                target.segments[a] = new Point(4f, 0); target.segments[b] = new Point(4.1f, 0);
                renderer.GuideFirstBite = false; renderer.Draw(state, "you");
                renderer.GuideFirstBite = true; renderer.Draw(state, "you");
                Require(ring.enabled && (int)selected.GetValue(renderer) == a, "guide did not resume after the close-range floor");
                target.segments[a] = new Point(16f, 0); renderer.Draw(state, "you");
                Require((int)selected.GetValue(renderer) == b, "guide retained an out-of-range segment");
                var hudProperty = typeof(ArenaRenderer).GetProperty("FirstBiteHudBounds", flags);
                var guideCamera = (Camera)typeof(ArenaRenderer).GetField("view", flags).GetValue(renderer);
                Vector3 chosenCenter = (ring.GetPosition(0) + ring.GetPosition(ring.positionCount / 2)) * .5f;
                Vector3 chosenPixel = guideCamera.WorldToScreenPoint(chosenCenter);
                hudProperty.SetValue(renderer, new[] { new Rect(chosenPixel.x - 1, chosenPixel.y - 1, 2, 2) });
                renderer.Draw(state, "you");
                Require(!ring.enabled && renderer.FirstBiteTarget(state) == "", "covered weak point kept its nearby guide");
                target.segments[a] = new Point(8f, 0);
                renderer.Draw(state, "you");
                Require(ring.enabled && (int)selected.GetValue(renderer) == a, "guide failed to select an uncovered weak point");
                target.segments[a] = new Point(16f, 0);
                hudProperty.SetValue(renderer, null); renderer.Draw(state, "you");
                Require(ring.enabled && (int)selected.GetValue(renderer) == b, "uncovered weak point did not restore guidance");
                var hudMethod = typeof(SnakeGameApp).GetMethod("FirstBiteHudBounds", BindingFlags.Static | BindingFlags.NonPublic);
                var hudRects = new Rect[7];
                var contact = new Rect(190, 520, 700, 90); var headline = new Rect(250, 430, 580, 110);
                hudMethod.Invoke(null, new object[] { hudRects, new Rect(10, 20, 300, 600), 320f, 640f, true, contact, headline });
                var clearMethod = typeof(ArenaRenderer).GetMethod("FirstBiteClearOfHud", BindingFlags.Static | BindingFlags.NonPublic);
                foreach (var obstacle in hudRects)
                    Require(obstacle.width > 0 && obstacle.height > 0 &&
                        !(bool)clearMethod.Invoke(null, new object[] { new Vector3(obstacle.center.x, obstacle.center.y, 1), hudRects, 0f }),
                        "fixed HUD area did not block the guide");
                Require(!(bool)clearMethod.Invoke(null, new object[] { new Vector3(hudRects[2].xMin - 2, hudRects[2].center.y, 1), new[] { hudRects[2] }, 3f }),
                    "ring radius was ignored near a HUD edge");
                hudMethod.Invoke(null, new object[] { hudRects, new Rect(10, 20, 300, 600), 320f, 640f, false, default(Rect), default(Rect) });
                Require(hudRects[4].width == 0 && hudRects[5].width == 0 && hudRects[6].width == 0,
                    "hidden transient panels left stale obstacles");
                // Project a temporary combat panel over the currently selected
                // real weak segment, then let the renderer choose an alternative.
                var fromPixels = typeof(SnakeGameApp).GetMethod("NameplateVirtualBounds", BindingFlags.Static | BindingFlags.NonPublic);
                var fullScreen = new Rect(0, 0, Screen.width, Screen.height);
                var blockedPixels = new Rect(chosenPixel.x - 1, chosenPixel.y - 1, 2, 2);
                var virtualPanel = (Rect)fromPixels.Invoke(null, new object[] { blockedPixels, fullScreen, (float)Screen.width, (float)Screen.height });
                hudMethod.Invoke(null, new object[] { hudRects, fullScreen, (float)Screen.width, (float)Screen.height, false, virtualPanel, default(Rect) });
                hudProperty.SetValue(renderer, new[] { hudRects[5] }); renderer.Draw(state, "you");
                Require(!ring.enabled, "transient combat panel did not hide the covered first-bite cue");
                target.segments[a] = new Point(8f, 0); renderer.Draw(state, "you");
                Require(ring.enabled && (int)selected.GetValue(renderer) == a, "transient panel prevented an uncovered alternative");
                target.segments[a] = new Point(16f, 0); hudProperty.SetValue(renderer, null); renderer.Draw(state, "you");
                Require(ring.enabled && (int)selected.GetValue(renderer) == b, "guide did not return after transient panel cleared");
                var screenCheck = typeof(ArenaRenderer).GetMethod("FirstBitePointOnScreen", BindingFlags.Static | BindingFlags.NonPublic);
                bool OnScreen(Vector3 p, Rect safe, bool previous = false, float radius = 0f) => (bool)screenCheck.Invoke(null, new object[] { p, safe, 200f, 400f, previous, radius });
                var inset = new Rect(10, 20, 180, 350);
                Require(OnScreen(new Vector3(20, 30, 1), inset) && !OnScreen(new Vector3(5, 30, 1), inset) &&
                    !OnScreen(new Vector3(20, 30, -1), inset) && !OnScreen(new Vector3(float.NaN, 30, 1), inset) &&
                    OnScreen(new Vector3(10, 10, 1), new Rect()) &&
                    !OnScreen(new Vector3(12, 30, 1), inset) && OnScreen(new Vector3(12, 30, 1), inset, true) &&
                    !OnScreen(new Vector3(9, 30, 1), inset, true), "first-bite safe-area hysteresis failed");
                Require(!OnScreen(new Vector3(19, 100, 1), inset, true, 10f) &&
                    OnScreen(new Vector3(20, 100, 1), inset, true, 10f) &&
                    !OnScreen(new Vector3(21, 100, 1), inset, false, 10f) &&
                    OnScreen(new Vector3(25, 100, 1), inset, false, 10f) &&
                    !OnScreen(new Vector3(100, 100, 1), inset, false, float.NaN) &&
                    !OnScreen(new Vector3(100, 100, 1), inset, false, -1f),
                    "first-bite ring radius or edge hysteresis was ignored");
                if (Screen.width > 0 && Screen.height > 0)
                {
                    var view = (Camera)typeof(ArenaRenderer).GetField("view", flags).GetValue(renderer);
                    var oldPosition = view.transform.position; float oldSize = view.orthographicSize;
                    renderer.MotionPaused = true;
                    view.orthographicSize = 30f; view.transform.position = new Vector3(12f, oldPosition.y, oldPosition.z);
                    target.segments[a] = new Point(12f, 0); target.segments[b] = new Point(16f, 0);
                    renderer.GuideFirstBite = false; renderer.Draw(state, "you");
                    renderer.GuideFirstBite = true; renderer.Draw(state, "you");
                    Require(ring.enabled && (int)selected.GetValue(renderer) == a, "guide did not include a visible weak point beyond ten units");
                    target.segments[a] = new Point(15f, 0); renderer.Draw(state, "you");
                    Require(!ring.enabled, "guide exceeded its fifteen-unit limit");
                    view.orthographicSize = 3f; view.transform.position = new Vector3(4.5f, oldPosition.y, oldPosition.z);
                    target.segments[a] = new Point(-3f, 0); target.segments[b] = new Point(4.5f, 0);
                    renderer.GuideFirstBite = false; renderer.Draw(state, "you");
                    renderer.GuideFirstBite = true; renderer.Draw(state, "you");
                    Require(ring.enabled && (int)selected.GetValue(renderer) == b, "guide chose an offscreen segment over a visible one");
                    Rect safe = Screen.safeArea;
                    if (safe.width <= 0 || safe.height <= 0) safe = new Rect(0, 0, Screen.width, Screen.height);
                    float edgeMargin = Mathf.Min(safe.width, safe.height) * .025f;
                    Vector3 bPixel = view.WorldToScreenPoint(new Vector3(4.5f, .49f, 0));
                    float ringPadding = Screen.height * .45f / view.orthographicSize;
                    float shift = (bPixel.x - (safe.xMin + ringPadding + edgeMargin * .5f)) * 2f * view.orthographicSize / Screen.height;
                    view.transform.position += new Vector3(shift, 0, 0); renderer.Draw(state, "you");
                    Require(ring.enabled && (int)selected.GetValue(renderer) == b, "existing guide flickered in edge margin");
                    renderer.GuideFirstBite = false; renderer.Draw(state, "you");
                    renderer.GuideFirstBite = true; renderer.Draw(state, "you");
                    Require(!ring.enabled, "new guide entered before reaching the inner margin");
                    view.transform.position = new Vector3(4.5f, oldPosition.y, oldPosition.z); renderer.Draw(state, "you");
                    Require(ring.enabled && (int)selected.GetValue(renderer) == b, "guide did not enter inside the margin");
                    target.segments[b] = new Point(-4f, 0); renderer.Draw(state, "you");
                    Require(!ring.enabled && renderer.FirstBiteTarget(state) == "", "offscreen-only target retained nearby guide");
                    view.orthographicSize = oldSize; view.transform.position = oldPosition; renderer.MotionPaused = false;
                    target.segments[a] = new Point(16f, 0); target.segments[b] = new Point(4f, 0); renderer.Draw(state, "you");
                    Require(ring.enabled && (int)selected.GetValue(renderer) == b, "guide did not return when a target became visible");
                }
                fighters[1].shieldTicks = 100; renderer.Draw(world.RenderState(), "you");
                Require(!ring.enabled, "guidance highlighted a protected opponent");
                Require(renderer.FirstBiteTarget(state) == "", "protected target retained a misleading owner label");
                fighters[1].shieldTicks = 0; fighters[1].alive = false; renderer.Draw(world.RenderState(), "you");
                Require(!ring.enabled && renderer.FirstBiteTarget(state) == "", "guidance retained an eliminated opponent");
                fighters[1].alive = true; renderer.Draw(world.RenderState(), "you");
                Require(ring.enabled && renderer.FirstBiteTarget(state) == "bot-1", "guidance failed to return when a valid target reappeared");
                fighters[1].shieldTicks = 0; fighters[0].shieldTicks = 100; renderer.Draw(world.RenderState(), "you");
                Require(!ring.enabled, "guidance appeared while the player was protected");
                // Default first-run combo (multi-opening + local growth + protected
                // bite): while the player is birth-protected, an unprotected
                // opponent's real body must light the actual ring. This contrasts
                // with the legacy world above and is the per-frame ring evidence the
                // 2026-12-08 missing-guide finding asked for.
                var combo = new PveFixedWorld(52, true, null, true, localAdvantage: true, localOpeningFood: true,
                    localOpeningEncounter: true, localRecoverySupply: true, localSafeRecovery: true, localAlignedStart: true,
                    localCappedStart: true, localStableBlocked: true, localRecoveryPriority: true, localSqueezeEscape: true,
                    localMultiBite: true, localHeadTieAfterBite: true, localOpeningBoost: true, localFreeBoost: true,
                    localOpeningDefense: true, localOpeningFruit: true, localGrowthLevel: 1, localMultiOpening: true, localProtectedBite: true);
                var comboFighters = (PveFixedFighter[])typeof(PveFixedWorld).GetField("fighters", flags).GetValue(combo);
                comboFighters[0] = new PveFixedFighter("you", new PveFixedMotion(0, 0, 0, 16)) { shieldTicks = 10 };
                comboFighters[1] = new PveFixedFighter("bot-1", new PveFixedMotion(5000, 0, 0, 16));
                for (int i = 2; i < comboFighters.Length; i++) comboFighters[i].alive = false;
                var comboState = combo.RenderState();
                var comboMarks = (System.Collections.Generic.List<bool>)typeof(SnakeState).GetField("strengthWeakSegments", flags).GetValue(comboState.snakes[1]);
                Require(combo.BirthProtectedBiteActive && comboMarks.Contains(true),
                    "default combo did not mark an edible opponent during birth protection");
                renderer.Draw(comboState, "you");
                Require(ring.enabled && renderer.FirstBiteTarget(comboState) == "bot-1",
                    "default combo did not light the first-bite ring during birth protection");
                Debug.Log("PASS default combo lights the first-bite ring during birth protection");
                fighters[0].shieldTicks = 0; state = world.RenderState();
                renderer.LegacyDangerWarning = false;
                typeof(ArenaState).GetField("strengthHeadThreat", flags).SetValue(state, "bot-1"); renderer.Draw(state, "you");
                Require(!ring.enabled, "first-bite guidance competed with a nearby lethal head warning");
                var danger = (LineRenderer)typeof(ArenaRenderer).GetField("dangerArrow", flags).GetValue(renderer);
                var overlay = (Material)typeof(ArenaRenderer).GetField("damageImpactMaterial", flags).GetValue(renderer);
                var fallback = (Material)typeof(ArenaRenderer).GetField("trailLineMaterial", flags).GetValue(renderer);
                Require(danger.enabled && Mathf.Abs(danger.widthMultiplier - .25f) < .001f &&
                    danger.startColor.r > danger.startColor.g && danger.sharedMaterial == (overlay != null ? overlay : fallback),
                    "head-threat arrow did not use its visible strength-mode presentation");
                state = world.RenderState(); renderer.GuideFirstBite = false; renderer.Draw(state, "you");
                Require(!ring.enabled, "disabled guidance remained visible");
                Debug.Log("PASS Unity first-bite guide follows eligible nearby body and respects protection");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestGameplayComparison()
        {
            var root = new GameObject("Offline comparison regression");
            try
            {
                var app = root.AddComponent<SnakeGameApp>();
                var api = root.AddComponent<GameApiClient>();
                var config = new GameConfiguration { experimentalComparison = true, apiUrl = "", serverUrl = "", allowDevLogin = false };
                Require(config.ComparisonPreview, "offline comparison was not enabled");
                config.apiUrl = "https://example.invalid"; Require(!config.ComparisonPreview, "comparison allowed a backend");
                config.apiUrl = ""; config.allowDevLogin = true; Require(!config.ComparisonPreview, "comparison allowed development login");
                config.allowDevLogin = false; config.experimentalFixedPve = true; Require(!config.ComparisonPreview, "comparison allowed overlapping modes");
                config.experimentalFixedPve = false; api.Configure(config);
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var type = typeof(SnakeGameApp);
                FieldInfo Field(string name) => type.GetField(name, flags) ?? throw new Exception("Missing field: " + name);
                void Call(string name, params object[] args) => type.GetMethod(name, flags).Invoke(app, args);
                Field("api").SetValue(app, api); Field("arenaRenderer").SetValue(app, root.AddComponent<ArenaRenderer>());
                Field("connection").SetValue(app, root.AddComponent<RoomConnection>());
                string pending = PlayerPrefs.GetString("snake.v3.pending", "");
                var profile = (PlayerProgress)Field("practiceProfile").GetValue(app);
                Call("StartMain"); Require((string)Field("frontPage").GetValue(app) == "comparison", "main entry did not open comparison");
                for (int variant = 0; variant < 4; variant++)
                {
                    Call("BeginComparison", variant);
                    var daily = (DailyMatch)Field("daily").GetValue(app);
                    bool capture = (bool)typeof(DailyMatch).GetField("captures", flags).GetValue(daily);
                    Require((int)Field("comparisonVariant").GetValue(app) == variant && capture == (variant == 1 || variant == 3) && Field("activeRun").GetValue(app) == null,
                        "comparison variant was not isolated or had incorrect capture rules");
                    foreach (var snake in daily.State.snakes)
                        Require(Mathf.Abs(snake.shield - (variant == 3 ? 4f : 3f)) < .001f, "opening shield was asymmetric or used by another variant");
                    Field("controlActions").SetValue(app, 1); Call("RecordResult");
                    Require(profile.completedMatches == 0 && !profile.tutorialComplete && PlayerPrefs.GetString("snake.v3.pending", "") == pending,
                        "comparison modified account or practice progression");
                    Require(((string)Field("resultNote").GetValue(app)).Contains("不计账号奖励"), "comparison reward state missing");
                    Call("BackToMenu");
                    Require((string)Field("frontPage").GetValue(app) == "comparison", "comparison did not return to selection");
                }
                Debug.Log("PASS Unity offline comparison is isolated and selectable");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestLocalStrengthBest()
        {
            string[] keys = { "snake.v3.bestBites.v16", "snake.v3.bestBites.v17", "snake.v3.bestBites.multiOpening1",
                "snake.v3.bestBites.growth1.level2", "snake.v3.bestBites.multiGrowth1.level2", "snake.v3.bestBites.protectedGrowth1.level2",
                "snake.v3.bestBites.protectedGrowth1.level3" };
            bool[] present = Array.ConvertAll(keys, PlayerPrefs.HasKey);
            int[] saved = Array.ConvertAll(keys, key => PlayerPrefs.GetInt(key, 0));
            try
            {
                foreach (string key in keys) PlayerPrefs.DeleteKey(key);
                var method = typeof(SnakeGameApp).GetMethod("SaveStrengthPracticeBest", BindingFlags.Static | BindingFlags.NonPublic);
                Require(method != null, "local best handler missing");
                PveFixedWorld World(bool guard, bool multi = false, int level = 0, bool protectedBite = false) => new PveFixedWorld(1, false, null, true, localAdvantage: true, localOpeningFood: true,
                    localOpeningEncounter: true, localRecoverySupply: true, localSafeRecovery: true, localAlignedStart: true,
                    localCappedStart: true, localStableBlocked: true, localRecoveryPriority: true, localSqueezeEscape: true,
                    localMultiBite: true, localHeadTieAfterBite: true, localOpeningBoost: true, localFreeBoost: true,
                    localOpeningDefense: true, localOpeningFruit: true, localBiteGuard: guard, localGrowthLevel: level, localMultiOpening: multi, localProtectedBite: protectedBite);
                string Save(PveFixedWorld world, bool first, int actions, bool offline) =>
                    (string)method.Invoke(null, new object[] { world, first, actions, offline });
                void Set(PveFixedWorld world, string property, object value) =>
                    typeof(PveFixedWorld).GetProperty(property).GetSetMethod(true).Invoke(world, new[] { value });
                var v16 = World(false); var v17 = World(true);
                Set(v16, "PlayerSegmentsEaten", 7);
                Require(Save(v16, false, 1, true) == "" && !PlayerPrefs.HasKey(keys[0]), "unfinished practice saved a record");
                Set(v16, "Finished", true);
                Require(Save(v16, true, 1, true) == "" && Save(v16, false, 0, true) == "" && Save(v16, false, 1, false) == "",
                    "tutorial, unattended or server run saved a local best");
                Require(Save(v16, false, 1, true) == "新纪录 · 本机普通局最高吞食 7 节" && PlayerPrefs.GetInt(keys[0]) == 7, "completed local best missing");
                Require(Save(v16, false, 1, true) == "本机普通局最高吞食 7 节", "equal result was incorrectly called a new record");
                Set(v16, "PlayerSegmentsEaten", 2);
                Require(Save(v16, false, 1, true) == "本机普通局最高吞食 7 节" && PlayerPrefs.GetInt(keys[0]) == 7, "lower result overwrote local best");
                Set(v17, "Finished", true); Set(v17, "PlayerSegmentsEaten", 4);
                Require(Save(v17, false, 1, true) == "新纪录 · 本机普通局最高吞食 4 节" && PlayerPrefs.GetInt(keys[1]) == 4 && PlayerPrefs.GetInt(keys[0]) == 7,
                    "guard and ordinary rule records were mixed");
                var candidate = World(false, true); Set(candidate, "PlayerSegmentsEaten", 5);
                Require(Save(candidate, false, 1, true) == "" && !PlayerPrefs.HasKey(keys[2]), "unfinished candidate saved a record");
                Set(candidate, "Finished", true);
                Require(Save(candidate, true, 1, true) == "" && Save(candidate, false, 0, true) == "" && Save(candidate, false, 1, false) == "",
                    "tutorial, unattended or server candidate saved a record");
                Require(Save(candidate, false, 1, true) == "新纪录 · 四向开局本机最高吞食 5 节" &&
                    PlayerPrefs.GetInt(keys[2]) == 5 && PlayerPrefs.GetInt(keys[0]) == 7 && PlayerPrefs.GetInt(keys[1]) == 4,
                    "candidate record was missing or mixed with older rules");
                Set(candidate, "PlayerSegmentsEaten", 3);
                Require(Save(candidate, false, 1, true) == "四向开局本机最高吞食 5 节" && PlayerPrefs.GetInt(keys[2]) == 5,
                    "lower candidate result overwrote local best");
                var growthVariants = new[] { World(false, false, 2), World(false, true, 2), World(false, true, 2, true), World(false, true, 3, true) };
                for (int i = 0; i < growthVariants.Length; i++)
                {
                    var growth = growthVariants[i]; Set(growth, "PlayerSegmentsEaten", i + 3);
                    Require(Save(growth, false, 1, true) == "" && !PlayerPrefs.HasKey(keys[i + 3]), "unfinished growth practice saved a record");
                    Set(growth, "Finished", true);
                    Require(Save(growth, true, 1, true) == "" && Save(growth, false, 0, true) == "" && Save(growth, false, 1, false) == "",
                        "tutorial, unattended or online growth practice saved a record");
                    string label = "本机" + growth.LocalGrowthLevel + "级最高吞食 " + (i + 3) + " 节";
                    Require(Save(growth, false, 1, true) == "新纪录 · " + label && PlayerPrefs.GetInt(keys[i + 3]) == i + 3,
                        "growth record missing or mixed across rules or start levels");
                    Set(growth, "PlayerSegmentsEaten", 1);
                    Require(Save(growth, false, 1, true) == label && PlayerPrefs.GetInt(keys[i + 3]) == i + 3,
                        "smaller growth result overwrote the record");
                }
                Require(PlayerPrefs.GetInt(keys[0]) == 7 && PlayerPrefs.GetInt(keys[1]) == 4 && PlayerPrefs.GetInt(keys[2]) == 5,
                    "growth records changed older practice records");
                Debug.Log("PASS Unity local strength best is isolated by rule and only records completed active practice");
            }
            finally
            {
                for (int i = 0; i < keys.Length; i++) if (present[i]) PlayerPrefs.SetInt(keys[i], saved[i]); else PlayerPrefs.DeleteKey(keys[i]);
                PlayerPrefs.Save();
            }
        }

        private static void TestPendingStorageProtection()
        {
            const string key = "snake.v3.pending";
            bool hadKey = PlayerPrefs.HasKey(key);
            string original = PlayerPrefs.GetString(key, "");
            var flags = BindingFlags.Static | BindingFlags.NonPublic;
            var read = typeof(SnakeGameApp).GetMethod("ReadPending", flags);
            try
            {
                PlayerPrefs.DeleteKey(key);
                Require(read.Invoke(null, null) != null, "missing queue should be readable");
                PlayerPrefs.SetString(key, "{\"entries\":[]}");
                Require(read.Invoke(null, null) != null, "valid empty queue was rejected");
                PlayerPrefs.SetString(key, "{\"entries\":[{\"playerId\":\"p\",\"runId\":\"r\",\"token\":\"t\",\"mode\":\"pve\"},{\"playerId\":\"p\",\"runId\":\"d\",\"token\":\"t\",\"mode\":\"daily\",\"inputs\":\"AQ==\"}]}");
                Require(read.Invoke(null, null) != null, "legacy PvE and daily entries were rejected");
                foreach (string damaged in new[] { "", "{", "{}", "{\"entries\":null}", "{\"entries\":[{}]}",
                    "{\"entries\":[{\"playerId\":\"p\",\"runId\":\"r\"}]}",
                    "{\"entries\":[{\"playerId\":\"p\",\"runId\":\"r\",\"token\":\"t\"}]}",
                    "{\"entries\":[{\"playerId\":\"p\",\"runId\":\"r\",\"token\":\"t\",\"mode\":\"daily\"}]}",
                    "{\"entries\":[{\"playerId\":\"p\",\"runId\":\"r\",\"token\":\"t\",\"mode\":\"pve\"},{}]}" })
                {
                    PlayerPrefs.SetString(key, damaged);
                    Require(read.Invoke(null, null) == null, "damaged queue was treated as empty: " + damaged);
                    Require(PlayerPrefs.GetString(key) == damaged, "damaged queue was overwritten");
                }
                PlayerPrefs.SetString(key, "{}");
                var owner = new GameObject("Pending storage regression");
                try
                {
                    var app = owner.AddComponent<SnakeGameApp>();
                    var instance = BindingFlags.Instance | BindingFlags.NonPublic;
                    typeof(SnakeGameApp).GetField("activeRun", instance).SetValue(app, new ApiReply { runId = "run-1", token = "token" });
                    typeof(SnakeGameApp).GetField("activePlayerId", instance).SetValue(app, "player-1");
                    typeof(SnakeGameApp).GetMethod("RecordResult", instance).Invoke(app, null);
                    Require(((string)typeof(SnakeGameApp).GetField("resultNote", instance).GetValue(app)).Contains("未保存"), "unsaved result was not disclosed");
                    Require(PlayerPrefs.GetString(key) == "{}", "recording overwrote damaged queue");
                }
                finally { UnityEngine.Object.DestroyImmediate(owner); }
                Debug.Log("PASS Unity preserves unreadable pending settlements");
            }
            finally
            {
                if (hadKey) PlayerPrefs.SetString(key, original); else PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
            }
        }

        private static void TestLocalGrowthPreviewFlow(bool multi, bool protectedBite = false, bool defaultMain = false)
        {
            const string xpKey = "snake.v034.localGrowthXp", normalKey = "snake.v033.strengthPracticeTutorial";
            const string baseTutorialKey = "snake.v034.localGrowthTutorial";
            string tutorialKey = protectedBite ? "snake.v034.protectedBiteTutorial" : baseTutorialKey;
            bool hadBaseTutorial = PlayerPrefs.HasKey(baseTutorialKey);
            int oldBaseTutorial = PlayerPrefs.GetInt(baseTutorialKey, 0);
            bool hadXp = PlayerPrefs.HasKey(xpKey), hadTutorial = PlayerPrefs.HasKey(tutorialKey);
            int oldXp = PlayerPrefs.GetInt(xpKey, 0), oldTutorial = PlayerPrefs.GetInt(tutorialKey, 0), normal = PlayerPrefs.GetInt(normalKey, 0);
            string pending = PlayerPrefs.GetString("snake.v3.pending", "");
            var root = new GameObject("Local growth preview flow");
            try
            {
                PlayerPrefs.SetInt(xpKey, 49); PlayerPrefs.DeleteKey(tutorialKey);
                if (protectedBite) PlayerPrefs.SetInt(baseTutorialKey, 1);
                var config = defaultMain ? new GameConfiguration() : new GameConfiguration { experimentalFixedPve = true, experimentalStrengthPve = true,
                    experimentalLocalGrowth = true, experimentalMultiOpening = multi, experimentalProtectedBite = protectedBite, apiUrl = "", serverUrl = "", allowDevLogin = false };
                Require(config.LocalGrowthPreview, "isolated local growth unavailable");
                if (defaultMain) Require(config.DefaultOfflineGrowth && config.MultiOpeningPreview && config.ProtectedBitePreview, "default offline main did not select combined growth rules");
                config.experimentalBiteGuard = true; Require(!config.LocalGrowthPreview && !config.BiteGuardPreview, "growth combined with guard");
                config.experimentalBiteGuard = false; config.experimentalOpportunitySpawn = true;
                Require(!config.LocalGrowthPreview && !config.OpportunitySpawnPreview, "growth combined with opening candidate");
                config.experimentalOpportunitySpawn = false; config.apiUrl = "https://example.invalid";
                Require(defaultMain ? config.LocalGrowthPreview && config.ProtectedBitePreview : !config.LocalGrowthPreview,
                    "default practice and explicit experiments did not isolate configured account service"); config.apiUrl = "";
                var app = root.AddComponent<SnakeGameApp>(); var api = root.AddComponent<GameApiClient>(); api.Configure(config);
                var flags = BindingFlags.Instance | BindingFlags.NonPublic; var type = typeof(SnakeGameApp);
                FieldInfo Field(string name) => type.GetField(name, flags) ?? throw new Exception("Missing field: " + name);
                void Call(string name) => type.GetMethod(name, flags).Invoke(app, null);
                var growthHudTitle = type.GetMethod("LocalGrowthHudTitle", BindingFlags.Static | BindingFlags.NonPublic);
                Require((string)growthHudTitle.Invoke(null, new object[] { 2, false, false, false }) == "本机成长 2级" &&
                    (string)growthHudTitle.Invoke(null, new object[] { 1, true, true, false }) == "读取失败 · 不保存" &&
                    (string)growthHudTitle.Invoke(null, new object[] { 2, false, true, false }) == "保存异常 · 进度未确认" &&
                    (string)growthHudTitle.Invoke(null, new object[] { 1, true, false, true }) == "进度异常 · 不保存",
                    "growth HUD did not distinguish a failed read from saved progress");
                Field("api").SetValue(app, api); Field("arenaRenderer").SetValue(app, root.AddComponent<ArenaRenderer>());
                Field("connection").SetValue(app, root.AddComponent<RoomConnection>());
                Call("StartMain"); var world = (PveFixedWorld)Field("fixedPve").GetValue(app);
                Require(world != null && world.LocalGrowthLevel == 1 && world.RulesVersion == (protectedBite ? PveFixedRecording.LocalStrengthProtectedBiteRules : multi ? PveFixedRecording.LocalStrengthMultiGrowthRules : PveFixedRecording.LocalStrengthGrowthRules) && world.LocalMultiOpening == multi && world.LocalProtectedBite == protectedBite &&
                    (bool)Field("firstRun").GetValue(app) && Field("activeRun").GetValue(app) == null && !(bool)Field("online").GetValue(app),
                    "growth preview did not freeze its offline starting level");
                Field("controlActions").SetValue(app, 1); Call("RecordResult");
                Require(PlayerPrefs.GetInt(xpKey) == 49 && !PlayerPrefs.HasKey(tutorialKey), "unfinished game received growth");
                Call("StartMain"); world = (PveFixedWorld)Field("fixedPve").GetValue(app);
                world.Fighters[0].alive = false; world.Step(0, false);
                Call("RecordResult"); Require(PlayerPrefs.GetInt(xpKey) == 49, "unattended game received growth");
                Call("StartMain"); world = (PveFixedWorld)Field("fixedPve").GetValue(app);
                world.Fighters[0].alive = false; world.Step(0, false); Field("controlActions").SetValue(app, 1);
                Call("RecordResult");
                Require(PlayerPrefs.GetInt(xpKey) == 54 && PlayerPrefs.GetInt(tutorialKey) == 1 && PlayerPrefs.GetInt(normalKey, 0) == normal &&
                    PlayerPrefs.GetString("snake.v3.pending", "") == pending && (!protectedBite || PlayerPrefs.GetInt(baseTutorialKey, 0) == 1) && !(bool)Field("opportunityPracticeCompleted").GetValue(app) && ((string)Field("resultNote").GetValue(app)).Contains("本机经验 +5"),
                    "growth did not persist locally or affected account/normal progress");
                Call("RecordResult"); Require(PlayerPrefs.GetInt(xpKey) == 54, "duplicate completion awarded growth twice");
                Require(world.LocalGrowthLevel == 1, "a completed match changed its frozen starting level");
                Call("StartMain"); var next = (PveFixedWorld)Field("fixedPve").GetValue(app);
                Require(next.LocalGrowthLevel == 2 && next.LocalMultiOpening == multi && !(bool)Field("firstRun").GetValue(app), "next match did not apply local progression");
                if (protectedBite)
                {
                    Field("inGame").SetValue(app, false);
                    Call("ToggleProtectedFirstReplay"); Require((bool)Field("protectedFirstReplayArmed").GetValue(app), "replay option not armed");
                    Call("ToggleProtectedFirstReplay"); Require(!(bool)Field("protectedFirstReplayArmed").GetValue(app), "replay option could not be cancelled");
                    Call("ToggleProtectedFirstReplay"); Call("StartMain");
                    var practice = (PveFixedWorld)Field("fixedPve").GetValue(app);
                    Require((bool)Field("firstRun").GetValue(app) && practice.LocalProtectedBite && practice.LocalGrowthLevel == 2 &&
                        !(bool)Field("protectedFirstReplayArmed").GetValue(app), "replay did not start once with existing level");
                    practice.Fighters[0].alive = false; practice.Step(0, false); Field("controlActions").SetValue(app, 1); Call("RecordResult");
                    Require(PlayerPrefs.GetInt(xpKey) == 54 && PlayerPrefs.GetInt(tutorialKey) == 1 &&
                        ((string)Field("resultNote").GetValue(app)).Contains("首局练习 · 不增加本机经验"), "replay changed stored progress or omitted its explanation");
                    Call("RecordResult"); Require(PlayerPrefs.GetInt(xpKey) == 54, "replay awarded experience on repeated settlement");
                    Call("StartMain"); Require(!(bool)Field("firstRun").GetValue(app), "replay affected subsequent ordinary matches");
                }
                var root2 = new GameObject("Reload local growth");
                try
                {
                    var second = root2.AddComponent<SnakeGameApp>(); var secondApi = root2.AddComponent<GameApiClient>(); secondApi.Configure(config);
                    Field("api").SetValue(second, secondApi); Field("arenaRenderer").SetValue(second, root2.AddComponent<ArenaRenderer>());
                    Field("connection").SetValue(second, root2.AddComponent<RoomConnection>());
                    type.GetMethod("StartMain", flags).Invoke(second, null);
                    Require(((PveFixedWorld)Field("fixedPve").GetValue(second)).LocalGrowthLevel == 2, "growth did not reload");
                }
                finally { UnityEngine.Object.DestroyImmediate(root2); }
                for (int failAt = 1; failAt <= 2; failAt++)
                {
                    var failedRoot = new GameObject("Local growth read failure");
                    try
                    {
                        int reads = 0;
                        var failed = failedRoot.AddComponent<SnakeGameApp>();
                        var failedApi = failedRoot.AddComponent<GameApiClient>(); failedApi.Configure(config);
                        Field("api").SetValue(failed, failedApi);
                        Field("arenaRenderer").SetValue(failed, failedRoot.AddComponent<ArenaRenderer>());
                        Field("connection").SetValue(failed, failedRoot.AddComponent<RoomConnection>());
                        Field("localGrowthRead").SetValue(failed, new Func<string, int, int>((key, fallback) =>
                        {
                            if (++reads == failAt) throw new Exception("injected read failure");
                            return PlayerPrefs.GetInt(key, fallback);
                        }));
                        type.GetMethod("StartMain", flags).Invoke(failed, null);
                        var failedWorld = (PveFixedWorld)Field("fixedPve").GetValue(failed);
                        Require(failedWorld.LocalGrowthLevel == 1 && (bool)Field("localGrowthReadFailed").GetValue(failed),
                            "partial read used stored progress after failure");
                        failedWorld.Fighters[0].alive = false; failedWorld.Step(0, false);
                        Field("controlActions").SetValue(failed, 1);
                        type.GetMethod("RecordResult", flags).Invoke(failed, null);
                        Require(PlayerPrefs.GetInt(xpKey) == 54 && PlayerPrefs.GetInt(tutorialKey) == 1 &&
                            ((string)Field("resultNote").GetValue(failed)).Contains("本机进度读取失败 · 本局未保存"),
                            "read failure overwrote stored progress or did not explain the loss");
                        type.GetMethod("StartMain", flags).Invoke(failed, null);
                        var failedRetry = (PveFixedWorld)Field("fixedPve").GetValue(failed);
                        Require(reads == failAt && failedRetry.LocalGrowthLevel == 1,
                            "failed session silently retried or applied partial progress");
                        failedRetry.Fighters[0].alive = false; failedRetry.Step(0, false);
                        Field("controlActions").SetValue(failed, 1);
                        type.GetMethod("RecordResult", flags).Invoke(failed, null);
                        Require(PlayerPrefs.GetInt(xpKey) == 54 && PlayerPrefs.GetInt(tutorialKey) == 1 &&
                            ((string)Field("resultNote").GetValue(failed)).Contains("本机进度读取失败 · 本局未保存"),
                            "later match overwrote progress after read failure");
                    }
                    finally { UnityEngine.Object.DestroyImmediate(failedRoot); }
                }
                foreach (var invalid in new[] { (key: xpKey, value: -1), (key: xpKey, value: StrengthLocalGrowth.MaxExperience + 1),
                    (key: xpKey, value: int.MaxValue), (key: tutorialKey, value: -1), (key: tutorialKey, value: 2), (key: tutorialKey, value: int.MaxValue) })
                {
                    var invalidRoot = new GameObject("Invalid local growth data");
                    try
                    {
                        int writes = 0, saves = 0;
                        var data = new System.Collections.Generic.Dictionary<string, int> { [xpKey] = 54, [tutorialKey] = 1 };
                        data[invalid.key] = invalid.value;
                        var bad = invalidRoot.AddComponent<SnakeGameApp>(); var badApi = invalidRoot.AddComponent<GameApiClient>(); badApi.Configure(config);
                        Field("api").SetValue(bad, badApi); Field("arenaRenderer").SetValue(bad, invalidRoot.AddComponent<ArenaRenderer>());
                        Field("connection").SetValue(bad, invalidRoot.AddComponent<RoomConnection>());
                        Field("localGrowthRead").SetValue(bad, new Func<string, int, int>((key, fallback) => data.TryGetValue(key, out int value) ? value : fallback));
                        Field("localGrowthWrite").SetValue(bad, new Action<string, int>((key, value) => { writes++; data[key] = value; }));
                        Field("localGrowthSave").SetValue(bad, new Action(() => saves++));
                        type.GetMethod("StartMain", flags).Invoke(bad, null);
                        var badWorld = (PveFixedWorld)Field("fixedPve").GetValue(bad);
                        Require(badWorld.LocalGrowthLevel == 1 && (bool)Field("localGrowthReadFailed").GetValue(bad) && (bool)Field("localGrowthInvalidData").GetValue(bad),
                            "invalid stored value was used as progress");
                        badWorld.Fighters[0].alive = false; badWorld.Step(0, false); Field("controlActions").SetValue(bad, 1);
                        type.GetMethod("RecordResult", flags).Invoke(bad, null);
                        Require(data[invalid.key] == invalid.value && writes == 0 && saves == 0 &&
                            ((string)Field("resultNote").GetValue(bad)).Contains("本机进度异常 · 本局未保存"), "invalid progress was overwritten or not explained");
                        type.GetMethod("StartMain", flags).Invoke(bad, null);
                        var second = (PveFixedWorld)Field("fixedPve").GetValue(bad); second.Fighters[0].alive = false; second.Step(0, false);
                        Field("controlActions").SetValue(bad, 1); type.GetMethod("RecordResult", flags).Invoke(bad, null);
                        Require(data[invalid.key] == invalid.value && writes == 0 && saves == 0, "later round overwrote invalid data");
                    }
                    finally { UnityEngine.Object.DestroyImmediate(invalidRoot); }
                }
                for (int failAt = 1; failAt <= 3; failAt++)
                {
                    var failedRoot = new GameObject("Local growth write failure");
                    try
                    {
                        var data = new System.Collections.Generic.Dictionary<string, int> { [xpKey] = 49 };
                        int writes = 0; bool failing = true;
                        var failed = failedRoot.AddComponent<SnakeGameApp>();
                        var failedApi = failedRoot.AddComponent<GameApiClient>(); failedApi.Configure(config);
                        Field("api").SetValue(failed, failedApi);
                        Field("arenaRenderer").SetValue(failed, failedRoot.AddComponent<ArenaRenderer>());
                        Field("connection").SetValue(failed, failedRoot.AddComponent<RoomConnection>());
                        Field("localGrowthRead").SetValue(failed, new Func<string, int, int>((key, fallback) => data.TryGetValue(key, out int value) ? value : fallback));
                        Field("localGrowthWrite").SetValue(failed, new Action<string, int>((key, value) =>
                        {
                            if (failing && ++writes == failAt) throw new Exception("injected write failure");
                            data[key] = value;
                        }));
                        Field("localGrowthSave").SetValue(failed, new Action(() =>
                        {
                            if (failing && ++writes == failAt) throw new Exception("injected flush failure");
                        }));
                        type.GetMethod("StartMain", flags).Invoke(failed, null);
                        var failedWorld = (PveFixedWorld)Field("fixedPve").GetValue(failed);
                        failedWorld.Fighters[0].alive = false; failedWorld.Step(0, false);
                        Field("controlActions").SetValue(failed, 1);
                        type.GetMethod("RecordResult", flags).Invoke(failed, null);
                        Require((bool)Field("localGrowthSaveFailed").GetValue(failed) &&
                            ((string)Field("resultNote").GetValue(failed)).Contains("保存异常，重启后进度不确定"), "save failure not exposed");
                        type.GetMethod("RecordResult", flags).Invoke(failed, null);
                        Require((int)Field("localGrowthXp").GetValue(failed) == 54, "failed save duplicated XP");
                        type.GetMethod("StartMain", flags).Invoke(failed, null);
                        Require((bool)Field("localGrowthSaveFailed").GetValue(failed) && ((PveFixedWorld)Field("fixedPve").GetValue(failed)).LocalGrowthLevel == 2,
                            "save warning did not persist into next match");
                        failing = false;
                        var retry = (PveFixedWorld)Field("fixedPve").GetValue(failed);
                        retry.Fighters[0].alive = false; retry.Step(0, false);
                        Field("controlActions").SetValue(failed, 1);
                        type.GetMethod("RecordResult", flags).Invoke(failed, null);
                        Require(!(bool)Field("localGrowthSaveFailed").GetValue(failed) && data[xpKey] == 59 && data[tutorialKey] == 1,
                            "later successful save did not persist the session and clear the warning");
                    }
                    finally { UnityEngine.Object.DestroyImmediate(failedRoot); }
                }
                Debug.Log("PASS Unity local growth stays offline, persists and settles once");
            }
            finally
            {
                if (hadXp) PlayerPrefs.SetInt(xpKey, oldXp); else PlayerPrefs.DeleteKey(xpKey);
                if (hadTutorial) PlayerPrefs.SetInt(tutorialKey, oldTutorial); else PlayerPrefs.DeleteKey(tutorialKey);
                if (protectedBite) { if (hadBaseTutorial) PlayerPrefs.SetInt(baseTutorialKey, oldBaseTutorial); else PlayerPrefs.DeleteKey(baseTutorialKey); }
                PlayerPrefs.Save(); UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void TestOpportunitySpawnPreviewFlow()
        {
            var config = new GameConfiguration { experimentalFixedPve = true, experimentalStrengthPve = true,
                experimentalOpportunitySpawn = true, apiUrl = "", serverUrl = "", allowDevLogin = false };
            Require(config.OpportunitySpawnPreview, "isolated candidate unavailable");
            config.experimentalBiteGuard = true; Require(!config.OpportunitySpawnPreview, "candidate combined with guard");
            config.experimentalBiteGuard = false; config.apiUrl = "https://example.invalid";
            Require(!config.OpportunitySpawnPreview, "candidate allowed a backend"); config.apiUrl = "";
            var root = new GameObject("Offline opportunity preview flow");
            try
            {
                var app = root.AddComponent<SnakeGameApp>(); var api = root.AddComponent<GameApiClient>(); api.Configure(config);
                var flags = BindingFlags.Instance | BindingFlags.NonPublic; var type = typeof(SnakeGameApp);
                FieldInfo Field(string name) => type.GetField(name, flags) ?? throw new Exception("Missing field: " + name);
                void Call(string name) => type.GetMethod(name, flags).Invoke(app, null);
                Field("api").SetValue(app, api); Field("arenaRenderer").SetValue(app, root.AddComponent<ArenaRenderer>());
                Field("connection").SetValue(app, root.AddComponent<RoomConnection>());
                string pending = PlayerPrefs.GetString("snake.v3.pending", "");
                Call("StartMain"); var world = (PveFixedWorld)Field("fixedPve").GetValue(app);
                Require(world != null && world.LocalOpportunitySpawn && !world.LocalBiteGuard &&
                    world.RulesVersion == PveFixedRecording.LocalStrengthOpportunityRules && Field("activeRun").GetValue(app) == null &&
                    !(bool)Field("online").GetValue(app) && ((string)Field("resultNote").GetValue(app)).Contains("不计账号奖励或排行"),
                    "candidate was not isolated or labelled");
                Call("RetryMatch"); var retry = (PveFixedWorld)Field("fixedPve").GetValue(app);
                Require(retry != world && retry.LocalOpportunitySpawn && PlayerPrefs.GetString("snake.v3.pending", "") == pending,
                    "candidate retry created settlement");
                int tutorialBefore = PlayerPrefs.GetInt("snake.v033.strengthPracticeTutorial", 0);
                retry.Fighters[0].alive = false; retry.Step(0, false); Field("controlActions").SetValue(app, 1);
                Call("VerifyFixedPreview");
                Require((bool)Field("opportunityPracticeCompleted").GetValue(app) &&
                    PlayerPrefs.GetInt("snake.v033.strengthPracticeTutorial", 0) == tutorialBefore &&
                    ((string)Field("resultNote").GetValue(app)).Contains("开局候选试玩"),
                    "candidate completion changed regular progression or lost its label");
                Call("StartMain");
                Require(!(bool)Field("firstRun").GetValue(app), "candidate did not advance to ordinary round in session");
                Debug.Log("PASS Unity isolated opening opportunity preview");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestMultiOpeningPreviewFlow()
        {
            var config = new GameConfiguration { experimentalFixedPve = true, experimentalStrengthPve = true,
                experimentalMultiOpening = true, apiUrl = "", serverUrl = "", allowDevLogin = false };
            Require(config.MultiOpeningPreview, "isolated multi-opening unavailable");
            config.experimentalProtectedBite = true;
            Require(!config.ProtectedBitePreview, "protected bite lacked growth isolation");
            config.experimentalLocalGrowth = true; Require(config.ProtectedBitePreview, "protected bite combined preview unavailable");
            config.apiUrl = "https://example.invalid"; Require(!config.ProtectedBitePreview, "protected bite allowed a server");
            config.apiUrl = ""; config.experimentalLocalGrowth = false; config.experimentalProtectedBite = false;
            config.experimentalBiteGuard = true; Require(!config.MultiOpeningPreview && !config.BiteGuardPreview, "multi-opening combined with guard");
            config.experimentalBiteGuard = false; config.experimentalOpportunitySpawn = true;
            Require(!config.MultiOpeningPreview && !config.OpportunitySpawnPreview, "opening candidates combined");
            config.experimentalOpportunitySpawn = false; config.experimentalLocalGrowth = true;
            Require(config.MultiOpeningPreview && config.LocalGrowthPreview, "combined opening and growth preview unavailable");
            config.experimentalLocalGrowth = false; config.apiUrl = "https://example.invalid";
            Require(!config.MultiOpeningPreview, "multi-opening allowed a server"); config.apiUrl = "";
            var root = new GameObject("Offline multi-opening preview flow");
            try
            {
                var app = root.AddComponent<SnakeGameApp>(); var api = root.AddComponent<GameApiClient>(); api.Configure(config);
                var flags = BindingFlags.Instance | BindingFlags.NonPublic; var type = typeof(SnakeGameApp);
                FieldInfo Field(string name) => type.GetField(name, flags) ?? throw new Exception("Missing field: " + name);
                void Call(string name) => type.GetMethod(name, flags).Invoke(app, null);
                Field("api").SetValue(app, api); Field("arenaRenderer").SetValue(app, root.AddComponent<ArenaRenderer>());
                Field("connection").SetValue(app, root.AddComponent<RoomConnection>());
                string pending = PlayerPrefs.GetString("snake.v3.pending", "");
                int tutorial = PlayerPrefs.GetInt("snake.v033.strengthPracticeTutorial", 0);
                Call("StartMain"); var world = (PveFixedWorld)Field("fixedPve").GetValue(app);
                Require(world != null && world.LocalMultiOpening && world.RulesVersion == PveFixedRecording.LocalStrengthMultiOpeningRules &&
                    Field("activeRun").GetValue(app) == null && !(bool)Field("online").GetValue(app), "multi-opening not isolated");
                world.Fighters[0].alive = false; world.Step(0, false); Field("controlActions").SetValue(app, 1);
                Call("VerifyFixedPreview");
                Require((bool)Field("opportunityPracticeCompleted").GetValue(app) &&
                    PlayerPrefs.GetInt("snake.v033.strengthPracticeTutorial", 0) == tutorial &&
                    PlayerPrefs.GetString("snake.v3.pending", "") == pending &&
                    ((string)Field("resultNote").GetValue(app)).Contains("开局候选试玩"), "candidate altered progress or label");
                Call("RetryMatch");
                Require(((PveFixedWorld)Field("fixedPve").GetValue(app)).LocalMultiOpening && !(bool)Field("firstRun").GetValue(app),
                    "candidate did not retain rule and advance within session");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestBiteGuardPreviewFlow()
        {
            var root = new GameObject("Offline bite guard preview flow");
            try
            {
                var app = root.AddComponent<SnakeGameApp>();
                var api = root.AddComponent<GameApiClient>();
                api.Configure(new GameConfiguration { experimentalFixedPve = true, experimentalStrengthPve = true,
                    experimentalBiteGuard = true, apiUrl = "", serverUrl = "", allowDevLogin = false });
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var type = typeof(SnakeGameApp);
                FieldInfo Field(string name) => type.GetField(name, flags) ?? throw new Exception("Missing field: " + name);
                void Call(string name) => type.GetMethod(name, flags).Invoke(app, null);
                Field("api").SetValue(app, api); Field("arenaRenderer").SetValue(app, root.AddComponent<ArenaRenderer>());
                Field("connection").SetValue(app, root.AddComponent<RoomConnection>());
                string pendingBefore = PlayerPrefs.GetString("snake.v3.pending", "");
                Call("OpenBoard");
                Require((string)Field("frontPage").GetValue(app) == "leaderboard" && (string)Field("frontNotice").GetValue(app) == "试玩版暂不开放排行榜", "offline-only board advertised unavailable connection");
                api.Configure(new GameConfiguration { apiUrl = "https://example.invalid", serverUrl = "", allowDevLogin = false });
                Call("OpenBoard");
                Require((string)Field("frontNotice").GetValue(app) == "连接后可查看真人排行", "configured disconnected board lost reconnect guidance");
                api.Configure(new GameConfiguration { experimentalFixedPve = true, experimentalStrengthPve = true,
                    experimentalBiteGuard = true, apiUrl = "", serverUrl = "", allowDevLogin = false });
                Call("StartMain");
                var world = (PveFixedWorld)Field("fixedPve").GetValue(app);
                Require(world != null && world.LocalBiteGuard && world.RulesVersion == PveFixedRecording.LocalStrengthBiteGuardRules &&
                    Field("activeRun").GetValue(app) == null && !(bool)Field("online").GetValue(app), "offline main did not start v17");
                Call("RetryMatch");
                var retry = (PveFixedWorld)Field("fixedPve").GetValue(app);
                Require(retry != world && retry.LocalBiteGuard && retry.LastBiteGuardAwardTick == -1 &&
                    PlayerPrefs.GetString("snake.v3.pending", "") == pendingBefore, "retry did not reset offline guard or created settlement");
                Debug.Log("PASS Unity offline bite guard preview starts and retries without settlement");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestCaveCountdownClamp()
        {
            var clamp = typeof(SnakeGameApp).GetMethod("CaveRemainingMillis", BindingFlags.Static | BindingFlags.NonPublic);
            Require(clamp != null, "the cave countdown has no clamp");
            long Remaining(long startedAt, int minutes, long now) => (long)clamp.Invoke(null, new object[] { startedAt, minutes, now });
            const long hour = 3600000L;
            Require(Remaining(hour, 240, hour + hour) == 3 * hour, "a fresh expedition lost its remaining time");
            Require(Remaining(hour, 240, hour + 5 * hour) == 0, "a finished expedition did not stop at zero");
            // A device clock behind the server used to render "499254:31:24" on a four hour cave.
            Require(Remaining(hour, 240, 0) == 4 * hour, "a behind clock was not clamped to the expedition length");
            Require(Remaining(hour, 240, -90000000L) == 4 * hour, "a wildly behind clock was not clamped");
            Require(Remaining(hour, 0, hour) == 0, "a zero minute expedition kept a countdown");
            Debug.Log("PASS Unity cave countdown stays inside the expedition it started");
        }

        private static void TestSyncedProfileClearsEmptyExpedition()
        {
            var normalize = typeof(GameApiClient).GetMethod("NormalizeApiReply", BindingFlags.Static | BindingFlags.NonPublic);
            Require(normalize != null, "the API reply normalizer is missing");
            ApiReply Normalize(string json) => (ApiReply)normalize.Invoke(null, new object[] { 200L, JsonUtility.FromJson<ApiReply>(json) });
            // Every synced account without a running cave used to see a default zero reward
            // expedition object here, which blocked dispatching a new cave.
            var missing = Normalize("{\"ok\":true,\"serverTime\":1,\"profile\":{\"playerId\":\"p1\",\"coins\":12}}");
            Require(missing.profile != null && missing.profile.expedition == null, "a missing expedition became a phantom running cave");
            var explicitNull = Normalize("{\"ok\":true,\"serverTime\":1,\"profile\":{\"playerId\":\"p1\",\"expedition\":null}}");
            Require(explicitNull.profile != null && explicitNull.profile.expedition == null, "a null expedition became a phantom running cave");
            var running = Normalize("{\"ok\":true,\"serverTime\":1,\"profile\":{\"playerId\":\"p1\",\"expedition\":{\"id\":\"e1\",\"cave\":1,\"durationMinutes\":240,\"startedAt\":5,\"claimed\":false}}}");
            Require(running.profile.expedition != null && running.profile.expedition.id == "e1" &&
                running.profile.expedition.durationMinutes == 240 && !running.profile.expedition.claimed, "a real running expedition was cleared");
            var claimed = Normalize("{\"ok\":true,\"serverTime\":1,\"profile\":{\"playerId\":\"p1\",\"expedition\":{\"id\":\"e1\",\"cave\":1,\"durationMinutes\":240,\"claimed\":true,\"coins\":60}}}");
            Require(claimed.profile.expedition != null && claimed.profile.expedition.id == "e1" && claimed.profile.expedition.claimed &&
                claimed.profile.expedition.coins == 60, "a claimed expedition record was cleared");
            Debug.Log("PASS Unity synced profile without an active expedition stays empty");
        }

        private static void TestLeaderboardSelfRow()
        {
            var selfRow = typeof(SnakeGameApp).GetMethod("IsSelfBoardRow", BindingFlags.Static | BindingFlags.NonPublic);
            Require(selfRow != null, "the ranking has no self-row matcher");
            bool IsSelf(string row, string self) => (bool)selfRow.Invoke(null, new object[] { row, self });
            Require(IsSelf("p1", "p1"), "the current player's own ranking row was not matched");
            Require(!IsSelf("p2", "p1"), "another player's ranking row was treated as mine");
            Require(!IsSelf("", ""), "rows without player ids all matched as mine");
            Require(!IsSelf("p1", ""), "an offline profile with no player id matched a real row");
            Require(!IsSelf(null, "p1"), "a null row id matched a real player");
            Debug.Log("PASS Unity leaderboard highlights only the matching non-empty player row");
        }

        private static void TestBoardPositionText()
        {
            var text = typeof(SnakeGameApp).GetMethod("BoardPositionText", BindingFlags.Static | BindingFlags.NonPublic);
            Require(text != null, "the ranking has no shared position text");
            string Text(int rank, int total, int gap) => (string)text.Invoke(null, new object[] { rank, total, gap });
            Require(Text(1, 2, 0) == "今日最佳第 1 名 / 2 人", "rank 1 position text was wrong");
            Require(Text(2, 2, 210) == "今日最佳第 2 名 / 2 人 · 距上一名 210 分", "gap position text was wrong");
            Require(Text(2, 3, 0) == "今日最佳第 2 名 / 3 人 · 同分先达者领先", "tie position text was wrong or had a typo");
            Debug.Log("PASS Unity ranking position text shares one tie-break wording");
        }

        private static void TestDailyRewardSummary()
        {
            var summary = typeof(SnakeGameApp).GetMethod("DailyRewardSummary", BindingFlags.Static | BindingFlags.NonPublic);
            Require(summary != null, "the daily result has no reward summary");
            string Summary(int coins, int xp, int questCoins, int questXp) => (string)summary.Invoke(null, new object[] { coins, xp, questCoins, questXp });
            Require(Summary(35, 20, 0, 0) == "金币 +35  经验 +20", "first daily reward wording changed");
            Require(Summary(35, 20, 40, 20) == "金币 +75  经验 +40（含日常）", "second daily reward wording changed");
            Require(Summary(0, 0, 40, 20) == "金币 +40  经验 +20（含日常）", "quest-only reward lost its coins or marker");
            Require(Summary(35, 0, 0, 0) == "金币 +35", "a fourth daily run still claimed +0 experience");
            Require(Summary(0, 20, 0, 0) == "经验 +20", "an experience-only reward showed +0 coins");
            Require(Summary(0, 0, 0, 0) == "今日奖励已达上限 · 成绩仍计入排行榜", "a fully capped run showed an empty receipt");
            Debug.Log("PASS Unity daily reward summary omits zero parts and explains capped runs");
        }

        private static void TestLeaderboardRowNames()
        {
            var fit = typeof(SnakeGameApp).GetMethod("FitRowName", BindingFlags.Static | BindingFlags.NonPublic);
            Require(fit != null, "the ranking has no row-name fitter");
            string Fit(string name) => (string)fit.Invoke(null, new object[] { name, 28, 400f });
            Require(Fit("铃兰") == "铃兰", "a short ranking name was altered");
            Require(Fit("") == "", "an empty ranking name was not empty");
            foreach (var longName in new[] { "背刺之王不服就干一整天绝不后退的挑战者", "SNAKE_PRO_CHAMPION_2026_DAILY_RUN", "打不过就绕后打不过就绕后打不过就绕后打不过就绕后" })
            {
                string fitted = Fit(longName);
                Require(fitted.EndsWith("…") && fitted.Length < longName.Length,
                    "a long ranking name was not cut: " + longName);
                float width = 0f;
                foreach (char c in fitted) width += c <= 0x7f ? 28f * (c == ' ' ? .32f : .56f) : 28f * 1.02f;
                Require(width <= 400f, "a fitted ranking name still overflows its column: " + fitted);
            }
            Debug.Log("PASS Unity long ranking names stay inside their column");
        }

        private static void TestFrontNoticeScopedToPage()
        {
            var root = new GameObject("Front notice scoping");
            try
            {
                var app = root.AddComponent<SnakeGameApp>();
                var api = root.AddComponent<GameApiClient>();
                api.Configure(new GameConfiguration { apiUrl = "", serverUrl = "", allowDevLogin = false });
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var type = typeof(SnakeGameApp);
                FieldInfo Field(string name) => type.GetField(name, flags) ?? throw new Exception("Missing field: " + name);
                void Call(string name, params object[] args)
                {
                    var method = type.GetMethod(name, flags) ?? throw new Exception("Missing method: " + name);
                    method.Invoke(app, args);
                }
                Field("api").SetValue(app, api); Field("arenaRenderer").SetValue(app, root.AddComponent<ArenaRenderer>());
                Call("OpenBoard");
                string boardNotice = (string)Field("frontNotice").GetValue(app);
                Require((string)Field("frontPage").GetValue(app) == "leaderboard" && boardNotice == "试玩版暂不开放排行榜",
                    "offline board did not explain the unavailable ranking");
                // The ranking hint used to follow the player onto the talent page and read as if
                // the talent screen was the one that stayed closed.
                Call("OpenPage", "talents");
                Require((string)Field("frontPage").GetValue(app) == "talents" && (string)Field("frontNotice").GetValue(app) == "",
                    "a leaderboard hint leaked onto the talent page");
                Call("OpenPage", "talents");
                Require((string)Field("frontPage").GetValue(app) == "talents", "reopening the same page changed the page");
                Call("OpenBoard");
                Require((string)Field("frontNotice").GetValue(app) == boardNotice, "returning to the ranking lost its own hint");
                Debug.Log("PASS Unity front notices stay on the page that produced them");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestFixedPvePreviewFlow()
        {
            var root = new GameObject("Offline fixed PvE regression");
            try
            {
                var app = root.AddComponent<SnakeGameApp>();
                var api = root.AddComponent<GameApiClient>();
                api.Configure(new GameConfiguration { experimentalFixedPve = true, apiUrl = "", serverUrl = "", allowDevLogin = false });
                var renderer = root.AddComponent<ArenaRenderer>();
                var connection = root.AddComponent<RoomConnection>();
                var type = typeof(SnakeGameApp);
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                FieldInfo Field(string name) => type.GetField(name, flags) ?? throw new Exception("Missing field: " + name);
                void Call(string name, params object[] args)
                {
                    var method = type.GetMethod(name, flags) ?? throw new Exception("Missing method: " + name);
                    method.Invoke(app, args);
                }
                Field("api").SetValue(app, api); Field("arenaRenderer").SetValue(app, renderer); Field("connection").SetValue(app, connection);
                string pendingBefore = PlayerPrefs.GetString("snake.v3.pending", "");
                Call("StartMain");
                var world = Field("fixedPve").GetValue(app) as PveFixedWorld;
                Require(world != null && (bool)Field("inGame").GetValue(app) && Field("activeRun").GetValue(app) == null, "main button did not start isolated fixed PvE");
                var state = Field("state").GetValue(app) as ArenaState;
                Require(state != null && state.phase == "running" && state.snakes.Count == 8, "preview did not project playable state");
                var rendererFlags = BindingFlags.Instance | BindingFlags.NonPublic;
                // Editor batch tests do not invoke MonoBehaviour.Awake on AddComponent.
                typeof(ArenaRenderer).GetMethod("Initialize", rendererFlags).Invoke(renderer, null);
                renderer.Draw(state, "you");
                var characters = (System.Collections.Generic.Dictionary<string, SpriteRenderer>)typeof(ArenaRenderer).GetField("characters", rendererFlags).GetValue(renderer);
                Require(characters["you"].sortingOrder > characters["bot-1"].sortingOrder, "controlled character is behind opponent sprites");
                renderer.Draw(state, "bot-1");
                Require(characters["bot-1"].sortingOrder > characters["you"].sortingOrder, "sprite priority did not follow a changed player identity");
                renderer.Draw(state, "you");
                var protections = (System.Collections.Generic.Dictionary<string, LineRenderer>)typeof(ArenaRenderer).GetField("protectionMarkers", rendererFlags).GetValue(renderer);
                var marker = (LineRenderer)typeof(ArenaRenderer).GetField("marker", rendererFlags).GetValue(renderer);
                var head = state.snakes[0].segments[0];
                var marked = marker.GetPosition(0);
                Require(marker.enabled && Mathf.Abs(marked.x - head.x - Arena.CollisionRadius) < .001f && Mathf.Abs(marked.z - head.y) < .001f,
                    "player collision marker did not match the real head and collision radius");
                Require(protections.ContainsKey("you") && protections["you"].enabled && protections.ContainsKey("bot-1") && protections["bot-1"].enabled,
                    "protected player or opponent lacked a protection marker");
                state.snakes[0].shield = 0; state.snakes[1].shield = 0;
                renderer.Draw(state, "you");
                Require(!protections["you"].enabled && !protections["bot-1"].enabled, "expired protection remained visible");
                state.snakes[0].shield = 4; state.snakes[1].shield = 3;
                Field("direction").SetValue(app, new Point(0, 1));
                Field("pointerBoost").SetValue(app, true);
                Call("AdvanceFixedPve", .2f);
                Require(world.Tick == 4 && state.tick == 4 && world.Fighters[0].motion.Boosting, "preview did not advance using input");
                Require((bool)Field("tutorialBoosted").GetValue(app), "actual boost was not observed for the tutorial");
                var inputs = (System.Collections.Generic.List<byte>)Field("runInputs").GetValue(app);
                Require(inputs.Count == 8 && inputs[0] == 64 && inputs[1] == 1 && inputs[6] == 64 && inputs[7] == 1,
                    "preview did not record the actual per-tick controls");
                Field("paused").SetValue(app, true); Call("AdvanceFixedPve", .2f);
                Require(world.Tick == 4 && inputs.Count == 8, "paused preview advanced or recorded input");
                Field("paused").SetValue(app, false);
                var visibilityMethod = type.GetMethod("OnPlatformVisibilityChanged", flags);
                var visibilityHandler = (Action<bool>)Delegate.CreateDelegate(typeof(Action<bool>), app, visibilityMethod);
                api.PlatformVisibilityChanged += visibilityHandler;
                var notify = typeof(GameApiClient).GetMethod("NotifyPlatformVisibility", flags);
                notify.Invoke(api, new object[] { false });
                Require(!(bool)Field("platformVisible").GetValue(app) && (bool)Field("paused").GetValue(app) && !(bool)Field("pointerBoost").GetValue(app),
                    "platform hide did not suspend the offline game and input");
                Field("paused").SetValue(app, false); Call("AdvanceFixedPve", .2f);
                Require(world.Tick == 4 && inputs.Count == 8, "platform-hidden preview advanced or recorded input");
                Field("paused").SetValue(app, true);
                notify.Invoke(api, new object[] { true });
                Require((bool)Field("paused").GetValue(app), "platform show resumed the game without player action");
                Field("paused").SetValue(app, false);
                Field("adShowing").SetValue(app, true); Call("AdvanceFixedPve", .2f);
                Require(world.Tick == 4 && inputs.Count == 8, "preview advanced during an ad");
                Field("adShowing").SetValue(app, false); Field("appPaused").SetValue(app, true); Call("AdvanceFixedPve", .2f);
                Require(world.Tick == 4 && inputs.Count == 8, "application-paused preview advanced");
                Field("appPaused").SetValue(app, false); Field("appFocused").SetValue(app, false); Call("AdvanceFixedPve", .2f);
                Require(world.Tick == 4 && inputs.Count == 8, "unfocused preview advanced");
                Field("appFocused").SetValue(app, true); Call("AdvanceFixedPve", .2f);
                Require(world.Tick == 8 && inputs.Count == 16, "visible preview failed to resume after suspension");
                api.PlatformVisibilityChanged -= visibilityHandler;
                Field("controlActions").SetValue(app, 1);
                var profile = (PlayerProgress)Field("practiceProfile").GetValue(app);
                int previousMatches = profile.completedMatches;
                Call("RecordResult");
                Field("homeScreen").SetValue(app, root.AddComponent<HomeScreen>());
                state.phase = "ended";
                var overlay = type.GetProperty("ResultOverlayVisible", flags) ?? throw new Exception("Missing result overlay policy");
                Require((bool)overlay.GetValue(app), "offline result should suppress the game HUD");
                Field("status").SetValue(app, "error"); Require(!(bool)overlay.GetValue(app), "error overlay was suppressed");
                Field("status").SetValue(app, ""); Field("online").SetValue(app, true); Require(!(bool)overlay.GetValue(app), "online result was suppressed");
                Field("online").SetValue(app, false); Field("depthMode").SetValue(app, true); Require(!(bool)overlay.GetValue(app), "depth result was suppressed");
                Field("depthMode").SetValue(app, false);
                Require(PlayerPrefs.GetString("snake.v3.pending", "") == pendingBefore && profile.completedMatches == previousMatches,
                    "preview modified settlement queue or practice progression");
                Require(((string)Field("resultNote").GetValue(app)).Contains("试玩"), "preview result was not labelled");
                Call("BackToMenu");
                Require(Field("fixedPve").GetValue(app) == null && !(bool)Field("inGame").GetValue(app), "preview did not return to menu");
                api.Configure(new GameConfiguration { experimentalFixedPve = true, experimentalStrengthPve = true,
                    apiUrl = "", serverUrl = "", allowDevLogin = false });
                Call("StartMain");
                var strengthWorld = Field("fixedPve").GetValue(app) as PveFixedWorld;
                Require(strengthWorld != null && strengthWorld.StrengthPreview && Field("activeRun").GetValue(app) == null,
                    "main entry did not start isolated strength practice");
                renderer.StrengthBodyVisual = true; renderer.Draw(strengthWorld.RenderState(), "you");
                var bodyLines = (System.Collections.Generic.Dictionary<string, LineRenderer[]>)typeof(ArenaRenderer).GetField("characterTrails", rendererFlags).GetValue(renderer);
                Require(bodyLines.ContainsKey("you") && bodyLines["you"][0].positionCount == strengthWorld.Fighters[0].motion.Length - 1,
                    "strength preview did not show the first collidable body segment");
                Call("RecordResult");
                Require(((string)Field("resultNote").GetValue(app)).Contains("不计账号奖励") && PlayerPrefs.GetString("snake.v3.pending", "") == pendingBefore,
                    "strength practice changed a settlement or was not labelled");
                Call("BackToMenu");
                api.Configure(new GameConfiguration { experimentalFixedPveServer = true, apiUrl = "http://127.0.0.1:2568", serverUrl = "", allowDevLogin = true });
                typeof(GameApiClient).GetProperty("Profile").SetValue(api, new PlayerProgress { playerId = "local-eval" });
                var snapshot = new PveStartConfig { version = PveStartConfig.CurrentVersion, firstRun = true, skin = 2,
                    talents = new[] { 1, 2, 1, 0, 1, 0, 0, 0, 0 } };
                var run = new ApiReply { ok = true, runId = "run", token = "token", seed = 12345,
                    mode = "fixed-eval", rules = PveFixedRecording.ExperimentalRules, startConfig = snapshot };
                Call("BeginFixedPveWithRun", run);
                var actual = (PveFixedWorld)Field("fixedPve").GetValue(app);
                var expected = new PveFixedWorld(run.seed, snapshot.firstRun, snapshot.MatchProfile());
                Require(actual.Fighters[0].motion.X == expected.Fighters[0].motion.X && actual.Fighters[0].motion.Y == expected.Fighters[0].motion.Y &&
                    actual.Fighters[0].shieldTicks == expected.Fighters[0].shieldTicks && (string)Field("activePlayerId").GetValue(app) == "local-eval" &&
                    renderer.SelectedSkin == 2, "local verifier did not start from the server seed and snapshot");
                Call("BackToMenu");
                api.Configure(new GameConfiguration { experimentalStrengthPveServer = true, apiUrl = "http://127.0.0.1:2568", serverUrl = "", allowDevLogin = true });
                Call("RequestPve");
                var offlineStrength = (PveFixedWorld)Field("fixedPve").GetValue(app);
                Require(offlineStrength != null && offlineStrength.StrengthPreview && Field("activeRun").GetValue(app) == null &&
                    ((string)Field("resultNote").GetValue(app)).Contains("离线试玩"), "unavailable strength verifier did not fall back to offline strength practice");
                Call("BackToMenu");
                var strengthSnapshot = StrengthEvalStartConfig.Capture(new PlayerProgress { experience = 700, tutorialComplete = false });
                var strengthRun = new ApiReply { ok = true, runId = "strength-run", token = "token", seed = 73,
                    mode = "strength-eval", rules = PveFixedRecording.ExperimentalStrengthRules, strengthStartConfig = strengthSnapshot };
                Call("BeginFixedPveWithRun", strengthRun);
                var actualStrength = (PveFixedWorld)Field("fixedPve").GetValue(app);
                var expectedStrength = new PveFixedWorld(strengthRun.seed, strengthSnapshot.firstRun, null, strengthPreview: true, strengthSnapshot: strengthSnapshot);
                Require(actualStrength.StrengthPreview && actualStrength.StrengthBasePower == 103 && actualStrength.StrengthHardness == 14 && actualStrength.Fighters[0].motion.X == expectedStrength.Fighters[0].motion.X &&
                    actualStrength.Fighters[0].motion.Y == expectedStrength.Fighters[0].motion.Y && actualStrength.Fighters[0].shieldTicks == expectedStrength.Fighters[0].shieldTicks &&
                    (string)Field("activePlayerId").GetValue(app) == "local-eval", "strength verifier did not use the server seed and snapshot");
                Call("BackToMenu");
                Debug.Log("PASS Unity offline fixed PvE start, input, pause and isolated settlement");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void TestLocalStrengthServerPreview()
        {
            var config = new GameConfiguration { experimentalLocalStrengthPveServer = true,
                apiUrl = "http://127.0.0.1:2568", serverUrl = "", allowDevLogin = true };
            Require(config.LocalStrengthPveServerPreview && config.StrengthRulesPreview, "local v13 verifier rejected safe loopback");
            config.apiUrl = "http://127.0.0.1.example.com:2568"; Require(!config.LocalStrengthPveServerPreview, "v13 verifier accepted non-loopback host");
            config.apiUrl = "https://127.0.0.1:2568"; Require(!config.LocalStrengthPveServerPreview, "v13 verifier accepted HTTPS endpoint");
            config.apiUrl = "http://127.0.0.1:2568/path"; Require(!config.LocalStrengthPveServerPreview, "v13 verifier accepted API path");
            config.apiUrl = "http://127.0.0.1:2568"; config.allowDevLogin = false;
            Require(!config.LocalStrengthPveServerPreview, "v13 verifier accepted disabled development login");
            config.allowDevLogin = true; config.serverUrl = "ws://127.0.0.1:2567/ws";
            Require(!config.LocalStrengthPveServerPreview, "v13 verifier accepted room connection");
            config.serverUrl = ""; config.experimentalStrengthPveServer = true;
            Require(!config.LocalStrengthPveServerPreview && !config.StrengthPveServerPreview, "v13 and account-growth verifiers both enabled");
            config.experimentalStrengthPveServer = false; config.experimentalFixedPveServer = true;
            Require(!config.LocalStrengthPveServerPreview && !config.FixedPveServerPreview, "v13 and fixed verifiers both enabled");
            config.experimentalFixedPveServer = false; config.experimentalComparison = true;
            Require(!config.LocalStrengthPveServerPreview && !config.ComparisonPreview, "v13 verifier allowed comparison mode");
            config.experimentalComparison = false; config.experimentalFixedPve = true;
            Require(!config.LocalStrengthPveServerPreview && !config.FixedPvePreview, "v13 verifier allowed offline preview");
            config.experimentalFixedPve = false;
            config.experimentalLocalStrengthPveV17 = true;
            Require(config.LocalStrengthPveV17ServerPreview && !config.LocalStrengthPveV16ServerPreview, "v17 verifier rejected explicit loopback");
            config.experimentalLocalStrengthPveV16 = true;
            Require(!config.LocalStrengthPveServerPreview && !config.LocalStrengthPveV17ServerPreview && !config.LocalStrengthPveV16ServerPreview,
                "conflicting local versions were accepted");
            config.experimentalLocalStrengthPveV16 = false; config.experimentalLocalStrengthPveV17 = false;
            config.experimentalLocalStrengthPveGrowth = true;
            Require(config.LocalStrengthPveGrowthServerPreview, "growth verifier rejected safe loopback");
            config.experimentalLocalStrengthPveV17 = true;
            Require(!config.LocalStrengthPveServerPreview && !config.LocalStrengthPveGrowthServerPreview, "conflicting growth and v17 accepted");
            config.experimentalLocalStrengthPveV17 = false; config.experimentalLocalStrengthPveGrowth = false;
            var startCheck = typeof(SnakeGameApp).GetMethod("ValidLocalStrengthStart", BindingFlags.Static | BindingFlags.NonPublic);
            var receiptCheck = typeof(SnakeGameApp).GetMethod("LocalStrengthReceiptMatches", BindingFlags.Static | BindingFlags.NonPublic);
            Require(startCheck != null && receiptCheck != null, "missing local v13 validation helpers");
            bool ValidStart(ApiReply value) => (bool)startCheck.Invoke(null, new object[] { value });
            bool ValidReceipt(ApiReply value, PveFixedWorld valueWorld) => (bool)receiptCheck.Invoke(null, new object[] { value, valueWorld });
            var v16StartCheck = typeof(SnakeGameApp).GetMethod("ValidLocalStrengthV16Start", BindingFlags.Static | BindingFlags.NonPublic);
            var v16ReceiptCheck = typeof(SnakeGameApp).GetMethod("LocalStrengthV16ReceiptMatches", BindingFlags.Static | BindingFlags.NonPublic);
            Require(v16StartCheck != null && v16ReceiptCheck != null, "missing local v16 validation helpers");
            var parsed = JsonUtility.FromJson<ApiReply>("{\"ok\":true,\"runId\":\"run\",\"token\":\"token\",\"mode\":\"strength-local-eval\",\"rules\":\"strength-local-advantage-13\",\"seed\":73,\"localStrengthStartConfig\":{\"version\":\"local-strength-eval-setup-1\",\"firstRun\":true,\"firstRunCode\":1}}");
            Require(ValidStart(parsed), "valid v13 start reply rejected");
            var invalid = JsonUtility.FromJson<ApiReply>("{\"ok\":true,\"runId\":\"run\",\"token\":\"token\",\"mode\":\"strength-local-eval\",\"rules\":\"strength-local-advantage-13\",\"localStrengthStartConfig\":{\"version\":\"local-strength-eval-setup-1\",\"firstRun\":true}}");
            Require(!ValidStart(invalid), "missing first-run discriminator accepted");
            parsed.localStrengthStartConfig.firstRunCode = 2;
            Require(!ValidStart(parsed), "inconsistent first-run discriminator accepted");
            parsed.localStrengthStartConfig.firstRunCode = 1; parsed.rules = PveFixedRecording.LocalStrengthHeadTieRules;
            Require(!ValidStart(parsed), "old v12 rule accepted for v13 experiment");
            parsed.rules = PveFixedRecording.LocalStrengthOpeningBoostRules; parsed.token = "";
            Require(!ValidStart(parsed), "missing v13 token accepted");
            parsed.token = "token";
            var root = new GameObject("Local strength server regression");
            try
            {
                var app = root.AddComponent<SnakeGameApp>(); var api = root.AddComponent<GameApiClient>();
                api.Configure(config); typeof(GameApiClient).GetProperty("Profile").SetValue(api, new PlayerProgress { playerId = "local-eval" });
                var renderer = root.AddComponent<ArenaRenderer>(); var connection = root.AddComponent<RoomConnection>();
                var flags = BindingFlags.Instance | BindingFlags.NonPublic; var type = typeof(SnakeGameApp);
                FieldInfo Field(string name) => type.GetField(name, flags) ?? throw new Exception("Missing field: " + name);
                void Call(string name, params object[] args) => type.GetMethod(name, flags).Invoke(app, args);
                Field("api").SetValue(app, api); Field("arenaRenderer").SetValue(app, renderer); Field("connection").SetValue(app, connection);
                Field("strengthPracticeTutorialComplete").SetValue(app, true); // opposite to the authoritative server snapshot
                Call("BeginFixedPveWithRun", parsed);
                var world = (PveFixedWorld)Field("fixedPve").GetValue(app);
                Require(world.RulesVersion == PveFixedRecording.LocalStrengthOpeningBoostRules && world.LocalOpeningBoost && !world.LocalFreeBoost &&
                    world.LocalHeadTieAfterBite && world.LocalAlignedStart && world.Fighters[0].shieldTicks == 80 &&
                    (bool)Field("firstRun").GetValue(app) && (string)Field("activePlayerId").GetValue(app) == "local-eval",
                    "v13 experiment did not use the server seed, first-run state and complete rules");
                Call("AdvanceFixedPve", .05f);
                var tape = (System.Collections.Generic.List<byte>)Field("runInputs").GetValue(app);
                Require(world.Tick == 1 && tape.Count == 2 && tape[0] == 0 && tape[1] == 0,
                    "v13 experiment did not record initial unsteered input");
                while (!world.Finished) world.Step(0, false, false);
                var receipt = new ApiReply { ok = true, verified = true, experimental = true, rules = world.RulesVersion,
                    rewards = 0, ticks = world.Tick, winner = world.Winner, kills = world.Fighters[0].kills,
                    length = world.Fighters[0].motion.Length, stateDigest = StrengthStateDigest.Compute(world) };
                Require(ValidReceipt(receipt, world), "matching v13 receipt rejected");
                receipt.rewards = 1; Require(!ValidReceipt(receipt, world), "reward-bearing receipt accepted");
                receipt.rewards = 0; receipt.stateDigest = "s1-invalid"; Require(!ValidReceipt(receipt, world), "bad v13 digest accepted");
                receipt.stateDigest = StrengthStateDigest.Compute(world); receipt.rules = PveFixedRecording.ExperimentalStrengthRules;
                Require(!ValidReceipt(receipt, world), "legacy server rule accepted as v13 receipt");
                Call("BackToMenu");
                var normal = JsonUtility.FromJson<ApiReply>("{\"ok\":true,\"runId\":\"normal\",\"token\":\"token\",\"mode\":\"strength-local-eval\",\"rules\":\"strength-local-advantage-13\",\"seed\":73,\"localStrengthStartConfig\":{\"version\":\"local-strength-eval-setup-1\",\"firstRun\":false,\"firstRunCode\":2}}");
                Require(ValidStart(normal), "valid returning-player snapshot rejected");
                Field("strengthPracticeTutorialComplete").SetValue(app, false); // opposite to server snapshot
                Call("BeginFixedPveWithRun", normal);
                var normalWorld = (PveFixedWorld)Field("fixedPve").GetValue(app);
                Require(!((bool)Field("firstRun").GetValue(app)) && normalWorld.LocalOpeningBoost &&
                    normalWorld.Fighters[0].shieldTicks == 60 && normalWorld.RenderState().remaining == 90,
                    "server returning-player snapshot did not control the v13 world");
                Call("BackToMenu");
                var v16 = JsonUtility.FromJson<ApiReply>("{\"ok\":true,\"runId\":\"v16\",\"token\":\"token\",\"mode\":\"strength-local-eval\",\"rules\":\"strength-local-advantage-16\",\"seed\":73,\"localStrengthStartConfig\":{\"version\":\"local-strength-eval-setup-1\",\"firstRun\":true,\"firstRunCode\":1}}");
                v16.startConfig = null; // The local strength endpoint does not supply a PvE start snapshot.
                Require((bool)v16StartCheck.Invoke(null, new object[] { v16 }) && !ValidStart(v16), "v16 start was not isolated from v13");
                ((PlayerProgress)Field("practiceProfile").GetValue(app)).selectedSkin = 1;
                Call("BeginFixedPveWithRun", v16);
                var v16World = (PveFixedWorld)Field("fixedPve").GetValue(app);
                Require(v16World.RulesVersion == PveFixedRecording.LocalStrengthOpeningFruitRules && v16World.LocalFreeBoost &&
                    v16World.LocalOpeningDefense && v16World.LocalOpeningFruit && renderer.SelectedSkin == 1,
                    "v16 start did not preserve the rules or selected visual skin");
                while (!v16World.Finished) v16World.Step(0, false, false);
                var v16Receipt = new ApiReply { ok = true, verified = true, experimental = true, rules = v16World.RulesVersion,
                    rewards = 0, ticks = v16World.Tick, winner = v16World.Winner, kills = v16World.Fighters[0].kills,
                    length = v16World.Fighters[0].motion.Length, stateDigest = StrengthStateDigest.Compute(v16World),
                    stateDigestV2 = StrengthStateDigest.ComputeV2(v16World) };
                Require((bool)v16ReceiptCheck.Invoke(null, new object[] { v16Receipt, v16World }) && !ValidReceipt(v16Receipt, v16World),
                    "v16 receipt was not isolated from v13");
                v16Receipt.rewards = 1;
                Require(!(bool)v16ReceiptCheck.Invoke(null, new object[] { v16Receipt, v16World }), "reward-bearing v16 receipt accepted");
                v16Receipt.rewards = 0; v16Receipt.stateDigestV2 = "";
                Require(!(bool)v16ReceiptCheck.Invoke(null, new object[] { v16Receipt, v16World }), "v16 receipt missing extended digest accepted");
                v16Receipt.stateDigestV2 = "s2-0000000000000000";
                Require(!(bool)v16ReceiptCheck.Invoke(null, new object[] { v16Receipt, v16World }), "incorrect extended digest accepted");
                Call("BackToMenu");
                var v17StartCheck = type.GetMethod("ValidLocalStrengthV17Start", BindingFlags.Static | BindingFlags.NonPublic);
                var v17ReceiptCheck = type.GetMethod("LocalStrengthV17ReceiptMatches", BindingFlags.Static | BindingFlags.NonPublic);
                var v17 = JsonUtility.FromJson<ApiReply>("{\"ok\":true,\"runId\":\"v17\",\"token\":\"token\",\"mode\":\"strength-local-eval\",\"rules\":\"strength-local-advantage-17\",\"seed\":73,\"localStrengthStartConfig\":{\"version\":\"local-strength-eval-setup-1\",\"firstRun\":true,\"firstRunCode\":1}}");
                Require((bool)v17StartCheck.Invoke(null, new object[] { v17 }) && !(bool)v16StartCheck.Invoke(null, new object[] { v17 }) && !ValidStart(v17), "v17 start was not version isolated");
                config.experimentalLocalStrengthPveV17 = true;
                Call("BeginFixedPveWithRun", v17);
                var v17World = (PveFixedWorld)Field("fixedPve").GetValue(app);
                Require(v17World.LocalBiteGuard && v17World.RulesVersion == PveFixedRecording.LocalStrengthBiteGuardRules && v17World.LocalOpeningFruit,
                    "v17 snapshot did not start guard rules");
                while (!v17World.Finished) v17World.Step(0, false, false);
                var v17Receipt = new ApiReply { ok = true, verified = true, experimental = true, rules = v17World.RulesVersion,
                    rewards = 0, ticks = v17World.Tick, winner = v17World.Winner, kills = v17World.Fighters[0].kills,
                    length = v17World.Fighters[0].motion.Length, stateDigest = StrengthStateDigest.Compute(v17World),
                    stateDigestV2 = StrengthStateDigest.ComputeV2(v17World) };
                Require((bool)v17ReceiptCheck.Invoke(null, new object[] { v17Receipt, v17World }) && !(bool)v16ReceiptCheck.Invoke(null, new object[] { v17Receipt, v17World }),
                    "v17 receipt was not version isolated");
                v17Receipt.rules = PveFixedRecording.LocalStrengthOpeningBoostRules;
                Require(!ValidReceipt(v17Receipt, v17World), "v13 receipt accepted a v17 world even with its matching digest");
                v17Receipt.rules = PveFixedRecording.LocalStrengthBiteGuardRules;
                v17Receipt.stateDigestV2 = "s2-0000000000000000";
                Require(!(bool)v17ReceiptCheck.Invoke(null, new object[] { v17Receipt, v17World }), "wrong v17 extended digest accepted");
                v17Receipt.stateDigestV2 = StrengthStateDigest.ComputeV2(v17World); v17Receipt.experimental = false;
                Require(!(bool)v17ReceiptCheck.Invoke(null, new object[] { v17Receipt, v17World }), "non-experimental v17 receipt accepted");
                v17Receipt.experimental = true; v17Receipt.rewards = 1;
                Require(!(bool)v17ReceiptCheck.Invoke(null, new object[] { v17Receipt, v17World }), "reward-bearing v17 receipt accepted");
                Call("BackToMenu");
                var growthStartCheck = type.GetMethod("ValidLocalStrengthGrowthStart", BindingFlags.Static | BindingFlags.NonPublic);
                var growthReceiptCheck = type.GetMethod("LocalStrengthGrowthReceiptMatches", BindingFlags.Static | BindingFlags.NonPublic);
                var growth = JsonUtility.FromJson<ApiReply>("{\"ok\":true,\"runId\":\"growth\",\"token\":\"token\",\"mode\":\"strength-growth-eval\",\"rules\":\"strength-local-multi-growth-protected-bite-1\",\"seed\":73,\"localStrengthStartConfig\":{\"version\":\"strength-growth-eval-setup-1\",\"firstRun\":true,\"firstRunCode\":1,\"level\":21}}");
                Require((bool)growthStartCheck.Invoke(null, new object[] { growth }), "valid growth snapshot rejected");
                growth.localStrengthStartConfig.level = 0;
                Require(!(bool)growthStartCheck.Invoke(null, new object[] { growth }), "missing growth level accepted");
                growth.localStrengthStartConfig.level = 21; growth.localStrengthStartConfig.firstRunCode = 2;
                Require(!(bool)growthStartCheck.Invoke(null, new object[] { growth }), "inconsistent growth first-run code accepted");
                growth.localStrengthStartConfig.firstRunCode = 1;
                config.experimentalLocalStrengthPveV17 = false; config.experimentalLocalStrengthPveGrowth = true;
                Call("BeginFixedPveWithRun", growth);
                var growthWorld = (PveFixedWorld)Field("fixedPve").GetValue(app);
                Require(growthWorld.LocalGrowthLevel == 21 && growthWorld.LocalMultiOpening && growthWorld.LocalProtectedBite &&
                    growthWorld.RulesVersion == PveFixedRecording.LocalStrengthProtectedBiteRules, "growth world did not use signed snapshot");
                while (!growthWorld.Finished) growthWorld.Step(0, false, false);
                var growthReceipt = new ApiReply { ok = true, verified = true, experimental = true, rules = growthWorld.RulesVersion,
                    ticks = growthWorld.Tick, winner = growthWorld.Winner, kills = growthWorld.Fighters[0].kills,
                    length = growthWorld.Fighters[0].motion.Length, stateDigest = StrengthStateDigest.Compute(growthWorld), stateDigestV2 = StrengthStateDigest.ComputeV2(growthWorld) };
                Require((bool)growthReceiptCheck.Invoke(null, new object[] { growthReceipt, growthWorld }), "valid growth receipt rejected");
                growthReceipt.rewards = 1;
                Require(!(bool)growthReceiptCheck.Invoke(null, new object[] { growthReceipt, growthWorld }), "reward-bearing growth receipt accepted");
                growthReceipt.rewards = 0;
                growthReceipt.stateDigestV2 = "bad";
                Require(!(bool)growthReceiptCheck.Invoke(null, new object[] { growthReceipt, growthWorld }), "bad growth digest accepted");
                config.experimentalLocalStrengthPveGrowth = false; config.experimentalLocalStrengthPveV17 = true;
                Call("BackToMenu"); Call("RequestPve");
                var guardFallback = (PveFixedWorld)Field("fixedPve").GetValue(app);
                Require(guardFallback != null && guardFallback.LocalBiteGuard && Field("activeRun").GetValue(app) == null &&
                    ((string)Field("resultNote").GetValue(app)).Contains("离线试玩"), "unavailable v17 verifier did not preserve offline v17 rules");
                config.experimentalLocalStrengthPveV17 = false;
                Call("BackToMenu"); Call("RequestPve");
                var fallback = (PveFixedWorld)Field("fixedPve").GetValue(app);
                Require(fallback != null && fallback.LocalOpeningBoost && Field("activeRun").GetValue(app) == null &&
                    ((string)Field("resultNote").GetValue(app)).Contains("离线试玩"), "unavailable v13 verifier did not fall back to local practice");
                Debug.Log("PASS Unity local v13/v16/v17 experiments are isolated, snapshot-bound and verify receipts");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
