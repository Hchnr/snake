using System;
using System.Collections.Generic;
using SnakeClub.Core;
using UnityEngine;

namespace SnakeClub
{
    public sealed partial class SnakeGameApp
    {
        [Serializable] private sealed class PendingChallenge
        {
            public string playerId, runId, token, inputs, mode, rules;
            public int score, seconds, actions;
        }
        [Serializable] private sealed class PendingChallenges { public List<PendingChallenge> entries; }

        private GameApiClient api;
        private readonly PlayerProgress practiceProfile = new PlayerProgress();
        private DailyMatch daily;
        private readonly List<byte> runInputs = new List<byte>();
        private ApiReply activeRun;
        private Texture2D caveBackground;
        private HomeAvatar homeAvatar;
        private HomeScreen homeScreen;
        private string frontPage = "home", frontNotice = "", resultNote = "", lastRewardId = "", lastRewardKind = "", activePlayerId = "", friendDate = "";
        private string activePracticeAccount = "", practicedAccount = "";
        private bool busy, resultRecorded, flushing, adShowing, connecting, verifiedDaily;
        private bool defaultStrengthPractice;
        private bool DefaultStrengthMain => !api.Config.ComparisonPreview && !api.Config.FixedPvePreview &&
            !api.Config.FixedPveServerPreview && !api.Config.StrengthPveServerPreview && !api.Config.LocalStrengthPveServerPreview;
        private int comparisonVariant = -1;
        private int guardComparisonVariant = -1, guardComparisonSeed, boostComparisonLevel;
        private bool guardComparisonFirstRun;
        private bool StrengthComparisonEnabled => api.Config.GuardComparisonPreview || api.Config.BoostComparisonPreview;
        private readonly string[] guardComparisonResults = { "", "" };
        private int friendScore, activeFriendScore = -1;
        private string friendRules = "", activeFriendDate = "", activeFriendRules = "", verifiedShareToken = "";
        private string shareNotice = "";
        private int shareGeneration;
        private int verifiedShareScore;
        private bool developerRooms = false;
        private string caveStory = "";
        private float caveStoryUntil;
        private int previewSkin, lastRewardCoins, localVisualSkin = -1, offlineVisualSkin = -1;
        private const string OfflineCosmeticSkinKey = "snake.v034.offlineCosmeticSkin";
        private int strengthTrialSkin = -1;
        private string strengthTrialOwner = "";
        private ApiReply board;
        private int boardGeneration;
        private const string StrengthPracticeTutorialKey = "snake.v033.strengthPracticeTutorial";
        private bool strengthPracticeTutorialComplete;
        private bool opportunityPracticeCompleted;
        private const string LocalGrowthXpKey = "snake.v034.localGrowthXp", LocalGrowthTutorialKey = "snake.v034.localGrowthTutorial", ProtectedBiteTutorialKey = "snake.v034.protectedBiteTutorial";
        private string LocalGrowthTutorialStorageKey => api != null && api.Config.ProtectedBitePreview ? ProtectedBiteTutorialKey : LocalGrowthTutorialKey;
        private bool localGrowthLoaded, localGrowthReadFailed, localGrowthInvalidData, localGrowthSaveFailed, localGrowthTutorialComplete;
        private int localGrowthXp;
        private bool protectedFirstReplayArmed;
        private PveFixedWorld protectedFirstReplayWorld;
        private Func<string, int, int> localGrowthRead = PlayerPrefs.GetInt;
        private Action<string, int> localGrowthWrite = PlayerPrefs.SetInt;
        private Action localGrowthSave = PlayerPrefs.Save;
        private PveFixedWorld localGrowthRecordedWorld;
        private string localGrowthRecordedText = "";
        private const string PendingKey = "snake.v3.pending";
        private readonly PendingRetrySchedule pendingRetry = new PendingRetrySchedule();
        private readonly CaveSyncState caveSync = new CaveSyncState();
        private readonly PendingSettlementSchedule settlementRetry = new PendingSettlementSchedule();
        private readonly IncomingFriendChallenge incomingFriend = new IncomingFriendChallenge();
        private int observedChallengeRevision;
        private float nextPendingPoll;
        private PlayerProgress CurrentProfile => api != null && api.Connected ? api.Profile : practiceProfile;
        private bool TutorialReady => CurrentProfile.tutorialComplete || (api != null && api.Connected &&
            !string.IsNullOrEmpty(practicedAccount) && api.Profile.playerId == practicedAccount);
        private bool ReferencePreviewEnabled => api != null && api.Config.allowReferenceSkinPreview && SkinVisual.ReferenceAvailable;
        // This is a visual-only session preview, never an ownership or stats change.
        private bool OfflineCosmeticPreview => api != null && !api.Connected && !api.Config.allowDevLogin &&
            !api.Config.AccountServiceConfigured && string.IsNullOrWhiteSpace(api.Config.serverUrl);
        private bool AccountServiceAvailable => api != null && api.Config.AccountServiceConfigured;
        private int EffectiveSkin => ReferencePreviewEnabled && SkinCatalog.IsReference(localVisualSkin) ? localVisualSkin :
            OfflineCosmeticPreview && SkinCatalog.IsOwnedSkin(offlineVisualSkin) ? offlineVisualSkin : CurrentProfile.selectedSkin;
        private bool ConnectedStrengthTrialAvailable => api != null && api.Connected && DefaultStrengthMain &&
            api.Profile != null && !string.IsNullOrEmpty(api.Profile.playerId);
        private int ActiveStrengthTrial => ConnectedStrengthTrialAvailable && strengthTrialOwner == api.Profile.playerId &&
            SkinCatalog.IsOwnedSkin(strengthTrialSkin) && !api.Profile.ownedSkins.Contains(strengthTrialSkin) ? strengthTrialSkin : -1;
        private int StrengthPracticeVisualSkin => ActiveStrengthTrial >= 0 ? ActiveStrengthTrial : EffectiveSkin;

        private void SetupHomeScreen()
        {
            homeScreen = GetComponent<HomeScreen>();
            if (homeScreen == null) homeScreen = gameObject.AddComponent<HomeScreen>();
            homeScreen.Setup(uiFont, StartMain, () => { OpenPage("skins"); previewSkin = StrengthPracticeVisualSkin; },
                OpenCaves, () => OpenPage("more"), () => feedback.Enabled = !feedback.Enabled,
                () => { OpenPage("home"); arenaRenderer.SelectedSkin = StrengthPracticeVisualSkin; },
                index => previewSkin = index, EquipPreviewSkin, TrialPreviewSkin);
            homeScreen.SetupReconnect(ConnectProfile);
            homeScreen.SetupPreferences(
                () => { reducedEffects = !reducedEffects; PlayerPrefs.SetInt("snake.v031.reducedEffects", reducedEffects ? 1 : 0); PlayerPrefs.Save(); },
                () => feedback.HapticsEnabled = !feedback.HapticsEnabled,
                () => feedback.MusicEnabled = !feedback.MusicEnabled,
                () => feedback.MusicVolume = AudioLevels.Next(feedback.MusicVolume),
                () => feedback.EffectsVolume = AudioLevels.Next(feedback.EffectsVolume),
                () => SetTutorialHints(!tutorialHints), CycleViewPreference, ToggleProtectedFirstReplay);
            homeScreen.SetupResults(
                RetryMatch, BackToMenu,
                ShareCurrentChallenge,
                () =>
                {
                    if (string.IsNullOrEmpty(lastRewardId) || lastRewardCoins <= 0) return;
                    string source = lastRewardId; ArenaState origin = state;
                    StartRewarded(lastRewardKind, source, 0, reply => ApplyRewardOfferOutcome(source, origin, reply));
                });
        }

        private void EquipPreviewSkin(int index)
        {
            if (index < 0 || index >= SkinCatalog.All.Length || index == EffectiveSkin) return;
            PlayerProgress p = CurrentProfile;
            if (SkinCatalog.Get(index).ReferencePreview)
            {
                if (!ReferencePreviewEnabled || SkinVisual.Texture(index) == null) return;
                offlineVisualSkin = -1; localVisualSkin = index; PlayerPrefs.SetInt("snake.v031.previewSkin", index); PlayerPrefs.Save();
                previewSkin = index; frontNotice = "本机造型试用中";
            }
            else if (!api.Connected && !p.ownedSkins.Contains(index))
            {
                if (!OfflineCosmeticPreview) { frontNotice = "联网后可解锁并保存皮肤"; return; }
                if (SkinVisual.Texture(index) == null) { frontNotice = "素材暂不可用，无法试玩"; return; }
                localVisualSkin = -1; offlineVisualSkin = index; PlayerPrefs.DeleteKey("snake.v031.previewSkin"); previewSkin = index;
                frontNotice = SaveOfflineCosmetic(index) ? "离线造型已保存在本机 · 不解锁" : "离线造型仅本次有效 · 保存失败";
            }
            else if (!api.Connected)
            {
                localVisualSkin = -1; offlineVisualSkin = -1; practiceProfile.selectedSkin = index; PlayerPrefs.DeleteKey("snake.v031.previewSkin"); previewSkin = index;
                if (OfflineCosmeticPreview && !SaveOfflineCosmetic(index)) frontNotice = "造型已切换 · 保存失败";
            }
            else Mutate(p.ownedSkins.Contains(index) ? "skin/equip" : "skin/buy", new ApiRequest { index = index }, reply =>
            {
                if (reply.ok) { strengthTrialSkin = -1; strengthTrialOwner = ""; localVisualSkin = -1; offlineVisualSkin = -1; PlayerPrefs.DeleteKey("snake.v031.previewSkin"); previewSkin = index; }
            });
        }

        private void TrialPreviewSkin()
        {
            if (busy) return;
            if (ConnectedStrengthTrialAvailable)
            {
                if (ActiveStrengthTrial >= 0 && (previewSkin == ActiveStrengthTrial || previewSkin == EffectiveSkin))
                {
                    strengthTrialSkin = -1; strengthTrialOwner = "";
                    frontNotice = "已恢复账号造型";
                    return;
                }
                if (previewSkin < 1 || !SkinCatalog.IsOwnedSkin(previewSkin) || CurrentProfile.ownedSkins.Contains(previewSkin) || SkinVisual.Texture(previewSkin) == null) return;
                strengthTrialSkin = previewSkin; strengthTrialOwner = api.Profile.playerId;
                frontNotice = "强弱试玩造型 · 本次会话有效，不解锁、不保存";
                return;
            }
            if (previewSkin < 1 || !SkinCatalog.IsOwnedSkin(previewSkin)) return;
            int selected = previewSkin;
            StartRewarded("trial", "", selected, reply => { if (reply.ok) frontNotice = "试穿已领取，将在下场普通对局使用"; });
        }

        private void StartMain()
        {
            if (busy) return;
            if (StrengthComparisonEnabled)
            {
                if (api.Config.BoostComparisonPreview) LoadLocalGrowthOnce();
                guardComparisonSeed = PracticeSeed();
                guardComparisonFirstRun = api.Config.BoostComparisonPreview ? !localGrowthTutorialComplete : !strengthPracticeTutorialComplete;
                boostComparisonLevel = api.Config.BoostComparisonPreview ? StrengthLocalGrowth.Level(localGrowthXp) : 0;
                guardComparisonVariant = -1; Array.Clear(guardComparisonResults, 0, guardComparisonResults.Length);
                OpenPage("guard-comparison"); return;
            }
            if (api.Config.ComparisonPreview) { OpenPage("comparison"); return; }
            if (api.Config.FixedPvePreview || api.Config.FixedPveServerPreview || api.Config.StrengthPveServerPreview || api.Config.LocalStrengthPveServerPreview) { RequestPve(); return; }
            BeginDefaultStrengthPractice();
        }

        private void RetryMatch()
        {
            if (busy) return;
            if (comparisonVariant >= 0 && api.Config.ComparisonPreview) BeginComparison(comparisonVariant);
            else if (fixedPve != null && defaultStrengthPractice) BeginDefaultStrengthPractice();
            else if (daily != null) RequestDaily();
            else RequestPve();
        }

        private void LoadPreferences()
        {
            reducedEffects = PlayerPrefs.GetInt("snake.v031.reducedEffects", 0) != 0;
            tutorialHints = PlayerPrefs.GetInt("snake.v031.tutorialHints", 1) != 0;
            viewPreference = GrowthView.NormalizePreference(PlayerPrefs.GetInt("snake.v034.viewPreference", 0));
            strengthPracticeTutorialComplete = PlayerPrefs.GetInt(StrengthPracticeTutorialKey, 0) != 0;
            offlineVisualSkin = -1;
            if (OfflineCosmeticPreview)
            {
                try
                {
                    int saved = PlayerPrefs.GetInt(OfflineCosmeticSkinKey, -1);
                    if (SkinCatalog.IsOwnedSkin(saved) && SkinVisual.Texture(saved) != null) offlineVisualSkin = saved;
                }
                catch (Exception) { frontNotice = "离线造型读取失败"; }
            }
        }

        private static bool SaveOfflineCosmetic(int index)
        {
            try
            {
                if (index < 0) PlayerPrefs.DeleteKey(OfflineCosmeticSkinKey);
                else PlayerPrefs.SetInt(OfflineCosmeticSkinKey, index);
                PlayerPrefs.Save();
                return true;
            }
            catch (Exception) { return false; }
        }

        private void CycleViewPreference()
        {
            viewPreference = GrowthView.NextPreference(viewPreference);
            PlayerPrefs.SetInt("snake.v034.viewPreference", viewPreference);
            PlayerPrefs.Save();
        }

        private void ToggleProtectedFirstReplay()
        {
            if (inGame || api == null || !api.Config.ProtectedBitePreview) return;
            protectedFirstReplayArmed = !protectedFirstReplayArmed;
        }

        private void SetTutorialHints(bool enabled)
        {
            tutorialHints = enabled;
            PlayerPrefs.SetInt("snake.v031.tutorialHints", enabled ? 1 : 0);
            PlayerPrefs.Save();
        }

        private void ConnectProfile()
        {
            if (connecting) return;
            connecting = true;
            caveBackground = Resources.Load<Texture2D>("HomeGarden");
            if (caveBackground == null) caveBackground = Resources.Load<Texture2D>("MysticCave");
            if (caveBackground == null) Debug.LogWarning("[Snake Club] Home background could not be loaded.");
            if (homeAvatar == null) homeAvatar = gameObject.AddComponent<HomeAvatar>();
            frontNotice = "正在连接进度服务…";
            api.Login(reply =>
            {
                connecting = false;
                // Without an account service this "login" can never succeed, so a
                // failure notice only repeats the offline banner every page header
                // already shows and hides the rules hint underneath it.
                frontNotice = reply.ok ? "进度已同步" : !AccountServiceAvailable ? "" : (reply.httpStatus == 409 || reply.httpStatus == 426) && !string.IsNullOrEmpty(reply.error) ? reply.error : "离线练习 · 进度和排行暂不同步";
                localVisualSkin = ReferencePreviewEnabled ? PlayerPrefs.GetInt("snake.v031.previewSkin", SkinCatalog.FirstReferenceIndex) : -1;
                previewSkin = EffectiveSkin;
                arenaRenderer.SelectedSkin = previewSkin;
                if (reply.ok)
                {
                    pendingRetry.Reset();
                    FlushPending();
                }
                else pendingRetry.Fail(Time.unscaledTime);
            });
        }

        private static byte EncodeDirection(Point point)
        {
            double angle = Math.Atan2(point.y, point.x);
            return (byte)(((int)Math.Round(angle * 256 / (Math.PI * 2)) + 256) & 255);
        }

        private static int PracticeSeed()
        {
            string date = DateTime.UtcNow.AddHours(8).ToString("yyyy-MM-dd");
            unchecked { uint hash = 2166136261; foreach (char c in date) hash = (hash ^ c) * 16777619; return (int)hash; }
        }

        internal static bool ValidLocalStrengthStart(ApiReply reply) => reply != null && reply.ok &&
            reply.mode == "strength-local-eval" && reply.rules == PveFixedRecording.LocalStrengthOpeningBoostRules &&
            !string.IsNullOrEmpty(reply.runId) && !string.IsNullOrEmpty(reply.token) &&
            reply.localStrengthStartConfig != null && reply.localStrengthStartConfig.Supported;

        internal static bool ValidLocalStrengthV16Start(ApiReply reply) => reply != null && reply.ok &&
            reply.mode == "strength-local-eval" && reply.rules == PveFixedRecording.LocalStrengthOpeningFruitRules &&
            !string.IsNullOrEmpty(reply.runId) && !string.IsNullOrEmpty(reply.token) &&
            reply.localStrengthStartConfig != null && reply.localStrengthStartConfig.Supported;

        internal static bool ValidLocalStrengthV17Start(ApiReply reply) => reply != null && reply.ok &&
            reply.mode == "strength-local-eval" && reply.rules == PveFixedRecording.LocalStrengthBiteGuardRules &&
            !string.IsNullOrEmpty(reply.runId) && !string.IsNullOrEmpty(reply.token) &&
            reply.localStrengthStartConfig != null && reply.localStrengthStartConfig.Supported;

        internal static bool ValidLocalStrengthGrowthStart(ApiReply reply) => reply != null && reply.ok &&
            reply.mode == "strength-growth-eval" && reply.rules == PveFixedRecording.LocalStrengthProtectedBiteRules &&
            !string.IsNullOrEmpty(reply.runId) && !string.IsNullOrEmpty(reply.token) &&
            reply.localStrengthStartConfig != null && reply.localStrengthStartConfig.GrowthSupported;

        internal static bool LocalStrengthGrowthReceiptMatches(ApiReply reply, PveFixedWorld world) =>
            reply != null && world != null && world.LocalProtectedBite && reply.ok && reply.verified && reply.experimental &&
            reply.rules == PveFixedRecording.LocalStrengthProtectedBiteRules && world.RulesVersion == reply.rules &&
            reply.rewards == 0 && reply.ticks == world.Tick && reply.winner == world.Winner &&
            reply.kills == world.Fighters[0].kills && reply.length == world.Fighters[0].motion.Length &&
            StrengthStateDigest.Matches(world, reply.stateDigest) && StrengthStateDigest.MatchesV2(world, reply.stateDigestV2);

        internal static bool LocalStrengthV17ReceiptMatches(ApiReply reply, PveFixedWorld world) =>
            reply != null && world != null && world.LocalBiteGuard && reply.ok && reply.verified && reply.experimental &&
            reply.rules == PveFixedRecording.LocalStrengthBiteGuardRules && world.RulesVersion == reply.rules &&
            reply.rewards == 0 && reply.ticks == world.Tick && reply.winner == world.Winner &&
            reply.kills == world.Fighters[0].kills && reply.length == world.Fighters[0].motion.Length &&
            StrengthStateDigest.Matches(world, reply.stateDigest) && StrengthStateDigest.MatchesV2(world, reply.stateDigestV2);

        internal static bool LocalStrengthReceiptMatches(ApiReply reply, PveFixedWorld world) =>
            reply != null && world != null && world.LocalOpeningBoost && reply.ok && reply.verified && reply.experimental &&
            reply.rules == PveFixedRecording.LocalStrengthOpeningBoostRules && world.RulesVersion == reply.rules && reply.rewards == 0 && reply.ticks == world.Tick &&
            reply.winner == world.Winner && reply.kills == world.Fighters[0].kills && reply.length == world.Fighters[0].motion.Length &&
            StrengthStateDigest.Matches(world, reply.stateDigest);

        internal static bool LocalStrengthV16ReceiptMatches(ApiReply reply, PveFixedWorld world) =>
            reply != null && world != null && world.LocalOpeningFruit && reply.ok && reply.verified && reply.experimental &&
            reply.rules == PveFixedRecording.LocalStrengthOpeningFruitRules && world.RulesVersion == reply.rules &&
            reply.rewards == 0 && reply.ticks == world.Tick && reply.winner == world.Winner &&
            reply.kills == world.Fighters[0].kills && reply.length == world.Fighters[0].motion.Length &&
            StrengthStateDigest.Matches(world, reply.stateDigest) && StrengthStateDigest.MatchesV2(world, reply.stateDigestV2);

        private void RequestPve()
        {
            if (busy) return;
            depthMode = false;
            if (api.Config.LocalStrengthPveServerPreview)
            {
                if (!api.Connected) { BeginFixedPve(); resultNote = "本机验证服务未连接 · 离线试玩，不计奖励"; return; }
                busy = true;
                bool growth = api.Config.LocalStrengthPveGrowthServerPreview;
                bool localV17 = api.Config.LocalStrengthPveV17ServerPreview;
                bool localV16 = api.Config.LocalStrengthPveV16ServerPreview;
                api.Post(growth ? "internal/local-strength-pve/growth/start" : localV17 ? "internal/local-strength-pve/v17/start" : localV16 ? "internal/local-strength-pve/v16/start" : "internal/local-strength-pve/start", new ApiRequest(), reply =>
                {
                    busy = false;
                    if (growth ? ValidLocalStrengthGrowthStart(reply) : localV17 ? ValidLocalStrengthV17Start(reply) : localV16 ? ValidLocalStrengthV16Start(reply) : ValidLocalStrengthStart(reply)) BeginFixedPveWithRun(reply);
                    else { BeginFixedPve(); resultNote = "本机实验开局不可用 · 离线试玩，不计奖励"; }
                });
                return;
            }
            if (api.Config.StrengthPveServerPreview)
            {
                if (!api.Connected) { BeginFixedPve(); resultNote = "本机验证服务未连接 · 离线试玩，不计奖励"; return; }
                busy = true;
                api.Post("internal/strength-pve/start", new ApiRequest(), reply =>
                {
                    busy = false;
                    if (reply.ok && reply.mode == "strength-eval" && reply.rules == PveFixedRecording.ExperimentalStrengthRules &&
                        !string.IsNullOrEmpty(reply.runId) && !string.IsNullOrEmpty(reply.token) && reply.strengthStartConfig != null && reply.strengthStartConfig.Supported)
                        BeginFixedPveWithRun(reply);
                    else { BeginFixedPve(); resultNote = "本机实验开局不可用 · 离线试玩，不计奖励"; }
                });
                return;
            }
            if (api.Config.FixedPvePreview) { BeginFixedPve(); return; }
            if (api.Config.FixedPveServerPreview)
            {
                if (!api.Connected) { BeginFixedPve(); resultNote = "本机验证服务未连接 · 离线试玩，不计奖励"; return; }
                busy = true;
                api.Post("internal/fixed-pve/start", new ApiRequest(), reply =>
                {
                    busy = false;
                    if (reply.ok && reply.mode == "fixed-eval" && reply.rules == PveFixedRecording.ExperimentalRules &&
                        !string.IsNullOrEmpty(reply.runId) && !string.IsNullOrEmpty(reply.token) && reply.startConfig != null && reply.startConfig.Supported)
                        BeginFixedPveWithRun(reply);
                    else { BeginFixedPve(); resultNote = "本机实验开局不可用 · 离线试玩，不计奖励"; }
                });
                return;
            }
            if (!api.Connected || ReadPending() == null) { BeginPve(null); resultNote = PendingStorageNotice(); return; }
            busy = true;
            api.Post("match/start", new ApiRequest(), reply =>
            {
                busy = false;
                BeginPve(reply.ok ? reply : null);
                resultNote = reply.ok ? "" : "离线练习不计账号奖励";
            });
        }

        private void RequestDaily()
        {
            if (busy) return;
            depthMode = false;
            activeFriendScore = !string.IsNullOrEmpty(friendDate) && friendDate == api.Date && DailyMatch.SupportsFriendChallenge(friendRules) ? friendScore : -1;
            activeFriendDate = friendDate; activeFriendRules = friendRules;
            string requestedRules = activeFriendScore >= 0 ? activeFriendRules : DailyMatch.RulesVersion;
            friendDate = ""; friendRules = "";
            if (!api.Connected || ReadPending() == null) { BeginDaily(null); resultNote = PendingStorageNotice(); return; }
            busy = true;
            api.Post("challenge/start?rules=" + requestedRules, new ApiRequest(), reply => { busy = false; BeginDaily(reply.ok ? reply : null); });
        }

        private void StartDepth()
        {
            if (busy) return;
            int completed = DepthChallenge.CompletedMatches(CurrentProfile);
            if (!DepthChallenge.IsUnlocked(CurrentProfile)) { frontNotice = "完成 3 场对局后开启深潜（" + completed + "/3）"; return; }
            depthMode = true; depthRoom = 1; depthShield = depthRebound = depthGrowth = 0;
            RequestDepthRoom();
        }

        private void RequestDepthRoom()
        {
            if (busy) return;
            depthWon = false;
            // Depth uses different rules and cannot be settled as an ordinary PvE match.
            BeginPve(null);
            resultNote = "深潜练习 · 不计账号奖励或排行";
        }

        private string DepthGoalText() => depthRoom == 1 ? "目标：淘汰 1 条对手" : depthRoom == 2 ? "目标：携带星核得分" : "目标：击破护盾并围猎首领";

        private bool DepthGoalReached(ArenaState world)
        {
            return DepthChallenge.GoalReached(depthRoom, world, playerId);
        }

        private void SelectDepthBonus(int choice)
        {
            if (busy) return;
            if (choice == 0) depthShield++;
            else if (choice == 1) depthRebound++;
            else depthGrowth++;
            depthRoom++;
            RequestDepthRoom();
        }

        private void DrawDepthResult(SnakeState me)
        {
            // The bonus page carries three rows of choices, the other two outcomes only a
            // reason and two buttons, so the panel shrinks with its content instead of
            // leaving a dark void under the last button.
            bool choosingBonus = depthWon && depthRoom < 3;
            Panel(new Rect(105, 490, 870, choosingBonus ? 970 : 760), new Color(.035f, .065f, .12f, .96f));
            string title = depthWon ? depthRoom == 3 ? "深潜完成！" : "房间完成！" : "本次深潜结束";
            Label(new Rect(140, 530, 800, 90), title, 49, Color.white, TextAnchor.MiddleCenter, true);
            Label(new Rect(150, 640, 780, 70), me == null ? "" : "淘汰 " + me.kills + "  ·  长度 " + me.segments.Count, 29, new Color(.75f, .92f, .88f), TextAnchor.MiddleCenter);
            Label(new Rect(150, 710, 780, 70), resultNote, 22, new Color(.75f, .88f, .91f), TextAnchor.MiddleCenter);
            Label(new Rect(140, 765, 800, 75), DepthChallenge.BonusSummary(depthShield, depthRebound, depthGrowth), 20, new Color(.68f, .84f, .86f), TextAnchor.MiddleCenter);
            if (choosingBonus)
            {
                Label(new Rect(150, 835, 780, 55), busy ? "正在准备下一间…" : "选择一个本次深潜增益", 29, new Color(1f, .86f, .56f), TextAnchor.MiddleCenter, true);
                if (Button(new Rect(175, 900, 730, 100), DepthChallenge.BonusChoice(0, depthShield, depthRebound, depthGrowth), new Color(.13f, .51f, .46f))) SelectDepthBonus(0);
                if (Button(new Rect(175, 1020, 730, 100), DepthChallenge.BonusChoice(1, depthShield, depthRebound, depthGrowth), new Color(.23f, .40f, .62f))) SelectDepthBonus(1);
                if (Button(new Rect(175, 1140, 730, 100), DepthChallenge.BonusChoice(2, depthShield, depthRebound, depthGrowth), new Color(.42f, .33f, .60f))) SelectDepthBonus(2);
                if (Button(new Rect(250, 1280, 580, 85), "退出深潜，返回大厅", new Color(.15f, .22f, .31f)) && !busy) BackToMenu();
            }
            else
            {
                Label(new Rect(150, 850, 780, 80), depthWon ? "三间秘境全部完成" : DepthChallenge.FailureReason(depthRoom, state, playerId), 24, new Color(.80f, .94f, .90f), TextAnchor.MiddleCenter);
                if (Button(new Rect(210, 980, 660, 105), "再次深潜", new Color(.10f, .60f, .49f))) StartDepth();
                if (Button(new Rect(210, 1110, 660, 100), "返回大厅", new Color(.17f, .25f, .34f))) BackToMenu();
            }
        }

        private void BeginDaily(ApiReply run) => BeginDailyWithMatch(run, null);

        private void BeginComparison(int variant)
        {
            if (!api.Config.ComparisonPreview || variant < 0 || variant > 3) return;
            comparisonVariant = variant;
            int seed = PracticeSeed();
            var match = variant == 0 ? new DailyMatch(seed, DailyMatch.PreviousRulesVersion) :
                variant == 1 ? new DailyMatch(seed, DailyMatch.RulesVersion) : variant == 2 ? DailyMatch.CreateNoCaptureComparison(seed) : DailyMatch.CreateOpeningExperiment(seed);
            BeginDailyWithMatch(null, match);
            firstRun = false;
            resultNote = "对照试玩 · 不计账号奖励或排行";
        }

        private void BeginGuardComparison(int variant)
        {
            if (busy || !StrengthComparisonEnabled || variant < 0 || variant > 1) return;
            guardComparisonVariant = variant;
            BeginDefaultStrengthPractice();
        }

        private void BeginDailyWithMatch(ApiReply run, DailyMatch comparison)
        {
            nameplates.ClearHistory(); opponentEdgeId = "";
            dragSteering.Reset();
            connection.Close(); online = false; inGame = true; paused = false; status = ""; room = "";
            playerId = "you"; arena = null; fixedPve = null; daily = comparison ?? new DailyMatch(run != null ? run.seed : PracticeSeed(),
                run != null && !string.IsNullOrEmpty(run.rules) ? run.rules : DailyMatch.RulesVersion);
            state = daily.State; verifiedDaily = false; verifiedShareToken = ""; shareNotice = ""; matchHighlights.Reset(); matchHighlights.Observe(state, playerId); eventOutcome.Reset(); eliminationFeedback.Reset(); eliminationFeedback.Observe(state, playerId);
            killFeedback.Reset(); killFeedback.Observe(state, playerId);
            activeRun = run; resultRecorded = false; runInputs.Clear();
            activePracticeAccount = "";
            activePlayerId = api.Profile != null ? api.Profile.playerId : ""; lastRewardId = "";
            stepTimer = 0; direction = new Point(1, 0); pointerBoost = false;
            controlActions = 0; firstRun = !CurrentProfile.tutorialComplete;
            hasSteered = false; tutorialClosedLoop = false; tutorialRebounded = false; tutorialBoosted = false;
            resultNote = run == null ? "离线练习不计入排行榜" : "挑战完成后验证成绩";
            arenaRenderer.SelectedSkin = EffectiveSkin;
        }

        private void RecordResult()
        {
            resultRecorded = true;
            if (comparisonVariant >= 0 && api.Config.ComparisonPreview) { resultNote = "对照试玩 · 不计账号奖励或排行"; return; }
            if (fixedPve != null) { VerifyFixedPreview(); return; }
            if (depthMode) { resultNote = "深潜练习 · 不计账号奖励或排行"; return; }
            if (activeRun == null || string.IsNullOrEmpty(activePlayerId))
            {
                if (controlActions > 0) { practiceProfile.tutorialComplete = true; practiceProfile.completedMatches++; }
                if (daily == null && !depthMode && controlActions > 0 && !string.IsNullOrEmpty(activePracticeAccount))
                    practicedAccount = activePracticeAccount;
                resultNote = daily != null ? "练习局 · 不计入排行榜" : api.Connected ? "练习局 · 不计账号奖励" : "离线练习 · 不计账号奖励";
                if (daily == null && !depthMode && api.Connected && api.Profile.playerId == practicedAccount && !string.IsNullOrEmpty(practicedAccount))
                    resultNote += "\n返回大厅可参加每日挑战";
                return;
            }
            string runId = activeRun.runId;
            var pending = ReadPending();
            if (pending == null) { resultNote = "成绩未保存：本机结算记录无法读取"; return; }
            pending.entries.Add(new PendingChallenge { playerId = activePlayerId, runId = runId, token = activeRun.token,
                mode = daily != null ? "daily" : "pve", rules = activeRun.rules, inputs = daily != null || !depthMode ? Convert.ToBase64String(runInputs.ToArray()) : "",
                score = daily != null ? daily.Score : 0, seconds = state.tick / 20, actions = controlActions });
            if (!SavePending(pending)) { resultNote = "成绩未保存：本机存储不可用"; return; }
            resultNote = api.Connected && appFocused && !appPaused && platformVisible && !adShowing ? "正在结算…" : "结果已保存，返回游戏后重试";
            FlushPending();
        }

        private void LoadLocalGrowthOnce()
        {
            if (localGrowthLoaded) return;
            localGrowthLoaded = true;
            try
            {
                int xp = localGrowthRead(LocalGrowthXpKey, 0);
                int tutorial = localGrowthRead(LocalGrowthTutorialStorageKey, 0);
                if (xp < 0 || xp > StrengthLocalGrowth.MaxExperience || (tutorial != 0 && tutorial != 1))
                {
                    localGrowthInvalidData = localGrowthReadFailed = true;
                    return;
                }
                localGrowthXp = xp;
                localGrowthTutorialComplete = tutorial == 1;
            }
            catch (Exception) { localGrowthReadFailed = true; }
        }

        private string RecordLocalGrowth(PveFixedWorld world, int actions)
        {
            if (world == null || world.LocalGrowthLevel <= 0 || !world.Finished || actions <= 0) return "";
            if (ReferenceEquals(localGrowthRecordedWorld, world)) return localGrowthRecordedText;
            if (ReferenceEquals(protectedFirstReplayWorld, world))
            {
                localGrowthRecordedWorld = world;
                return localGrowthRecordedText = "首局练习 · 不增加本机经验";
            }
            LoadLocalGrowthOnce();
            if (localGrowthReadFailed)
            {
                localGrowthRecordedWorld = world;
                return localGrowthRecordedText = localGrowthInvalidData ? "本机进度异常 · 本局未保存" : "本机进度读取失败 · 本局未保存";
            }
            int before = localGrowthXp;
            int earned = StrengthLocalGrowth.EarnedExperience(true, actions, world.Tick, world.PlayerSegmentsEaten, world.Fighters[0].kills);
            localGrowthXp = StrengthLocalGrowth.AddExperience(before, earned);
            localGrowthTutorialComplete = true;
            localGrowthRecordedWorld = world;
            int credited = localGrowthXp - before;
            int level = StrengthLocalGrowth.Level(localGrowthXp);
            string message = credited > 0 ? "本机经验 +" + credited + " · " + level + "级" +
                (level < StrengthLocalGrowth.MaxLevel ? " " + (localGrowthXp % StrengthLocalGrowth.ExperiencePerLevel) + "/" + StrengthLocalGrowth.ExperiencePerLevel : " 满级") : "本机成长已达上限";
            try
            {
                localGrowthWrite(LocalGrowthXpKey, localGrowthXp);
                localGrowthWrite(LocalGrowthTutorialStorageKey, 1);
                localGrowthSave();
                localGrowthSaveFailed = false;
            }
            catch (Exception) { localGrowthSaveFailed = true; message += " · 保存异常，重启后进度不确定"; }
            localGrowthRecordedText = message;
            return message;
        }

        private void VerifyFixedPreview()
        {
            var world = fixedPve;
            var run = activeRun;
            bool guardComparing = StrengthComparisonEnabled && guardComparisonVariant >= 0;
            if (guardComparing && guardComparisonVariant < guardComparisonResults.Length && world != null && world.StrengthPreview &&
                world.Finished && run == null && controlActions > 0)
                guardComparisonResults[guardComparisonVariant] = "吃 " + world.PlayerSegmentsEaten + " 节 · 失 " + world.PlayerSegmentsLostToBites + " 节 · 存活 " + (world.Tick / PveFixedWorld.TickRate) + " 秒";
            if (world != null && (world.LocalOpportunitySpawn || world.LocalMultiOpening) && world.LocalGrowthLevel == 0 && world.Finished && run == null && controlActions > 0)
                opportunityPracticeCompleted = true;
            if (!guardComparing && world != null && !world.LocalOpportunitySpawn && !world.LocalMultiOpening && world.LocalGrowthLevel == 0 && world.StrengthPreview && world.Finished && run == null &&
                (api.Config.StrengthPvePreview || api.Config.LocalStrengthPveServerPreview || defaultStrengthPractice) && controlActions > 0 && !strengthPracticeTutorialComplete)
            {
                // Only this local preview changes; never mutate an account or
                // mark an abandoned / unattended match as a completed tutorial.
                strengthPracticeTutorialComplete = true;
                try { PlayerPrefs.SetInt(StrengthPracticeTutorialKey, 1); PlayerPrefs.Save(); }
                catch (Exception) { /* Keep session progress even if storage is unavailable. */ }
            }
            bool localStrength = world != null && world.LocalOpeningBoost && run != null && (run.mode == "strength-local-eval" || run.mode == "strength-growth-eval") && api.Config.LocalStrengthPveServerPreview;
            bool strength = localStrength || (world != null && world.StrengthPreview && run != null && run.mode == "strength-eval" && api.Config.StrengthPveServerPreview);
            bool fixedEval = world != null && !world.StrengthPreview && run != null && run.mode == "fixed-eval" && api.Config.FixedPveServerPreview;
            if ((!strength && !fixedEval) || !api.Connected || api.Profile.playerId != activePlayerId)
            {
                resultNote = guardComparing ? (api.Config.BoostComparisonPreview ? "加速对照 · 不计账号奖励或排行" : "护尾对照 · 不计账号奖励或排行") : world != null && world.LocalGrowthLevel > 0 ? (world.LocalMultiOpening ? "四向成长试玩 · 不计账号奖励/排行" : "本机成长加攻防 · 不计账号奖励/排行") : world != null && (world.LocalOpportunitySpawn || world.LocalMultiOpening) ? "开局候选试玩 · 不计账号奖励或排行" : world != null && world.StrengthPreview ? "试玩 · 不计账号奖励或排行" : "整数规则试玩 · 不计账号奖励或排行";
                if (!guardComparing && run == null && world != null && world.LocalGrowthLevel > 0)
                {
                    string growth = RecordLocalGrowth(world, controlActions);
                    if (!string.IsNullOrEmpty(growth)) resultNote += "\n" + growth;
                }
                string personalBest = SaveStrengthPracticeBest(world, firstRun, controlActions, run == null && !guardComparing);
                if (!string.IsNullOrEmpty(personalBest)) resultNote += "\n" + personalBest;
                return;
            }
            string player = activePlayerId;
            resultNote = "正在验证本机回放 · 不计奖励或排行";
            bool growthEval = localStrength && world.LocalProtectedBite;
            bool localV17 = localStrength && world.LocalBiteGuard;
            bool localV16 = localStrength && world.LocalOpeningFruit && !localV17 && !growthEval;
            bool localExtended = localV16 || localV17 || growthEval;
            api.Post(growthEval ? "internal/local-strength-pve/growth/verify" : localV17 ? "internal/local-strength-pve/v17/verify" : localV16 ? "internal/local-strength-pve/v16/verify" : localStrength ? "internal/local-strength-pve/verify" : strength ? "internal/strength-pve/verify" : "internal/fixed-pve/verify", new ApiRequest { runId = run.runId, token = run.token,
                inputs = Convert.ToBase64String(runInputs.ToArray()) }, reply =>
            {
                if (fixedPve != world || activeRun != run || activePlayerId != player || !api.Connected || api.Profile.playerId != player) return;
                bool matches = growthEval ? LocalStrengthGrowthReceiptMatches(reply, world) : localV17 ? LocalStrengthV17ReceiptMatches(reply, world) : localV16 ? LocalStrengthV16ReceiptMatches(reply, world) : localStrength ? LocalStrengthReceiptMatches(reply, world) : reply.ok && reply.verified && reply.experimental && reply.rules == (strength ? PveFixedRecording.ExperimentalStrengthRules : PveFixedRecording.ExperimentalRules) &&
                    reply.rewards == 0 && reply.ticks == world.Tick && reply.winner == world.Winner &&
                    reply.kills == world.Fighters[0].kills && reply.length == world.Fighters[0].motion.Length &&
                    (strength ? StrengthStateDigest.Matches(world, reply.stateDigest) : reply.eventPoints == world.Fighters[0].eventPoints);
                resultNote = matches ? "本机回放一致 · 不计奖励或排行" : reply.ok && localExtended && string.IsNullOrEmpty(reply.stateDigestV2) ?
                    (localV17 ? "回执缺少扩展校验 · 不计奖励或排行" : "旧回执缺少扩展校验 · 不计奖励或排行") : reply.ok && strength && string.IsNullOrEmpty(reply.stateDigest) ?
                    "回执缺少状态校验 · 不计奖励或排行" : reply.ok ?
                    "本机回放结果不一致 · 不计奖励或排行" : "本机回放未验证 · 不计奖励或排行";
            });
        }

        // Device-local, non-reward record. Compare only ordinary completed
        // offline runs with the same rules; never change account progression.
        private static string SaveStrengthPracticeBest(PveFixedWorld world, bool first, int actions, bool offline)
        {
            if (!offline || first || actions <= 0 || world == null || !world.Finished || world.PlayerSegmentsEaten < 0) return "";
            string key = world.RulesVersion == PveFixedRecording.LocalStrengthOpeningFruitRules ? "snake.v3.bestBites.v16" :
                world.RulesVersion == PveFixedRecording.LocalStrengthBiteGuardRules ? "snake.v3.bestBites.v17" :
                world.RulesVersion == PveFixedRecording.LocalStrengthMultiOpeningRules ? "snake.v3.bestBites.multiOpening1" :
                world.RulesVersion == PveFixedRecording.LocalStrengthGrowthRules ? "snake.v3.bestBites.growth1.level" + world.LocalGrowthLevel :
                world.RulesVersion == PveFixedRecording.LocalStrengthMultiGrowthRules ? "snake.v3.bestBites.multiGrowth1.level" + world.LocalGrowthLevel :
                world.RulesVersion == PveFixedRecording.LocalStrengthProtectedBiteRules ? "snake.v3.bestBites.protectedGrowth1.level" + world.LocalGrowthLevel :
                world.RulesVersion == PveFixedRecording.LocalStrengthBoostReserveRules ? "snake.v3.bestBites.boostReserve1.level" + world.LocalGrowthLevel :
                world.RulesVersion == PveFixedRecording.LocalStrengthAlignedOpeningProtectionRules ? "snake.v3.bestBites.alignedOpening1.level" + world.LocalGrowthLevel : "";
            if (string.IsNullOrEmpty(key)) return "";
            try
            {
                int previous = Mathf.Max(0, PlayerPrefs.GetInt(key, 0));
                int best = Mathf.Max(previous, world.PlayerSegmentsEaten);
                if (best == 0) return "";
                if (best > previous) { PlayerPrefs.SetInt(key, best); PlayerPrefs.Save(); }
                string label = world.LocalGrowthLevel > 0 ? "本机" + world.LocalGrowthLevel + "级最高吞食 " :
                    world.LocalMultiOpening ? "四向开局本机最高吞食 " : "本机普通局最高吞食 ";
                return (best > previous ? "新纪录 · " : "") + label + best + " 节";
            }
            catch (Exception) { return ""; }
        }

        // Never replace unreadable settlement data with an empty queue. A damaged
        // queue must remain intact for recovery instead of erasing earlier runs.
        private static PendingChallenges ReadPending()
        {
            try
            {
                string raw = PlayerPrefs.GetString(PendingKey, "");
                if (string.IsNullOrEmpty(raw)) return PlayerPrefs.HasKey(PendingKey) ? null : new PendingChallenges { entries = new List<PendingChallenge>() };
                // JsonUtility silently materializes an empty list for missing or null
                // fields, so check the envelope produced by our serializer first.
                if (!System.Text.RegularExpressions.Regex.IsMatch(raw, @"^\s*\{\s*""entries""\s*:\s*\[.*\]\s*\}\s*$", System.Text.RegularExpressions.RegexOptions.Singleline)) return null;
                var data = JsonUtility.FromJson<PendingChallenges>(raw);
                // A partially materialized record cannot be retried safely. Keep
                // the original queue intact rather than rewriting it on another
                // run's successful settlement and hiding the damaged record.
                return data != null && data.entries != null && !data.entries.Exists(item => item == null ||
                    string.IsNullOrEmpty(item.playerId) || string.IsNullOrEmpty(item.runId) || string.IsNullOrEmpty(item.token) ||
                    (item.mode != "pve" && item.mode != "daily") || (item.mode == "daily" && string.IsNullOrEmpty(item.inputs))) ? data : null;
            }
            catch (Exception) { return null; }
        }

        private static bool SavePending(PendingChallenges data)
        {
            try
            {
                PlayerPrefs.SetString(PendingKey, JsonUtility.ToJson(data));
                PlayerPrefs.Save();
                return true;
            }
            catch (Exception) { return false; }
        }

        private string PendingStorageNotice() => api.Connected
            ? "本机结算记录无法读取，本局仅供练习"
            : "离线练习不计账号奖励";

        private void PumpIncomingFriend()
        {
            if (api.ChallengeRevision != observedChallengeRevision)
            {
                observedChallengeRevision = api.ChallengeRevision;
                incomingFriend.Offer(api.LaunchChallengeToken);
            }
            if (!incomingFriend.Pending || !appFocused || appPaused || !platformVisible || adShowing || connecting || busy ||
                (inGame && state != null && state.phase == "running")) return;
            if (!incomingFriend.Begin(Time.unscaledTime, out string token, out int version)) return;
            if (!api.Connected)
            {
                incomingFriend.Complete(version, true, Time.unscaledTime);
                ConnectProfile();
                return;
            }
            api.Get("challenge/shared?token=" + Uri.EscapeDataString(token), shared =>
            {
                bool retryable = !shared.ok && (shared.httpStatus == 0 || shared.httpStatus == 401 || shared.httpStatus == 429 || shared.httpStatus >= 500);
                if (!incomingFriend.Complete(version, retryable, Time.unscaledTime)) return;
                if (shared.ok && shared.date == api.Date && DailyMatch.SupportsFriendChallenge(shared.rules))
                {
                    friendDate = shared.date; friendRules = shared.rules; friendScore = shared.score;
                    frontNotice = "好友旧版挑战 " + friendScore + " 分 · 前往更多玩法";
                }
                else frontNotice = retryable ? "好友挑战暂时无法验证，将自动重试" : "好友挑战无效或已过期";
            });
        }

        private void PumpPending()
        {
            if (!appFocused || appPaused || !platformVisible || adShowing || flushing || connecting || busy ||
                (inGame && state != null && state.phase == "running") || Time.unscaledTime < nextPendingPoll ||
                !pendingRetry.Due(Time.unscaledTime)) return;
            nextPendingPoll = Time.unscaledTime + 2f;
            var pending = ReadPending();
            if (pending == null) { frontNotice = "本机结算记录无法读取，已停止自动结算"; return; }
            var entries = pending.entries;
            if (api.Profile == null)
            {
                if (entries.Exists(item => item != null && !string.IsNullOrEmpty(item.playerId))) ConnectProfile();
            }
            else if (entries.Exists(item => item != null && PendingRetrySchedule.OwnedBy(item.playerId, api.Profile.playerId)))
            {
                if (api.Connected) FlushPending(); else ConnectProfile();
            }
        }

        private void FlushPending()
        {
            if (!appFocused || appPaused || !platformVisible || adShowing || flushing || !api.Connected) return;
            var pending = ReadPending();
            if (pending == null) { frontNotice = "本机结算记录无法读取，已停止自动结算"; return; }
            var entry = pending.entries.Find(item => item != null && PendingRetrySchedule.OwnedBy(item.playerId, api.Profile.playerId) &&
                settlementRetry.Due(item.playerId, item.runId, Time.unscaledTime));
            if (entry == null) return;
            flushing = true;
            bool challenge = entry.mode != "pve";
            api.Post(challenge ? "challenge/submit" : "match/finish", new ApiRequest { runId = entry.runId, token = entry.token, inputs = entry.inputs, score = entry.score, seconds = entry.seconds, actions = entry.actions }, reply =>
            {
                flushing = false;
                bool terminal = SettlementFailure.IsTerminal(reply.httpStatus, reply.error);
                if (reply.ok || terminal)
                {
                    settlementRetry.Remove(entry.playerId, entry.runId);
                    var latest = ReadPending();
                    if (latest == null)
                    {
                        frontNotice = "本机结算记录无法读取，已停止自动结算";
                        if (activeRun != null && activeRun.runId == entry.runId) resultNote = "结算记录无法读取，请稍后查看账号进度";
                        return;
                    }
                    latest.entries.RemoveAll(item => item != null && item.runId == entry.runId && PendingRetrySchedule.OwnedBy(item.playerId, entry.playerId));
                    if (!SavePending(latest))
                    {
                        frontNotice = "结算记录保存失败，请稍后查看账号进度";
                        if (activeRun != null && activeRun.runId == entry.runId) resultNote = "结算状态保存失败，请稍后查看账号进度";
                        settlementRetry.Fail(entry.playerId, entry.runId, Time.unscaledTime);
                        return;
                    }
                    if (!reply.ok && (activeRun == null || activeRun.runId != entry.runId)) frontNotice = "待结算对局未通过：" + reply.error;
                    if (activeRun != null && activeRun.runId == entry.runId)
                    {
                        string rewards = DailyRewardSummary(reply.coins, reply.experience, reply.questCoins, reply.questExperience);
                        if (reply.unlockedSkin > 0 && SkinCatalog.IsOwnedSkin(reply.unlockedSkin)) rewards += "\n解锁皮肤：" + SkinCatalog.Get(reply.unlockedSkin).Name;
                        verifiedDaily = challenge && reply.ok && reply.verified;
                        verifiedShareToken = verifiedDaily ? reply.shareToken : "";
                        verifiedShareScore = reply.score;
                        string comparison = verifiedDaily && activeFriendScore >= 0 && activeRun.date == activeFriendDate && entry.rules == activeFriendRules
                            ? FriendChallengeComparison.Format(reply.score, activeFriendScore) : "";
                        resultNote = reply.ok ? (challenge ? "成绩已验证 · " : "") + rewards + comparison : reply.error;
                        if (reply.ok && reply.coins > 0) { lastRewardId = entry.runId; lastRewardKind = "match"; lastRewardCoins = reply.coins; }
                        if (reply.ok && challenge && activeRun.date == api.Date)
                        {
                            string expectedDate = activeRun.date;
                            string expectedRules = string.IsNullOrEmpty(entry.rules) ? DailyMatch.LegacyRulesVersion : entry.rules;
                            api.Get("challenge/leaderboard?rules=" + Uri.EscapeDataString(expectedRules), ranking =>
                            {
                                if (!ranking.ok || activeRun == null || activeRun.runId != entry.runId || api.Profile == null ||
                                    api.Profile.playerId != entry.playerId || api.Date != expectedDate || ranking.date != expectedDate ||
                                    (!string.IsNullOrEmpty(ranking.rules) && ranking.rules != expectedRules)) return;
                                string position = ranking.rank > 0 ? BoardPositionText(ranking.rank, ranking.total, ranking.gap) : "成绩已记录";
                                resultNote = position + "\n" + rewards + comparison;
                            });
                        }
                    }
                    FlushPending();
                }
                else
                {
                    settlementRetry.Fail(entry.playerId, entry.runId, Time.unscaledTime);
                    // Check other due runs on the next frame without recursive
                    // callbacks; this run remains durable and backs off alone.
                    nextPendingPoll = Time.unscaledTime;
                    if (activeRun != null && activeRun.runId == entry.runId) resultNote = "成绩已保存，将自动重试";
                    else frontNotice = "有待结算对局，将自动重试";
                }
            });
        }

        private void ShareCurrentChallenge()
        {
            if (busy || !verifiedDaily || activeRun == null || !api.Connected || string.IsNullOrEmpty(verifiedShareToken)) return;
            var origin = state; var run = activeRun; int request = ++shareGeneration;
            shareNotice = "";
            // The signed token was delivered with the verified result, so the
            // platform share call remains directly inside the user's tap.
            GamePlatform.ShareChallenge(verifiedShareToken, verifiedShareScore, message => {
                if (request == shareGeneration && inGame && ReferenceEquals(state, origin) && ReferenceEquals(activeRun, run) &&
                    state != null && state.phase == "ended") shareNotice = message ?? "";
            });
        }

        // The front screens are authored in a 1080x1920 box centred inside the safe area. On a
        // 19.5:9 phone that box does not reach the screen edges, and the pool art used to stop
        // at the box, so the player saw flat clear-colour bands above and below every front
        // page. This returns the box grown to the whole screen in design units so the
        // background can bleed into those bands.
        private Rect FrontFullScreenRect()
        {
            SafeUiMetrics(out float uiScale, out float uiLeft, out float uiTop);
            if (uiScale <= 0f) return new Rect(0, 0, 1080, 1920);
            return new Rect(-uiLeft / uiScale, -uiTop / uiScale, Screen.width / uiScale, Screen.height / uiScale);
        }

        private void DrawFront()
        {
            if (Event.current.type == EventType.KeyDown && frontPage == "home")
            {
                if (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter) { StartMain(); Event.current.Use(); }
                else if (Event.current.keyCode == KeyCode.D) { RequestDaily(); Event.current.Use(); }
            }
#if UNITY_EDITOR
            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.F10) { developerRooms = !developerRooms; onlineMenu = false; }
#endif
            if (developerRooms) { if (homeAvatar != null) homeAvatar.Visible = false; DrawLegacyMenu(); return; }
            if (frontPage == "home" || frontPage == "skins") return;
            if (homeAvatar != null) { homeAvatar.Visible = frontPage == "caves"; homeAvatar.Skin = EffectiveSkin; }
            if (caveBackground != null) GUI.DrawTexture(FrontFullScreenRect(), caveBackground, ScaleMode.ScaleAndCrop);
            Color old = GUI.color; GUI.color = new Color(.015f, .035f, .065f, .28f); GUI.DrawTexture(FrontFullScreenRect(), Texture2D.whiteTexture); GUI.color = old;
            if (frontPage == "home") DrawHome();
            else if (frontPage == "skins") DrawSkins();
            else if (frontPage == "talents") DrawTalents();
            else if (frontPage == "caves") DrawCaves();
            else if (frontPage == "cave-album") DrawCaveAlbum();
            else if (frontPage == "leaderboard") DrawLeaderboard();
            else if (frontPage == "more") DrawMore();
            else if (frontPage == "comparison" && api.Config.ComparisonPreview) DrawComparison();
            else if (frontPage == "guard-comparison" && StrengthComparisonEnabled) DrawGuardComparison();
        }

        private void DrawGuardComparison()
        {
            Panel(new Rect(75, 360, 930, 1110), new Color(.035f, .065f, .12f, .96f));
            bool boost = api.Config.BoostComparisonPreview;
            Label(new Rect(120, 410, 840, 80), boost ? "加速储备对照" : "护尾玩法对照", 45, Color.white, TextAnchor.MiddleCenter, true);
            Label(new Rect(135, 510, 810, 170), boost ? "同一场景和本机等级 · 不计成长或排行\n方案 B 吃到身体后可储存免耗加速\n双指使用 · 对手和局势随操作变化" : "同一初始场景 · 不计奖励或排行\n吃到身体后，护尾方案可短暂减少受击损失\n对手和局势会随操作变化", 32, new Color(.75f, .88f, .91f), TextAnchor.MiddleCenter);
            if (Button(new Rect(180, 700, 720, 110), boost ? "方案 A · 原有加速" : "方案 A · 无护尾", new Color(.13f, .48f, .45f))) BeginGuardComparison(0);
            Label(new Rect(180, 815, 720, 55), string.IsNullOrEmpty(guardComparisonResults[0]) ? "尚未完成" : guardComparisonResults[0], 32, new Color(.75f, .88f, .91f), TextAnchor.MiddleCenter);
            if (Button(new Rect(180, 900, 720, 110), boost ? "方案 B · 吞食存加速" : "方案 B · 吞食后护尾", new Color(.21f, .36f, .58f))) BeginGuardComparison(1);
            Label(new Rect(180, 1015, 720, 55), string.IsNullOrEmpty(guardComparisonResults[1]) ? "尚未完成" : guardComparisonResults[1], 32, new Color(.75f, .88f, .91f), TextAnchor.MiddleCenter);
            if (Button(new Rect(250, 1120, 580, 90), "返回大厅", new Color(.15f, .22f, .31f))) OpenPage("home");
        }

        private void DrawComparison()
        {
            Panel(new Rect(75, 320, 930, 1160), new Color(.035f, .065f, .12f, .96f));
            Label(new Rect(120, 370, 840, 80), "玩法对照试玩", 45, Color.white, TextAnchor.MiddleCenter, true);
            Label(new Rect(140, 465, 800, 95), "请选择一个方案 · 不计奖励或排行\n各方案使用同一角色和当日种子", 25, new Color(.75f, .88f, .91f), TextAnchor.MiddleCenter);
            if (Button(new Rect(180, 585, 720, 115), "试玩方案 A", new Color(.13f, .48f, .45f))) BeginComparison(0);
            if (Button(new Rect(180, 730, 720, 115), "试玩方案 B", new Color(.21f, .36f, .58f))) BeginComparison(1);
            if (Button(new Rect(180, 875, 720, 115), "试玩方案 C", new Color(.40f, .31f, .57f))) BeginComparison(2);
            if (Button(new Rect(180, 1020, 720, 115), "试玩方案 D", new Color(.48f, .34f, .25f))) BeginComparison(3);
            if (Button(new Rect(250, 1210, 580, 90), "返回大厅", new Color(.15f, .22f, .31f))) OpenPage("home");
        }

        private void DrawHome()
        {
            PlayerProgress p = CurrentProfile;
            Panel(new Rect(50, 50, 980, 116), new Color(.025f, .07f, .12f, .84f));
            Label(new Rect(85, 72, 440, 55), AccountServiceAvailable ? "等级 " + Progression.Level(p.experience) + "   天赋点 " + Progression.AvailablePoints(p) : "试玩模式", 27, Color.white, TextAnchor.MiddleLeft, true);
            Label(new Rect(560, 72, 420, 55), AccountServiceAvailable ? "金币  " + p.coins : "不计奖励", 29, new Color(1f, .82f, .43f), TextAnchor.MiddleRight, true);
            Label(new Rect(80, 205, 920, 56), "S N A K E   C L U B", 28, new Color(.50f, .96f, .88f), TextAnchor.MiddleCenter, true);
            Label(new Rect(80, 262, 920, 120), "小蛇吃大蛇", 82, Color.white, TextAnchor.MiddleCenter, true);
            Label(new Rect(100, 382, 880, 55), AccountServiceAvailable ? "围猎对手  ·  梦游探洞  ·  每日争榜" : "全屏操控  ·  吃掉更弱身体", 30, new Color(.76f, .91f, .93f), TextAnchor.MiddleCenter);
            if (homeAvatar != null && homeAvatar.Texture != null) GUI.DrawTexture(new Rect(260, 465, 560, 540), homeAvatar.Texture, ScaleMode.ScaleToFit, true);
            if (Button(new Rect(120, 1035, 840, 142), busy ? "正在准备…" : "开始吞食试玩", new Color(.08f, .61f, .50f))) StartMain();
            if (Button(new Rect(120, 1205, 840, 130), !string.IsNullOrEmpty(friendDate) && friendDate == api.Date ? "旧版好友挑战  ·  60 秒" : "旧版每日挑战  ·  60 秒", new Color(.20f, .38f, .69f))) RequestDaily();
            if (SmallButton(new Rect(90, 1390, 205, 108), "皮肤", new Color(.26f, .36f, .54f), 30)) { OpenPage("skins"); previewSkin = p.selectedSkin; }
            if (SmallButton(new Rect(320, 1390, 205, 108), "天赋", new Color(.30f, .30f, .56f), 30)) OpenPage("talents");
            if (SmallButton(new Rect(550, 1390, 205, 108), "探洞", new Color(.19f, .42f, .47f), 30)) OpenCaves();
            if (SmallButton(new Rect(780, 1390, 205, 108), "排行", new Color(.40f, .32f, .47f), 30)) OpenBoard();
            Panel(new Rect(120, 1560, 840, 156), new Color(.025f, .07f, .12f, .82f));
            string progress = !AccountServiceAvailable ? "离线试玩 · 不计账号奖励" : p.expedition != null && !p.expedition.claimed ? "梦游探洞进行中，回来可领取奖励" : "派遣灵蛇梦游探洞，离线也有收获";
            Label(new Rect(145, 1580, 790, 65), progress, 28, new Color(.85f, .96f, .94f), TextAnchor.MiddleCenter);
            Label(new Rect(145, 1650, 790, 40), frontNotice, 22, new Color(.67f, .84f, .86f), TextAnchor.MiddleCenter);
            if (AccountServiceAvailable && !api.Connected && SmallButton(new Rect(90, 1760, 240, 70), "重新连接", new Color(.12f, .35f, .34f), 22)) ConnectProfile();
            if (SmallButton(new Rect(790, 1760, 200, 70), feedback.Enabled ? "音效：开" : "音效：关", new Color(.12f, .24f, .31f), 22)) feedback.Enabled = !feedback.Enabled;
        }

        private void OpenPage(string page)
        {
            // Notices are per-page feedback ("试玩版暂不开放排行榜", "已按推荐方案分配"), so
            // switching pages has to drop the previous line: the next page used to inherit
            // it and read as if the player's new screen was the broken one.
            if (page != frontPage) frontNotice = "";
            frontPage = page;
        }

        private void FrontHeader(string title, string subtitle, string back = "home")
        {
            Panel(new Rect(55, 65, 970, 215), new Color(.025f, .065f, .12f, .91f));
            if (SmallButton(new Rect(80, 102, 130, 76), "返回", new Color(.15f, .25f, .33f), 24)) { OpenPage(back); arenaRenderer.SelectedSkin = EffectiveSkin; }
            Label(new Rect(225, 91, 610, 82), title, 48, Color.white, TextAnchor.MiddleCenter, true);
            Label(new Rect(100, 185, 880, 55), subtitle, 25, new Color(.68f, .84f, .87f), TextAnchor.MiddleCenter);
        }

        private void DrawSkins()
        {
            PlayerProgress p = CurrentProfile;
            FrontHeader("灵蛇衣橱", api.Config.StrengthPveServerPreview ? "本机成长实验 · 皮肤仅改变外观" : (api.Config.StrengthRulesPreview || DefaultStrengthMain) ? "玩家有攻防优势 · 皮肤仅改变外观" : "收集外观与小幅属性 · 每日挑战使用统一属性");
            if (homeAvatar != null && homeAvatar.Texture != null) GUI.DrawTexture(new Rect(185, 280, 710, 600), homeAvatar.Texture, ScaleMode.ScaleToFit, true);
            Label(new Rect(180, 815, 720, 70), Progression.SkinNames[previewSkin] + "  ·  " + (OfflineCosmeticPreview && !p.ownedSkins.Contains(previewSkin) && SkinCatalog.IsOwnedSkin(previewSkin) ? "试玩仅改变外观" : Progression.SkinDescriptions[previewSkin]), 32, Color.white, TextAnchor.MiddleCenter, true);
            int count = api.Config.allowReferenceSkinPreview ? SkinCatalog.All.Length : SkinCatalog.OwnedSkinCount;
            for (int slot = 0; slot < count; slot++)
            {
                int i = SkinCatalog.DisplayIndex(slot);
                int index = i;
                Rect card = new Rect(90 + slot % 2 * 465, 905 + slot / 2 * 225, 435, 205);
                Panel(card, i == previewSkin ? new Color(.10f, .31f, .33f, .96f) : new Color(.035f, .10f, .16f, .93f));
                Label(new Rect(card.x + 25, card.y + 8, 385, 48), Progression.SkinNames[i], 31, Color.white, TextAnchor.MiddleCenter, true);
                Label(new Rect(card.x + 25, card.y + 58, 385, 43), OfflineCosmeticPreview && !p.ownedSkins.Contains(i) && !SkinCatalog.IsReference(i) ? "试玩仅改变外观" : Progression.SkinDescriptions[i], 22, new Color(.66f, .89f, .84f), TextAnchor.MiddleCenter);
                if (SmallButton(new Rect(card.x + 24, card.y + 118, 145, 70), "预览", new Color(.18f, .31f, .40f), 24)) previewSkin = index;
                bool reference = SkinCatalog.Get(i).ReferencePreview;
                string action = reference ? (EffectiveSkin == i ? "试用中" : "本机试用") : p.ownedSkins.Contains(i) ? (EffectiveSkin == i ? "已使用" : "使用") :
                    OfflineCosmeticPreview ? (EffectiveSkin == i ? "试玩中" : "试玩造型") : Progression.SkinPrices[i] + " 金币";
                if (SmallButton(new Rect(card.x + 188, card.y + 118, 220, 70), action, new Color(.12f, .51f, .44f), 23) && EffectiveSkin != index)
                    EquipPreviewSkin(index);
            }
            if (p.trialSkin > 0)
                Label(new Rect(120, 1600, 840, 70), "下场普通对局试穿 " + Progression.SkinNames[p.trialSkin], 26, new Color(.65f, .95f, .84f), TextAnchor.MiddleCenter);
            else if (SkinCatalog.IsOwnedSkin(previewSkin) && p.tutorialComplete && !p.dailyTrialUsed && !p.ownedSkins.Contains(previewSkin) && GamePlatform.HasRewardedAds(api))
            {
                int selected = previewSkin;
                if (SmallButton(new Rect(210, 1590, 660, 95), "看 1 次广告，试穿 1 局", new Color(.25f, .40f, .55f), 25))
                    StartRewarded("trial", "", selected, reply => { if (reply.ok) frontNotice = "试穿已领取，将在下场普通对局使用"; });
            }
            Label(new Rect(100, 1710, 880, 90), "当前金币 " + p.coins + "  ·  " + frontNotice, 25, new Color(.83f, .92f, .92f), TextAnchor.MiddleCenter);
        }

        private void DrawMore()
        {
            FrontHeader("更多玩法", api.Connected ? "成长、挑战与排行" : "离线练习 · 不计账号奖励或排行");
            if (Button(new Rect(130, 390, 820, 140), api.Config.StrengthPveServerPreview ? "强弱吞食  ·  成长实验" : api.Config.StrengthRulesPreview ? "强弱吞食  ·  玩家优势" : "旧版围猎  ·  属性生效", new Color(.10f, .55f, .46f))) RequestPve();
            string dailyLabel = !api.Connected ? "旧版每日练习  ·  60 秒" :
                !string.IsNullOrEmpty(friendDate) && friendDate == api.Date ? "旧版好友挑战  ·  60 秒" : "旧版每日挑战  ·  60 秒";
            if (Button(new Rect(130, 570, 820, 140), dailyLabel, new Color(.20f, .38f, .69f))) RequestDaily();
            if (Button(new Rect(130, 750, 820, 140), "旧版每日排行榜", new Color(.34f, .31f, .62f))) OpenBoard();
            if (Button(new Rect(130, 930, 820, 140), "灵蛇天赋", new Color(.30f, .30f, .56f))) OpenPage("talents");
            int completed = DepthChallenge.CompletedMatches(CurrentProfile);
            if (Button(new Rect(130, 1110, 820, 140), completed >= 3 ? "秘境深潜  ·  三重挑战" : "秘境深潜  ·  " + completed + "/3 场", new Color(.42f, .28f, .57f))) StartDepth();
            // The rule/notice block used to float straight on the bright pedestal art,
            // which made the light text unreadable at 320 wide, so give it a plate.
            Panel(new Rect(120, 1288, 840, 142), new Color(.02f, .07f, .12f, .80f));
            Label(new Rect(150, 1300, 780, 120), string.IsNullOrEmpty(frontNotice) ? (api.Config.StrengthPveServerPreview ? "本机实验使用账号成长\n皮肤和天赋不影响本局" : api.Config.StrengthRulesPreview ? "强弱试玩玩家有攻防优势\n皮肤和天赋不影响本局" : "旧版对局沿用身体碰撞规则\n强弱吞食试玩不计账号奖励") : frontNotice, 25, new Color(.84f, .96f, .94f), TextAnchor.MiddleCenter);
        }

        private void DrawTalents()
        {
            PlayerProgress p = CurrentProfile;
            FrontHeader("灵蛇天赋", api.Config.StrengthPveServerPreview ? "本机实验的攻防取决于账号成长；天赋不影响" : (api.Config.StrengthRulesPreview || DefaultStrengthMain) ? "强弱试玩玩家有攻防优势，天赋不影响本局" : "自由搭配，可免费重置；每日榜不应用属性");
            Panel(new Rect(75, 310, 930, 150), new Color(.025f, .08f, .14f, .91f));
            Label(new Rect(100, 330, 880, 55), "成长等级 " + Progression.Level(p.experience) + "     可用点数 " + Progression.AvailablePoints(p), 32, Color.white, TextAnchor.MiddleCenter, true);
            int next = Progression.ExperienceForLevel(Progression.Level(p.experience) + 1);
            Label(new Rect(100, 390, 880, 40), "距离下一级还需 " + Math.Max(0, next - p.experience) + " 经验", 24, new Color(.68f, .84f, .87f), TextAnchor.MiddleCenter);
            string[] branches = { "追风", "周旋", "探洞" };
            for (int column = 0; column < 3; column++)
            {
                Label(new Rect(80 + column * 305, 505, 295, 60), branches[column], 32, new Color(.63f, .96f, .85f), TextAnchor.MiddleCenter, true);
                for (int row = 0; row < 3; row++)
                {
                    int index = column * 3 + row;
                    Rect card = new Rect(82 + column * 305, 580 + row * 265, 285, 235);
                    Panel(card, new Color(.035f, .10f, .16f, .93f));
                    Label(new Rect(card.x + 10, card.y + 16, 265, 48), Progression.TalentNames[index], 25, Color.white, TextAnchor.MiddleCenter, true);
                    Label(new Rect(card.x + 12, card.y + 62, 261, 42), Progression.TalentDescriptions[index], 19, new Color(.68f, .84f, .87f), TextAnchor.MiddleCenter);
                    int rank = p.talents[index];
                    float each = index < 6 ? .5f : 1f;
                    string current = (rank * each).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
                    string nextRank = (Math.Min(3, rank + 1) * each).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
                    Label(new Rect(card.x + 12, card.y + 102, 261, 35), rank >= 3 ? "当前 +" + current + "% · 已满级" : "当前 +" + current + "% → +" + nextRank + "%", 18, new Color(.80f, .94f, .86f), TextAnchor.MiddleCenter);
                    string value = p.talents[index] + " / 3  +";
                    if (SmallButton(new Rect(card.x + 40, card.y + 137, 205, 70), value, new Color(.13f, .43f, .42f), 24))
                    {
                        if (api.Connected) Mutate("talent/allocate", new ApiRequest { index = index });
                        else if (!Progression.Allocate(practiceProfile, index)) frontNotice = "天赋点不足或已满级";
                    }
                }
            }
            if (SmallButton(new Rect(95, 1450, 425, 95), "推荐加点", new Color(.12f, .45f, .40f), 27))
            {
                if (api.Connected) Mutate("talent/recommend", new ApiRequest());
                else frontNotice = Progression.AllocateRecommended(practiceProfile) > 0 ? "已按推荐方案分配" : "没有可分配的天赋点";
            }
            if (SmallButton(new Rect(560, 1450, 425, 95), "免费重置", new Color(.23f, .32f, .40f), 27))
            {
                if (api.Connected) Mutate("talent/reset", new ApiRequest()); else practiceProfile.talents = new int[9];
            }
            // This hint used to sit straight on the bright pond art and washed out at 320
            // wide, so it gets the same dark plate as the other front pages.
            Panel(new Rect(90, 1552, 900, 96), new Color(.02f, .07f, .12f, .80f));
            Label(new Rect(110, 1564, 860, 72), string.IsNullOrEmpty(frontNotice) ? (api.Connected ? "推荐加点会分配全部可用点数，可随时免费重置" : "离线天赋仅供练习，不会写入账号") : frontNotice, 23, new Color(.75f, .88f, .88f), TextAnchor.MiddleCenter);
        }

        private void OpenCaves()
        {
            caveSync.Invalidate();
            OpenPage("caves");
        }

        private void PumpCaveSync()
        {
            if (inGame || frontPage != "caves" || !appFocused || appPaused || !platformVisible || !api.Connected ||
                busy || connecting || flushing || adShowing || !caveSync.TryBegin(Time.unscaledTime, out int version)) return;
            busy = true;
            api.Get("bootstrap", reply =>
            {
                busy = false;
                bool success = reply.ok && reply.serverTime > 0;
                if (!caveSync.Complete(version, success, Time.unscaledTime)) return;
                frontNotice = success ? "探洞进度已同步" : "暂时无法同步探洞进度，将自动重试";
            });
        }

        // Milliseconds left on an expedition, clamped to the run it actually asked for: a clock
        // that lags behind the server must not turn a 4 hour cave into a five-digit hour count.
        private static long CaveRemainingMillis(long startedAt, int durationMinutes, long now)
        {
            long duration = Math.Max(0, durationMinutes) * 60000L;
            return Math.Clamp(startedAt + duration - now, 0, duration);
        }

        private void DrawCaves()
        {
            PlayerProgress p = api.Profile ?? practiceProfile;
            // The subtitle describes what this page is for on every page; repeating the
            // unavailable state here would print the same sentence twice, because the
            // card below already explains the offline limit and the next step.
            FrontHeader("梦游探洞", "派遣梦境分身，离开游戏后也会继续探索");
            ExpeditionState expedition = p.expedition;
            if (!api.Connected)
            {
                Panel(new Rect(100, 570, 880, 390), new Color(.025f, .08f, .14f, .94f));
                string offline = !AccountServiceAvailable
                    ? (expedition != null && !expedition.claimed ? "已有探洞记录\n当前试玩版暂不能同步" : "试玩版暂不开放探洞\n可以继续体验吞食对战")
                    : expedition != null && !expedition.claimed
                        ? "已有探洞进行中\n联网后同步进度并领取" : "连接账号后可派遣探洞\n对战仍可离线练习";
                Label(new Rect(150, 650, 780, 170), offline, 35, Color.white, TextAnchor.MiddleCenter, true);
                if (AccountServiceAvailable && SmallButton(new Rect(250, 845, 580, 90), "重新连接", new Color(.12f, .51f, .44f), 28)) ConnectProfile();
                return;
            }
            if (!caveSync.Ready)
            {
                Panel(new Rect(100, 570, 880, 390), new Color(.025f, .08f, .14f, .94f));
                Label(new Rect(150, 650, 780, 140), caveSync.InFlight ? "正在同步探洞进度…" : "探洞进度待同步\n联网后可领取", 32, Color.white, TextAnchor.MiddleCenter, true);
                if (!caveSync.InFlight && SmallButton(new Rect(250, 845, 580, 90), "重试同步", new Color(.12f, .51f, .44f), 28)) caveSync.Invalidate();
                return;
            }
            if (expedition != null && !expedition.claimed)
            {
                // A device whose clock is behind the server would print a remaining time far
                // past the expedition length ("499254:31:24"), so the countdown is clamped to
                // the run the player actually started.
                long remaining = CaveRemainingMillis(expedition.startedAt, expedition.durationMinutes, api.EstimatedServerTime);
                Panel(new Rect(100, 410, 880, 560), new Color(.025f, .08f, .14f, .94f));
                Label(new Rect(150, 460, 780, 75), Progression.CaveNames[expedition.cave] + " · 梦游中", 40, Color.white, TextAnchor.MiddleCenter, true);
                if (homeAvatar != null && homeAvatar.Texture != null)
                {
                    float drift = reducedEffects ? 0 : Mathf.Sin(Time.unscaledTime * 2f) * 12f;
                    GUI.DrawTexture(new Rect(135 + drift, 550, 250, 230), homeAvatar.Texture, ScaleMode.ScaleToFit, true);
                }
                Label(new Rect(380, 560, 535, 80), remaining == 0 ? "探索完成" : "剩余 " + FormatCountdown(remaining), 34, new Color(.60f, .95f, .83f), TextAnchor.MiddleCenter);
                Label(new Rect(365, 665, 550, 100), "预计完整收益 " + Progression.ExpeditionCoins(expedition.durationMinutes, expedition.bonusPercent) + " 金币 + " + Progression.ExpeditionAvailableExperience(expedition.durationMinutes, p.dailyExpeditionXp) + " 经验\n每日探洞经验剩余 " + Progression.ExpeditionRemainingExperience(p.dailyExpeditionXp), 23, new Color(.72f, .85f, .88f), TextAnchor.MiddleCenter);
                if (SmallButton(new Rect(240, 805, 600, 105), remaining == 0 ? "领取收获" : "提前带回（按时间结算）", new Color(.10f, .55f, .46f), 27))
                {
                    string id = expedition.id;
                    Mutate("expedition/claim", new ApiRequest { id = id }, reply =>
                    {
                        if (reply.ok)
                        {
                            frontNotice = "探洞收获：金币 +" + reply.coins + "  经验 +" + reply.experience + (reply.fragments > 0 ? "  碎片 +" + reply.fragments : "");
                            caveStory = reply.fragments > 0 ? "我回来啦！带回了洞穴碎片" : "我回来啦，收获已经带回"; caveStoryUntil = Time.unscaledTime + 4f;
                            lastRewardId = id; lastRewardKind = "cave"; lastRewardCoins = reply.baseCoins;
                        }
                    });
                }
            }
            else
            {
                for (int i = 0; i < 3; i++)
                {
                    int index = i;
                    Rect card = new Rect(95, 360 + i * 260, 890, 225);
                    Panel(card, new Color(.025f, .08f, .14f, .93f));
                    Label(new Rect(card.x + 35, card.y + 24, 430, 60), Progression.CaveNames[i] + "  ·  " + (Progression.CaveMinutes[i] / 60) + " 小时", 32, Color.white, TextAnchor.MiddleLeft, true);
                    int fragments = p.caveFragments != null && p.caveFragments.Length == 3 ? p.caveFragments[i] : 0;
                    Label(new Rect(card.x + 35, card.y + 95, 545, 100), "约 " + Progression.ExpeditionCoins(Progression.CaveMinutes[i], Progression.CaveBonusPercent(p)) + " 金币 + " + Progression.ExpeditionAvailableExperience(Progression.CaveMinutes[i], p.dailyExpeditionXp) + " 经验\n碎片 " + fragments + " · " + Progression.CaveMilestone(fragments), 23, new Color(.68f, .86f, .87f), TextAnchor.MiddleLeft);
                    if (SmallButton(new Rect(card.x + 610, card.y + 75, 230, 95), "派遣", new Color(.10f, .55f, .46f), 30))
                        Mutate("expedition/start", new ApiRequest { index = index }, reply =>
                        {
                            if (reply.ok) { caveStory = "我出发啦，稍后见！"; caveStoryUntil = Time.unscaledTime + 4f; }
                        });
                }
                if (SmallButton(new Rect(260, 1140, 560, 90), "查看碎片图鉴", new Color(.24f, .36f, .48f), 26)) OpenPage("cave-album");
                // The rule line used to sit straight on the bright pedestal art and was cut by
                // the crystal edge at 320 wide, so it gets the same dark plate as the rest.
                Panel(new Rect(95, 1252, 890, 132), new Color(.02f, .07f, .12f, .80f));
                Label(new Rect(115, 1264, 850, 108), "同时仅可探索一个洞穴，最多累计 8 小时。\n每日探洞经验剩余 " + Progression.ExpeditionRemainingExperience(p.dailyExpeditionXp), 24, new Color(.77f, .88f, .88f), TextAnchor.MiddleCenter);
                DrawRewardOffer(new Rect(200, 1340, 680, 95));
            }
            if (Time.unscaledTime < caveStoryUntil && homeAvatar != null && homeAvatar.Texture != null)
            {
                GUI.DrawTexture(new Rect(95, 1470, 220, 220), homeAvatar.Texture, ScaleMode.ScaleToFit, true);
                Label(new Rect(315, 1500, 650, 65), caveStory, 27, new Color(1f, .92f, .65f), TextAnchor.MiddleLeft, true);
                Label(new Rect(315, 1570, 650, 80), frontNotice, 22, new Color(.80f, .91f, .91f), TextAnchor.MiddleLeft);
            }
            else Label(new Rect(100, 1530, 880, 100), frontNotice, 24, new Color(.80f, .91f, .91f), TextAnchor.MiddleCenter);
        }

        private void DrawCaveAlbum()
        {
            FrontHeader("梦游图鉴", "完整探洞获得碎片，解锁各洞穴的故事", "caves");
            PlayerProgress profile = CurrentProfile;
            for (int cave = 0; cave < Progression.CaveNames.Length; cave++)
            {
                int fragments = profile.caveFragments != null && cave < profile.caveFragments.Length ? Math.Max(0, profile.caveFragments[cave]) : 0;
                float y = 340 + cave * 360;
                Panel(new Rect(95, y, 890, 325), new Color(.025f, .08f, .14f, .93f));
                Label(new Rect(130, y + 20, 820, 60), Progression.CaveNames[cave] + "  ·  碎片 " + fragments, 32, Color.white, TextAnchor.MiddleLeft, true);
                for (int chapter = 0; chapter < 3; chapter++)
                {
                    bool unlocked = fragments >= Progression.CaveStoryThreshold(chapter);
                    Label(new Rect(145, y + 90 + chapter * 65, 790, 55), (chapter + 1) + "  " + Progression.CaveStory(cave, chapter, fragments), 25,
                        unlocked ? new Color(.80f, .95f, .87f) : new Color(.55f, .65f, .69f), TextAnchor.MiddleLeft);
                }
            }
            // The footer used to float on the bright water art; it gets the same plate as the
            // other front pages so it stays readable on a 320 wide screen.
            Panel(new Rect(100, 1432, 880, 112), new Color(.02f, .07f, .12f, .80f));
            Label(new Rect(115, 1444, 850, 88), api.Connected ? "图鉴根据账号碎片自动解锁，不消耗碎片" : "连接账号后查看已解锁的图鉴", 23, new Color(.77f, .88f, .88f), TextAnchor.MiddleCenter);
        }

        private void OpenBoard()
        {
            OpenPage("leaderboard"); board = null;
            int generation = ++boardGeneration;
            if (!api.Connected) { frontNotice = AccountServiceAvailable ? "连接后可查看真人排行" : "试玩版暂不开放排行榜"; return; }
            api.Get("challenge/leaderboard?rules=" + DailyMatch.RulesVersion, reply =>
            {
                if (frontPage != "leaderboard" || generation != boardGeneration) return;
                bool matches = string.IsNullOrEmpty(reply.rules) || reply.rules == DailyMatch.RulesVersion;
                board = reply.ok && matches ? reply : null;
                frontNotice = !reply.ok ? reply.error : matches ? "" : "排行榜规则不一致，请重试";
            });
        }

        private void DrawLeaderboard()
        {
            FrontHeader("每日挑战榜", board != null ? board.date + " · " + DailyMatch.RulesVersion + " · 真实玩家" : "真实玩家 · 统一规则 · 成绩经回放验证");
            // An empty board used to keep the full 1110 high card and print one lonely line in
            // the middle of it, so the page read as a broken table. The card now shrinks to the
            // size of the explanation or the rows it actually has.
            int shownRows = board == null || board.rows == null ? 0 : Math.Min(8, board.rows.Count);
            Panel(new Rect(80, 315, 920, board == null ? 620 : 250 + shownRows * 102), new Color(.025f, .08f, .14f, .94f));
            if (board == null)
            {
                bool loading = string.IsNullOrEmpty(frontNotice);
                Label(new Rect(120, 470, 840, 90), loading ? "正在加载今日榜单…" : frontNotice, 31, Color.white, TextAnchor.MiddleCenter, true);
                Label(new Rect(140, 590, 800, 280), loading ? "成绩上传后经回放验证\n统一规则下和真人比较" : "每日挑战成绩上传后经回放验证，\n统一规则下和真人比较排名。\n连接账号后可刷新真人榜单。", 25, new Color(.68f, .84f, .87f), TextAnchor.MiddleCenter);
            }
            else
            {
                string position = board.rank > 0 ? BoardPositionText(board.rank, board.total, board.gap) : "完成挑战后参与排名";
                Label(new Rect(115, 345, 850, 90), position, 28, new Color(.71f, .96f, .84f), TextAnchor.MiddleCenter, true);
                // Alternating bands keep the eye on one row: rank, name and score are far apart
                // and eight unbroken lines used to read as one block of text.
                string selfId = CurrentProfile != null ? CurrentProfile.playerId : "";
                for (int i = 0; i < shownRows; i++)
                {
                    bool self = IsSelfBoardRow(board.rows[i].playerId, selfId);
                    Panel(new Rect(125, 458 + i * 102, 830, 92),
                        self ? new Color(1f, .82f, .43f, .16f) : new Color(1f, 1f, 1f, i % 2 == 0 ? .05f : .015f));
                }
                for (int i = 0; i < shownRows; i++)
                {
                    var row = board.rows[i];
                    bool self = IsSelfBoardRow(row.playerId, selfId);
                    Color text = self ? new Color(1f, .95f, .82f) : Color.white;
                    Label(new Rect(140, 470 + i * 102, 160, 70), "#" + row.rank, 32, new Color(1f, .82f, .43f), TextAnchor.MiddleLeft, true);
                    string name = FitRowName(row.name, 28, self ? 320f : 400f);
                    Label(new Rect(290, 470 + i * 102, 430, 70), self ? name + "（我）" : name, 28, text, TextAnchor.MiddleLeft, self);
                    Label(new Rect(700, 470 + i * 102, 180, 70), row.score.ToString(), 30, text, TextAnchor.MiddleRight, true);
                }
            }
            if (AccountServiceAvailable && SmallButton(new Rect(190, 1490, 700, 105), "挑战好友", new Color(.17f, .40f, .65f), 29))
                frontNotice = "请在已验证的每日挑战结果页分享";
            // While the panel is empty it already prints the state message in the middle
            // of the card, so the bottom line only appears for real result feedback; it
            // also gets a plate now, because it used to float on the bright pool art.
            if (board != null && !string.IsNullOrEmpty(frontNotice))
            {
                Panel(new Rect(105, 1600, 870, 85), new Color(.02f, .07f, .12f, .80f));
                Label(new Rect(120, 1610, 840, 65), frontNotice, 22, new Color(.75f, .88f, .88f), TextAnchor.MiddleCenter);
            }
        }

        private void Mutate(string route, ApiRequest request, Action<ApiReply> after = null)
        {
            if (busy) return;
            busy = true;
            api.Post(route, request, reply => { busy = false; frontNotice = reply.ok ? "已保存" : reply.error; after?.Invoke(reply); });
        }

        // Later daily runs stop granting experience after the third match and coins after
        // the twentieth, so a fixed "金币 +0  经验 +0" read like a broken receipt. Keep the
        // familiar first-run wording, omit empty parts and explain a fully capped run.
        private static string DailyRewardSummary(int coins, int experience, int questCoins, int questExperience)
        {
            int totalCoins = coins + questCoins, totalExperience = experience + questExperience;
            bool quest = questCoins > 0 || questExperience > 0;
            if (totalCoins <= 0 && totalExperience <= 0) return "今日奖励已达上限 · 成绩仍计入排行榜";
            string text = "";
            if (totalCoins > 0) text += "金币 +" + totalCoins;
            if (totalExperience > 0) text += (text.Length > 0 ? "  " : "") + "经验 +" + totalExperience;
            if (quest) text += "（含日常）";
            return text;
        }

        // Result page and board page used to drift (one had a typo), so both read the same
        // wording for rank, tie-break and gap.
        private static string BoardPositionText(int rank, int total, int gap)
        {
            string text = "今日最佳第 " + rank + " 名 / " + total + " 人";
            if (rank > 1) text += gap == 0 ? " · 同分先达者领先" : " · 距上一名 " + gap + " 分";
            return text;
        }

        // Empty ids mean an older payload or the offline practice profile; never treat those
        // as "me", or a whole table of rows without ids would all light up.
        private static bool IsSelfBoardRow(string rowPlayerId, string selfPlayerId)
        {
            return !string.IsNullOrEmpty(rowPlayerId) && !string.IsNullOrEmpty(selfPlayerId) && rowPlayerId == selfPlayerId;
        }

        // Ranking names come from other players. A long one used to shrink only its own row
        // through the font floor, so the table mixed sizes; cutting it once keeps eight rows
        // on one size and the score column aligned.
        private static string FitRowName(string name, int size, float width)
        {
            if (string.IsNullOrEmpty(name)) return "";
            float Advance(char c) => c <= 0x7f ? size * (c == ' ' ? .32f : .56f) : size * 1.02f;
            float total = 0f;
            foreach (char c in name) total += Advance(c);
            if (total <= width) return name;
            var kept = new System.Text.StringBuilder();
            float used = 0f, limit = width - Advance('…');
            foreach (char c in name)
            {
                float advance = Advance(c);
                if (used + advance > limit) break;
                kept.Append(c); used += advance;
            }
            return kept.Length == 0 ? "…" : kept + "…";
        }

        private void DrawRewardOffer(Rect rect)
        {
            if (string.IsNullOrEmpty(lastRewardId) || lastRewardCoins <= 0 || !GamePlatform.HasRewardedAds(api)) return;
            if (!SmallButton(rect, "看广告再得 " + lastRewardCoins + " 金币", new Color(.25f, .40f, .55f), 25)) return;
            string source = lastRewardId, kind = lastRewardKind;
            ArenaState origin = inGame && state != null && state.phase == "ended" ? state : null;
            StartRewarded(kind, source, 0, reply => ApplyRewardOfferOutcome(source, origin, reply));
        }

        private void ApplyRewardOfferOutcome(string source, ArenaState origin, ApiReply reply)
        {
            if (reply == null || string.IsNullOrEmpty(source) || lastRewardId != source) return;
            if (reply.ok) lastRewardId = "";
            string message = reply.ok ? "额外金币 +" + reply.coins : reply.error;
            if (string.IsNullOrEmpty(message)) return;
            if (origin != null && inGame && ReferenceEquals(state, origin) && state.phase == "ended") resultNote = message;
            else frontNotice = message;
        }

        private void StartRewarded(string kind, string source, int index, Action<ApiReply> after)
        {
            if (adShowing) return;
            Mutate("ad/prepare", new ApiRequest { sourceId = source, kind = kind, index = index }, prepared =>
            {
                if (!prepared.ok) { after?.Invoke(prepared); return; }
                adShowing = true;
                feedback.SuspendAudio();
                if (inGame && state != null && state.phase == "running") SuspendInput();
                GamePlatform.ShowRewarded(api, (completed, error) =>
                {
                    adShowing = false;
                    if (!completed) { frontNotice = error; after?.Invoke(new ApiReply { error = error }); return; }
                    Mutate("ad/complete", new ApiRequest { id = prepared.id }, after);
                });
            });
        }

        private static string FormatCountdown(long milliseconds)
        {
            int seconds = (int)(milliseconds / 1000);
            return (seconds / 3600).ToString("00") + ":" + (seconds / 60 % 60).ToString("00") + ":" + (seconds % 60).ToString("00");
        }

        private bool SmallButton(Rect rect, string text, Color color, int size)
        {
            var style = Style(HudFontSize(size, text, rect.width - 24f, rect.height - 12f),
                Color.white, TextAnchor.MiddleCenter, true);
            style.normal.background = rounded; style.hover.background = rounded; style.active.background = rounded;
            style.border = new RectOffset(12, 12, 12, 12); style.hover.textColor = Color.white; style.active.textColor = Color.white;
            Color previous = GUI.backgroundColor; GUI.backgroundColor = color;
            bool pressed = GUI.Button(rect, text, style); GUI.backgroundColor = previous; return pressed;
        }
    }
}
