using System;
using SnakeClub.Core;
using UnityEngine;

namespace SnakeClub
{
    // Short procedural cues avoid large audio downloads. They are optional and
    // describe game events, never collision or scoring inputs.
    public sealed class ArenaFeedback : MonoBehaviour
    {
        private AudioSource output, musicOutput;
        private AudioClip homeMusic, battleMusic;
        private bool interacted, musicPaused, homeGenerated, battleGenerated, initialized;
        private readonly MusicLoadRetry homeRetry = new MusicLoadRetry(), battleRetry = new MusicLoadRetry();
        private readonly MusicLoadRetry playbackRetry = new MusicLoadRetry();
        private bool playbackFailed;
        private bool observedMusicEnabled = true;
        private int observedMusicScene = -1;
#if UNITY_EDITOR
        private Func<bool, AudioClip> musicClipLoaderOverride = null;
        private Func<string, float, float, float, AudioClip> soundClipLoaderOverride = null;
        private Action<AudioClip> soundPlayerOverride = null;
        private Action musicPlayerOverride = null;
#endif
        private AudioClip growth, rebound, elimination, capture, star, finish, countdown, strengthBite, strengthCombo, strengthDamage, strengthLevelUp, strengthPickup;
        private int length, kills, stars;
        private readonly FeedbackCursor cursor = new FeedbackCursor();
        private readonly MusicTransition musicTransition = new MusicTransition();
        private readonly MusicDucking musicDucking = new MusicDucking();
        private void ApplyMusicVolume()
        {
            if (musicOutput != null) musicOutput.volume = .25f * MusicVolume / 100f * musicTransition.Gain * musicDucking.Gain;
        }
        private int captureTick = -1;
        private int bossShield = -1;
        private float pulse;
        private float previousRemaining;
        private bool ended;
        private float nextGrowth, nextHaptic;
        public int MusicVolume
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt("snake.v3.musicVolume", 100), 0, 100);
            set { PlayerPrefs.SetInt("snake.v3.musicVolume", Mathf.Clamp(value, 0, 100)); PlayerPrefs.Save(); ApplyMusicVolume(); }
        }
        public int EffectsVolume
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt("snake.v3.effectsVolume", 100), 0, 100);
            set { PlayerPrefs.SetInt("snake.v3.effectsVolume", Mathf.Clamp(value, 0, 100)); PlayerPrefs.Save(); if (output != null) output.volume = .38f * EffectsVolume / 100f; if (EffectsVolume == 0) { musicDucking.Reset(); ApplyMusicVolume(); } }
        }
        public bool MusicEnabled
        {
            get => PlayerPrefs.GetInt("snake.v3.music", 1) != 0;
            set
            {
                if (value && !MusicEnabled) { homeRetry.Reset(); battleRetry.Reset(); playbackRetry.Reset(); playbackFailed = false; }
                PlayerPrefs.SetInt("snake.v3.music", value ? 1 : 0); PlayerPrefs.Save();
                if (!value) SuspendMusic();
            }
        }
        public bool HapticsEnabled
        {
            get => PlayerPrefs.GetInt("snake.v3.haptics", 0) != 0;
            set { PlayerPrefs.SetInt("snake.v3.haptics", value ? 1 : 0); PlayerPrefs.Save(); }
        }
        public bool Enabled
        {
            get => PlayerPrefs.GetInt("snake.v3.sound", 1) != 0;
            set { PlayerPrefs.SetInt("snake.v3.sound", value ? 1 : 0); PlayerPrefs.Save(); if (output != null) { output.mute = !value; if (!value) output.Stop(); } if (!value) { musicDucking.Reset(); ApplyMusicVolume(); } }
        }

        private void Awake() => Initialize();

        private void OnEnable()
        {
            if (Application.isPlaying && !initialized) Initialize();
        }

        private void Initialize()
        {
            output = GetComponent<AudioSource>();
            if (output == null) output = gameObject.AddComponent<AudioSource>();
            output.playOnAwake = false; output.spatialBlend = 0; output.volume = .38f * EffectsVolume / 100f; output.mute = !Enabled;
            if (musicOutput == null) musicOutput = gameObject.AddComponent<AudioSource>();
            musicOutput.playOnAwake = false; musicOutput.spatialBlend = 0; musicOutput.loop = true; musicOutput.volume = .25f * MusicVolume / 100f * musicTransition.Gain;
            growth = LoadEffect("Growth", 700, 960, .07f);
            rebound = LoadEffect("Rebound", 300, 580, .16f);
            elimination = LoadEffect("Elimination", 440, 880, .20f);
            capture = LoadEffect("Loop closed", 520, 780, .12f);
            star = LoadEffect("Star", 620, 1180, .24f);
            finish = LoadEffect("Finish", 600, 360, .28f);
            countdown = LoadEffect("Countdown", 850, 850, .06f);
            strengthBite = LoadEffect("Body bite", 520, 1040, .10f);
            strengthCombo = LoadComboEffect();
            strengthDamage = LoadEffect("Body damage", 480, 190, .16f);
            strengthLevelUp = LoadEffect("Match level up", 680, 1320, .18f);
            strengthPickup = LoadEffect("Energy pickup", 740, 1180, .13f);
            initialized = true;
        }

        public void Observe(ArenaState state, string playerId, PveFixedWorld strengthWorld = null, int biteMilestone = 0)
        {
            if (state == null || string.IsNullOrEmpty(playerId)) return;
            var snake = state.snakes.Find(item => item.id == playerId);
            if (snake == null) return;
            var boss = state.snakes.Find(item => item.boss);
            int previousTick = cursor.LastTick;
            if (cursor.Observe(state.tick))
            {
                length = snake.segments.Count; kills = snake.kills; stars = snake.starPoints;
                bossShield = boss != null ? boss.bossShield : -1;
                pulse = snake.rebound; ended = state.phase == "ended"; captureTick = state.captureTick; previousRemaining = state.remaining; return;
            }
            bool eliminationOccurred = snake.kills > kills;
            bool captureOccurred = StrengthSoundFeedback.CaptureHaptic(strengthWorld != null && strengthWorld.StrengthPreview,
                previousTick, state.tick, state.captureTick, state.captureOwner, playerId, state.captureCount);
            bool ownLoopOccurred = strengthWorld != null && strengthWorld.StrengthPreview && strengthWorld.Tick == state.tick &&
                StrengthSoundFeedback.OwnLoopSince(previousTick, state.tick, strengthWorld.StrengthLoopTicks(playerId));
            captureOccurred |= ownLoopOccurred;
            bool reboundOccurred = snake.rebound > 0 && pulse <= 0;
            bool starOccurred = snake.starPoints > stars;
            bool bossHit = boss != null && bossShield >= 0 && boss.bossShield < bossShield;
            var strengthCue = StrengthSoundFeedback.Select(strengthWorld != null && strengthWorld.StrengthPreview,
                previousTick, state.tick, strengthWorld != null ? strengthWorld.LastPlayerAttackTick : -1,
                strengthWorld != null ? strengthWorld.LastPlayerDamageTick : -1,
                strengthWorld != null ? strengthWorld.LastPlayerPickupTick : -1);
            if (HapticsEnabled && GamePlatform.SupportsHaptics && Time.unscaledTime >= nextHaptic &&
                (eliminationOccurred || captureOccurred || reboundOccurred || starOccurred || bossHit || strengthCue != StrengthSoundCue.None))
            {
                GamePlatform.VibrateShort();
                nextHaptic = Time.unscaledTime + .5f;
            }
            if (Enabled)
            {
                if (!ended && state.phase == "ended") PlayEffect(finish, true);
                else if (boss != null && bossShield >= 0 && boss.bossShield < bossShield) PlayEffect(star);
                else if (snake.starPoints > stars) PlayEffect(star);
                else if (snake.kills > kills) PlayEffect(elimination, true);
                else if (strengthCue == StrengthSoundCue.Damage) PlayEffect(strengthDamage, true);
                else if (strengthCue == StrengthSoundCue.Bite) PlayEffect(biteMilestone > 0 && strengthWorld != null && strengthWorld.LocalOpeningFruit ? (strengthCombo != null ? strengthCombo : strengthBite) : strengthBite);
                else if (strengthCue == StrengthSoundCue.Pickup) PlayEffect(strengthPickup);
                else if (StrengthLevelNotice.NewSince(strengthWorld, previousTick, state.tick)) PlayEffect(strengthLevelUp);
                else if (ownLoopOccurred || (state.captureOwner == playerId && state.captureTick >= 0 && state.captureTick != captureTick)) PlayEffect(capture);
                else if (snake.rebound > 0 && pulse <= 0) PlayEffect(rebound);
                else if (RoundTimerPresentation.FinalSecondCrossed(previousRemaining, state)) PlayEffect(countdown);
                else if (snake.segments.Count > length && Time.unscaledTime >= nextGrowth)
                {
                    PlayEffect(growth); nextGrowth = Time.unscaledTime + .18f;
                }
            }
            length = snake.segments.Count; kills = snake.kills;
            bossShield = boss != null ? boss.bossShield : -1;
            stars = snake.starPoints; pulse = snake.rebound; ended = state.phase == "ended"; captureTick = state.captureTick; previousRemaining = state.remaining;
        }

        public void UpdateMusic(bool battle, bool focused, bool paused, bool adShowing, bool userInteraction)
        {
            if (userInteraction) interacted = true;
            bool enabled = MusicEnabled;
            if (enabled && !observedMusicEnabled) { homeRetry.Reset(); battleRetry.Reset(); playbackRetry.Reset(); playbackFailed = false; }
            observedMusicEnabled = enabled;
            if (!MusicPolicy.ShouldPlay(enabled, interacted, focused, paused, adShowing))
            {
                SuspendMusic();
                return;
            }
            int scene = battle ? 1 : 0;
            var retry = battle ? battleRetry : homeRetry;
            if (observedMusicScene != scene) { retry.Reset(); playbackRetry.Reset(); playbackFailed = false; observedMusicScene = scene; }
            retry.Advance(Time.unscaledDeltaTime);
            AudioClip desired = battle ? battleMusic : homeMusic;
            if (desired == null)
            {
                if (!retry.Ready) { StopUnavailableMusic(); return; }
                retry.Attempted();
                // The previous cached clip is absent; ownership applies only
                // to a clip generated by this attempt.
                if (battle) battleGenerated = false; else homeGenerated = false;
                try
                {
#if UNITY_EDITOR
                    if (musicClipLoaderOverride != null) desired = musicClipLoaderOverride(battle);
                    else
#endif
                    {
                        // Resources clips must be cleared for the game's actual distribution rights.
                        try { desired = Resources.Load<AudioClip>(battle ? "Music/Battle" : "Music/Home"); }
                        catch (Exception) { desired = null; }
                        if (desired == null)
                        {
                            float[] samples = MusicComposer.Create(battle);
                            desired = AudioClip.Create(battle ? "Original battle loop" : "Original home loop", samples.Length, 1, MusicComposer.SampleRate, false);
                            if (battle) battleGenerated = desired != null; else homeGenerated = desired != null;
                            if (desired != null && !desired.SetData(samples, 0))
                            {
                                Destroy(desired); desired = null;
                                if (battle) battleGenerated = false; else homeGenerated = false;
                            }
                        }
                    }
                    if (battle) battleMusic = desired; else homeMusic = desired;
                }
                catch (Exception)
                {
                    if (desired != null && (battle ? battleGenerated : homeGenerated)) Destroy(desired);
                    if (battle) battleGenerated = false; else homeGenerated = false;
                    desired = null;
                }
                if (desired == null) { StopUnavailableMusic(); return; }
                retry.Reset();
            }
            if (playbackFailed)
            {
                playbackRetry.Advance(Time.unscaledDeltaTime);
                if (!playbackRetry.Ready) return;
            }
            try
            {
                if (musicPaused) { musicOutput.UnPause(); musicPaused = false; }
                if (musicTransition.Advance(battle, Time.unscaledDeltaTime))
                {
                    musicOutput.Stop(); musicOutput.clip = desired;
                    musicOutput.volume = 0; PlayMusic();
                    playbackRetry.Reset(); playbackFailed = false;
                }
                else if (musicOutput.clip != null && !musicOutput.isPlaying)
                {
                    PlayMusic(); playbackRetry.Reset(); playbackFailed = false;
                }
            }
            catch (Exception)
            {
                playbackFailed = true; playbackRetry.Attempted();
                StopUnavailableMusic();
                return;
            }
            musicDucking.Advance(Time.unscaledDeltaTime);
            ApplyMusicVolume();
        }

        private void PlayMusic()
        {
#if UNITY_EDITOR
            if (musicPlayerOverride != null) { musicPlayerOverride(); return; }
#endif
            musicOutput.Play();
        }

        private void StopUnavailableMusic()
        {
            musicOutput.Stop(); musicOutput.clip = null; musicOutput.volume = 0;
            musicPaused = false; musicTransition.Reset(); musicDucking.Reset();
        }

        public void SuspendAudio()
        {
            SuspendMusic();
            if (output != null) output.Stop();
            cursor.Suspend();
        }

        // Called before the next simulation step so new events on that step
        // remain audible while old background events are not replayed.
        public void RebaselineAfterSuspend(ArenaState state, string playerId)
        {
            if (cursor.PendingBaseline) Observe(state, playerId);
        }

        public void SuspendMusic()
        {
            if (musicOutput != null && musicOutput.isPlaying) { musicOutput.Pause(); musicPaused = true; }
            musicDucking.Reset(); ApplyMusicVolume();
        }

        private void PlayEffect(AudioClip clip, bool duckMusic = false)
        {
            if (output == null || clip == null) return;
            try
            {
#if UNITY_EDITOR
                if (soundPlayerOverride != null) soundPlayerOverride(clip);
                else
#endif
                    output.PlayOneShot(clip);
                if (duckMusic && EffectsVolume > 0 && MusicEnabled && MusicVolume > 0 && musicOutput != null && musicOutput.clip != null && !musicPaused)
                { musicDucking.Trigger(); ApplyMusicVolume(); }
            }
            catch (Exception) { /* Audio failure must not interrupt a match. */ }
        }

        private AudioClip LoadComboEffect()
        {
            try
            {
#if UNITY_EDITOR
                if (soundClipLoaderOverride != null) return soundClipLoaderOverride("Body combo", 0, 0, .24f);
#endif
                float[] samples = StrengthComboAudio.Create();
                var clip = AudioClip.Create("Body combo", samples.Length, 1, StrengthComboAudio.SampleRate, false);
                if (clip == null) return null;
                try { if (!clip.SetData(samples, 0)) { Destroy(clip); return null; } }
                catch (Exception) { Destroy(clip); throw; }
                return clip;
            }
            catch (Exception) { return null; }
        }

        private AudioClip LoadEffect(string name, float from, float to, float seconds)
        {
            try
            {
#if UNITY_EDITOR
                if (soundClipLoaderOverride != null) return soundClipLoaderOverride(name, from, to, seconds);
#endif
                return MakeClip(name, from, to, seconds);
            }
            catch (Exception) { return null; }
        }

        private static AudioClip MakeClip(string name, float from, float to, float seconds)
        {
            const int rate = 22050;
            int size = Mathf.CeilToInt(rate * seconds);
            var samples = new float[size];
            float phase = 0;
            for (int i = 0; i < size; i++)
            {
                float progress = i / (float)size;
                phase += Mathf.Lerp(from, to, progress) * 2 * Mathf.PI / rate;
                float envelope = Mathf.Min(1f, progress * 25f) * (1f - progress) * (1f - progress);
                samples[i] = Mathf.Sin(phase) * envelope;
            }
            var clip = AudioClip.Create(name, size, 1, rate, false);
            if (clip == null) return null;
            try { if (!clip.SetData(samples, 0)) { Destroy(clip); return null; } }
            catch (Exception) { Destroy(clip); throw; }
            return clip;
        }

        private static void ReleaseGenerated(AudioClip clip)
        {
            if (clip == null) return;
            if (Application.isPlaying) Destroy(clip);
            else DestroyImmediate(clip);
        }

        private void OnDestroy()
        {
            if (homeGenerated) ReleaseGenerated(homeMusic); if (battleGenerated) ReleaseGenerated(battleMusic);
            ReleaseGenerated(growth); ReleaseGenerated(rebound);
            ReleaseGenerated(elimination); ReleaseGenerated(capture); ReleaseGenerated(star); ReleaseGenerated(finish); ReleaseGenerated(countdown);
            ReleaseGenerated(strengthBite); ReleaseGenerated(strengthCombo); ReleaseGenerated(strengthDamage);
            ReleaseGenerated(strengthLevelUp); ReleaseGenerated(strengthPickup);
        }
    }
}
