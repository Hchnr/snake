using System;
using System.Collections.Generic;
using SnakeClub.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SnakeClub
{
    // Runtime uGUI home: one dominant action and a live 3D character.
    public sealed class HomeScreen : MonoBehaviour
    {
        private readonly List<Graphic> motes = new List<Graphic>();
        private readonly List<Vector2> moteOrigins = new List<Vector2>();
        private readonly List<Graphic> resultSparks = new List<Graphic>();
        private readonly List<Vector2> resultSparkOrigins = new List<Vector2>();
        private Canvas canvas;
        private RectTransform safe, layout, homePage, skinPage, resultPage, resultCard, resultRetryRect, resultMenuRect, settingsModal;
        private Image resultVeil;
        private RawImage background, portrait, skinPortrait, skinArenaPreview, resultPortrait;
        private Text skinPreviewModeText, skinPreviewNotice;
        private bool skinArenaMode;
        public bool ArenaPreview => skinArenaMode;
        private Text level, coins, notice, primaryText, primaryHint, caveText, caveTileSubtitle, moreTileSubtitle, soundText;
        private Text skinName, skinDescription, skinActionText, skinNotice, skinTrialText;
        private Text resultTitle, resultStats, resultHighlight, resultOutcome, resultDetails, resultAdText, settingsSound, settingsEffects, settingsHaptics, settingsMusic, settingsMusicVolume, settingsEffectsVolume, settingsTutorial, settingsView;
        private readonly Image[] skinCards = new Image[SkinCatalog.All.Length];
        private readonly RawImage[] skinThumbnails = new RawImage[SkinCatalog.All.Length];
        private readonly Text[] skinStates = new Text[SkinCatalog.All.Length];
        private Button primary, skinAction, skinTrial, resultRetry, resultShare, resultAd, reconnect;
        private Button skinPrevious, skinNext, hapticsButton;
        private Image skinPagePlate;
        private Text skinPageLabel;
        private RectTransform primaryRect;
        private Texture2D roundTexture;
        private Sprite roundSprite;
        private Font font;
        private Action onStart, onSkins, onCaves, onMore, onSound;
        private Action onSkinBack, onSkinTrial;
        private Action onResultRetry, onResultMenu, onResultShare, onResultAd, onReconnect, onEffects, onHaptics, onMusic, onMusicVolume, onEffectsVolume, onTutorial, onView, onProtectedFirstReplay;
        private Button protectedFirstReplay;
        private Text protectedFirstReplayText, settingsControls;
        private Action<int> onSkinSelect, onSkinEquip;
        private int selectedPreview, skinPageIndex;
        private Rect lastSafe;
        private Vector2Int lastSize;
        // The front end authored several labels at 19-29 px, which is 6-9 CSS px on a
        // 320 wide phone and only 10 CSS px on the 540 wide reference. All of them are
        // raised to the same floor the pause guide uses so every screen stays readable.
        internal const int CompactFontFloor = 30;
        private sealed class CompactLabel { public Text Label; public int Size; public int AuthoredMax; }
        private readonly List<CompactLabel> compactLabels = new List<CompactLabel>();
        private float resultOpenedAt;
        private bool reducedEffects, resultWon;

        public bool Visible
        {
            get => canvas != null && canvas.gameObject.activeSelf;
            set { if (canvas != null && canvas.gameObject.activeSelf != value) canvas.gameObject.SetActive(value); }
        }

        public void Setup(Font uiFont, Action start, Action skins, Action caves, Action more, Action sound,
            Action skinBack, Action<int> skinSelect, Action<int> skinEquip, Action skinTry)
        {
            font = uiFont; onStart = start; onSkins = skins; onCaves = caves; onMore = more; onSound = sound;
            onSkinBack = skinBack; onSkinSelect = skinSelect; onSkinEquip = skinEquip; onSkinTrial = skinTry;
            var prior = transform.Find("Polished Home UI");
            if (prior != null) { prior.gameObject.SetActive(false); Destroy(prior.gameObject); }
            motes.Clear(); moteOrigins.Clear(); resultSparks.Clear(); resultSparkOrigins.Clear();
            var root = new GameObject("Polished Home UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.transform.SetParent(transform, false);
            canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 50;
            var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920); scaler.matchWidthOrHeight = .5f;
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var events = new GameObject("Home Event System", typeof(EventSystem), typeof(StandaloneInputModule));
                events.transform.SetParent(root.transform, false);
            }
            MakeRoundSprite();
            var homeBackground = ResolveHomeBackground(Resources.Load<Texture2D>);
            background = MakeRaw("Garden backdrop", root.transform, new Rect(0, 0, 1080, 1920), homeBackground);
            background.color = HomeBackgroundColor(homeBackground);
            var bgRect = background.rectTransform; bgRect.anchorMin = Vector2.zero; bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = bgRect.offsetMax = Vector2.zero; background.raycastTarget = false;
            safe = NewRect("Safe area", root.transform);
            safe.anchorMin = Vector2.zero; safe.anchorMax = Vector2.one; safe.offsetMin = safe.offsetMax = Vector2.zero;
            layout = NewRect("Portrait layout", safe);
            layout.anchorMin = layout.anchorMax = new Vector2(.5f, .5f); layout.pivot = new Vector2(.5f, .5f);
            layout.sizeDelta = new Vector2(1080, 1920); layout.anchoredPosition = Vector2.zero;

            Panel("Top shade", layout, new Rect(55, 45, 970, 115), new Color(.025f, .09f, .16f, .82f));
            level = MakeText("Level", layout, new Rect(95, 62, 430, 70), "等级 1", 36, Color.white, TextAnchor.MiddleLeft, true);
            coins = MakeText("Coins", layout, new Rect(580, 62, 390, 70), "金币 0", 36, new Color(1f, .88f, .54f), TextAnchor.MiddleRight, true);
            level.resizeTextForBestFit = coins.resizeTextForBestFit = true;
            level.resizeTextMinSize = coins.resizeTextMinSize = 24;
            level.resizeTextMaxSize = coins.resizeTextMaxSize = 36;

            MakeText("Brand", layout, new Rect(140, 190, 800, 54), "S N A K E   C L U B", 26, new Color(.69f, 1f, .93f), TextAnchor.MiddleCenter, true);
            var title = MakeText("Title", layout, new Rect(100, 245, 880, 120), "小蛇吃大蛇", 82, Color.white, TextAnchor.MiddleCenter, true);
            var titleShadow = title.gameObject.AddComponent<Shadow>(); titleShadow.effectColor = new Color(.02f, .14f, .22f, .8f); titleShadow.effectDistance = new Vector2(0, -5);
            MakeText("Subtitle", layout, new Rect(130, 365, 820, 55), "围猎对手  ·  成为今日蛇王", 29, new Color(.83f, .99f, .95f), TextAnchor.MiddleCenter);

            portrait = MakeRaw("Live character", layout, new Rect(75, 375, 930, 880), null);
            portrait.raycastTarget = false;
            var characterButton = MakeButton("Character button", layout, new Rect(220, 500, 640, 600), new Color(1, 1, 1, 0), () => onSkins?.Invoke());
            characterButton.image.raycastTarget = true;
            Panel("Skin invitation plate", layout, new Rect(210, 1146, 660, 66), new Color(.02f, .10f, .15f, .72f));
            MakeText("Skin invitation", layout, new Rect(230, 1156, 620, 46), "点击灵蛇更换造型", 26, new Color(.88f, 1f, .95f), TextAnchor.MiddleCenter);

            for (int i = 0; i < 16; i++)
            {
                float x = 120 + (i * 197 % 830), y = 465 + (i * 239 % 590);
                var mote = Panel("Floating light", layout, new Rect(x, y, 12 + i % 3 * 5, 12 + i % 3 * 5),
                    i % 2 == 0 ? new Color(1f, .94f, .66f, .85f) : new Color(.61f, 1f, .94f, .8f));
                mote.raycastTarget = false; motes.Add(mote); moteOrigins.Add(mote.rectTransform.anchoredPosition);
            }

            Panel("Primary shadow", layout, new Rect(112, 1230, 856, 153), new Color(.01f, .19f, .22f, .80f));
            primary = MakeButton("Start hunt", layout, new Rect(112, 1218, 856, 145), new Color(.08f, .72f, .56f, 1f), () => onStart?.Invoke());
            primaryRect = primary.GetComponent<RectTransform>();
            primaryText = MakeText("Primary label", primary.transform, new Rect(0, 13, 856, 74), "开始围猎", 45, Color.white, TextAnchor.MiddleCenter, true);
            primaryHint = MakeText("Primary hint", primary.transform, new Rect(0, 81, 856, 42), "今日挑战 · 同图 60 秒", 23, new Color(.83f, 1f, .93f), TextAnchor.MiddleCenter);
            // The caption is one short line sitting on the button face: truncating it
            // dropped the whole line on the 393 wide canvas (layout scale 0.906), so it
            // is allowed to draw past its own rect instead of vanishing.
            primaryHint.verticalOverflow = VerticalWrapMode.Overflow;

            Tile("装扮", "角色与皮肤", 80, () => onSkins?.Invoke(), new Color(.30f, .39f, .72f, .94f));
            caveTileSubtitle = Tile("探洞", "派遣后离线探索", 390, () => onCaves?.Invoke(), new Color(.14f, .50f, .51f, .94f));
            moreTileSubtitle = Tile("更多", "排行 · 天赋", 700, () => onMore?.Invoke(), new Color(.43f, .33f, .61f, .94f));

            Panel("Progress panel", layout, new Rect(95, 1640, 890, 120), new Color(.025f, .10f, .16f, .84f));
            caveText = MakeText("Cave progress", layout, new Rect(125, 1653, 830, 55), "派灵蛇去梦游探洞", 25, Color.white, TextAnchor.MiddleCenter);
            notice = MakeText("Connection", layout, new Rect(125, 1706, 830, 38), "", 20, new Color(.72f, .91f, .88f), TextAnchor.MiddleCenter);
            var soundButton = MakeButton("Sound", layout, new Rect(780, 1790, 200, 68), new Color(.04f, .16f, .21f, .8f), () => onSound?.Invoke());
            soundText = MakeText("Sound label", soundButton.transform, new Rect(0, 0, 200, 68), "音效：开", 22, Color.white, TextAnchor.MiddleCenter, true);
            reconnect = MakeButton("Reconnect", layout, new Rect(100, 1790, 240, 68), new Color(.08f, .35f, .34f, .9f), () => onReconnect?.Invoke());
            MakeText("Reconnect label", reconnect.transform, new Rect(0, 0, 240, 68), "重新连接", 22, Color.white, TextAnchor.MiddleCenter, true);
            var settings = MakeButton("Settings", layout, new Rect(410, 1790, 240, 68), new Color(.04f, .16f, .21f, .8f), () => settingsModal.gameObject.SetActive(true));
            MakeText("Settings label", settings.transform, new Rect(0, 0, 240, 68), "设置", 22, Color.white, TextAnchor.MiddleCenter, true);
            var homeChildren = new List<Transform>();
            foreach (Transform child in layout) homeChildren.Add(child);
            homePage = NewRect("Home page", layout); Position(homePage, new Rect(0, 0, 1080, 1920));
            foreach (var child in homeChildren) child.SetParent(homePage, false);
            BuildSettings();
            BuildSkinPage();
            BuildResultPage();
            lastSize = Vector2Int.zero; UpdateSafeArea();
        }

        public void SetupResults(Action retry, Action menu, Action share, Action ad)
        {
            onResultRetry = retry; onResultMenu = menu; onResultShare = share; onResultAd = ad;
        }

        public void SetupReconnect(Action reconnectAction) => onReconnect = reconnectAction;
        public void SetupPreferences(Action effects, Action haptics, Action music, Action musicVolume, Action effectsVolume, Action tutorial = null, Action view = null, Action protectedFirstReplayAction = null)
        { onProtectedFirstReplay = protectedFirstReplayAction; onEffects = effects; onHaptics = haptics; onMusic = music; onMusicVolume = musicVolume; onEffectsVolume = effectsVolume; onTutorial = tutorial; onView = view; }

        public void SetPage(bool skins, bool results = false)
        {
            if (homePage == null || skinPage == null || resultPage == null) return;
            bool showHome = !skins && !results, showSkins = skins && !results;
            if (!showSkins) skinArenaMode = false;
            if (homePage.gameObject.activeSelf != showHome) homePage.gameObject.SetActive(showHome);
            if (skinPage.gameObject.activeSelf != showSkins) skinPage.gameObject.SetActive(showSkins);
            if (resultPage.gameObject.activeSelf != results)
            {
                resultPage.gameObject.SetActive(results);
                resultVeil.gameObject.SetActive(results);
                if (results) { resultOpenedAt = Time.unscaledTime; resultWon = false; }
            }
            if (background.enabled == results) background.enabled = !results;
        }

        public void SetArenaPreview(Texture texture)
        {
            if (skinArenaPreview == null || skinPortrait == null) return;
            bool showArena = skinArenaMode && texture != null;
            skinArenaPreview.texture = showArena ? texture : null;
            skinArenaPreview.enabled = showArena;
            skinPortrait.enabled = !showArena;
            Set(skinPreviewModeText, skinArenaMode ? "查看大图" : "查看局内演示");
            Set(skinPreviewNotice, skinArenaMode ? (showArena ? "自动演示 · 不改变装备" : "局内演示暂不可用") : "");
        }

        public void SetState(PlayerProgress profile, Texture character, string message, bool busy, bool connected, bool sound,
            int equipped, int preview, bool referencesEnabled, bool trialAvailable, bool friendChallenge = false,
            bool reduce = false, bool haptics = false, bool hapticsSupported = false, bool music = true, int musicVolume = 100, int effectsVolume = 100, int friendScore = 0, string friendRules = "", string friendDate = "", bool tutorialHints = true, bool fixedPvePreview = false, bool tutorialReady = false, bool strengthPvePreview = false, bool strengthServerPreview = false, bool offlineCosmeticPreview = false, int viewPreference = 0, bool strengthTrialAvailable = false, int strengthTrialSkin = -1, bool accountServiceAvailable = true, bool localGrowthPreview = false, bool multiOpeningPreview = false, bool protectedBitePreview = false, bool protectedFirstReplayArmed = false)
        {
            if (canvas == null || profile == null) return;
            reducedEffects = reduce;
            if (protectedFirstReplay != null && protectedFirstReplay.gameObject.activeSelf != protectedBitePreview) protectedFirstReplay.gameObject.SetActive(protectedBitePreview);
            Set(protectedFirstReplayText, protectedFirstReplayArmed ? "已选首局 · 不加经验 · 点此取消" : "下局体验首局 · 不增加经验");
            tutorialReady = tutorialReady || profile.tutorialComplete;
            Set(level, accountServiceAvailable ? "等级 " + Progression.Level(profile.experience) : "试玩模式");
            Set(coins, accountServiceAvailable ? "金币  " + profile.coins : "不计奖励");
            Set(caveTileSubtitle, accountServiceAvailable ? "派遣后离线探索" : "试玩暂不开放");
            Set(moreTileSubtitle, accountServiceAvailable ? "排行 · 天赋" : "旧版玩法");
            Set(primaryText, busy ? "正在准备…" : strengthPvePreview ? "开始吞食" : friendChallenge ? (tutorialReady ? "接受好友挑战" : "先完成新手练习") : "开始围猎");
            Set(primaryHint, strengthServerPreview ? "本机成长实验 · 不计奖励和排行" : strengthPvePreview && protectedBitePreview ? "首局保护可吃弱体 · 本机成长 · 不计奖励" : strengthPvePreview && localGrowthPreview && multiOpeningPreview ? "四向开局 · 本机成长 · 不计奖励" : strengthPvePreview && localGrowthPreview ? "本机成长试玩 · 不计奖励" : strengthPvePreview && multiOpeningPreview ? "四向开局试玩 · 不计奖励" : strengthPvePreview ? "强弱吞食试玩 · 不计奖励和排行" : fixedPvePreview ? "整数规则试玩 · 不计奖励和排行" : !connected ? "离线练习 · 不计排行榜" : !tutorialReady ? (friendChallenge ? "新手练习后可应战好友" : "新手练习 · 学会围猎") : friendChallenge ? friendDate + " · " + friendRules + " · 好友 " + friendScore + " 分" : "今日挑战 · 同图 60 秒");
            Set(caveText, !accountServiceAvailable ? "离线试玩 · 不计账号奖励" : connected && !profile.ownedSkins.Contains(1) && profile.completedMatches < 2 ?
                (strengthPvePreview ? "完成 2 场旧版账号对局，免费解锁曜焰  " : "完成 2 场，免费解锁曜焰  ") + profile.completedMatches + "/2" :
                profile.expedition != null && !profile.expedition.claimed ? "梦游探洞进行中，回来可领取奖励" : "派灵蛇去梦游探洞，离线也有收获");
            Set(notice, SkinVisual.Texture(equipped) == null ? "当前造型素材不可用，已切换备用显示" : message ?? "");
            Set(soundText, sound ? "音效：开" : "音效：关");
            Set(settingsSound, sound ? "音效：开" : "音效：关");
            Set(settingsMusic, music ? "音乐：开" : "音乐：关");
            Set(settingsMusicVolume, "音量 " + musicVolume + "%");
            Set(settingsEffectsVolume, "音量 " + effectsVolume + "%");
            hapticsButton.interactable = hapticsSupported;
            Set(settingsHaptics, !hapticsSupported ? "震动：当前平台不可用" : haptics ? "震动：开" : "震动：关");
            Set(settingsEffects, reducedEffects ? "画面特效：简洁" : "画面特效：丰富");
            Set(settingsTutorial, tutorialHints ? "新手提示：开" : "新手提示：关");
            Set(settingsView, "强弱试玩视野：" + GrowthView.PreferenceLabel(viewPreference));
            primary.interactable = !busy;
            bool showReconnect = accountServiceAvailable && !connected;
            if (reconnect.gameObject.activeSelf != showReconnect) reconnect.gameObject.SetActive(showReconnect);
            if (portrait.texture != character) portrait.texture = character;
            if (skinPortrait.texture != character) skinPortrait.texture = character;
            if (resultPortrait.texture != character) resultPortrait.texture = character;
            selectedPreview = Mathf.Clamp(preview, 0, SkinCatalog.All.Length - 1);
            var skin = SkinCatalog.Get(selectedPreview);
            Set(skinName, skin.Name);
            Set(skinDescription, offlineCosmeticPreview && !skin.ReferencePreview && !profile.ownedSkins.Contains(selectedPreview) ? "离线试玩仅改变外观 · 不增加属性" :
                strengthServerPreview ? "皮肤仅改变外观 · 账号成长影响攻防" : strengthPvePreview ? (skin.ReferencePreview ? "内部参考 · 试玩仅改变外观" : "皮肤仅改变外观 · 玩家有攻防优势") :
                skin.Description + (skin.ReferencePreview ? " · 内部参考" : " · 每日挑战属性统一"));
            for (int i = 0; i < skinCards.Length; i++)
            {
                var card = skinCards[i];
                bool show = (SkinCatalog.IsOwnedSkin(i) || referencesEnabled) && SkinCatalog.DisplayPosition(i) / 6 == skinPageIndex;
                if (card.gameObject.activeSelf != show) card.gameObject.SetActive(show);
                var thumbnail = skinThumbnails[i];
                if (show && thumbnail.texture == null)
                {
                    thumbnail.texture = SkinVisual.Texture(i);
                    if (thumbnail.texture != null)
                    {
                        float scale = Mathf.Min(90f / thumbnail.texture.width, 130f / thumbnail.texture.height);
                        float width = thumbnail.texture.width * scale, height = thumbnail.texture.height * scale;
                        Position(thumbnail.rectTransform, new Rect(70f - width / 2f, 78f - height / 2f, width, height));
                    }
                }
                thumbnail.enabled = show && thumbnail.texture != null;
                Color cardColor = i == selectedPreview ? new Color(.17f, .63f, .57f, .96f) : new Color(.035f, .14f, .21f, .94f);
                if (card.color != cardColor) card.color = cardColor;
                Set(skinStates[i], SkinCatalog.Get(i).ReferencePreview ? "造型预览" : profile.ownedSkins.Contains(i) ? "已拥有" :
                    offlineCosmeticPreview ? "可离线试玩" : i == 1 ? (strengthPvePreview ? (connected ? "旧版完成 2 场领取" : "联网完成旧版 2 场领取") : connected ? "完成 2 场免费领取" : "联网完成 2 场领取") : SkinCatalog.Get(i).Price + " 金币");
            }
            int pages = ((referencesEnabled ? SkinCatalog.All.Length : SkinCatalog.OwnedSkinCount) + 5) / 6;
            if (skinPageIndex >= pages) skinPageIndex = pages - 1;
            skinPrevious.interactable = skinPageIndex > 0;
            skinNext.interactable = skinPageIndex + 1 < pages;
            Set(skinPageLabel, (skinPageIndex + 1) + " / " + pages);
            // Six ownable skins fit one page, so the shipped build has nothing to page
            // through: the two arrows looked tappable but did nothing, and the counter
            // sat as white text on the bright crystal behind it. Hide the row instead,
            // and keep a plate under the counter for the internal preview pages.
            bool showPager = pages > 1;
            if (skinPagePlate.gameObject.activeSelf != showPager)
            {
                skinPagePlate.gameObject.SetActive(showPager);
                skinPageLabel.gameObject.SetActive(showPager);
                skinPrevious.gameObject.SetActive(showPager);
                skinNext.gameObject.SetActive(showPager);
            }
            bool owned = profile.ownedSkins.Contains(selectedPreview);
            bool available = SkinVisual.Texture(selectedPreview) != null && (!skin.ReferencePreview || referencesEnabled);
            bool canEquip = available || (owned && !skin.ReferencePreview);
            Set(skinActionText, equipped == selectedPreview ? (!owned && !skin.ReferencePreview && offlineCosmeticPreview ? "试玩中 · 未解锁" : "使用中") : !available ? (canEquip ? "使用备用显示" : "素材不可用") : skin.ReferencePreview ? "本机试用" : owned ? "使用造型" :
                offlineCosmeticPreview ? "离线试玩造型" : skin.Price + (selectedPreview == 1 ? " 金币提前解锁" : " 金币解锁"));
            Set(skinNotice, !available ? (owned ? "素材暂不可用，使用备用显示；拥有状态保留" : "素材暂不可用，请稍后再试") : string.IsNullOrEmpty(message) ? (offlineCosmeticPreview && !owned && !skin.ReferencePreview ? "离线造型保存在本机 · 不解锁" : "金币 " + profile.coins) : message);
            skinAction.interactable = canEquip && !busy && equipped != selectedPreview;
            bool restoreTrial = strengthTrialSkin >= 0 && (selectedPreview == strengthTrialSkin || selectedPreview == equipped);
            skinTrial.gameObject.SetActive(available && !skin.ReferencePreview && (strengthTrialAvailable ? (!owned || restoreTrial) : trialAvailable && !owned));
            skinTrial.interactable = !busy;
            Set(skinTrialText, strengthTrialAvailable ? (restoreTrial ? "结束试玩 · 恢复账号造型" : "免费试玩 · 仅强弱模式") : "看 1 次广告，试穿 1 局");
            if (strengthTrialAvailable && selectedPreview == strengthTrialSkin && available) Set(skinNotice, "本次会话试玩 · 不解锁、不保存");
        }

        // Only used by the isolated device-growth preview; account balances
        // remain controlled by SetState in every other mode.
        public void SetLocalGrowthSummary(int xp, bool readFailed, bool saveFailed, bool invalidData)
        {
            if (level == null || coins == null) return;
            if (readFailed)
            {
                Set(level, invalidData ? "本机进度异常" : "本机读取失败");
                Set(coins, "本局暂不保存");
                return;
            }
            int current = StrengthLocalGrowth.Level(xp);
            Set(level, "本机成长 " + current + "级");
            Set(coins, saveFailed ? "保存未确认" : current == StrengthLocalGrowth.MaxLevel ? "已满级" :
                "下级 " + (xp % StrengthLocalGrowth.ExperiencePerLevel) + "/" + StrengthLocalGrowth.ExperiencePerLevel);
        }

        private void BuildSettings()
        {
            settingsModal = NewRect("Settings modal", homePage); Position(settingsModal, new Rect(0, 0, 1080, 1920));
            var veil = Panel("Settings veil", settingsModal, new Rect(0, 0, 1080, 1920), new Color(.015f, .035f, .08f, .82f));
            veil.raycastTarget = true;
            Panel("Settings panel", settingsModal, new Rect(130, 390, 820, 1190), new Color(.035f, .13f, .19f, .98f));
            MakeText("Settings title", settingsModal, new Rect(180, 430, 720, 90), "游戏设置", 47, Color.white, TextAnchor.MiddleCenter, true);
            var sound = MakeButton("Settings sound", settingsModal, new Rect(220, 550, 300, 105), new Color(.12f, .35f, .40f, .98f), () => onSound?.Invoke());
            settingsSound = MakeText("Settings sound label", sound.transform, new Rect(0, 0, 300, 105), "音效：开", 28, Color.white, TextAnchor.MiddleCenter, true);
            var musicButton = MakeButton("Settings music", settingsModal, new Rect(220, 670, 300, 105), new Color(.12f, .35f, .40f, .98f), () => onMusic?.Invoke());
            settingsMusic = MakeText("Settings music label", musicButton.transform, new Rect(0, 0, 300, 105), "音乐：开", 28, Color.white, TextAnchor.MiddleCenter, true);
            var soundVolume = MakeButton("Settings effects volume", settingsModal, new Rect(540, 550, 320, 105), new Color(.09f, .24f, .30f, .98f), () => onEffectsVolume?.Invoke());
            settingsEffectsVolume = MakeText("Settings effects volume label", soundVolume.transform, new Rect(0, 0, 320, 105), "音量 100%", 25, Color.white, TextAnchor.MiddleCenter, true);
            var musicVolumeButton = MakeButton("Settings music volume", settingsModal, new Rect(540, 670, 320, 105), new Color(.09f, .24f, .30f, .98f), () => onMusicVolume?.Invoke());
            settingsMusicVolume = MakeText("Settings music volume label", musicVolumeButton.transform, new Rect(0, 0, 320, 105), "音量 100%", 25, Color.white, TextAnchor.MiddleCenter, true);
            hapticsButton = MakeButton("Settings haptics", settingsModal, new Rect(220, 790, 640, 105), new Color(.12f, .35f, .40f, .98f), () => onHaptics?.Invoke());
            settingsHaptics = MakeText("Settings haptics label", hapticsButton.transform, new Rect(0, 0, 640, 105), "震动：关", 28, Color.white, TextAnchor.MiddleCenter, true);
            settingsControls = MakeText("Settings controls label", settingsModal, new Rect(220, 1480, 640, 60), "控制：全屏拖动 · 双指加速", 28, Color.white, TextAnchor.MiddleCenter, true);
            protectedFirstReplay = MakeButton("Settings protected first replay", settingsModal, new Rect(220, 1255, 640, 90), new Color(.12f, .35f, .40f, .98f), () => onProtectedFirstReplay?.Invoke());
            protectedFirstReplayText = MakeText("Settings protected first replay label", protectedFirstReplay.transform, new Rect(0, 0, 640, 90), "下局体验首局 · 不增加经验", 26, Color.white, TextAnchor.MiddleCenter, true);
            protectedFirstReplay.gameObject.SetActive(false);
            var tutorial = MakeButton("Settings tutorial", settingsModal, new Rect(220, 1030, 640, 100), new Color(.12f, .35f, .40f, .98f), () => onTutorial?.Invoke());
            settingsTutorial = MakeText("Settings tutorial label", tutorial.transform, new Rect(0, 0, 640, 100), "新手提示：开", 28, Color.white, TextAnchor.MiddleCenter, true);
            var effects = MakeButton("Settings effects", settingsModal, new Rect(220, 910, 640, 105), new Color(.12f, .35f, .40f, .98f), () => onEffects?.Invoke());
            settingsEffects = MakeText("Settings effects label", effects.transform, new Rect(0, 0, 640, 105), "画面特效：丰富", 28, Color.white, TextAnchor.MiddleCenter, true);
            var view = MakeButton("Settings view", settingsModal, new Rect(220, 1145, 640, 100), new Color(.12f, .35f, .40f, .98f), () => onView?.Invoke());
            settingsView = MakeText("Settings view label", view.transform, new Rect(0, 0, 640, 100), "强弱试玩视野：标准", 28, Color.white, TextAnchor.MiddleCenter, true);
            var close = MakeButton("Settings close", settingsModal, new Rect(300, 1370, 480, 100), new Color(.08f, .68f, .54f, 1f), () => settingsModal.gameObject.SetActive(false));
            MakeText("Settings close label", close.transform, new Rect(0, 0, 480, 100), "完成", 30, Color.white, TextAnchor.MiddleCenter, true);
            settingsModal.gameObject.SetActive(false);
        }

        public void SetResult(string title, string stats, string outcome, string details, bool busy, bool canShare, int adCoins, string highlight = "", bool won = false)
        {
            if (resultPage == null) return;
            resultWon = won;
            bool showSpark = won && !reducedEffects;
            foreach (var spark in resultSparks)
                if (spark != null && spark.gameObject.activeSelf != showSpark) spark.gameObject.SetActive(showSpark);
            Set(resultTitle, title); Set(resultStats, stats); Set(resultHighlight, highlight ?? "");
            string detailsText = (details ?? "").Replace("新纪录 · ", "<b><color=#FFE28A>新纪录</color></b> · ");
            Set(resultOutcome, outcome ?? ""); Set(resultDetails, detailsText);
            resultRetry.interactable = !busy;
            if (resultShare.gameObject.activeSelf != canShare) resultShare.gameObject.SetActive(canShare);
            // 返回大厅 is built as the left half of a two-button row. When 挑战好友 is
            // unavailable (offline practice, no share target) the pair collapses and the
            // lone button used to keep its left slot, leaving the row visibly lopsided.
            if (resultMenuRect != null)
                resultMenuRect.anchoredPosition = new Vector2(canShare ? 125 : 377, -1155);
            bool canAd = adCoins > 0;
            if (resultAd.gameObject.activeSelf != canAd) resultAd.gameObject.SetActive(canAd);
            Set(resultAdText, "看广告再得 " + adCoins + " 金币");
        }

        private void BuildResultPage()
        {
            resultPage = NewRect("Result page", layout); Position(resultPage, new Rect(0, 0, 1080, 1920));
            // The veil has to reach the screen edges: the portrait layout is letterboxed on
            // tall phones (19.5:9) and a veil sized with it left strips of the live match
            // visible above and below the result card. Stretch it to the safe area instead
            // and keep it behind the layout so the card still draws on top.
            resultVeil = Panel("Result veil", safe, new Rect(0, 0, 1080, 1920), new Color(.015f, .035f, .08f, .82f));
            resultVeil.rectTransform.anchorMin = Vector2.zero;
            resultVeil.rectTransform.anchorMax = Vector2.one;
            resultVeil.rectTransform.offsetMin = resultVeil.rectTransform.offsetMax = Vector2.zero;
            resultVeil.transform.SetSiblingIndex(0);
            resultVeil.raycastTarget = true;
            resultCard = NewRect("Result card", resultPage); Position(resultCard, new Rect(75, 270, 930, 1370));
            Panel("Result glow", resultCard, new Rect(0, 0, 930, 1370), new Color(.045f, .15f, .22f, .96f));
            Panel("Result accent", resultCard, new Rect(95, 120, 740, 660), new Color(.11f, .42f, .43f, .28f));
            // Celebration confetti is built before every text and the portrait so the card
            // keeps its content on top: as the last children the sparkles used to drift over
            // the stats and the outcome line and punch holes in the glyphs.
            for (int i = 0; i < 14; i++)
            {
                float x = 78 + (i * 179 % 770), y = 175 + (i * 163 % 520);
                var spark = Panel("Result sparkle", resultCard, new Rect(x, y, 14 + i % 3 * 6, 14 + i % 3 * 6),
                    i % 2 == 0 ? new Color(1f, .86f, .42f, .85f) : new Color(.57f, 1f, .87f, .8f));
                resultSparks.Add(spark); resultSparkOrigins.Add(spark.rectTransform.anchoredPosition);
            }
            resultTitle = MakeText("Result title", resultCard, new Rect(90, 50, 750, 95), "围猎结束", 55, new Color(1f, .93f, .70f), TextAnchor.MiddleCenter, true);
            resultPortrait = MakeRaw("Result character", resultCard, new Rect(250, 135, 430, 430), null); resultPortrait.raycastTarget = false;
            resultStats = MakeText("Result stats", resultCard, new Rect(45, 505, 840, 130), "", 40, Color.white, TextAnchor.MiddleCenter, true);
            resultStats.resizeTextForBestFit = true; resultStats.resizeTextMinSize = 24; resultStats.resizeTextMaxSize = 40;
            resultHighlight = MakeText("Result highlight", resultCard, new Rect(45, 635, 840, 48), "", 34, new Color(1f, .88f, .56f), TextAnchor.MiddleCenter, true);
            resultHighlight.resizeTextForBestFit = true; resultHighlight.resizeTextMinSize = 21; resultHighlight.resizeTextMaxSize = 34;
            resultOutcome = MakeText("Result outcome", resultCard, new Rect(45, 683, 840, 60), "", 46, Color.white, TextAnchor.MiddleCenter);
            resultOutcome.resizeTextForBestFit = true; resultOutcome.resizeTextMinSize = 22; resultOutcome.resizeTextMaxSize = 46;
            resultDetails = MakeText("Result details", resultCard, new Rect(45, 743, 840, 260), "", 46, new Color(.78f, .93f, .90f), TextAnchor.MiddleCenter);
            resultDetails.resizeTextForBestFit = true; resultDetails.resizeTextMinSize = 21; resultDetails.resizeTextMaxSize = 46;
            resultRetry = MakeButton("Result retry", resultCard, new Rect(125, 1015, 680, 120), new Color(.08f, .72f, .56f, 1f), () => onResultRetry?.Invoke());
            resultRetryRect = resultRetry.GetComponent<RectTransform>();
            MakeText("Retry label", resultRetry.transform, new Rect(0, 0, 680, 120), "再来一局", 36, Color.white, TextAnchor.MiddleCenter, true);
            var menu = MakeButton("Result menu", resultCard, new Rect(125, 1155, 325, 100), new Color(.18f, .30f, .40f, .98f), () => onResultMenu?.Invoke());
            resultMenuRect = menu.GetComponent<RectTransform>();
            MakeText("Menu label", menu.transform, new Rect(0, 0, 325, 100), "返回大厅", 28, Color.white, TextAnchor.MiddleCenter, true);
            resultShare = MakeButton("Result share", resultCard, new Rect(480, 1155, 325, 100), new Color(.26f, .38f, .65f, .98f), () => onResultShare?.Invoke());
            MakeText("Share label", resultShare.transform, new Rect(0, 0, 325, 100), "挑战好友", 28, Color.white, TextAnchor.MiddleCenter, true);
            resultAd = MakeButton("Result ad", resultCard, new Rect(170, 1275, 590, 80), new Color(.32f, .42f, .53f, .96f), () => onResultAd?.Invoke());
            resultAdText = MakeText("Ad label", resultAd.transform, new Rect(0, 0, 590, 80), "", 23, Color.white, TextAnchor.MiddleCenter, true);
            resultPage.gameObject.SetActive(false);
            resultVeil.gameObject.SetActive(false);
        }

        private void BuildSkinPage()
        {
            skinPage = NewRect("Skin page", layout); Position(skinPage, new Rect(0, 0, 1080, 1920));
            Panel("Skin header", skinPage, new Rect(50, 45, 980, 175), new Color(.025f, .09f, .16f, .9f));
            var back = MakeButton("Skin back", skinPage, new Rect(65, 66, 220, 100), new Color(.12f, .40f, .43f, 1f), () => onSkinBack?.Invoke());
            Panel("Back arrow shaft", back.transform, new Rect(27, 47, 42, 7), Color.white);
            var arrowUpper = Panel("Back arrow upper", back.transform, new Rect(27, 50, 27, 7), Color.white);
            var arrowLower = Panel("Back arrow lower", back.transform, new Rect(27, 50, 27, 7), Color.white);
            arrowUpper.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
            arrowLower.rectTransform.localRotation = Quaternion.Euler(0, 0, -45);
            MakeText("Back label", back.transform, new Rect(78, 0, 130, 100), "返回", 30, Color.white, TextAnchor.MiddleCenter, true);
            MakeText("Skin title", skinPage, new Rect(300, 72, 555, 78), "灵蛇衣橱", 47, Color.white, TextAnchor.MiddleCenter, true);
            MakeText("Skin subtitle", skinPage, new Rect(210, 158, 660, 45), "选择喜欢的角色，带它去围猎", 23, new Color(.75f, .94f, .90f), TextAnchor.MiddleCenter);
            skinPortrait = MakeRaw("Skin character", skinPage, new Rect(190, 205, 700, 700), null); skinPortrait.raycastTarget = false;
            skinArenaPreview = MakeRaw("Skin arena preview", skinPage, new Rect(387, 205, 306, 544), null);
            skinArenaPreview.raycastTarget = false; skinArenaPreview.enabled = false;
            var previewToggle = MakeButton("Skin preview toggle", skinPage, new Rect(335, 700, 410, 68), new Color(.10f, .32f, .38f, .94f), () => skinArenaMode = !skinArenaMode);
            skinPreviewModeText = MakeText("Skin preview toggle label", previewToggle.transform, new Rect(0, 0, 410, 68), "查看局内演示", 24, Color.white, TextAnchor.MiddleCenter, true);
            skinPreviewNotice = MakeText("Skin preview notice", skinPage, new Rect(240, 650, 600, 45), "", 19, new Color(.82f, .95f, .91f), TextAnchor.MiddleCenter);
            skinPreviewNotice.raycastTarget = false;
            skinName = MakeText("Skin name", skinPage, new Rect(120, 810, 840, 70), "", 39, Color.white, TextAnchor.MiddleCenter, true);
            skinDescription = MakeText("Skin description", skinPage, new Rect(120, 872, 840, 55), "", 23, new Color(.80f, .96f, .92f), TextAnchor.MiddleCenter);
            Color[] swatches = { new Color(.12f, .83f, .69f), new Color(1f, .43f, .20f), new Color(.44f, .39f, .91f),
                new Color(.23f, .78f, .93f), new Color(.93f, .95f, 1f), new Color(.88f, .18f, .22f),
                new Color(1f, .43f, .10f), new Color(.68f, .72f, .75f), new Color(1f, .9f, .12f),
                new Color(.12f, .8f, .4f), new Color(.48f, .49f, .52f), new Color(.95f, .27f, .7f) };
            for (int i = 0; i < skinCards.Length; i++)
            {
                int index = i;
                int slot = SkinCatalog.DisplayPosition(i) % 6;
                var card = MakeButton("Skin card " + i, skinPage, new Rect(85 + slot % 2 * 465, 945 + slot / 2 * 175, 445, 155),
                    new Color(.035f, .14f, .21f, .94f), () => onSkinSelect?.Invoke(index));
                skinCards[i] = card.image;
                Panel("Color swatch", card.transform, new Rect(25, 34, 80, 95), swatches[i % swatches.Length]);
                var thumbnail = MakeRaw("Character thumbnail", card.transform, new Rect(25, 13, 90, 130), null);
                thumbnail.raycastTarget = false; thumbnail.enabled = false; skinThumbnails[i] = thumbnail;
                var cardName = MakeText("Name", card.transform, new Rect(125, 25, 295, 58), SkinCatalog.Get(i).Name, 36, Color.white, TextAnchor.MiddleLeft, true);
                cardName.resizeTextForBestFit = true; cardName.resizeTextMinSize = 22; cardName.resizeTextMaxSize = 36;
                skinStates[i] = MakeText("Status", card.transform, new Rect(125, 90, 295, 48), "", 28, new Color(.76f, .92f, .90f), TextAnchor.MiddleLeft);
                skinStates[i].resizeTextForBestFit = true; skinStates[i].resizeTextMinSize = 18; skinStates[i].resizeTextMaxSize = 28;
            }
            skinPrevious = MakeButton("Previous skins", skinPage, new Rect(220, 1475, 210, 55), new Color(.13f, .30f, .37f), () => { if (skinPageIndex > 0) skinPageIndex--; });
            MakeText("Previous label", skinPrevious.transform, new Rect(0, 0, 210, 55), "上一页", 22, Color.white, TextAnchor.MiddleCenter, true);
            skinNext = MakeButton("Next skins", skinPage, new Rect(650, 1475, 210, 55), new Color(.13f, .30f, .37f), () => { if ((skinPageIndex + 1) * 6 < SkinCatalog.All.Length) skinPageIndex++; });
            MakeText("Next label", skinNext.transform, new Rect(0, 0, 210, 55), "下一页", 22, Color.white, TextAnchor.MiddleCenter, true);
            skinPagePlate = Panel("Skin page plate", skinPage, new Rect(440, 1475, 200, 55), new Color(.13f, .30f, .37f, .95f));
            skinPageLabel = MakeText("Skin page number", skinPage, new Rect(440, 1475, 200, 55), "1 / 2", 22, Color.white, TextAnchor.MiddleCenter);
            skinAction = MakeButton("Equip skin", skinPage, new Rect(155, 1545, 770, 118), new Color(.08f, .68f, .54f), () => onSkinEquip?.Invoke(selectedPreview));
            skinActionText = MakeText("Equip label", skinAction.transform, new Rect(0, 0, 770, 118), "使用造型", 34, Color.white, TextAnchor.MiddleCenter, true);
            skinTrial = MakeButton("Trial skin", skinPage, new Rect(190, 1668, 700, 90), new Color(.12f, .30f, .40f), () => onSkinTrial?.Invoke());
            skinTrialText = MakeText("Trial label", skinTrial.transform, new Rect(0, 0, 700, 90), "", 30, Color.white, TextAnchor.MiddleCenter, true);
            var noticeBackdrop = Panel("Skin notice background", skinPage, new Rect(120, 1766, 840, 64), new Color(.025f, .09f, .16f, .82f));
            noticeBackdrop.raycastTarget = false;
            skinNotice = MakeText("Skin notice", skinPage, new Rect(120, 1766, 840, 64), "", 25, Color.white, TextAnchor.MiddleCenter);
            skinPage.gameObject.SetActive(false);
        }

        private static void Set(Text label, string value) { if (label != null && label.text != value) label.text = value; }

        private Text Tile(string title, string subtitle, float x, Action action, Color color)
        {
            var button = MakeButton(title, layout, new Rect(x, 1435, 300, 165), color, action);
            MakeText(title + " title", button.transform, new Rect(0, 22, 300, 58), title, 34, Color.white, TextAnchor.MiddleCenter, true);
            return MakeText(title + " subtitle", button.transform, new Rect(0, 88, 300, 42), subtitle, 21, new Color(.84f, .95f, .96f), TextAnchor.MiddleCenter);
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var item = new GameObject(name, typeof(RectTransform)); item.transform.SetParent(parent, false);
            return item.GetComponent<RectTransform>();
        }

        private static void Position(RectTransform target, Rect bounds)
        {
            target.anchorMin = target.anchorMax = new Vector2(0, 1); target.pivot = new Vector2(0, 1);
            target.anchoredPosition = new Vector2(bounds.x, -bounds.y); target.sizeDelta = new Vector2(bounds.width, bounds.height);
        }

        private static Texture2D ResolveHomeBackground(Func<string, Texture2D> load)
        {
            var primary = load("HomeGarden");
            return primary != null ? primary : load("MysticCave");
        }

        // A missing texture must not turn the full-screen RawImage white.
        private static Color HomeBackgroundColor(Texture texture) => texture != null ? Color.white : new Color(.035f, .075f, .12f, 1f);

        private RawImage MakeRaw(string name, Transform parent, Rect bounds, Texture texture)
        {
            var rect = NewRect(name, parent); Position(rect, bounds);
            var image = rect.gameObject.AddComponent<RawImage>(); image.texture = texture; return image;
        }

        private Image Panel(string name, Transform parent, Rect bounds, Color color)
        {
            var rect = NewRect(name, parent); Position(rect, bounds);
            var image = rect.gameObject.AddComponent<Image>(); image.sprite = roundSprite; image.type = Image.Type.Sliced;
            image.color = color; image.raycastTarget = false; return image;
        }

        private Button MakeButton(string name, Transform parent, Rect bounds, Color color, Action action)
        {
            var image = Panel(name, parent, bounds, color); image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>(); button.targetGraphic = image;
            var colors = button.colors; colors.normalColor = Color.white; colors.highlightedColor = new Color(1f, 1f, 1f, .94f);
            colors.pressedColor = new Color(.78f, .87f, .88f, 1f); colors.disabledColor = new Color(.70f, .70f, .70f, .8f); button.colors = colors;
            button.onClick.AddListener(() => action?.Invoke()); return button;
        }

        private Text MakeText(string name, Transform parent, Rect bounds, string value, int size, Color color, TextAnchor anchor, bool bold = false)
        {
            var rect = NewRect(name, parent); Position(rect, bounds);
            var text = rect.gameObject.AddComponent<Text>(); text.font = font; text.text = value; text.fontSize = size;
            text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal; text.color = color; text.alignment = anchor;
            text.horizontalOverflow = HorizontalWrapMode.Wrap; text.verticalOverflow = VerticalWrapMode.Truncate; text.raycastTarget = false;
            if (size < CompactFontFloor) compactLabels.Add(new CompactLabel { Label = text, Size = size });
            return text;
        }

        // Best-fit labels ignore fontSize, so their authored maximum is captured before
        // the first switch and raised with the same floor on narrow screens.
        internal static int CompactFontSize(int size) => Mathf.Max(size, CompactFontFloor);
        private void ApplyCompactFonts()
        {
            foreach (var item in compactLabels)
            {
                if (item.Label == null) continue;
                bool bestFit = item.Label.resizeTextForBestFit;
                if (bestFit && item.AuthoredMax <= 0) item.AuthoredMax = item.Label.resizeTextMaxSize;
                int target = CompactFontSize(item.Size);
                if (item.Label.fontSize != target) item.Label.fontSize = target;
                if (!bestFit) continue;
                int max = CompactFontSize(item.AuthoredMax);
                if (item.Label.resizeTextMaxSize != max) item.Label.resizeTextMaxSize = max;
            }
        }

        private void MakeRoundSprite()
        {
            const int size = 96, corner = 32;
            roundTexture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Rounded UI", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(0, Mathf.Abs(x - 47.5f) - (47.5f - corner));
                float dy = Mathf.Max(0, Mathf.Abs(y - 47.5f) - (47.5f - corner));
                float alpha = Mathf.Clamp01(corner + .5f - Mathf.Sqrt(dx * dx + dy * dy));
                roundTexture.SetPixel(x, y, new Color(1, 1, 1, alpha));
            }
            roundTexture.Apply();
            roundSprite = Sprite.Create(roundTexture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, new Vector4(corner, corner, corner, corner));
        }

        private void UpdateSafeArea()
        {
            if (safe == null || Screen.width <= 0 || Screen.height <= 0) return;
            Rect bounds = Screen.safeArea;
            safe.anchorMin = new Vector2(bounds.xMin / Screen.width, bounds.yMin / Screen.height);
            safe.anchorMax = new Vector2(bounds.xMax / Screen.width, bounds.yMax / Screen.height);
            safe.offsetMin = safe.offsetMax = Vector2.zero;
            Canvas.ForceUpdateCanvases();
            float scale = Mathf.Min(safe.rect.width / 1080f, safe.rect.height / 1920f);
            layout.localScale = Vector3.one * Mathf.Max(.01f, scale);
            ApplyCompactFonts();
            if (background != null && background.texture != null)
            {
                float imageAspect = background.texture.width / (float)background.texture.height;
                float screenAspect = Screen.width / (float)Screen.height;
                if (screenAspect < imageAspect)
                {
                    float width = screenAspect / imageAspect; background.uvRect = new Rect((1f - width) * .5f, 0, width, 1);
                }
                else
                {
                    float height = imageAspect / screenAspect; background.uvRect = new Rect(0, (1f - height) * .5f, 1, height);
                }
            }
            lastSafe = bounds; lastSize = new Vector2Int(Screen.width, Screen.height);
        }

        private void Update()
        {
            if (!Visible) return;
            if (lastSize.x != Screen.width || lastSize.y != Screen.height || lastSafe != Screen.safeArea) UpdateSafeArea();
            float time = Time.unscaledTime;
            if (primaryRect != null)
            {
                float pulse = reducedEffects ? 1f : 1f + .012f * Mathf.Sin(time * 2.2f);
                primaryRect.localScale = new Vector3(pulse, pulse, 1);
            }
            if (resultPage != null && resultPage.gameObject.activeSelf)
            {
                float entrance = Mathf.Clamp01((time - resultOpenedAt) / .35f);
                float size = reducedEffects ? 1f : Mathf.Lerp(.90f, 1f, 1f - (1f - entrance) * (1f - entrance));
                resultCard.localScale = new Vector3(size, size, 1);
                float pulse = reducedEffects ? 1f : 1f + .015f * Mathf.Sin(time * 3f);
                resultRetryRect.localScale = new Vector3(pulse, pulse, 1);
                for (int i = 0; i < resultSparks.Count; i++)
                {
                    var spark = resultSparks[i];
                    bool showSpark = resultWon && !reducedEffects;
                    if (spark.gameObject.activeSelf != showSpark) spark.gameObject.SetActive(showSpark);
                    if (!showSpark) continue;
                    var color = spark.color; color.a = .35f + .55f * (.5f + .5f * Mathf.Sin(time * 3f + i)); spark.color = color;
                    spark.rectTransform.anchoredPosition = resultSparkOrigins[i] + new Vector2(Mathf.Sin(time + i) * 14f, Mathf.Cos(time * 1.4f + i) * 19f);
                    spark.rectTransform.localRotation = Quaternion.Euler(0, 0, time * (20 + i * 2));
                }
            }
            for (int i = 0; i < motes.Count; i++)
            {
                var mote = motes[i]; if (mote == null) continue;
                if (mote.gameObject.activeSelf == reducedEffects) mote.gameObject.SetActive(!reducedEffects);
                if (reducedEffects) continue;
                float alpha = .35f + .5f * (.5f + .5f * Mathf.Sin(time * 2f + i));
                var color = mote.color; color.a = alpha; mote.color = color;
                mote.rectTransform.localRotation = Quaternion.Euler(0, 0, time * (8f + i));
                mote.rectTransform.anchoredPosition = moteOrigins[i] + new Vector2(Mathf.Sin(time * .7f + i) * 12f, Mathf.Cos(time * .9f + i) * 17f);
            }
        }

        private void OnDestroy()
        {
            if (roundSprite != null) { if (Application.isPlaying) Destroy(roundSprite); else DestroyImmediate(roundSprite); }
            if (roundTexture != null) { if (Application.isPlaying) Destroy(roundTexture); else DestroyImmediate(roundTexture); }
        }
    }
}
