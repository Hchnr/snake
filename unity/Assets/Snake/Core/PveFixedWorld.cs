#nullable disable
using System;
using System.Collections.Generic;

namespace SnakeClub.Core
{
    public readonly struct PveFixedFruit
    {
        public readonly CapturePoint position;
        public readonly int color;
        public PveFixedFruit(CapturePoint position, int color) { this.position = position; this.color = color; }
    }

    // Deterministic device-only reward; one allowance can be earned per cooldown.
    public sealed class StrengthBoostReserve
    {
        public const int GrantTicks = 20, MaximumTicks = 80, CooldownTicks = 300;
        public int Granted { get; private set; }
        public int Banked { get; private set; }
        public int LastAwardTick { get; private set; } = -1;
        public void Award(int tick, bool attack, bool damage, bool alive)
        {
            if (!alive || !attack || damage || tick < 0 || Granted >= MaximumTicks ||
                (LastAwardTick >= 0 && tick - LastAwardTick < CooldownTicks)) return;
            int amount = Math.Min(GrantTicks, MaximumTicks - Granted);
            Granted += amount; Banked += amount; LastAwardTick = tick;
        }
        public void Release(int freeRemaining)
        {
            int room = Math.Max(0, PveFixedWorld.FreeBoostDurationTicks - Math.Max(0, freeRemaining));
            Banked -= Math.Min(Banked, room);
        }
    }

    // Internal prototype replay only. The world rules are not frozen or
    // verified on the target platforms and must not authorize rewards.
    public static class PveFixedRecording
    {
        public const string ExperimentalRules = "fixed-pve-experiment-1";
        // Internal development markers, never release or rewards rulesets.
        public const string OldestExperimentalStrengthRules = "strength-pve-dev-1";
        public const string PreviousExperimentalStrengthRules = "strength-pve-dev-2";
        public const string PriorExperimentalStrengthRules = "strength-pve-dev-3";
        public const string ExperimentalStrengthRules = "strength-pve-dev-4";
        // Offline-only practice variant; never accepted as a server reward rule.
        public const string LocalStrengthAdvantageRules = "strength-local-advantage-1";
        public const string LocalStrengthOpeningRules = "strength-local-advantage-2";
        public const string LocalStrengthEncounterRules = "strength-local-advantage-3";
        public const string LocalStrengthRecoveryRules = "strength-local-advantage-4";
        public const string LocalStrengthSafeRecoveryRules = "strength-local-advantage-5";
        public const string LocalStrengthAlignedStartRules = "strength-local-advantage-6";
        public const string LocalStrengthCappedStartRules = "strength-local-advantage-7";
        public const string LocalStrengthStableBlockedRules = "strength-local-advantage-8";
        public const string LocalStrengthRecoveryPriorityRules = "strength-local-advantage-9";
        public const string LocalStrengthSqueezeEscapeRules = "strength-local-advantage-10";
        public const string LocalStrengthMultiBiteRules = "strength-local-advantage-11";
        public const string LocalStrengthHeadTieRules = "strength-local-advantage-12";
        public const string LocalStrengthOpeningBoostRules = "strength-local-advantage-13";
        public const string LocalStrengthFreeBoostRules = "strength-local-advantage-14";
        public const string LocalStrengthOpeningDefenseRules = "strength-local-advantage-15";
        public const string LocalStrengthOpeningFruitRules = "strength-local-advantage-16";
        public const string LocalStrengthBiteGuardRules = "strength-local-advantage-17";
        public const string LocalStrengthOpportunityRules = "strength-local-opportunity-1";
        public const string LocalStrengthGrowthRules = "strength-local-growth-1";
        public const string LocalStrengthMultiOpeningRules = "strength-local-multi-opening-1";
        public const string LocalStrengthMultiGrowthRules = "strength-local-multi-growth-1";
        public const string LocalStrengthProtectedBiteRules = "strength-local-multi-growth-protected-bite-1";
        public const string LocalStrengthBoostReserveRules = "strength-local-protected-boost-reserve-1";
        public const string LocalStrengthAlignedOpeningProtectionRules = "strength-local-multi-growth-aligned-opening-1";
        public const int MaxTicks = 90 * PveFixedWorld.TickRate;
        public static bool TryReplay(int seed, bool firstRun, PlayerProgress profile, byte[] inputs, out PveFixedWorld result)
            => TryReplayInternal(seed, firstRun, profile, inputs, false, null, out result);

        // Diagnostic only: explicit flags select offline development variants.
        // They must not be used to verify accounts, rankings, or rewards.
        public static bool TryReplayStrength(int seed, bool firstRun, byte[] inputs, out PveFixedWorld result, bool localAdvantage = false, bool localOpeningFood = false, bool localOpeningEncounter = false, bool localRecoverySupply = false, bool localSafeRecovery = false, bool localAlignedStart = false, bool localCappedStart = false, bool localStableBlocked = false, bool localRecoveryPriority = false, bool localSqueezeEscape = false, bool localMultiBite = false, bool localHeadTieAfterBite = false, bool localOpeningBoost = false, bool localFreeBoost = false, bool localOpeningDefense = false, bool localOpeningFruit = false, bool localBiteGuard = false, bool localOpportunitySpawn = false, int localGrowthLevel = 0, bool localMultiOpening = false, bool localProtectedBite = false, bool localBoostReserve = false, bool localAlignedOpeningProtection = false)
            => TryReplayInternal(seed, firstRun, null, inputs, true, null, out result, localAdvantage, localOpeningFood, localOpeningEncounter, localRecoverySupply, localSafeRecovery, localAlignedStart, localCappedStart, localStableBlocked, localRecoveryPriority, localSqueezeEscape, localMultiBite, localHeadTieAfterBite, localOpeningBoost, localFreeBoost, localOpeningDefense, localOpeningFruit, localBiteGuard, localOpportunitySpawn, localGrowthLevel, localMultiOpening, localProtectedBite, localBoostReserve, localAlignedOpeningProtection);

        // Diagnostic-only offline import. The version is explicitly selected;
        // never use these local recordings to verify accounts or rewards.
        public static bool TryReplayLocalStrength(string rules, int seed, bool firstRun, byte[] inputs, out PveFixedWorld result)
        {
            result = null;
            string[] versions = { LocalStrengthAdvantageRules, LocalStrengthOpeningRules, LocalStrengthEncounterRules,
                LocalStrengthRecoveryRules, LocalStrengthSafeRecoveryRules, LocalStrengthAlignedStartRules,
                LocalStrengthCappedStartRules, LocalStrengthStableBlockedRules, LocalStrengthRecoveryPriorityRules,
                LocalStrengthSqueezeEscapeRules, LocalStrengthMultiBiteRules, LocalStrengthHeadTieRules, LocalStrengthOpeningBoostRules, LocalStrengthFreeBoostRules, LocalStrengthOpeningDefenseRules, LocalStrengthOpeningFruitRules, LocalStrengthBiteGuardRules };
            bool opportunity = rules == LocalStrengthOpportunityRules;
            bool multiOpening = rules == LocalStrengthMultiOpeningRules;
            int v = Array.IndexOf(versions, opportunity || multiOpening ? LocalStrengthOpeningFruitRules : rules) + 1;
            if (v <= 0) return false;
            return TryReplayStrength(seed, firstRun, inputs, out result, true,
                v >= 2, v >= 3, v >= 4, v >= 5, v >= 6, v >= 7, v >= 8, v >= 9, v >= 10, v >= 11, v >= 12, v >= 13, v >= 14, v >= 15, v >= 16, v >= 17, opportunity, 0, multiOpening);
        }

        // The local-growth recording binds the level chosen at match start.
        // It is explicitly isolated from account and server reward verification.
        public static bool TryReplayLocalGrowth(string rules, int seed, bool firstRun, int level, byte[] inputs, out PveFixedWorld result)
        {
            result = null;
            if ((rules != LocalStrengthGrowthRules && rules != LocalStrengthMultiGrowthRules && rules != LocalStrengthProtectedBiteRules && rules != LocalStrengthBoostReserveRules && rules != LocalStrengthAlignedOpeningProtectionRules) || !StrengthLocalGrowth.ValidLevel(level)) return false;
            return TryReplayStrength(seed, firstRun, inputs, out result, true, true, true, true, true, true, true, true,
                true, true, true, true, true, true, true, true, false, false, level, rules == LocalStrengthMultiGrowthRules || rules == LocalStrengthProtectedBiteRules || rules == LocalStrengthBoostReserveRules || rules == LocalStrengthAlignedOpeningProtectionRules,
                rules == LocalStrengthProtectedBiteRules || rules == LocalStrengthBoostReserveRules || rules == LocalStrengthAlignedOpeningProtectionRules, rules == LocalStrengthBoostReserveRules, rules == LocalStrengthAlignedOpeningProtectionRules);
        }

        public static bool TryReplayStrength(int seed, StrengthEvalStartConfig snapshot, byte[] inputs, out PveFixedWorld result)
        {
            result = null;
            if (snapshot == null || !snapshot.Supported) return false;
            return TryReplayInternal(seed, snapshot.firstRun, null, inputs, true, snapshot, out result);
        }

        private static bool TryReplayInternal(int seed, bool firstRun, PlayerProgress profile, byte[] inputs, bool strength, StrengthEvalStartConfig snapshot, out PveFixedWorld result, bool localAdvantage = false, bool localOpeningFood = false, bool localOpeningEncounter = false, bool localRecoverySupply = false, bool localSafeRecovery = false, bool localAlignedStart = false, bool localCappedStart = false, bool localStableBlocked = false, bool localRecoveryPriority = false, bool localSqueezeEscape = false, bool localMultiBite = false, bool localHeadTieAfterBite = false, bool localOpeningBoost = false, bool localFreeBoost = false, bool localOpeningDefense = false, bool localOpeningFruit = false, bool localBiteGuard = false, bool localOpportunitySpawn = false, int localGrowthLevel = 0, bool localMultiOpening = false, bool localProtectedBite = false, bool localBoostReserve = false, bool localAlignedOpeningProtection = false)
        {
            result = null;
            int limit = (firstRun ? 60 : 90) * PveFixedWorld.TickRate;
            if (inputs == null || inputs.Length == 0 || inputs.Length % 2 != 0 || inputs.Length > limit * 2) return false;
            bool sawSteering = false;
            for (int i = 1; i < inputs.Length; i += 2)
            {
                if (inputs[i] > (localAlignedStart ? 3 : 1)) return false;
                if (localAlignedStart)
                {
                    bool steered = (inputs[i] & 2) != 0;
                    if (sawSteering && !steered) return false;
                    sawSteering |= steered;
                }
            }
            if ((localOpeningFood && !localAdvantage) || (localOpeningEncounter && !localOpeningFood) || (localRecoverySupply && !localOpeningEncounter) || (localSafeRecovery && !localRecoverySupply) || (localAlignedStart && !localSafeRecovery) || (localCappedStart && !localAlignedStart) || (localStableBlocked && !localCappedStart) || (localRecoveryPriority && !localStableBlocked) || (localSqueezeEscape && !localRecoveryPriority) || (localMultiBite && !localSqueezeEscape) || (localHeadTieAfterBite && !localMultiBite) || (localOpeningBoost && !localHeadTieAfterBite) || (localFreeBoost && !localOpeningBoost) || (localOpeningDefense && !localFreeBoost) || (localOpeningFruit && !localOpeningDefense) || (localBiteGuard && !localOpeningFruit) || (localOpportunitySpawn && (!localOpeningFruit || localBiteGuard)) || (localGrowthLevel != 0 && (!StrengthLocalGrowth.ValidLevel(localGrowthLevel) || !localOpeningFruit || localBiteGuard || localOpportunitySpawn)) || (localMultiOpening && (!strength || snapshot != null || !localOpeningFruit || localBiteGuard || localOpportunitySpawn)) || (localProtectedBite && (!localMultiOpening || localGrowthLevel == 0)) || (localBoostReserve && !localProtectedBite) || (localAlignedOpeningProtection && !localProtectedBite)) return false;
            var world = new PveFixedWorld(seed, firstRun, profile, strengthPreview: strength, strengthSnapshot: snapshot, localAdvantage: localAdvantage, localOpeningFood: localOpeningFood, localOpeningEncounter: localOpeningEncounter, localRecoverySupply: localRecoverySupply, localSafeRecovery: localSafeRecovery, localAlignedStart: localAlignedStart, localCappedStart: localCappedStart, localStableBlocked: localStableBlocked, localRecoveryPriority: localRecoveryPriority, localSqueezeEscape: localSqueezeEscape, localMultiBite: localMultiBite, localHeadTieAfterBite: localHeadTieAfterBite, localOpeningBoost: localOpeningBoost, localFreeBoost: localFreeBoost, localOpeningDefense: localOpeningDefense, localOpeningFruit: localOpeningFruit, localBiteGuard: localBiteGuard, localOpportunitySpawn: localOpportunitySpawn, localGrowthLevel: localGrowthLevel, localMultiOpening: localMultiOpening, localProtectedBite: localProtectedBite, localBoostReserve: localBoostReserve, localAlignedOpeningProtection: localAlignedOpeningProtection);
            for (int i = 0; i < inputs.Length; i += 2)
            {
                if (world.Finished) return false;
                world.Step(inputs[i], (inputs[i + 1] & 1) != 0, localAlignedStart && (inputs[i + 1] & 2) != 0);
            }
            if (!world.Finished) return false;
            result = world;
            return true;
        }
    }

    // Isolated first draft of a deterministic ordinary PvE match. This is
    // not yet a versioned release ruleset or a trusted reward verifier.
    public sealed class PveFixedWorld
    {
        public const int TickRate = 20;
        public const int StrengthLoopDurationTicks = 4 * TickRate;
        private uint random;
        private readonly int maxTicks;
        private readonly int eventType;
        private int eventTarget = -1, starHolder = -1, starTicks;
        private CapturePoint eventCenter, star;
        private bool eventActive, eventDone;
        public string EventKind => !eventActive && !eventDone ? "" : eventType == 0 ? "bounty" : eventType == 1 ? "star" : "fruit";
        public string EventStatus => eventActive ? "active" : eventDone ? "ended" : "";
        public string EventTarget => eventActive && eventTarget >= 0 ? fighters[eventTarget].id : "";
        public CapturePoint EventCenter => eventCenter;
        public CapturePoint StarPosition => star;
        public string StarHolder => eventActive && starHolder >= 0 ? fighters[starHolder].id : "";
        public int StarTicks => starTicks;
        public int EventTicksRemaining => eventActive ? Math.Max(0, 800 - Tick) : 0;
        private readonly PveFixedBonuses playerBonuses;
        private readonly PveFixedFighter[] fighters = new PveFixedFighter[8];
        private readonly PveFixedCombatWorkspace combatWorkspace = new PveFixedCombatWorkspace(8);
        private readonly StrengthBodyCombat strengthCombat = new StrengthBodyCombat();
        private readonly StrengthInputs[] strengthInputs = new StrengthInputs[8];
        private readonly StrengthValues[] strengthHeadValues = new StrengthValues[8];
        private readonly int[] strengthHeadWinners = new int[8], strengthHeadGrowth = new int[8];
        private readonly long[] strengthHeadAdvantages = new long[8];
        private readonly bool[] strengthSeparatedHeads = new bool[8];
        private readonly List<HeadTieContact> strengthHeadTies = new List<HeadTieContact>();
        public bool StrengthPreview { get; }
        public bool LocalStrengthAdvantage { get; }
        public bool LocalOpeningFood { get; }
        public bool LocalOpeningEncounter { get; }
        public bool LocalRecoverySupply { get; }
        public bool LocalSafeRecovery { get; }
        public bool LocalAlignedStart { get; }
        public bool LocalCappedStart { get; }
        public bool LocalStableBlocked { get; }
        public bool LocalRecoveryPriority { get; }
        public bool LocalSqueezeEscape { get; }
        public bool LocalMultiBite { get; }
        public bool LocalHeadTieAfterBite { get; }
        public bool LocalOpeningBoost { get; }
        public bool LocalFreeBoost { get; }
        public bool LocalOpeningDefense { get; }
        public bool LocalOpeningFruit { get; }
        public bool LocalBiteGuard { get; }
        public bool LocalOpportunitySpawn { get; }
        public bool LocalMultiOpening { get; }
        public int LocalGrowthLevel { get; }
        public bool LocalProtectedBite { get; }
        public bool LocalBoostReserve { get; }
        public bool LocalAlignedOpeningProtection { get; }
        private readonly StrengthBoostReserve boostReserve = new StrengthBoostReserve();
        public int BoostReserveBanked => LocalBoostReserve ? boostReserve.Banked : 0;
        public int BoostReserveGranted => LocalBoostReserve ? boostReserve.Granted : 0;
        public int LastBoostReserveAwardTick => LocalBoostReserve ? boostReserve.LastAwardTick : -1;
        public bool BirthProtectedBiteActive => LocalProtectedBite && maxTicks == 60 * TickRate && fighters[0].alive && fighters[0].shieldTicks > 0 && fighters[0].squeezeEscapeTicks == 0;
        public const int BiteGuardDurationTicks = 3 * TickRate, BiteGuardCooldownTicks = 15 * TickRate;
        public int BiteGuardUntilTick { get; private set; } = -1;
        public int LastBiteGuardAwardTick { get; private set; } = -1;
        public int LastBiteGuardConsumedTick { get; private set; } = -1;
        public int BiteGuardRemaining => LocalBiteGuard && fighters[0].alive && !Finished ? Math.Max(0, BiteGuardUntilTick - Tick) : 0;
        public const int OpeningFruitRadius = 2500, OpeningFruitMove = 450;
        public const int FreeBoostDurationTicks = 8 * TickRate;
        public int FreeBoostTicksUsed { get; private set; }
        public int LastFreeBoostTick { get; private set; } = -1;
        public int FreeBoostRemaining => LocalFreeBoost ? Math.Max(0, FreeBoostDurationTicks + BoostReserveGranted - BoostReserveBanked - FreeBoostTicksUsed) : 0;
        public int OpeningBoostRemaining => LocalOpeningBoost && fighters[0].alive && !Finished ? Math.Max(0, 300 - Math.Max(1, Tick) + 1) : 0;
        public bool SqueezeEscapeUsed { get; private set; }
        public int LastSqueezeEscapeTick { get; private set; } = -1;
        public int SqueezeEscapeTicks => fighters[0].alive ? fighters[0].squeezeEscapeTicks : 0;
        private int squeezeBlockedStreak;
        private string squeezeBlockedDefender;
        public const int SqueezeEscapeDurationTicks = 2 * TickRate;
        public const int OpeningTurnAssistWindowTicks = 2 * TickRate;
        public bool OpeningSteeringSeen { get; private set; }
        public bool OpeningTurnAssistUsed { get; private set; }
        public string RulesVersion => !StrengthPreview ? PveFixedRecording.ExperimentalRules :
            LocalAlignedOpeningProtection ? PveFixedRecording.LocalStrengthAlignedOpeningProtectionRules :
            LocalBoostReserve ? PveFixedRecording.LocalStrengthBoostReserveRules :
            LocalProtectedBite ? PveFixedRecording.LocalStrengthProtectedBiteRules :
            LocalMultiOpening && LocalGrowthLevel > 0 ? PveFixedRecording.LocalStrengthMultiGrowthRules :
            LocalMultiOpening ? PveFixedRecording.LocalStrengthMultiOpeningRules :
            LocalGrowthLevel > 0 ? PveFixedRecording.LocalStrengthGrowthRules :
            LocalOpportunitySpawn ? PveFixedRecording.LocalStrengthOpportunityRules :
            LocalBiteGuard ? PveFixedRecording.LocalStrengthBiteGuardRules :
            LocalOpeningFruit ? PveFixedRecording.LocalStrengthOpeningFruitRules :
            LocalOpeningDefense ? PveFixedRecording.LocalStrengthOpeningDefenseRules :
            LocalFreeBoost ? PveFixedRecording.LocalStrengthFreeBoostRules :
            LocalOpeningBoost ? PveFixedRecording.LocalStrengthOpeningBoostRules :
            LocalHeadTieAfterBite ? PveFixedRecording.LocalStrengthHeadTieRules :
            LocalMultiBite ? PveFixedRecording.LocalStrengthMultiBiteRules :
            LocalSqueezeEscape ? PveFixedRecording.LocalStrengthSqueezeEscapeRules :
            LocalRecoveryPriority ? PveFixedRecording.LocalStrengthRecoveryPriorityRules :
            LocalStableBlocked ? PveFixedRecording.LocalStrengthStableBlockedRules :
            LocalCappedStart ? PveFixedRecording.LocalStrengthCappedStartRules :
            LocalAlignedStart ? PveFixedRecording.LocalStrengthAlignedStartRules :
            LocalSafeRecovery ? PveFixedRecording.LocalStrengthSafeRecoveryRules :
            LocalRecoverySupply ? PveFixedRecording.LocalStrengthRecoveryRules :
            LocalOpeningEncounter ? PveFixedRecording.LocalStrengthEncounterRules :
            LocalOpeningFood ? PveFixedRecording.LocalStrengthOpeningRules :
            LocalStrengthAdvantage ? PveFixedRecording.LocalStrengthAdvantageRules : PveFixedRecording.ExperimentalStrengthRules;
        public int StrengthBasePower { get; }
        public int StrengthHardness { get; }
        public int LastPlayerBiteTick { get; private set; } = -1;
        public int LastPlayerBiteCount { get; private set; }
        public bool LastPlayerWasBitten { get; private set; }
        public int LastPlayerAttackTick { get; private set; } = -1;
        public int LastPlayerAttackCount { get; private set; }
        public int LastPlayerDamageTick { get; private set; } = -1;
        public int LastPlayerDamageCount { get; private set; }
        public int PlayerSegmentsEaten { get; private set; }
        public int PlayerSegmentsLostToBites { get; private set; }
        public const int RecoverySupplyLimit = 2, RecoverySupplyCooldownTicks = 15 * TickRate, RecoverySupplyCount = 4, RecoverySupplyLengthLimit = 16;
        public int RecoverySuppliesUsed { get; private set; }
        public int LastRecoverySupplyTick { get; private set; } = -1;
        public int NextRecoverySupplyTick { get; private set; }
        public int RecoverySupplyCollectedByPlayer { get; private set; }
        public int RecoverySupplyCollectedByOpponents { get; private set; }
        private readonly bool[] recoveryFruit;
        private readonly int[] recoveryPriorityExpiry;
        public const int RecoveryPriorityDurationTicks = 2 * TickRate;
        public int RecoveryPriorityTicks(int index) => LocalRecoveryPriority && fighters[0].alive && IsRecoveryFruit(index) ? Math.Max(0, recoveryPriorityExpiry[index] - Tick) : 0;
        public bool IsRecoveryFruit(int index) => recoveryFruit != null && index >= 0 && index < recoveryFruit.Length && recoveryFruit[index];
        public CapturePoint LastPlayerAttackPoint { get; private set; }
        public CapturePoint LastPlayerDamagePoint { get; private set; }
        private readonly List<CapturePoint> playerDamagePoints = new List<CapturePoint>(7);
        public IReadOnlyList<CapturePoint> LastPlayerDamagePoints => playerDamagePoints;
        public int LastPlayerBlockedTick { get; private set; } = -1;
        public int LastPlayerHeadTieTick { get; private set; } = -1;
        public int LastPlayerPickupTick { get; private set; } = -1;
        public int LastPlayerFruitTick { get; private set; } = -1;
        public CapturePoint LastPlayerFruitPoint { get; private set; }
        private readonly List<CapturePoint> lastPlayerFruitPoints = new List<CapturePoint>(3);
        public IReadOnlyList<CapturePoint> LastPlayerFruitPoints => lastPlayerFruitPoints;
        public int LastPlayerLevelUpTick { get; private set; } = -1;
        public int LastPlayerLevelUp { get; private set; }
        private readonly int[] strengthBuffTicks = new int[8];
        private readonly int[] strengthExperience = new int[8];
        // Presentation-only event timestamps; never affect simulation decisions.
        private readonly int[] strengthAttackTicks = new int[8], strengthDamageTicks = new int[8];
        private readonly int[] strengthLoopTicks = new int[8], strengthLoopCooldown = new int[8];
        private readonly CaptureLoop[] strengthLoops = new CaptureLoop[8];
        private readonly int[] strengthLoopTargets = new int[8];
        private int nextStrengthPickupTick, strengthPickupExpires, strengthPickupAppearsAt;
        public bool StrengthPickupPending { get; private set; }
        public int StrengthPickupPendingTicks => StrengthPickupPending ? Math.Max(0, strengthPickupAppearsAt - Tick) : 0;
        public bool StrengthPickupVisible { get; private set; }
        public CapturePoint StrengthPickupPosition { get; private set; }
        private readonly int[] botTimer = new int[8];
        private readonly byte[] botDirection = new byte[8];
        private readonly bool[] botBoost = new bool[8];
        private readonly bool[] previouslyAlive = new bool[8];
        private ArenaState projection;
        private int lastCaptureTick = -1, lastCaptureCount;
        private string lastCaptureOwner = "";
        private readonly List<CapturePoint> lastCapturePolygon = new List<CapturePoint>(Arena.MaximumLength + 1);
        private readonly List<PveFixedFruit> fruit = new List<PveFixedFruit>(Arena.FruitCount);
        private readonly bool[] openingFruitMoved;
        public IReadOnlyList<PveFixedFighter> Fighters => fighters;
        public IReadOnlyList<PveFixedFruit> Fruit => fruit;
        public int Tick { get; private set; }
        public bool Finished { get; private set; }
        public string Winner { get; private set; } = "";
        public PveFixedWorld(int seed, bool firstRun, PlayerProgress profile, bool strengthPreview = false, StrengthEvalStartConfig strengthSnapshot = null, bool localAdvantage = false, bool localOpeningFood = false, bool localOpeningEncounter = false, bool localRecoverySupply = false, bool localSafeRecovery = false, bool localAlignedStart = false, bool localCappedStart = false, bool localStableBlocked = false, bool localRecoveryPriority = false, bool localSqueezeEscape = false, bool localMultiBite = false, bool localHeadTieAfterBite = false, bool localOpeningBoost = false, bool localFreeBoost = false, bool localOpeningDefense = false, bool localOpeningFruit = false, bool localBiteGuard = false, bool localOpportunitySpawn = false, int localGrowthLevel = 0, bool localMultiOpening = false, bool localProtectedBite = false, bool localBoostReserve = false, bool localAlignedOpeningProtection = false)
        {
            if (strengthSnapshot != null && (!strengthPreview || !strengthSnapshot.Supported || strengthSnapshot.firstRun != firstRun))
                throw new ArgumentException("Invalid strength snapshot", nameof(strengthSnapshot));
            if (localAdvantage && (!strengthPreview || strengthSnapshot != null))
                throw new ArgumentException("Local advantage is available only in offline strength practice", nameof(localAdvantage));
            if (localOpeningFood && !localAdvantage)
                throw new ArgumentException("Opening food requires offline strength advantage", nameof(localOpeningFood));
            if (localOpeningEncounter && !localOpeningFood)
                throw new ArgumentException("Opening encounter requires offline opening food", nameof(localOpeningEncounter));
            if (localRecoverySupply && !localOpeningEncounter)
                throw new ArgumentException("Recovery supplies require offline opening encounter", nameof(localRecoverySupply));
            if (localSafeRecovery && !localRecoverySupply)
                throw new ArgumentException("Safe recovery requires offline recovery supplies", nameof(localSafeRecovery));
            if (localAlignedStart && !localSafeRecovery)
                throw new ArgumentException("Aligned start requires offline safe recovery", nameof(localAlignedStart));
            if (localCappedStart && !localAlignedStart)
                throw new ArgumentException("Capped start requires offline aligned start", nameof(localCappedStart));
            if (localStableBlocked && !localCappedStart)
                throw new ArgumentException("Stable blocked contacts require offline capped start", nameof(localStableBlocked));
            if (localRecoveryPriority && !localStableBlocked)
                throw new ArgumentException("Recovery priority requires offline stable blocked contacts", nameof(localRecoveryPriority));
            if (localSqueezeEscape && !localRecoveryPriority)
                throw new ArgumentException("Squeeze escape requires offline recovery priority", nameof(localSqueezeEscape));
            if (localOpeningFruit && !localOpeningDefense) throw new ArgumentException("Opening fruit requires opening defense rules", nameof(localOpeningFruit));
            if (localBiteGuard && !localOpeningFruit) throw new ArgumentException("Bite guard requires opening fruit rules", nameof(localBiteGuard));
            if (localOpportunitySpawn && (!localOpeningFruit || localBiteGuard)) throw new ArgumentException("Opportunity spawn requires the isolated v16 baseline", nameof(localOpportunitySpawn));
            if (localGrowthLevel != 0 && (!StrengthLocalGrowth.ValidLevel(localGrowthLevel) || !localOpeningFruit || localBiteGuard || localOpportunitySpawn)) throw new ArgumentException("Growth requires the isolated v16 baseline and a supported level", nameof(localGrowthLevel));
            if (localMultiOpening && (!strengthPreview || strengthSnapshot != null || !localOpeningFruit || localBiteGuard || localOpportunitySpawn)) throw new ArgumentException("Multi opening requires the isolated v16 baseline", nameof(localMultiOpening));
            if (localProtectedBite && (!localMultiOpening || localGrowthLevel == 0)) throw new ArgumentException("Protected bite requires isolated multi-opening growth", nameof(localProtectedBite));
            if (localBoostReserve && !localProtectedBite) throw new ArgumentException("Boost reserve requires protected growth practice", nameof(localBoostReserve));
            if (localAlignedOpeningProtection && !localProtectedBite) throw new ArgumentException("Aligned opening protection requires protected growth practice", nameof(localAlignedOpeningProtection));
            if (localOpeningDefense && !localFreeBoost) throw new ArgumentException("Opening defense requires free boost rules", nameof(localOpeningDefense));
            if (localFreeBoost && !localOpeningBoost) throw new ArgumentException("Free boost requires opening boost rules", nameof(localFreeBoost));
            if (localOpeningBoost && !localHeadTieAfterBite) throw new ArgumentException("Opening boost requires head tie rules", nameof(localOpeningBoost));
            if (localHeadTieAfterBite && !localMultiBite) throw new ArgumentException("Head-tie rule requires multi bite", nameof(localHeadTieAfterBite));
            if (localMultiBite && !localSqueezeEscape)
                throw new ArgumentException("Multi bite requires squeeze escape", nameof(localMultiBite));
            for (int i = 0; i < fighters.Length; i++) strengthAttackTicks[i] = strengthDamageTicks[i] = -1;
            StrengthPreview = strengthPreview;
            LocalStrengthAdvantage = localAdvantage;
            LocalOpeningFood = localOpeningFood;
            LocalOpeningEncounter = localOpeningEncounter;
            LocalRecoverySupply = localRecoverySupply;
            LocalSafeRecovery = localSafeRecovery;
            LocalAlignedStart = localAlignedStart;
            LocalCappedStart = localCappedStart;
            LocalStableBlocked = localStableBlocked;
            LocalRecoveryPriority = localRecoveryPriority;
            LocalSqueezeEscape = localSqueezeEscape;
            LocalMultiBite = localMultiBite; LocalHeadTieAfterBite = localHeadTieAfterBite; LocalOpeningBoost = localOpeningBoost; LocalFreeBoost = localFreeBoost; LocalOpeningDefense = localOpeningDefense; LocalOpeningFruit = localOpeningFruit; LocalBiteGuard = localBiteGuard; LocalOpportunitySpawn = localOpportunitySpawn; LocalGrowthLevel = localGrowthLevel; LocalMultiOpening = localMultiOpening; LocalProtectedBite = localProtectedBite; LocalBoostReserve = localBoostReserve; LocalAlignedOpeningProtection = localAlignedOpeningProtection;
            openingFruitMoved = localOpeningFruit ? new bool[Arena.FruitCount] : null;
            recoveryPriorityExpiry = localRecoveryPriority ? new int[Arena.FruitCount] : null;
            recoveryFruit = localRecoverySupply ? new bool[Arena.FruitCount] : null;
            StrengthBasePower = strengthSnapshot != null ? strengthSnapshot.EffectivePower : localGrowthLevel > 0 ? StrengthLocalGrowth.BasePower(localGrowthLevel) : localAdvantage ? 120 : 100;
            StrengthHardness = strengthSnapshot != null ? strengthSnapshot.EffectiveHardness : localGrowthLevel > 0 ? StrengthLocalGrowth.Hardness(localGrowthLevel) : localAdvantage ? 80 : 0;
            random = unchecked((uint)seed); if (random == 0) random = 0x6d2b79f5;
            maxTicks = (firstRun ? 60 : 90) * TickRate;
            uint selection = unchecked((uint)seed); eventType = (int)((selection ^ (selection >> 16)) % 3);
            // Movement remains neutral. Local advantage and the isolated server
            // snapshot are separate; talents and skins do not apply here.
            playerBonuses = StrengthPreview ? new PveFixedBonuses() : PveFixedBonuses.From(profile);
            for (int i = 0; i < Arena.FruitCount; i++) fruit.Add(NewFruit());
            for (int i = 0; i < fighters.Length; i++)
            {
                CapturePoint head = Spawn(i);
                int heading = Next(256);
                // Keep consuming the original draw so the new offline variant
                // preserves fruit, opponents and RNG state at match start.
                if (LocalAlignedStart && i == 0) heading = 0;
                if (LocalOpeningEncounter && i == 1)
                    heading = LocalOpportunitySpawn && !firstRun ? 0 : HeadingAwayFromPlayer(head);
                if (LocalMultiOpening && i > 0) SelectMultiOpeningSpawn(i, ref head, ref heading);
                // The aligned opening gives every fighter the same first-run
                // protection as the player, so no opponent is ever edible
                // during the player's own birth-protection window. Ordinary
                // rounds are already aligned and stay unchanged.
                int openingShieldSeconds = LocalAlignedOpeningProtection ? firstRun ? 4 : 3 : firstRun && i == 0 ? 4 : 3;
                fighters[i] = new PveFixedFighter(i == 0 ? "you" : "bot-" + i,
                    new PveFixedMotion(head.x, head.y, heading * 256, DailyMatch.CaptureStartingLength)) { shieldTicks = openingShieldSeconds * TickRate };
                botDirection[i] = (byte)heading;
            }
            if (StrengthPreview) nextStrengthPickupTick = 100 + Next(61);
            if (LocalOpeningFood) PlaceOpeningFood();
        }

        private void SelectMultiOpeningSpawn(int index, ref CapturePoint head, ref int heading)
        {
            bool Clear(CapturePoint p, int angle) => OpeningSpawnGeometry.IsClearAt(p.x, p.y, (byte)angle, fighters, index);
            if (index <= 4)
            {
                byte axis = (byte)((index - 1) * 64);
                int direction = axis == 128 ? 64 : axis;
                var preferred = new CapturePoint(fighters[0].motion.X + PveFixedMotion.DirectionX(axis) * 19000 / 10000,
                    fighters[0].motion.Y + PveFixedMotion.DirectionY(axis) * 19000 / 10000);
                if (Clear(preferred, direction)) { head = preferred; heading = direction; return; }
            }
            if (Clear(head, heading)) return;
            for (int attempt = 0; attempt < 31; attempt++)
            {
                var candidate = new CapturePoint(Next(72001) - 36000, Next(72001) - 36000);
                int direction = Next(256);
                if (Clear(candidate, direction)) { head = candidate; heading = direction; return; }
            }
            // Deterministic bounded fallback, rather than silently spawning an
            // overlapping fighter after random placement attempts are spent.
            if (OpeningSpawnGeometry.TryFindGrid(fighters, index, out var fallback))
            { head = fallback; heading = 0; return; }
            throw new InvalidOperationException("Unable to find a clear multi-opening spawn");
        }
        // Eight real fruit at a safe distance from the player's head. Keep the
        // original colors and random state; their later respawns are ordinary.
        private void PlaceOpeningFood()
        {
            int[] offsetsX = { 3000, 2121, 0, -2121, -3000, -2121, 0, 2121 };
            int[] offsetsY = { 0, 2121, 3000, 2121, 0, -2121, -3000, -2121 };
            var head = fighters[0].motion;
            for (int i = 0; i < offsetsX.Length && i < fruit.Count; i++)
                fruit[i] = new PveFixedFruit(new CapturePoint(head.X + offsetsX[i], head.Y + offsetsY[i]), fruit[i].color);
        }

        // An actual bite relocates distant existing fruit near a short player.
        // Everyone collects it normally; no growth or protection is granted.
        private void PlaceRecoverySupply()
        {
            if (!LocalRecoverySupply || Finished || !fighters[0].alive || LastPlayerDamageTick != Tick ||
                fighters[0].motion.Length > RecoverySupplyLengthLimit || RecoverySuppliesUsed >= RecoverySupplyLimit || Tick < NextRecoverySupplyTick) return;
            var player = fighters[0].motion;
            int[] selected = new int[RecoverySupplyCount];
            int placed = 0;
            int heading = player.Angle >> 8;
            for (int part = 0; part < RecoverySupplyCount; part++)
            {
                int radius = part < 3 ? 3000 + part * 1500 : 6000;
                byte direction = (byte)heading;
                if (part == 3)
                {
                    // Leave one fruit to the side of the upright character so
                    // the illustrated head does not hide the entire supply.
                    byte left = unchecked((byte)(heading + 32)), right = unchecked((byte)(heading - 32));
                    int leftX = Math.Abs(PveFixedMotion.DirectionX(left)), rightX = Math.Abs(PveFixedMotion.DirectionX(right));
                    direction = leftX == rightX ? ((Tick & 1) == 0 ? left : right) : leftX > rightX ? left : right;
                }
                int dx = PveFixedMotion.DirectionX(direction) * radius / 10000;
                int dy = PveFixedMotion.DirectionY(direction) * radius / 10000;
                // Reflect each component before placing so an edge or corner
                // never collapses the fruit onto the player's head.
                if (player.X + dx > PveFixedMotion.Edge || player.X + dx < -PveFixedMotion.Edge) dx = -dx;
                if (player.Y + dy > PveFixedMotion.Edge || player.Y + dy < -PveFixedMotion.Edge) dy = -dy;
                var position = new CapturePoint(player.X + dx, player.Y + dy);
                if (LocalSafeRecovery && !TryFindSafeRecoveryPoint(player, direction, radius, selected, placed, out position)) continue;
                int chosen = -1; long bestScore = -1;
                for (int candidate = 0; candidate < fruit.Count; candidate++)
                {
                    bool used = false;
                    for (int prior = 0; prior < placed; prior++) if (selected[prior] == candidate) { used = true; break; }
                    if (used) continue;
                    int x = fruit[candidate].position.x - player.X, y = fruit[candidate].position.y - player.Y;
                    long score = recoveryFruit[candidate] ? long.MaxValue : DistanceSquared(x, y);
                    if (score > bestScore) { bestScore = score; chosen = candidate; }
                }
                if (chosen < 0) break;
                selected[placed++] = chosen;
                fruit[chosen] = new PveFixedFruit(position, fruit[chosen].color);
                recoveryFruit[chosen] = true;
                if (LocalRecoveryPriority) recoveryPriorityExpiry[chosen] = Tick + RecoveryPriorityDurationTicks;
            }
            if (placed > 0) { RecoverySuppliesUsed++; LastRecoverySupplyTick = Tick; NextRecoverySupplyTick = Tick + RecoverySupplyCooldownTicks; }
        }
        private static readonly int[] RecoveryAngleOffsets = { 0, 16, -16, 32, -32, 48, -48, 64, -64, 96, -96, 128 };
        // Conservative margin around each living AI. Collision resolution
        // can still move a head farther on the following step.
        public const int RecoverySafetyDistance = 5000;
        private bool TryFindSafeRecoveryPoint(PveFixedMotion player, byte direction, int baseRadius, int[] selected, int placed, out CapturePoint point)
        {
            for (int ring = 0; ring < 3; ring++)
            foreach (int offset in RecoveryAngleOffsets)
            {
                int radius = baseRadius + ring * 1500;
                byte angle = unchecked((byte)(direction + offset));
                int dx = PveFixedMotion.DirectionX(angle) * radius / 10000, dy = PveFixedMotion.DirectionY(angle) * radius / 10000;
                if (player.X + dx > PveFixedMotion.Edge || player.X + dx < -PveFixedMotion.Edge) dx = -dx;
                if (player.Y + dy > PveFixedMotion.Edge || player.Y + dy < -PveFixedMotion.Edge) dy = -dy;
                int x = player.X + dx, y = player.Y + dy; bool clear = true;
                for (int i = 1; i < fighters.Length; i++)
                    if (fighters[i].alive && DistanceSquared(x - fighters[i].motion.X, y - fighters[i].motion.Y) <= (long)RecoverySafetyDistance * RecoverySafetyDistance)
                    { clear = false; break; }
                if (!clear) continue;
                for (int i = 0; i < placed; i++)
                    if (DistanceSquared(x - fruit[selected[i]].position.x, y - fruit[selected[i]].position.y) < 1250L * 1250L)
                    { clear = false; break; }
                if (clear) { point = new CapturePoint(x, y); return true; }
            }
            point = default; return false;
        }
        private int Next(int max)
        {
            random ^= random << 13; random ^= random >> 17; random ^= random << 5;
            return (int)(random % (uint)max);
        }
        private PveFixedFruit NewFruit() => new PveFixedFruit(new CapturePoint(Next(216001) - 108000, Next(216001) - 108000), Next(4));
        private static long DistanceSquared(int x, int y) => (long)x * x + (long)y * y;
        // A seeded opening opponent faces away from the player, leaving its
        // real trailing body approachable without changing its combat rules.
        private int HeadingAwayFromPlayer(CapturePoint head)
        {
            long best = long.MinValue; int heading = 0;
            int dx = head.x - fighters[0].motion.X, dy = head.y - fighters[0].motion.Y;
            for (int i = 0; i < 256; i++)
            {
                long dot = (long)dx * PveFixedMotion.DirectionX((byte)i) + (long)dy * PveFixedMotion.DirectionY((byte)i);
                if (dot > best) { best = dot; heading = i; }
            }
            return heading;
        }
        private CapturePoint Spawn(int index)
        {
            CapturePoint candidate = default;
            for (int attempt = 0; attempt < 80; attempt++)
            {
                if (index > 0 && index <= 2)
                {
                    byte angle = (byte)Next(256); int radius = (index == 1 ? 9000 : 12000) + Next(2001);
                    if (LocalOpeningEncounter && index == 1)
                    {
                        angle = LocalOpportunitySpawn && maxTicks > 60 * TickRate
                            ? unchecked((byte)((angle % 17) - 8))
                            : unchecked((byte)((angle % 65) - 32)); // seeded arc around the initial direction
                        radius += 5000;
                    }
                    candidate = new CapturePoint(fighters[0].motion.X + PveFixedMotion.DirectionX(angle) * radius / 10000,
                        fighters[0].motion.Y + PveFixedMotion.DirectionY(angle) * radius / 10000);
                }
                else candidate = new CapturePoint(Next(72001) - 36000, Next(72001) - 36000);
                bool clear = true;
                for (int j = 0; j < index; j++)
                    if (DistanceSquared(candidate.x - fighters[j].motion.X, candidate.y - fighters[j].motion.Y) < 8000L * 8000L) { clear = false; break; }
                if (clear) break;
            }
            return new CapturePoint(Math.Max(-PveFixedMotion.Edge, Math.Min(PveFixedMotion.Edge, candidate.x)),
                Math.Max(-PveFixedMotion.Edge, Math.Min(PveFixedMotion.Edge, candidate.y)));
        }
        // Treat a nearly expired shield as an approaching hazard so bots do
        // not overlap when immunity ends. Distant shielded snakes are safe.
        internal static void AccumulateTrailAvoidance(PveFixedFighter self, IReadOnlyList<PveFixedFighter> opponents, ref long vx, ref long vy)
        {
            if (self == null || !self.alive || self.ProtectionTicks > TickRate) return;
            for (int i = 0; i < opponents.Count; i++)
            {
                var other = opponents[i];
                if (other == null || other == self || !other.alive || other.ProtectionTicks > TickRate) continue;
                for (int part = 2; part < other.motion.Length; part += 2)
                {
                    var point = other.motion.Segments[part];
                    int dx = self.motion.X - point.x, dy = self.motion.Y - point.y;
                    int distance = PveFixedMotion.Distance(dx, dy);
                    if (distance <= 10 || distance >= 5000) continue;
                    long weight = (5000 - distance) * 8L;
                    vx += dx * weight / distance; vy += dy * weight / distance;
                }
            }
        }
        // Equal or longer heads can eliminate this bot. Avoid the current
        // position, including shortly before shields expire; no future input
        // or special player immunity is involved.
        internal static void AccumulateHeadAvoidance(PveFixedFighter self, IReadOnlyList<PveFixedFighter> opponents, ref long vx, ref long vy)
        {
            if (self == null || !self.alive || self.ProtectionTicks > TickRate) return;
            for (int i = 0; i < opponents.Count; i++)
            {
                var other = opponents[i];
                if (other == null || other == self || !other.alive || other.ProtectionTicks > TickRate || other.motion.Length < self.motion.Length) continue;
                int dx = self.motion.X - other.motion.X, dy = self.motion.Y - other.motion.Y;
                int distance = PveFixedMotion.Distance(dx, dy);
                if (distance <= 10 || distance >= 7000) continue;
                long weight = (7000 - distance) * 8L;
                vx += dx * weight / distance; vy += dy * weight / distance;
            }
        }
        private byte BotHeading(int index)
        {
            if (--botTimer[index] > 0) return StrengthPreview ? AvoidLethalHead(index, botDirection[index]) : botDirection[index];
            botTimer[index] = 6 + Next(8);
            var self = fighters[index]; int nearest = -1; long closest = long.MaxValue;
            for (int i = 0; i < fighters.Length; i++)
            {
                if (i == index || !fighters[i].alive) continue;
                long distance = DistanceSquared(fighters[i].motion.X - self.motion.X, fighters[i].motion.Y - self.motion.Y);
                if (distance < closest) { closest = distance; nearest = i; }
            }
            long vx = 0, vy = 0;
            bool strengthObjective = false;
            if (nearest >= 0 && !StrengthPreview)
            {
                int sign = self.motion.Length >= fighters[nearest].motion.Length || closest > 12000L * 12000L ? 1 : -1;
                vx += (long)(fighters[nearest].motion.X - self.motion.X) * sign;
                vy += (long)(fighters[nearest].motion.Y - self.motion.Y) * sign;
            }
            if (StrengthPreview)
            {
                // Aim for the nearest currently edible body segment; do not
                // treat every opponent body as a lethal trail.
                var own = StrengthFor(self); BodyStrength.TryCalculate(own, 0, out var attack);
                long bestTarget = 18000L * 18000L;
                foreach (var other in fighters)
                {
                    if (other == self || !other.alive || self.ProtectionTicks > 0 || other.ProtectionTicks > 0 ||
                        other.motion.Length <= PveFixedMotion.MinimumLength || strengthCombat.IsPairCoolingDown(Tick, self.id, other.id)) continue;
                    var defense = StrengthFor(other);
                    for (int part = 1; part < other.motion.Length; part++)
                    {
                        var p = other.motion.Segments[part];
                        long dx = (long)p.x - self.motion.X, dy = (long)p.y - self.motion.Y, distance = dx * dx + dy * dy;
                        if (distance >= bestTarget) continue;
                        BodyStrength.TryCalculate(defense, part, out var body);
                        if (!BodyStrength.CanEat(attack.attack, body.defense)) continue;
                        bestTarget = distance; vx = dx * 2; vy = dy * 2; strengthObjective = true;
                    }
                }
                if (StrengthPickupVisible || StrengthPickupPending)
                {
                    long dx = (long)StrengthPickupPosition.x - self.motion.X, dy = (long)StrengthPickupPosition.y - self.motion.Y;
                    if (dx * dx + dy * dy < 18000L * 18000L) { vx += dx * 2; vy += dy * 2; strengthObjective = true; }
                }
            }
            else { AccumulateTrailAvoidance(self, fighters, ref vx, ref vy); AccumulateHeadAvoidance(self, fighters, ref vx, ref vy); }
            if (nearest < 0 || closest > 10000L * 10000L || (StrengthPreview && !strengthObjective))
            {
                long closestFruit = 18000L * 18000L; int fruitIndex = -1;
                for (int i = 0; i < fruit.Count; i++)
                {
                    if (RecoveryPriorityTicks(i) > 0) continue;
                    long d = DistanceSquared(fruit[i].position.x - self.motion.X, fruit[i].position.y - self.motion.Y);
                    if (d < closestFruit) { closestFruit = d; fruitIndex = i; }
                }
                if (fruitIndex >= 0)
                { vx += (fruit[fruitIndex].position.x - self.motion.X) / 2; vy += (fruit[fruitIndex].position.y - self.motion.Y) / 2; }
            }
            botBoost[index] = nearest >= 0 && closest < 15000L * 15000L && self.motion.Length > fighters[nearest].motion.Length + 3;
            // Two hunters favor the actual player, using only present position.
            // Their ordinary boost costs length and remains optional for the bot.
            if (!StrengthPreview && index <= 2 && fighters[0].alive && !(eventActive && eventType == 1))
            {
                long dx = (long)fighters[0].motion.X - self.motion.X, dy = (long)fighters[0].motion.Y - self.motion.Y;
                long distance = dx * dx + dy * dy;
                if (distance < 50000L * 50000L && (distance > 12000L * 12000L || self.motion.Length >= fighters[0].motion.Length))
                {
                    vx += dx * 3; vy += dy * 3;
                    if (distance > 12000L * 12000L && distance < 40000L * 40000L && self.motion.Length > 12) botBoost[index] = true;
                }
            }
            if (eventActive && eventType == 1)
            {
                if (starHolder >= 0 && starHolder != index && fighters[starHolder].alive)
                {
                    long dx = fighters[starHolder].motion.X - self.motion.X, dy = fighters[starHolder].motion.Y - self.motion.Y;
                    if (dx * dx + dy * dy < 45000L * 45000L) { vx += dx * 4; vy += dy * 4; }
                }
                else if (starHolder == index && nearest >= 0 && closest < 18000L * 18000L)
                { vx += (long)(self.motion.X - fighters[nearest].motion.X) * 4; vy += (long)(self.motion.Y - fighters[nearest].motion.Y) * 4; }
                else if (starHolder < 0 && DistanceSquared(star.x - self.motion.X, star.y - self.motion.Y) < 45000L * 45000L)
                { vx += (long)(star.x - self.motion.X) * 2; vy += (long)(star.y - self.motion.Y) * 2; }
            }
            if (Math.Abs(self.motion.X) > 95000) vx -= (long)self.motion.X * 4;
            if (Math.Abs(self.motion.Y) > 95000) vy -= (long)self.motion.Y * 4;
            byte wander = (byte)Next(256);
            vx += PveFixedMotion.DirectionX(wander) / 2; vy += PveFixedMotion.DirectionY(wander) / 2;
            long best = long.MinValue; int heading = botDirection[index];
            for (int a = 0; a < 256; a++)
            {
                long dot = vx * PveFixedMotion.DirectionX((byte)a) + vy * PveFixedMotion.DirectionY((byte)a);
                if (dot > best) { best = dot; heading = a; }
            }
            botDirection[index] = (byte)heading;
            return StrengthPreview ? AvoidLethalHead(index, botDirection[index]) : botDirection[index];
        }
        // Check every step, including between normal AI planning updates. Only
        // currently lethal head contacts cause a retreat; edible bodies remain
        // valid targets. Both sides use the same comparison as head combat.
        private byte AvoidLethalHead(int index, byte planned)
        {
            var self = fighters[index];
            if (!self.alive || self.ProtectionTicks > 1 || !BodyStrength.TryCalculate(StrengthFor(self), 0, out var own)) return planned;
            long vx = 0, vy = 0;
            foreach (var other in fighters)
            {
                if (other == self || !other.alive || other.ProtectionTicks > 1) continue;
                int dx = self.motion.X - other.motion.X, dy = self.motion.Y - other.motion.Y;
                if ((long)dx * dx + (long)dy * dy >= 3500L * 3500L) continue;
                int distance = PveFixedMotion.Distance(dx, dy);
                if (!BodyStrength.TryCalculate(StrengthFor(other), 0, out var threat)) continue;
                long incoming = (long)threat.attack * 100 - (long)own.defense * 105;
                long outgoing = (long)own.attack * 100 - (long)threat.defense * 105;
                if (incoming <= 0 || incoming <= outgoing) continue;
                byte otherHeading = (byte)(other.motion.Angle >> 8);
                long toward = (long)dx * PveFixedMotion.DirectionX(otherHeading) + (long)dy * PveFixedMotion.DirectionY(otherHeading);
                if (distance > 2200 && toward <= 0) continue;
                if (distance == 0) { dx = string.CompareOrdinal(self.id, other.id) < 0 ? -1 : 1; dy = 0; distance = 1; }
                long weight = 3500 - distance;
                vx += dx * weight / distance; vy += dy * weight / distance;
            }
            if (vx == 0 && vy == 0) return planned;
            if (Math.Abs(self.motion.X) > 105000) vx -= self.motion.X / 4;
            if (Math.Abs(self.motion.Y) > 105000) vy -= self.motion.Y / 4;
            long best = long.MinValue; int heading = planned;
            for (int a = 0; a < 256; a++)
            {
                long dot = vx * PveFixedMotion.DirectionX((byte)a) + vy * PveFixedMotion.DirectionY((byte)a);
                if (dot > best) { best = dot; heading = a; }
            }
            return (byte)heading;
        }
        private static int ClampEvent(int value) => Math.Max(-107280, Math.Min(107280, value));
        private void StartEvent()
        {
            eventActive = true;
            var player = fighters[0].motion;
            if (eventType == 0)
            {
                var candidates = new List<int>();
                for (int i = 1; i < fighters.Length; i++) if (fighters[i].alive) candidates.Add(i);
                if (candidates.Count == 0) { EndEvent(); return; }
                eventTarget = candidates[Next(candidates.Count)];
                fighters[eventTarget].motion.Grow(Math.Max(0, 20 - fighters[eventTarget].motion.Length));
            }
            else if (eventType == 1)
            {
                byte direction = (byte)Next(256);
                star = new CapturePoint(ClampEvent(player.X + PveFixedMotion.DirectionX(direction) * 9000 / 10000),
                    ClampEvent(player.Y + PveFixedMotion.DirectionY(direction) * 9000 / 10000));
                starHolder = -1; starTicks = 0;
            }
            else
            {
                byte direction = (byte)(player.Angle >> 8);
                eventCenter = new CapturePoint(ClampEvent(player.X + PveFixedMotion.DirectionX(direction)),
                    ClampEvent(player.Y + PveFixedMotion.DirectionY(direction)));
                for (int i = 0; i < Math.Min(12, fruit.Count); i++)
                {
                    byte angle = (byte)Next(256); int radius = 2000 + Next(10001);
                    fruit[i] = new PveFixedFruit(new CapturePoint(ClampEvent(eventCenter.x + PveFixedMotion.DirectionX(angle) * radius / 10000),
                        ClampEvent(eventCenter.y + PveFixedMotion.DirectionY(angle) * radius / 10000)), Next(4));
                }
            }
        }
        private void EndEvent() { eventActive = false; eventDone = true; eventTarget = -1; starHolder = -1; starTicks = 0; }
        public static void AwardEventElimination(PveFixedFighter owner, PveFixedFighter victim, string kind, string target, CapturePoint center)
        {
            if (owner == null || victim == null || !victim.credited || victim.eliminatedBy != owner.id) return;
            int points = kind == "bounty" && victim.id == target ? 2 : kind == "fruit" &&
                DistanceSquared(owner.motion.X - center.x, owner.motion.Y - center.y) <= 14000L * 14000L ? 1 : 0;
            owner.eventPoints = Math.Min(2, owner.eventPoints + points);
        }
        private void UpdateEvent()
        {
            if (!eventActive) return;
            if (Tick >= 800 || (eventType == 0 && (eventTarget < 0 || !fighters[eventTarget].alive))) { EndEvent(); return; }
            if (eventType != 1) return;
            if (starHolder >= 0)
            {
                var holder = fighters[starHolder]; star = holder.motion.Segments[0];
                if (!holder.alive) { starHolder = -1; starTicks = 0; }
                else if (++starTicks >= 8 * TickRate)
                {
                    holder.eventPoints = Math.Min(2, holder.eventPoints + 1); starTicks = 0;
                    if (holder.eventPoints >= 2) { EndEvent(); return; }
                }
            }
            if (starHolder < 0)
                for (int i = 0; i < fighters.Length; i++)
                    if (fighters[i].alive && DistanceSquared(fighters[i].motion.X - star.x, fighters[i].motion.Y - star.y) <= 1500L * 1500L)
                    { starHolder = i; break; }
        }
        // Renderer-facing projection only. Integer simulation never reads it;
        // objects are reused so a renderer may request it once per frame.
        public ArenaState RenderState()
        {
            if (projection == null)
            {
                projection = new ArenaState { halfSize = Arena.WorldHalfSize };
                for (int i = 0; i < fighters.Length; i++)
                    projection.snakes.Add(new SnakeState { id = fighters[i].id, name = i == 0 ? "玩家" : "AI " + i, bot = i != 0, color = i });
                for (int i = 0; i < fruit.Count; i++) projection.fruits.Add(new FruitState());
            }
            projection.tick = Tick; projection.remaining = Math.Max(0, maxTicks - Tick) / (float)TickRate;
            projection.phase = Finished ? "ended" : "running"; projection.winner = Winner;
            projection.strengthHeadThreat = TryFindNearbyHeadThreat(fighters[0].id, out var threatId) ? threatId : "";
            projection.strengthBirthProtectedBite = BirthProtectedBiteActive;
            projection.eventKind = EventKind; projection.eventStatus = EventStatus; projection.eventTarget = EventTarget;
            projection.strengthPickupVisible = StrengthPreview && StrengthPickupVisible;
            projection.strengthPickupPending = StrengthPreview && !Finished && StrengthPickupPending;
            projection.strengthPickupPendingSeconds = (StrengthPickupPendingTicks + TickRate - 1) / TickRate;
            projection.strengthPickupPosition = ToPoint(StrengthPickupPosition);
            projection.eventPosition = ToPoint(eventCenter); projection.eventRadius = eventActive && eventType == 2 ? 14f : 0f;
            projection.eventRemaining = EventTicksRemaining / (float)TickRate;
            projection.starVisible = eventActive && eventType == 1; projection.starPosition = ToPoint(star);
            projection.starHolder = StarHolder; projection.starProgress = starTicks / (8f * TickRate);
            var viewer = fighters[0];
            StrengthValues viewerPower = default;
            bool canCompare = StrengthPreview && !Finished && viewer.alive && (viewer.ProtectionTicks <= 0 || BirthProtectedBiteActive) &&
                BodyStrength.TryCalculate(StrengthFor(viewer), 0, out viewerPower);
            for (int i = 0; i < fighters.Length; i++)
            {
                var source = fighters[i]; var target = projection.snakes[i];
                target.strengthAttackTick = StrengthPreview ? strengthAttackTicks[i] : -1;
                target.strengthDamageTick = StrengthPreview ? strengthDamageTicks[i] : -1;
                target.strengthHeadDefense = target.strengthTailDefense = target.strengthEffectFactor = 0;
                if (StrengthPreview && source.alive && TryGetStrength(source.id, out var appearancePower, out int appearanceTail))
                {
                    target.strengthHeadDefense = appearancePower.defense; target.strengthTailDefense = appearanceTail;
                    target.strengthEffectFactor = appearancePower.effectFactor;
                }
                target.alive = source.alive; target.shield = source.ProtectionTicks / (float)TickRate;
                target.kills = source.kills; target.starPoints = source.eventPoints;
                target.eliminatedBy = source.eliminatedBy; target.eliminationReason = source.eliminationReason;
                target.angle = source.motion.Angle * (float)(Math.PI * 2 / 65536); target.boosting = source.alive && source.motion.Boosting;
                target.rebound = source.motion.ReboundTicks / (float)TickRate;
                target.segments.Clear(); target.strengthWeakSegments.Clear(); target.strengthThreatSegments.Clear();
                bool eligible = canCompare && i != 0 && source.alive && source.ProtectionTicks <= 0 &&
                    source.motion.Length > PveFixedMotion.MinimumLength && !strengthCombat.IsPairCoolingDown(Tick + 1L, viewer.id, source.id);
                int firstWeak = eligible ? BodyStrength.FirstEdibleBodySegment(StrengthFor(source), viewerPower.attack) : source.motion.Length;
                for (int j = 0; j < source.motion.Length; j++)
                {
                    target.segments.Add(ToPoint(source.motion.Segments[j]));
                    bool weak = j >= firstWeak;
                    if (StrengthPreview) { target.strengthWeakSegments.Add(weak); target.strengthThreatSegments.Add(false); }
                }
            }
            // Indicate only the nearest actual player-body segment for each
            // nearby opponent. This is a current-state cue, not a prediction.
            if (canCompare && viewer.ProtectionTicks <= 0 && viewer.motion.Length > PveFixedMotion.MinimumLength)
            {
                var ownBody = StrengthFor(viewer);
                for (int i = 1; i < fighters.Length; i++)
                {
                    var other = fighters[i];
                    if (!other.alive || other.ProtectionTicks > 0 || strengthCombat.IsPairCoolingDown(Tick + 1L, other.id, viewer.id)) continue;
                    long headDx = (long)other.motion.X - viewer.motion.X, headDy = (long)other.motion.Y - viewer.motion.Y;
                    if (headDx * headDx + headDy * headDy < 1440L * 1440L) continue;
                    int closest = -1; long distance = 4500L * 4500L;
                    for (int j = 1; j < viewer.motion.Length; j++)
                    {
                        var point = viewer.motion.Segments[j];
                        long dx = (long)other.motion.X - point.x, dy = (long)other.motion.Y - point.y;
                        long candidate = dx * dx + dy * dy;
                        if (candidate < distance) { distance = candidate; closest = j; }
                    }
                    if (closest >= 0 && BodyStrength.TryCalculate(StrengthFor(other), 0, out var attack) &&
                        BodyStrength.TryCalculate(ownBody, closest, out var defense) && BodyStrength.CanEat(attack.attack, defense.defense))
                        projection.snakes[0].strengthThreatSegments[closest] = true;
                }
            }
            for (int i = 0; i < fruit.Count; i++)
            {
                projection.fruits[i].position = ToPoint(fruit[i].position); projection.fruits[i].color = fruit[i].color;
                projection.fruits[i].recoverySupply = IsRecoveryFruit(i);
                projection.fruits[i].openingAttracted = IsOpeningFruitAttracted(i);
            }
            projection.strengthLevelUpTick = StrengthPreview ? LastPlayerLevelUpTick : -1;
            projection.strengthFruitTick = StrengthPreview ? LastPlayerFruitTick : -1;
            projection.strengthFruitPoint = ToPoint(LastPlayerFruitPoint);
            projection.strengthFruitPoints.Clear();
            if (StrengthPreview) foreach (var point in lastPlayerFruitPoints) projection.strengthFruitPoints.Add(ToPoint(point));
            projection.strengthLevelUp = LastPlayerLevelUp;
            projection.strengthAttackTick = StrengthPreview ? LastPlayerAttackTick : -1;
            projection.strengthDamageTick = StrengthPreview ? LastPlayerDamageTick : -1;
            projection.strengthAttackPoint = ToPoint(LastPlayerAttackPoint);
            projection.strengthDamagePoint = ToPoint(LastPlayerDamagePoint);
            projection.strengthDamagePoints.Clear();
            foreach (var point in playerDamagePoints) projection.strengthDamagePoints.Add(ToPoint(point));
            projection.captureTick = lastCaptureTick; projection.captureCount = lastCaptureCount; projection.captureOwner = lastCaptureOwner;
            projection.capturePolygon.Clear();
            for (int i = 0; i < lastCapturePolygon.Count; i++) projection.capturePolygon.Add(ToPoint(lastCapturePolygon[i]));
            return projection;
        }
        public bool IsOpeningFruitAttracted(int index) => LocalOpeningFruit && !Finished && fighters[0].alive &&
            index >= 0 && index < fruit.Count && openingFruitMoved[index];
        private static Point ToPoint(CapturePoint point) => new Point(point.x / 1000f, point.y / 1000f);

        // The newer local practice option tapers the extra defense over the last
        // three seconds. Integer math keeps recorded simulations reproducible.
        public int CurrentPlayerHardness => LocalOpeningBoost && Tick <= 300
            ? LocalOpeningDefense ? StrengthHardness + (250 - StrengthHardness) * Math.Max(0, Math.Min(60, 300 - Tick)) / 60 : 120
            : StrengthHardness;

        private StrengthInputs StrengthFor(PveFixedFighter fighter) => new StrengthInputs {
            basePower = fighter.id == "you" ? (LocalOpeningBoost && Tick <= 300 ? 140 : StrengthBasePower) : 100, length = fighter.motion.Length,
            hardness = fighter.id == "you" ? CurrentPlayerHardness : 0, matchLevel = StrengthLevel(fighter.id),
            speed = fighter.motion.Boosting ? 495 : fighter.motion.ReboundTicks > 0 ? 345 : 300,
            baseSpeed = 300, boosting = fighter.motion.Boosting,
            randomFactor = StrengthBuffTicks(fighter.id) > 0 ? 1120 : 1000,
            operationFactor = StrengthLoopTicks(fighter.id) > 0 ? 1100 : 1000
        };

        public int StrengthBuffTicks(string id)
        {
            if (!StrengthPreview || string.IsNullOrEmpty(id)) return 0;
            for (int i = 0; i < fighters.Length; i++)
                if (fighters[i].id == id && fighters[i].alive) return strengthBuffTicks[i];
            return 0;
        }

        private static int StrengthLevelThreshold(int level) => level * level + 4 * level;
        private int StrengthIndex(string id)
        {
            if (!StrengthPreview || string.IsNullOrEmpty(id)) return -1;
            for (int i = 0; i < fighters.Length; i++) if (fighters[i].id == id && fighters[i].alive) return i;
            return -1;
        }
        public int StrengthLevel(string id)
        {
            int index = StrengthIndex(id); if (index < 0) return 0;
            int level = 0;
            while (level < 20 && strengthExperience[index] >= StrengthLevelThreshold(level + 1)) level++;
            return level;
        }
        public bool TryGetStrengthLevelProgress(string id, out int level, out int current, out int required)
        {
            level = current = required = 0;
            int index = StrengthIndex(id); if (index < 0) return false;
            level = StrengthLevel(id);
            if (level == 20) return true;
            current = strengthExperience[index] - StrengthLevelThreshold(level);
            required = StrengthLevelThreshold(level + 1) - StrengthLevelThreshold(level);
            return true;
        }
        private void AwardStrengthExperience(string id, int amount)
        {
            int index = StrengthIndex(id);
            if (index < 0 || amount <= 0) return;
            int before = StrengthLevel(id);
            strengthExperience[index] = (int)Math.Min(StrengthLevelThreshold(20), (long)strengthExperience[index] + amount);
            int after = StrengthLevel(id);
            if (id == "you" && after > before) { LastPlayerLevelUpTick = Tick; LastPlayerLevelUp = after; }
        }

        public int StrengthLoopTicks(string id)
        {
            if (!StrengthPreview || string.IsNullOrEmpty(id)) return 0;
            for (int i = 0; i < fighters.Length; i++)
                if (fighters[i].id == id && fighters[i].alive) return strengthLoopTicks[i];
            return 0;
        }

        // Detect closures against a shared post-movement snapshot. A closed
        // loop only qualifies when it encloses another unprotected live head.
        private void DetectStrengthLoops()
        {
            Array.Clear(strengthLoops, 0, strengthLoops.Length);
            Array.Clear(strengthLoopTargets, 0, strengthLoopTargets.Length);
            for (int i = 0; i < fighters.Length; i++)
            {
                var owner = fighters[i];
                if (!owner.alive || owner.ProtectionTicks > 0 || strengthLoopCooldown[i] > 0 || !owner.motion.TryCapture(out var loop)) continue;
                for (int j = 0; j < fighters.Length; j++)
                    if (i != j && fighters[j].alive && fighters[j].ProtectionTicks == 0 && CaptureGeometry.Contains(loop.polygon, fighters[j].motion.Segments[0]))
                        strengthLoopTargets[i] |= 1 << j;
                if (strengthLoopTargets[i] != 0) strengthLoops[i] = loop;
            }
        }

        // Applied after this tick's combat: no closure can change the combat
        // that created it, and eliminated owners or targets do not award it.
        private void ApplyStrengthLoops()
        {
            for (int i = 0; i < fighters.Length; i++)
            {
                if (strengthLoopTicks[i] > 0) strengthLoopTicks[i]--;
                if (strengthLoopCooldown[i] > 0) strengthLoopCooldown[i]--;
            }
            int shown = -1;
            for (int i = 0; i < fighters.Length; i++)
            {
                if (!fighters[i].alive || strengthLoops[i] == null) continue;
                bool targetAlive = false;
                for (int j = 0; j < fighters.Length; j++)
                    if ((strengthLoopTargets[i] & (1 << j)) != 0 && fighters[j].alive) { targetAlive = true; break; }
                if (!targetAlive) continue;
                strengthLoopTicks[i] = StrengthLoopDurationTicks; strengthLoopCooldown[i] = 200;
                if (shown < 0 || fighters[i].id == "you" || (fighters[shown].id != "you" && string.CompareOrdinal(fighters[i].id, fighters[shown].id) < 0)) shown = i;
            }
            if (shown >= 0)
            {
                lastCaptureTick = Tick; lastCaptureOwner = fighters[shown].id; lastCaptureCount = 0;
                lastCapturePolygon.Clear(); lastCapturePolygon.AddRange(strengthLoops[shown].polygon);
            }
        }

        private void UpdateStrengthPickupBeforeMovement()
        {
            for (int i = 0; i < strengthBuffTicks.Length; i++) if (strengthBuffTicks[i] > 0) strengthBuffTicks[i]--;
            if (StrengthPickupVisible && Tick >= strengthPickupExpires)
            { StrengthPickupVisible = false; nextStrengthPickupTick = Tick + 160 + Next(81); }
            if (StrengthPickupPending && Tick >= strengthPickupAppearsAt)
            {
                StrengthPickupPending = false; StrengthPickupVisible = true; strengthPickupExpires = Tick + 200;
            }
            if (!StrengthPickupVisible && !StrengthPickupPending && Tick >= nextStrengthPickupTick && fighters[0].alive)
            {
                int living = 0;
                for (int i = 0; i < fighters.Length; i++) if (fighters[i].alive) living++;
                int choice = Next(living), anchor = 0;
                for (int i = 0; i < fighters.Length; i++)
                    if (fighters[i].alive && choice-- == 0) { anchor = i; break; }
                byte angle = (byte)Next(256); int radius = 10000 + Next(6001);
                StrengthPickupPosition = new CapturePoint(ClampEvent(fighters[anchor].motion.X + PveFixedMotion.DirectionX(angle) * radius / 10000),
                    ClampEvent(fighters[anchor].motion.Y + PveFixedMotion.DirectionY(angle) * radius / 10000));
                // Announce the actual location for two seconds before it can
                // be collected. Bots and the player see the same location.
                StrengthPickupPending = true; strengthPickupAppearsAt = Tick + 2 * TickRate;
            }
        }

        private void CollectStrengthPickup()
        {
            if (!StrengthPickupVisible) return;
            int winner = -1; long closest = 1250L * 1250L + 1;
            for (int i = 0; i < fighters.Length; i++)
            {
                if (!fighters[i].alive) continue;
                long distance = DistanceSquared(fighters[i].motion.X - StrengthPickupPosition.x, fighters[i].motion.Y - StrengthPickupPosition.y);
                if (distance > 1250L * 1250L) continue;
                if (winner < 0 || distance < closest || (distance == closest && string.CompareOrdinal(fighters[i].id, fighters[winner].id) < 0))
                { winner = i; closest = distance; }
            }
            if (winner < 0) return;
            strengthBuffTicks[winner] = 120; // Six seconds; refresh, do not stack.
            if (fighters[winner].id == "you") LastPlayerPickupTick = Tick;
            StrengthPickupVisible = false; nextStrengthPickupTick = Tick + 160 + Next(81);
        }

        // Additional internal state for development-only cross-runtime vectors.
        // Scratch buffers and renderer projections are deliberately excluded.
        internal void AppendReplayDiagnostics(Action<int> add)
        {
            add(unchecked((int)random)); add(maxTicks); add(eventType);
            add(eventTarget); add(starHolder); add(starTicks);
            add(eventCenter.x); add(eventCenter.y); add(star.x); add(star.y);
            add(eventActive ? 1 : 0); add(eventDone ? 1 : 0);
            add(nextStrengthPickupTick); add(strengthPickupExpires); add(strengthPickupAppearsAt); add(StrengthPickupPending ? 1 : 0);
            for (int i = 0; i < fighters.Length; i++)
            {
                add(botTimer[i]); add(botDirection[i]); add(botBoost[i] ? 1 : 0);
                add(previouslyAlive[i] ? 1 : 0); add(strengthExperience[i]);
                add(strengthBuffTicks[i]); add(strengthLoopTicks[i]); add(strengthLoopCooldown[i]);
                add(fighters[i].captureCooldown); add(fighters[i].eventPoints); add(fighters[i].credited ? 1 : 0);
                fighters[i].motion.AppendReplayDiagnostics(add);
            }
            strengthCombat.AppendReplayDiagnostics(fighters, add);
            if (LocalRecoverySupply)
            {
                add(RecoverySuppliesUsed); add(LastRecoverySupplyTick); add(NextRecoverySupplyTick);
                add(RecoverySupplyCollectedByPlayer); add(RecoverySupplyCollectedByOpponents);
                for (int i = 0; i < recoveryFruit.Length; i++) add(recoveryFruit[i] ? 1 : 0);
            }
            // Identical current states can have different future placement
            // rules; retain every existing v4 vector and distinguish v5.
            if (LocalSafeRecovery) add(5);
            if (LocalAlignedStart) { add(6); add(OpeningSteeringSeen ? 1 : 0); add(OpeningTurnAssistUsed ? 1 : 0); }
            if (LocalCappedStart) add(7);
            if (LocalStableBlocked) add(8);
            if (LocalRecoveryPriority) { add(9); for (int i = 0; i < recoveryPriorityExpiry.Length; i++) add(recoveryPriorityExpiry[i]); }
            if (LocalSqueezeEscape) { add(10); add(SqueezeEscapeUsed ? 1 : 0); add(LastSqueezeEscapeTick); add(fighters[0].squeezeEscapeTicks); add(squeezeBlockedStreak); add(squeezeBlockedDefender == null ? -1 : squeezeBlockedDefender.Length); if (squeezeBlockedDefender != null) foreach (char c in squeezeBlockedDefender) add(c); }
            if (LocalMultiBite) add(11);
            if (LocalHeadTieAfterBite) add(12);
            if (LocalOpeningBoost) add(13);
            if (LocalFreeBoost) { add(14); add(FreeBoostTicksUsed); add(LastFreeBoostTick); }
            if (LocalOpeningDefense) add(15);
            if (LocalOpeningFruit) { add(16); for (int i = 0; i < openingFruitMoved.Length; i++) add(openingFruitMoved[i] ? 1 : 0); }
            if (LocalBiteGuard) { add(17); add(BiteGuardUntilTick); add(LastBiteGuardAwardTick); add(LastBiteGuardConsumedTick); }
            if (LocalOpportunitySpawn) add(18);
            if (LocalGrowthLevel > 0) { add(19); add(LocalGrowthLevel); }
            if (LocalMultiOpening) add(20);
            if (LocalProtectedBite) add(21);
            if (LocalBoostReserve) { add(22); add(BoostReserveGranted); add(BoostReserveBanked); add(LastBoostReserveAwardTick); }
            if (LocalAlignedOpeningProtection) add(23);
        }

        public bool TryGetStrength(string id, out StrengthValues head, out int tailDefense)
        {
            head = default; tailDefense = 0;
            if (!StrengthPreview || string.IsNullOrEmpty(id)) return false;
            foreach (var fighter in fighters)
            {
                if (fighter.id != id || !fighter.alive) continue;
                var input = StrengthFor(fighter);
                if (!BodyStrength.TryCalculate(input, 0, out head) || !BodyStrength.TryCalculate(input, input.length - 1, out var tail)) return false;
                tailDefense = tail.defense; return true;
            }
            return false;
        }

        // Presentation hint only: compare the same snapshot and tie band as
        // head combat. It does not predict movement or guarantee an outcome.
        public bool TryFindNearbyHeadThreat(string playerId, out string threatId)
        {
            threatId = "";
            if (!StrengthPreview || Finished || !TryGetStrength(playerId, out var ownPower, out _)) return false;
            PveFixedFighter player = null;
            foreach (var fighter in fighters) if (fighter.id == playerId) { player = fighter; break; }
            if (player == null || !player.alive || player.ProtectionTicks > 0) return false;
            long closest = 6000L * 6000L + 1;
            foreach (var other in fighters)
            {
                if (other == player || !other.alive || other.ProtectionTicks > 0 ||
                    !TryGetStrength(other.id, out var otherPower, out _)) continue;
                long dx = (long)player.motion.X - other.motion.X, dy = (long)player.motion.Y - other.motion.Y;
                long distance = dx * dx + dy * dy;
                if (distance > 6000L * 6000L) continue;
                long incoming = (long)otherPower.attack * 100 - (long)ownPower.defense * 105;
                long outgoing = (long)ownPower.attack * 100 - (long)otherPower.defense * 105;
                if (incoming <= 0 || incoming <= outgoing) continue;
                if (distance < closest || (distance == closest && string.CompareOrdinal(other.id, threatId) < 0))
                { closest = distance; threatId = other.id; }
            }
            return threatId.Length > 0;
        }

        private void RecordStrengthBite(BodyBite bite)
        {
            for (int i = 0; i < fighters.Length; i++)
            {
                if (fighters[i].id == bite.attacker) strengthAttackTicks[i] = Tick;
                if (fighters[i].id == bite.defender) strengthDamageTicks[i] = Tick;
            }
            AwardStrengthExperience(bite.attacker, bite.removed * 2);
            if (bite.attacker == "you")
            { LastPlayerAttackTick = Tick; LastPlayerAttackCount = bite.removed; LastPlayerAttackPoint = bite.point; PlayerSegmentsEaten += bite.removed; }
            if (bite.defender == "you")
            {
                if (LocalMultiBite && LastPlayerDamageTick == Tick) LastPlayerDamageCount += bite.removed;
                else
                {
                    LastPlayerDamageTick = Tick; LastPlayerDamageCount = bite.removed; LastPlayerDamagePoint = bite.point;
                    playerDamagePoints.Clear();
                }
                if (playerDamagePoints.Count < fighters.Length - 1) playerDamagePoints.Add(bite.point);
                PlayerSegmentsLostToBites += bite.removed;
            }
            if (bite.attacker == "you" || bite.defender == "you")
            {
                LastPlayerBiteTick = Tick;
                if (LocalMultiBite)
                {
                    LastPlayerWasBitten = LastPlayerDamageTick == Tick;
                    LastPlayerBiteCount = LastPlayerWasBitten ? LastPlayerDamageCount : LastPlayerAttackCount;
                }
                else
                {
                    LastPlayerBiteCount = bite.removed;
                    LastPlayerWasBitten = bite.defender == "you";
                }
            }
        }

        public void Step(byte heading, bool boost, bool playerSteered = false)
        {
            if (playerSteered && !LocalAlignedStart) throw new ArgumentException("Steering state is only supported by the aligned local variant", nameof(playerSteered));
            if (Finished) return;
            Tick++;
            if (StrengthPreview) UpdateStrengthPickupBeforeMovement();
            if (!StrengthPreview && Tick == 15 * TickRate && !eventDone) StartEvent();
            // A reward earned on the previous step must be available before
            // the next boost, even when the original allowance is exhausted.
            if (LocalBoostReserve && fighters[0].alive) boostReserve.Release(FreeBoostRemaining);
            for (int i = 0; i < fighters.Length; i++) previouslyAlive[i] = fighters[i].alive;
            for (int i = 0; i < fighters.Length; i++)
            {
                var fighter = fighters[i]; if (!fighter.alive) continue;
                if (fighter.shieldTicks > 0) fighter.shieldTicks--;
                // Actual steering is carried in v6's local tape. A user who
                // already dragged right or made a small correction consumes
                // the single chance, so a later reversal never surprises.
                if (i == 0 && LocalAlignedStart && !OpeningSteeringSeen && playerSteered)
                {
                    OpeningSteeringSeen = true;
                    if (Tick <= OpeningTurnAssistWindowTicks) OpeningTurnAssistUsed = fighter.motion.TryAlignOpeningTurn(heading, LocalCappedStart);
                }
                // The player gets a bounded allowance of actual boosted steps.
                // Time spent paused, not boosting, or at minimum length does not consume it.
                bool freeBoost = i == 0 && LocalFreeBoost && boost &&
                    fighter.motion.Length > PveFixedMotion.MinimumLength && FreeBoostRemaining > 0;
                fighter.motion.Step(i == 0 ? heading : BotHeading(i), i == 0 ? boost : botBoost[i],
                    i == 0 ? playerBonuses : new PveFixedBonuses(), freeBoost);
                if (freeBoost) { FreeBoostTicksUsed++; LastFreeBoostTick = Tick; }
            }
            if (StrengthPreview)
            {
                CollectStrengthPickup();
                DetectStrengthLoops();
                for (int i = 0; i < fighters.Length; i++) strengthInputs[i] = StrengthFor(fighters[i]);
                var headGrowth = StrengthHeadCombat.ResolveBuffered(fighters, strengthInputs, true, strengthHeadTies,
                    strengthHeadValues, strengthHeadWinners, strengthHeadAdvantages, strengthHeadGrowth);
                bool guardActive = LocalBiteGuard && fighters[0].alive && Tick > LastBiteGuardAwardTick && Tick <= BiteGuardUntilTick;
                var bites = strengthCombat.ResolveBuffered(Tick, fighters, strengthInputs, LocalStableBlocked, LocalMultiBite, guardActive ? "you" : null, BirthProtectedBiteActive);

                for (int i = 0; i < fighters.Length; i++) if (fighters[i].alive) fighters[i].motion.Grow(headGrowth[i]);
                ApplyStrengthLoops();
                var separatedHeads = StrengthHeadCombat.SeparateTiesBuffered(fighters, strengthHeadTies, bites, strengthSeparatedHeads, LocalHeadTieAfterBite);
                if (separatedHeads[0]) LastPlayerHeadTieTick = Tick;
                string blockedDefender = null;
                if (LocalStableBlocked && StableBlockedSeparation.Apply(fighters, bites, strengthCombat.AllBlockedContacts, separatedHeads, out blockedDefender, LocalMultiBite))
                    LastPlayerBlockedTick = Tick;
                var blockedContacts = strengthCombat.BlockedContacts;
                for (int contactIndex = 0; !LocalStableBlocked && contactIndex < blockedContacts.Count; contactIndex++)
                {
                    var contact = blockedContacts[contactIndex];
                    bool bit = false;
                    foreach (var bite in bites) if (bite.attacker == contact.attacker) { bit = true; break; }
                    if (bit) continue;
                    bool headSeparated = false;
                    for (int i = 0; i < fighters.Length; i++) if (fighters[i].id == contact.attacker && separatedHeads[i]) { headSeparated = true; break; }
                    if (headSeparated) continue;
                    if (contact.attacker == "you") LastPlayerBlockedTick = Tick;
                    foreach (var fighter in fighters)
                        if (fighter.alive && fighter.id == contact.attacker) { fighter.motion.SeparateFrom(contact.point, contact.tangent); break; }
                }
                if (LocalSqueezeEscape)
                {
                    if (fighters[0].squeezeEscapeTicks > 0) fighters[0].squeezeEscapeTicks--;
                    squeezeBlockedStreak = blockedDefender != null && blockedDefender == squeezeBlockedDefender
                        ? squeezeBlockedStreak + 1 : blockedDefender != null ? 1 : 0;
                    squeezeBlockedDefender = blockedDefender;
                    if (!SqueezeEscapeUsed && fighters[0].alive && squeezeBlockedStreak >= 4)
                    {
                        SqueezeEscapeUsed = true; LastSqueezeEscapeTick = Tick;
                        fighters[0].squeezeEscapeTicks = SqueezeEscapeDurationTicks;
                        for (int i = 1; i < botTimer.Length; i++) botTimer[i] = 0;
                        squeezeBlockedStreak = 0; squeezeBlockedDefender = null;
                    }
                }
                foreach (var bite in bites) RecordStrengthBite(bite);
                if (LocalBoostReserve)
                {
                    // Release earlier awards after this step's boost, before
                    // awarding this step's bite; the new award cannot fund itself.
                    boostReserve.Release(FreeBoostRemaining);
                    boostReserve.Award(Tick, LastPlayerAttackTick == Tick, LastPlayerDamageTick == Tick, fighters[0].alive);
                }
                if (LocalBiteGuard)
                {
                    if (guardActive && LastPlayerDamageTick == Tick) { BiteGuardUntilTick = -1; LastBiteGuardConsumedTick = Tick; }
                    if (fighters[0].alive && LastPlayerAttackTick == Tick && LastPlayerDamageTick != Tick &&
                        (LastBiteGuardAwardTick < 0 || Tick - LastBiteGuardAwardTick >= BiteGuardCooldownTicks))
                    { LastBiteGuardAwardTick = Tick; BiteGuardUntilTick = Tick + BiteGuardDurationTicks; }
                }
                for (int i = 0; i < fighters.Length; i++)
                    if (previouslyAlive[i] && !fighters[i].alive && fighters[i].credited)
                        AwardStrengthExperience(fighters[i].eliminatedBy, 5);
            }
            else PveFixedCombat.Resolve(fighters, combatWorkspace);
            if (!StrengthPreview && combatWorkspace.captureOwner.Length != 0)
            {
                lastCaptureTick = Tick; lastCaptureCount = combatWorkspace.captureCount; lastCaptureOwner = combatWorkspace.captureOwner;
                lastCapturePolygon.Clear(); lastCapturePolygon.AddRange(combatWorkspace.capturePolygon);
            }
            if (eventActive)
                for (int i = 0; i < fighters.Length; i++)
                    if (previouslyAlive[i] && !fighters[i].alive && fighters[i].credited)
                        for (int j = 0; j < fighters.Length; j++)
                            if (fighters[j].id == fighters[i].eliminatedBy)
                            { AwardEventElimination(fighters[j], fighters[i], EventKind, EventTarget, eventCenter); break; }
            // Attraction moves existing fruit before normal shared pickup;
            // it awards nothing until a fighter actually reaches the fruit.
            for (int i = 0; i < fruit.Count; i++)
            {
                if (LocalOpeningFruit)
                {
                    openingFruitMoved[i] = false;
                    if (Tick <= 300 && fighters[0].alive)
                    {
                        var point = fruit[i].position;
                        int dx = fighters[0].motion.X - point.x, dy = fighters[0].motion.Y - point.y;
                        long distanceSquared = (long)dx * dx + (long)dy * dy;
                        if (distanceSquared > 1250L * 1250 && distanceSquared <= (long)OpeningFruitRadius * OpeningFruitRadius)
                        {
                            int distance = PveFixedMotion.Distance(dx, dy);
                            fruit[i] = new PveFixedFruit(new CapturePoint(point.x + (int)((long)dx * OpeningFruitMove / distance),
                                point.y + (int)((long)dy * OpeningFruitMove / distance)), fruit[i].color);
                            openingFruitMoved[i] = true;
                        }
                    }
                }
                for (int j = 0; j < fighters.Length; j++)
                {
                    var fighter = fighters[j]; if (!fighter.alive) continue;
                    if (j > 0 && RecoveryPriorityTicks(i) > 0) continue;
                    int radius = 1250 * (10000 + (j == 0 ? playerBonuses.pickup : 0)) / 10000;
                    if (DistanceSquared(fighter.motion.X - fruit[i].position.x, fighter.motion.Y - fruit[i].position.y) > (long)radius * radius) continue;
                    if (LocalOpeningFruit) openingFruitMoved[i] = false;
                    if (StrengthPreview && j == 0)
                    {
                        if (LastPlayerFruitTick != Tick) lastPlayerFruitPoints.Clear();
                        LastPlayerFruitTick = Tick; LastPlayerFruitPoint = fruit[i].position;
                        if (lastPlayerFruitPoints.Count == 3) lastPlayerFruitPoints.RemoveAt(0);
                        lastPlayerFruitPoints.Add(LastPlayerFruitPoint);
                    }
                    fighter.motion.Grow(1);
                    if (StrengthPreview) AwardStrengthExperience(fighter.id, 1);
                    if (IsRecoveryFruit(i))
                    {
                        recoveryFruit[i] = false;
                        if (j == 0) RecoverySupplyCollectedByPlayer++; else RecoverySupplyCollectedByOpponents++;
                    }
                    fruit[i] = NewFruit(); break;
                }
            }
            UpdateEvent();
            int living = 0, best = -1; bool tied = false;
            for (int i = 0; i < fighters.Length; i++)
            {
                if (!fighters[i].alive) continue;
                living++;
                if (best < 0 || fighters[i].motion.Length > fighters[best].motion.Length ||
                    (fighters[i].motion.Length == fighters[best].motion.Length && fighters[i].kills > fighters[best].kills)) { best = i; tied = false; }
                else if (fighters[i].motion.Length == fighters[best].motion.Length && fighters[i].kills == fighters[best].kills) tied = true;
            }
            if (!fighters[0].alive || living <= 1 || Tick >= maxTicks)
            { Finished = true; Winner = best >= 0 && !tied ? fighters[best].id : ""; if (eventActive) EndEvent(); }
            if (!Finished) PlaceRecoverySupply();
        }
    }

    // Non-cryptographic terminal diagnostic for the local, no-reward strength
    // experiment. This is not an integrity proof or a complete simulation hash.
    public static class StrengthStateDigest
    {
        public static bool Matches(PveFixedWorld world, string digest) => !string.IsNullOrEmpty(digest) && world != null &&
            world.StrengthPreview && world.Finished && string.Equals(digest, Compute(world), StringComparison.Ordinal);
        // A separate diagnostic adds the existing hidden-state replay vector;
        // s1 is unchanged so previously issued receipts remain readable. The
        // v16 s2 fixture pins this vector: future changes need a new version.
        public static string ComputeV2(PveFixedWorld world)
        {
            string visible = Compute(world);
            ulong hash = 14695981039346656037UL;
            void Add(int value)
            {
                unchecked { for (int i = 0; i < 4; i++) { hash ^= (byte)(value >> (i * 8)); hash *= 1099511628211UL; } }
            }
            foreach (char c in visible) Add(c);
            world.AppendReplayDiagnostics(Add);
            return "s2-" + hash.ToString("x16");
        }
        public static bool MatchesV2(PveFixedWorld world, string digest) => !string.IsNullOrEmpty(digest) && world != null &&
            world.StrengthPreview && world.Finished && string.Equals(digest, ComputeV2(world), StringComparison.Ordinal);
        public static string Compute(PveFixedWorld world)
        {
            if (world == null || !world.StrengthPreview || !world.Finished) throw new ArgumentException("Expected a completed strength preview");
            ulong hash = 14695981039346656037UL;
            void AddInt(int value)
            {
                unchecked { for (int i = 0; i < 4; i++) { hash ^= (byte)(value >> (i * 8)); hash *= 1099511628211UL; } }
            }
            void AddString(string value)
            {
                if (value == null) { AddInt(-1); return; }
                AddInt(value.Length); foreach (char c in value) AddInt(c);
            }
            // Preserve every existing s1 receipt; only the new offline opening
            // is domain-separated from earlier local and server variants.
            if (world.LocalAlignedOpeningProtection) { AddString(PveFixedRecording.LocalStrengthAlignedOpeningProtectionRules); AddInt(world.LocalGrowthLevel); }
            else if (world.LocalBoostReserve) { AddString(PveFixedRecording.LocalStrengthBoostReserveRules); AddInt(world.LocalGrowthLevel); AddInt(world.BoostReserveGranted); AddInt(world.BoostReserveBanked); AddInt(world.LastBoostReserveAwardTick); }
            else if (world.LocalProtectedBite) { AddString(PveFixedRecording.LocalStrengthProtectedBiteRules); AddInt(world.LocalGrowthLevel); }
            else if (world.LocalMultiOpening && world.LocalGrowthLevel > 0) { AddString(PveFixedRecording.LocalStrengthMultiGrowthRules); AddInt(world.LocalGrowthLevel); }
            else if (world.LocalMultiOpening) AddString(PveFixedRecording.LocalStrengthMultiOpeningRules);
            else if (world.LocalGrowthLevel > 0) { AddString(PveFixedRecording.LocalStrengthGrowthRules); AddInt(world.LocalGrowthLevel); }
            else if (world.LocalOpportunitySpawn) AddString(PveFixedRecording.LocalStrengthOpportunityRules);
            else if (world.LocalBiteGuard) AddString(PveFixedRecording.LocalStrengthBiteGuardRules);
            else if (world.LocalOpeningFruit) AddString(PveFixedRecording.LocalStrengthOpeningFruitRules);
            else if (world.LocalOpeningDefense) AddString(PveFixedRecording.LocalStrengthOpeningDefenseRules);
            else if (world.LocalFreeBoost) AddString(PveFixedRecording.LocalStrengthFreeBoostRules);
            else if (world.LocalOpeningBoost) AddString(PveFixedRecording.LocalStrengthOpeningBoostRules);
            else if (world.LocalHeadTieAfterBite) AddString(PveFixedRecording.LocalStrengthHeadTieRules);
            else if (world.LocalMultiBite) AddString(PveFixedRecording.LocalStrengthMultiBiteRules);
            else if (world.LocalSqueezeEscape) AddString(PveFixedRecording.LocalStrengthSqueezeEscapeRules);
            else if (world.LocalRecoveryPriority) AddString(PveFixedRecording.LocalStrengthRecoveryPriorityRules);
            else if (world.LocalStableBlocked) AddString(PveFixedRecording.LocalStrengthStableBlockedRules);
            else if (world.LocalCappedStart) AddString(PveFixedRecording.LocalStrengthCappedStartRules);
            else if (world.LocalAlignedStart) AddString(PveFixedRecording.LocalStrengthAlignedStartRules);
            else if (world.LocalSafeRecovery) AddString(PveFixedRecording.LocalStrengthSafeRecoveryRules);
            else if (world.LocalRecoverySupply) AddString(PveFixedRecording.LocalStrengthRecoveryRules);
            else if (world.LocalOpeningEncounter) AddString(PveFixedRecording.LocalStrengthEncounterRules);
            else if (world.LocalOpeningFood) AddString(PveFixedRecording.LocalStrengthOpeningRules);
            AddInt(world.Tick); AddString(world.Winner); AddInt(world.StrengthBasePower); AddInt(world.StrengthHardness);
            if (world.LocalRecoverySupply)
            {
                AddInt(world.RecoverySuppliesUsed); AddInt(world.LastRecoverySupplyTick); AddInt(world.NextRecoverySupplyTick);
                AddInt(world.RecoverySupplyCollectedByPlayer); AddInt(world.RecoverySupplyCollectedByOpponents);
                for (int i = 0; i < world.Fruit.Count; i++) AddInt(world.IsRecoveryFruit(i) ? 1 : 0);
            }
            if (world.LocalRecoveryPriority) for (int i = 0; i < world.Fruit.Count; i++) AddInt(world.RecoveryPriorityTicks(i));
            if (world.LocalSqueezeEscape) { AddInt(world.SqueezeEscapeUsed ? 1 : 0); AddInt(world.LastSqueezeEscapeTick); AddInt(world.SqueezeEscapeTicks); }
            if (world.LocalAlignedStart) { AddInt(world.OpeningSteeringSeen ? 1 : 0); AddInt(world.OpeningTurnAssistUsed ? 1 : 0); }
            if (world.LocalFreeBoost) { AddInt(world.FreeBoostTicksUsed); AddInt(world.LastFreeBoostTick); }
            AddInt(world.StrengthPickupVisible ? 1 : 0); AddInt(world.StrengthPickupPosition.x); AddInt(world.StrengthPickupPosition.y);
            AddInt(world.LastPlayerAttackTick); AddInt(world.LastPlayerAttackCount); AddInt(world.LastPlayerDamageTick); AddInt(world.LastPlayerDamageCount);
            AddInt(world.LastPlayerBlockedTick); AddInt(world.LastPlayerHeadTieTick);
            foreach (var fighter in world.Fighters)
            {
                AddString(fighter.id); AddInt(fighter.alive ? 1 : 0); AddInt(fighter.shieldTicks); AddInt(fighter.kills);
                AddString(fighter.eliminatedBy); AddString(fighter.eliminationReason); AddInt(fighter.motion.Angle);
                AddInt(fighter.motion.Length); AddInt(fighter.motion.ReboundTicks); AddInt(fighter.motion.ReboundCooldown);
                AddInt(fighter.motion.Boosting ? 1 : 0); AddInt(world.StrengthBuffTicks(fighter.id)); AddInt(world.StrengthLoopTicks(fighter.id));
                bool hasLevel = world.TryGetStrengthLevelProgress(fighter.id, out int level, out int xp, out int required);
                AddInt(hasLevel ? 1 : 0); AddInt(level); AddInt(xp); AddInt(required);
                bool hasPower = world.TryGetStrength(fighter.id, out var power, out int tail);
                AddInt(hasPower ? 1 : 0); AddInt(power.attack); AddInt(power.defense); AddInt(tail);
                foreach (var part in fighter.motion.Segments) { AddInt(part.x); AddInt(part.y); }
            }
            foreach (var fruit in world.Fruit) { AddInt(fruit.position.x); AddInt(fruit.position.y); AddInt(fruit.color); }
            return "s1-" + hash.ToString("x16");
        }
    }

    // Match summaries report only actual body bites, not boost consumption.
    public static class StrengthMatchSummary
    {
        public static string Text(PveFixedWorld world)
        {
            if (world == null || !world.StrengthPreview || !world.Finished) return "";
            return "吃到 " + world.PlayerSegmentsEaten + " 节 · 被吃 " + world.PlayerSegmentsLostToBites + " 节";
        }

        // Offer one concrete next step after an unsuccessful practice. A real
        // head defeat takes precedence over the generic no-bite suggestion.
        public static string Coaching(PveFixedWorld world, bool won)
        {
            if (world == null || !world.StrengthPreview || !world.Finished || won) return "";
            var player = world.Fighters[0];
            if (!player.alive && player.eliminationReason == "strength_head") return "下局试试：避开正面，寻找尾巴";
            if (world.PlayerSegmentsEaten != 0) return "";
            return "下局试试：留意金点，从尾部接近";
        }
    }

    // Display the actual local, time-limited attack/defence modifier.
    // The countdown advances only with simulation ticks and does not imply a shield.
    public static class OpeningBoostNotice
    {
        public static string Text(PveFixedWorld world)
        {
            if (world == null || !world.LocalOpeningBoost || world.Finished || !world.Fighters[0].alive) return "";
            int remaining = world.OpeningBoostRemaining;
            if (world.LocalOpeningFruit && remaining > 0)
                return (world.Tick > 240 ? "吸果 · 防御渐弱 " : "吸果 · 攻防强化 ") +
                    ((remaining + PveFixedWorld.TickRate - 1) / PveFixedWorld.TickRate) + "秒";
            if (world.LocalOpeningFruit && remaining == 0 && world.Tick <= 320)
                return "吸果与强化已结束";
            if (world.LocalOpeningDefense && remaining > 0 && world.Tick > 240)
                return "防御逐渐降低 " + ((remaining + PveFixedWorld.TickRate - 1) / PveFixedWorld.TickRate) + "秒";
            if (remaining > 0) return remaining <= PveFixedWorld.TickRate
                ? "攻防强化 最后1秒" : "攻防强化 " + ((remaining + PveFixedWorld.TickRate - 1) / PveFixedWorld.TickRate) + "秒";
            return world.Tick <= 320 ? "攻防强化已结束" : "";
        }
    }

    public static class RecoverySupplyNotice
    {
        public static string Text(PveFixedWorld world, int tick, bool suspended)
        {
            if (world == null || !world.LocalRecoverySupply || world.Finished || suspended || world.LastRecoverySupplyTick < 0 ||
                tick < world.LastRecoverySupplyTick || tick - world.LastRecoverySupplyTick >= 4 * PveFixedWorld.TickRate) return "";
            int priority = 0; bool hasFruit = false;
            for (int i = 0; i < world.Fruit.Count; i++)
            {
                hasFruit |= world.IsRecoveryFruit(i);
                priority = Math.Max(priority, world.RecoveryPriorityTicks(i));
            }
            if (priority > 0) return "回追补给 · 部分亮圈你优先吃 " + ((priority + PveFixedWorld.TickRate - 1) / PveFixedWorld.TickRate) + " 秒";
            if (hasFruit) return "回追补给 " + world.RecoverySuppliesUsed + "/" + PveFixedWorld.RecoverySupplyLimit + " · 吃亮圈果实";
            return "";
        }
    }

    // Keep the pickup announcement visible alongside an active loop buff.
    // The pickup and both buffs are independent, so none implies the others.
    public static class StrengthPowerNotice
    {
        public static string Text(int energyTicks, int loopTicks, bool pending, int pendingSeconds, bool visible)
        {
            string text = energyTicks > 0 ? "能量 +12% " + (1 + (energyTicks - 1) / PveFixedWorld.TickRate) + "秒" : "";
            if (loopTicks > 0) text += (text.Length > 0 ? " · " : "") + "围猎 +10% " + (1 + (loopTicks - 1) / PveFixedWorld.TickRate) + "秒";
            if (pending) text += (text.Length > 0 ? "\n" : "") + "能量 " + pendingSeconds + "秒后出现";
            else if (visible) text += (text.Length > 0 ? "\n" : "") + "能量出现 · 拾取后攻防强化";
            return text;
        }
    }

    // Describe actual boosting and the minimum-length restriction; a touch
    // request alone is not proof that the snake accelerated.
    public static class StrengthBoostNotice
    {
        // The allowance counts actual boost use, not elapsed match time.
        public static string Available(PveFixedWorld world)
        {
            if (world == null || !world.StrengthPreview || !world.LocalFreeBoost || world.Finished || world.FreeBoostRemaining <= 0) return "";
            string text = "免耗加速剩 " + ((world.FreeBoostRemaining + PveFixedWorld.TickRate - 1) / PveFixedWorld.TickRate) + " 秒";
            if (world.LocalBoostReserve && world.BoostReserveBanked > 0)
                text = "免耗 " + ((world.FreeBoostRemaining + PveFixedWorld.TickRate - 1) / PveFixedWorld.TickRate) + " 秒 · 储备";
            return text;
        }

        public static string Text(PveFixedWorld world, ArenaState state, string playerId, bool requested, bool suspended)
        {
            if (world == null || !world.StrengthPreview || state == null || state.phase != "running" ||
                suspended || !requested || string.IsNullOrEmpty(playerId)) return "";
            var player = state.snakes.Find(s => s.id == playerId);
            if (player == null || !player.alive) return "";
            if (world.LocalFreeBoost && player.boosting && world.LastFreeBoostTick >= 0)
            {
                if (world.LastFreeBoostTick == state.tick)
                    return world.FreeBoostRemaining > 0
                        ? "免耗加速 · 剩余 " + ((world.FreeBoostRemaining + PveFixedWorld.TickRate - 1) / PveFixedWorld.TickRate) + " 秒"
                        : "免耗加速已用完";
                if (world.FreeBoostRemaining == 0 && state.tick - world.LastFreeBoostTick < PveFixedWorld.TickRate)
                    return "免耗已用完 · 加速会消耗身体";
            }
            if (player.boosting || player.segments.Count != PveFixedMotion.MinimumLength) return "";
            return "身体太短无法加速 · 吃果实恢复";
        }
    }

    // The most recent resolved contact takes precedence; simultaneous attacks
    // and losses are both shown regardless of the order of combat outcomes.
    public static class StrengthContactNotice
    {
        public static string Text(PveFixedWorld world, int tick, out bool warning)
        {
            warning = false;
            if (world == null || !world.StrengthPreview || tick < 0) return "";
            int Recent(int at) => at >= 0 && at <= tick && tick - at < 20 ? at : -1;
            int attack = Recent(world.LastPlayerAttackTick), damage = Recent(world.LastPlayerDamageTick);
            int blocked = Recent(world.LastPlayerBlockedTick), tie = Recent(world.LastPlayerHeadTieTick);
            int latest = Math.Max(Math.Max(attack, damage), Math.Max(blocked, tie));
            if (latest < 0) return "";
            // A head tie can resolve on the same step as a body bite or
            // blocked body contact. Mention both only for the actual tie tick.
            string headTie = tie == latest ? " · 正面弹开" : "";
            if (world.LocalBiteGuard && damage == latest && world.LastBiteGuardConsumedTick == latest)
            {
                warning = true;
                string result = attack == latest ? "互吃 +" + world.LastPlayerAttackCount + "/-" + world.LastPlayerDamageCount
                    : "失 " + world.LastPlayerDamageCount + " 节";
                return "护尾生效 · " + result + (blocked == latest ? " · 遇强弹开" : "") + headTie;
            }
            if (world.LocalStableBlocked && attack == latest && blocked == latest)
            {
                warning = true;
                return (damage == latest
                    ? "互吃 +" + world.LastPlayerAttackCount + "/-" + world.LastPlayerDamageCount + (tie == latest ? " · 遇强弹开" : " · 弹开")
                    : "吃 " + world.LastPlayerAttackCount + " 节 · 遇强弹开") + headTie;
            }
            if (world.LocalStableBlocked && damage == latest && blocked == latest)
            { warning = true; return "身体被吃 " + world.LastPlayerDamageCount + " 节 · 遇强弹开" + headTie; }
            if (damage == latest && attack == latest)
            { warning = true; return "互相吞食 · 吃 " + world.LastPlayerAttackCount + " 节 / 失 " + world.LastPlayerDamageCount + " 节" + headTie; }
            if (damage == latest) { warning = true; return "身体被吃掉 " + world.LastPlayerDamageCount + " 节" + headTie; }
            if (attack == latest) return "吃掉身体 " + world.LastPlayerAttackCount + " 节" + (tie == latest ? headTie : "！");
            warning = true;
            if (blocked == latest && world.LocalSqueezeEscape && world.SqueezeEscapeTicks > 0)
                return "遇强弹开 · 脱困保护中" + headTie;
            return blocked == latest ? "强度不足 · 试试更弱的部位" + headTie : "势均力敌 · 双方弹开";
        }
    }
}
