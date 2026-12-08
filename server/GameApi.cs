using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using SnakeClub.Core;

// JSON remains available for local compatibility. SQLite transactions are
// opt-in for a single-node deployment; TLS and operational setup remain external.
sealed class GameApi
{
    private readonly object gate = new();
    private readonly string path;
    private readonly byte[] secret;
    private readonly bool production;
    private GameData data;
    private readonly GameStore? store;
    private SqliteConnection? activeConnection;
    private SqliteTransaction? activeTransaction;
    private static readonly JsonSerializerOptions Json = new() { IncludeFields = true, PropertyNameCaseInsensitive = true };
    private static readonly TimeSpan China = TimeSpan.FromHours(8);
    private static readonly HttpClient Http = new();

    // A missing or unrecognised value must never disable production safeguards.
    internal static bool IsProductionEnvironment()
    {
        string? value = Environment.GetEnvironmentVariable("SNAKE_ENV");
        if (string.Equals(value, "development", StringComparison.OrdinalIgnoreCase)) return false;
        if (string.Equals(value, "production", StringComparison.OrdinalIgnoreCase)) return true;
        throw new InvalidOperationException("SNAKE_ENV must be development or production, without surrounding whitespace.");
    }

    private GameApi(string root)
    {
        path = Environment.GetEnvironmentVariable("SNAKE_DATA_FILE") ?? Path.Combine(root, "data", "v0.0.3.json");
        string? key = Environment.GetEnvironmentVariable("SNAKE_SESSION_KEY");
        string? database = Environment.GetEnvironmentVariable("SNAKE_SQLITE_FILE");
        production = IsProductionEnvironment();
        if (production && (string.IsNullOrWhiteSpace(database) || string.IsNullOrWhiteSpace(key) || key.Length < 32))
            throw new InvalidOperationException("Production requires SNAKE_SQLITE_FILE and a stable SNAKE_SESSION_KEY of at least 32 characters.");
        if (production && (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SNAKE_DOUYIN_APPID")) ||
                           string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SNAKE_DOUYIN_SECRET"))))
            throw new InvalidOperationException("Production requires SNAKE_DOUYIN_APPID and SNAKE_DOUYIN_SECRET for account login.");
        if (production && (Environment.GetEnvironmentVariable("SNAKE_DEV_AUTH") == "1" || Environment.GetEnvironmentVariable("SNAKE_DEV_ADS") == "1"))
            throw new InvalidOperationException("Development authentication and ad simulation cannot be enabled in production.");
        secret = string.IsNullOrEmpty(key) ? RandomNumberGenerator.GetBytes(32) : SHA256.HashData(Encoding.UTF8.GetBytes(key));
        store = string.IsNullOrWhiteSpace(database) ? null : new GameStore(database, path, Json);
        data = store == null && File.Exists(path) ? JsonSerializer.Deserialize<GameData>(File.ReadAllText(path), Json) ?? new GameData() : new GameData();
    }

    public static void Map(WebApplication app, string root)
    {
        var service = new GameApi(root);
        app.MapPost("/api/v3/auth/dev", (HttpContext context, AuthRequest request) => service.DevLogin(context, request));
        app.MapPost("/api/v3/auth/douyin", (HttpContext context, AuthRequest request) => service.DouyinLogin(context, request));
        app.MapGet("/api/v3/bootstrap", (HttpContext context) => service.WithPlayer(context, (profile, now) =>
            Results.Json(new { ok = true, profile, date = Day(now), seed = Seed(Day(now)), serverTime = now.ToUnixTimeMilliseconds(), adEnabled = Environment.GetEnvironmentVariable("SNAKE_DEV_ADS") == "1" })));
        app.MapPost("/api/v3/talent/allocate", (HttpContext context, IndexRequest request) => service.WithPlayer(context, (p, now) =>
            Progression.Allocate(p, request.index) ? Results.Json(new { ok = true, profile = p }) : Fail("天赋点不足或该天赋已满级")));
        app.MapPost("/api/v3/talent/recommend", (HttpContext context) => service.WithPlayer(context, (p, now) =>
            Progression.AllocateRecommended(p) > 0 ? Results.Json(new { ok = true, profile = p }) : Fail("没有可分配的天赋点")));
        app.MapPost("/api/v3/talent/reset", (HttpContext context) => service.WithPlayer(context, (p, now) => { p.talents = new int[9]; return Results.Json(new { ok = true, profile = p }); }));
        app.MapPost("/api/v3/skin/buy", (HttpContext context, IndexRequest request) => service.WithPlayer(context, (p, now) => !SupportsSkin(context, request.index) ? UpgradeRequired() : service.BuySkin(p, request.index)));
        app.MapPost("/api/v3/skin/equip", (HttpContext context, IndexRequest request) => service.WithPlayer(context, (p, now) => !SupportsSkin(context, request.index) ? UpgradeRequired() : EquipSkin(p, request.index)));
        app.MapPost("/api/v3/expedition/start", (HttpContext context, IndexRequest request) => service.WithPlayer(context, (p, now) => StartExpedition(p, request.index, now)));
        app.MapPost("/api/v3/expedition/claim", (HttpContext context, IdRequest request) => service.WithPlayer(context, (p, now) => service.ClaimExpedition(p, request.id, now), rewardId: request.id));
        // Experimental diagnostics are absent from production and never issue rewards.
        if (!service.production && Environment.GetEnvironmentVariable("SNAKE_FIXED_PVE_EVAL") == "1")
        {
            app.MapPost("/api/v3/internal/fixed-pve/start", (HttpContext context) =>
                IsLocal(context) ? service.WithPlayer(context, (p, now) => service.StartRun(p, now, "fixed-eval", FixedPveEvalRules)) : Fail("仅限本机测试", 403));
            app.MapPost("/api/v3/internal/fixed-pve/verify", (HttpContext context, FixedPveEvalRequest request) =>
                IsLocal(context) ? service.WithPlayer(context, (p, now) => service.VerifyFixedPve(p, request, now), request.runId) : Fail("仅限本机测试", 403));
        }
        // Separate, mutable strength prototype; unavailable in production and
        // only reachable over loopback when explicitly enabled.
        if (!service.production && Environment.GetEnvironmentVariable("SNAKE_STRENGTH_EVAL") == "1")
        {
            app.MapPost("/api/v3/internal/strength-pve/start", (HttpContext context) =>
                IsLocal(context) ? service.WithPlayer(context, (p, now) => service.StartRun(p, now, "strength-eval", StrengthPveEvalRules)) : Fail("仅限本机测试", 403));
            app.MapPost("/api/v3/internal/strength-pve/verify", (HttpContext context, FixedPveEvalRequest request) =>
                IsLocal(context) ? service.WithPlayer(context, (p, now) => service.VerifyStrengthPve(p, request, now), request.runId) : Fail("仅限本机测试", 403));
        }
        // v13 local candidate: diagnostic only. The direct peer must be
        // loopback; a public reverse proxy still needs to block these paths.
        if (!service.production && Environment.GetEnvironmentVariable("SNAKE_LOCAL_STRENGTH_EVAL") == "1")
        {
            app.MapPost("/api/v3/internal/local-strength-pve/start", (HttpContext context) =>
                IsLocal(context) ? service.WithPlayer(context, (p, now) => service.StartRun(p, now, "strength-local-eval", PveFixedRecording.LocalStrengthOpeningBoostRules), preserveProfile: true) : Fail("仅限本机测试", 403));
            app.MapPost("/api/v3/internal/local-strength-pve/verify", (HttpContext context, FixedPveEvalRequest request) =>
                IsLocal(context) ? service.WithPlayer(context, (p, now) => service.VerifyLocalStrengthPve(p, request, now), request.runId, preserveProfile: true) : Fail("仅限本机测试", 403));
            app.MapPost("/api/v3/internal/local-strength-pve/v16/start", (HttpContext context) =>
                IsLocal(context) ? service.WithPlayer(context, (p, now) => service.StartRun(p, now, "strength-local-eval", PveFixedRecording.LocalStrengthOpeningFruitRules), preserveProfile: true) : Fail("仅限本机测试", 403));
            app.MapPost("/api/v3/internal/local-strength-pve/v16/verify", (HttpContext context, FixedPveEvalRequest request) =>
                IsLocal(context) ? service.WithPlayer(context, (p, now) => service.VerifyLocalStrengthPve(p, request, now, PveFixedRecording.LocalStrengthOpeningFruitRules), request.runId, preserveProfile: true) : Fail("仅限本机测试", 403));
            app.MapPost("/api/v3/internal/local-strength-pve/v17/start", (HttpContext context) =>
                IsLocal(context) ? service.WithPlayer(context, (p, now) => service.StartRun(p, now, "strength-local-eval", PveFixedRecording.LocalStrengthBiteGuardRules), preserveProfile: true) : Fail("仅限本机测试", 403));
            app.MapPost("/api/v3/internal/local-strength-pve/v17/verify", (HttpContext context, FixedPveEvalRequest request) =>
                IsLocal(context) ? service.WithPlayer(context, (p, now) => service.VerifyLocalStrengthPve(p, request, now, PveFixedRecording.LocalStrengthBiteGuardRules), request.runId, preserveProfile: true) : Fail("仅限本机测试", 403));
            app.MapPost("/api/v3/internal/local-strength-pve/growth/start", (HttpContext context) =>
                IsLocal(context) ? service.WithPlayer(context, (p, now) => service.StartRun(p, now, "strength-growth-eval", PveFixedRecording.LocalStrengthProtectedBiteRules), preserveProfile: true) : Fail("仅限本机测试", 403));
            app.MapPost("/api/v3/internal/local-strength-pve/growth/verify", (HttpContext context, FixedPveEvalRequest request) =>
                IsLocal(context) ? service.WithPlayer(context, (p, now) => service.VerifyLocalStrengthPve(p, request, now, PveFixedRecording.LocalStrengthProtectedBiteRules), request.runId, preserveProfile: true) : Fail("仅限本机测试", 403));
        }
        app.MapPost("/api/v3/match/start", (HttpContext context) => service.WithPlayer(context, (p, now) => service.StartRun(p, now, "pve"), includeTrialRun: true));
        app.MapPost("/api/v3/match/finish", (HttpContext context, MatchRequest request) => service.WithPlayer(context, (p, now) => service.FinishPve(p, request, now), request.runId));
        app.MapPost("/api/v3/challenge/start", (HttpContext context) =>
        {
            string? rules = RequestedDailyRules(context);
            return rules == null ? Fail("挑战规则不存在") : service.WithPlayer(context, (p, now) => service.StartRun(p, now, "daily", rules));
        });
        app.MapPost("/api/v3/challenge/submit", (HttpContext context, ChallengeRequest request) => service.WithPlayer(context, (p, now) => service.SubmitChallenge(p, request, now), request.runId));
        app.MapPost("/api/v3/challenge/share", (HttpContext context, IdRequest request) => service.WithPlayer(context, (p, now) => service.CreateFriendChallenge(p, request.id, now), request.id));
        app.MapGet("/api/v3/challenge/shared", (HttpContext context) => service.WithPlayer(context, (p, now) => service.ResolveFriendChallenge(context.Request.Query["token"].ToString(), now)));
        app.MapGet("/api/v3/challenge/leaderboard", (HttpContext context) =>
        {
            string? rules = RequestedDailyRules(context);
            return rules == null ? Fail("挑战规则不存在") : service.WithPlayer(context, (p, now) => service.Leaderboard(p, Day(now), rules, now.ToUnixTimeMilliseconds()));
        });
        app.MapPost("/api/v3/ad/prepare", (HttpContext context, AdRequest request) => service.WithPlayer(context, (p, now) => request.kind == "trial" && !SupportsSkin(context, request.index) ? UpgradeRequired() : service.PrepareAd(p, request, now), rewardId: request.sourceId));
        app.MapPost("/api/v3/ad/complete", (HttpContext context, IdRequest request) => service.WithPlayer(context, (p, now) => service.CompleteAdForClient(context, p, request.id, now), adId: request.id));
    }

    // Missing or unknown capability means the pre-Tidal catalogue. Treat the
    // header as compatibility metadata, never as authorization.
    private const int LegacyCatalogSize = 24;
    private static bool SupportsExtendedCatalog(HttpContext context) => context.Request.Headers["X-Snake-Catalog"] == "2";
    private static bool SupportsSkin(HttpContext context, int index) => index < LegacyCatalogSize ||
        (index == LegacyCatalogSize && SupportsExtendedCatalog(context)) ||
        (index == SkinCatalog.JadeSerpentIndex && SupportsExtendedCatalog(context) && context.Request.Headers["X-Snake-Serpent"] == "1");
    private static bool SupportsProfile(HttpContext context, PlayerProgress p, DateTimeOffset now) =>
        SupportsSkin(context, p.selectedSkin) && (p.dailyKey != Day(now) || SupportsSkin(context, p.trialSkin)) &&
        (p.ownedSkins == null || p.ownedSkins.All(index => SupportsSkin(context, index)));
    private static IResult UpgradeRequired() => Fail("账号包含新版角色，请更新游戏后继续", 426);

    private const string FixedPveEvalRules = PveFixedRecording.ExperimentalRules;
    // Dev identifier only: prototype semantics may change, never use for rewards.
    private const string StrengthPveEvalRules = PveFixedRecording.ExperimentalStrengthRules;
    private static bool IsLocal(HttpContext context) => context.Connection.RemoteIpAddress != null && IPAddress.IsLoopback(context.Connection.RemoteIpAddress);

    private IResult DevLogin(HttpContext context, AuthRequest request)
    {
        if (Environment.GetEnvironmentVariable("SNAKE_DEV_AUTH") != "1" || context.Connection.RemoteIpAddress == null || !IPAddress.IsLoopback(context.Connection.RemoteIpAddress)) return Fail("本地开发登录未启用", 403);
        if (string.IsNullOrWhiteSpace(request.deviceId) || request.deviceId.Length > 100) return Fail("设备标识无效");
        return Login(context, "dev:" + request.deviceId);
    }

    private async Task<IResult> DouyinLogin(HttpContext context, AuthRequest request)
    {
        string? appId = Environment.GetEnvironmentVariable("SNAKE_DOUYIN_APPID");
        string? appSecret = Environment.GetEnvironmentVariable("SNAKE_DOUYIN_SECRET");
        var result = await new DouyinSessionExchange(Http).Exchange(appId ?? "", appSecret ?? "", request.code, request.anonymousCode, context.RequestAborted);
        // A disconnected client cannot receive a session. Do not create or
        // update an account if the upstream response raced with disconnect.
        if (context.RequestAborted.IsCancellationRequested) return Results.Empty;
        if (result.Status != 200) return Fail(result.Error, result.Status);
        if (result.IsAnonymous) return Fail("登录抖音后可同步进度，未登录可离线试玩", 401);
        string identity = "douyin:" + appId + ":" + result.OpenId;
        // A device-scoped anonymous identifier cannot authorize merging or
        // accessing another registered account on a shared phone.
        return Login(context, identity, requireExactIdentity: true);
    }

    private IResult Login(HttpContext context, string identity, bool requireExactIdentity = false)
    {
        string identityId = IdentityId(identity);
        var now = DateTimeOffset.UtcNow;
        return Transact(null, new[] { identityId }, now, () =>
        {
            string id = data.identityLinks.TryGetValue(identityId, out var linked) ? linked : identityId;
            // Earlier builds could map several registered identities to the
            // same device-scoped guest. Do not silently expose or overwrite
            // those existing records until their ownership can be resolved.
            if (requireExactIdentity && (id != identityId || HasAlias(id))) return Fail("历史账号关联需要核验，暂无法同步进度", 409);
            if (data.players.TryGetValue(id, out var existing) && !SupportsProfile(context, existing, now)) return UpgradeRequired();
            data.identityLinks[identityId] = id;
            if (!data.players.TryGetValue(id, out var profile))
            {
                profile = new PlayerProgress { playerId = id, displayName = "玩家" + id[..4] };
                data.players[id] = profile;
            }
            ResetDay(profile, now);
            profile.revision++;
            long expiry = now.AddDays(7).ToUnixTimeSeconds();
            return Results.Json(new { ok = true, session = Sign(id + ":" + expiry), profile, serverTime = now.ToUnixTimeMilliseconds() });
        });
    }

    private static string IdentityId(string identity) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity))).ToLowerInvariant()[..24];

    private bool HasAlias(string playerId) => data.identityLinks.Any(entry => entry.Value == playerId && entry.Key != playerId);

    private IResult WithPlayer(HttpContext context, Func<PlayerProgress, DateTimeOffset, IResult> action, string? receiptRunId = null, bool preserveProfile = false, string? rewardId = null, string? adId = null, bool includeTrialRun = false)
    {
        string header = context.Request.Headers.Authorization.ToString();
        string? payload = header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? Verify(header[7..]) : null;
        var parts = payload?.Split(':');
        if (parts == null || parts.Length != 2 || !long.TryParse(parts[1], out var expiry) || expiry < DateTimeOffset.UtcNow.ToUnixTimeSeconds()) return Fail("登录已过期，请重新登录", 401);
        var now = DateTimeOffset.UtcNow;
        return Transact(parts[0], null, now, () =>
        {
            if (!data.players.TryGetValue(parts[0], out var profile)) return Fail("账号不存在", 401);
            if (HasAlias(parts[0])) return Fail("历史账号关联需要核验，暂无法同步进度", 409);
            if (!SupportsProfile(context, profile, now)) return UpgradeRequired();
            if (!preserveProfile)
            {
                if (profile.completedMatches == 0 && profile.tutorialComplete) profile.completedMatches = Math.Max(1, profile.dailyMatches);
                ResetDay(profile, now);
                profile.revision++;
            }
            return action(profile, now);
        }, receiptRunId, rewardId, adId, includeTrialRun);
    }

    private IResult Transact(string? playerId, string?[]? identities, DateTimeOffset now, Func<IResult> action, string? receiptRunId = null, string? rewardId = null, string? adId = null, bool includeTrialRun = false)
    {
        lock (gate)
        {
            if (store == null)
            {
                var result = action();
                Save();
                return result;
            }
            using var connection = store.Open();
            using var transaction = connection.BeginTransaction(deferred: false);
            try
            {
                activeConnection = connection; activeTransaction = transaction;
                data = playerId == null ? store.LoadLogin(connection, transaction, identities ?? Array.Empty<string?>())
                    : store.LoadPlayerState(connection, transaction, playerId, Day(now), now.ToUnixTimeMilliseconds(), receiptRunId, rewardId, adId, includeTrialRun);
                var result = action();
                store.Save(connection, transaction, data);
                transaction.Commit();
                return result;
            }
            finally { activeConnection = null; activeTransaction = null; }
        }
    }

    private IResult BuySkin(PlayerProgress p, int index)
    {
        if (index <= 0 || !SkinCatalog.IsOwnedSkin(index)) return Fail("皮肤不存在");
        if (p.ownedSkins.Contains(index)) return Results.Json(new { ok = true, profile = p });
        if (p.coins < Progression.SkinPrices[index]) return Fail("金币不足");
        p.coins -= Progression.SkinPrices[index]; p.ownedSkins.Add(index);
        return Results.Json(new { ok = true, profile = p });
    }

    private static IResult EquipSkin(PlayerProgress p, int index)
    {
        if (!p.ownedSkins.Contains(index)) return Fail("尚未拥有这款皮肤");
        p.selectedSkin = index; return Results.Json(new { ok = true, profile = p });
    }

    private static IResult StartExpedition(PlayerProgress p, int cave, DateTimeOffset now)
    {
        if (cave < 0 || cave >= Progression.CaveMinutes.Length) return Fail("洞穴不存在");
        if (p.expedition != null && !p.expedition.claimed) return Fail("当前探洞尚未领取");
        p.expedition = new ExpeditionState { id = Guid.NewGuid().ToString("N"), cave = cave, durationMinutes = Progression.CaveMinutes[cave], startedAt = now.ToUnixTimeMilliseconds(), bonusPercent = Progression.CaveBonusPercent(p) };
        return Results.Json(new { ok = true, profile = p, serverTime = now.ToUnixTimeMilliseconds() });
    }

    private IResult ClaimExpedition(PlayerProgress p, string id, DateTimeOffset now)
    {
        var expedition = p.expedition;
        if (expedition == null || expedition.id != id) return Fail("探洞记录不存在");
        if (expedition.claimed) return Results.Json(new { ok = true, profile = p, coins = expedition.coins, baseCoins = data.rewards.TryGetValue(id, out var prior) ? prior.baseCoins : 0, experience = expedition.experience, fragments = expedition.fragments });
        long elapsed = Math.Max(0, now.ToUnixTimeMilliseconds() - expedition.startedAt);
        int minutes = (int)Math.Min(expedition.durationMinutes, elapsed / 600000 * 10);
        expedition.endedAt = now.ToUnixTimeMilliseconds(); expedition.claimed = true;
        expedition.coins = Progression.ExpeditionCoins(minutes, expedition.bonusPercent);
        p.dailyExpeditionXp = Math.Max(0, Math.Min(20, p.dailyExpeditionXp));
        expedition.experience = Progression.ExpeditionAvailableExperience(minutes, p.dailyExpeditionXp);
        if (minutes >= expedition.durationMinutes)
        {
            if (p.caveFragments == null || p.caveFragments.Length != 3) p.caveFragments = new int[3];
            expedition.fragments = 1;
            p.caveFragments[expedition.cave]++;
        }
        p.dailyExpeditionXp += expedition.experience; p.experience += expedition.experience; p.coins += expedition.coins;
        data.rewards[id] = new RewardSource { playerId = p.playerId, kind = "cave", baseCoins = minutes / 2 };
        return Results.Json(new { ok = true, profile = p, coins = expedition.coins, baseCoins = minutes / 2, experience = expedition.experience, fragments = expedition.fragments });
    }

    // Old clients did not send a rules version; continue issuing and ranking
    // daily-1 runs until the old client compatibility window is closed.
    private static string? RequestedDailyRules(HttpContext context)
    {
        string requested = context.Request.Query["rules"].ToString();
        if (string.IsNullOrEmpty(requested)) return DailyMatch.LegacyRulesVersion;
        return DailyMatch.SupportsRules(requested) ? requested : null;
    }

    private IResult StartRun(PlayerProgress p, DateTimeOffset now, string mode, string? requestedRules = null)
    {
        if (production && mode == "pve") return Fail("普通对局奖励验证尚未开放，请先进行练习", 503);
        string date = Day(now);
        string rules = requestedRules ?? DailyMatch.RulesVersion;
        var run = new RunRecord { id = Guid.NewGuid().ToString("N"), playerId = p.playerId, mode = mode, date = date, rules = rules, seed = mode == "pve" || mode == "fixed-eval" || mode == "strength-eval" || mode == "strength-local-eval" || mode == "strength-growth-eval" ? RandomNumberGenerator.GetInt32(int.MaxValue) : Seed(date, rules), startedAt = now.ToUnixTimeMilliseconds(), expiresAt = EndOfDay(now).AddMinutes(5).ToUnixTimeMilliseconds() };
        if (mode == "pve" && p.trialSkin > 0)
        {
            bool reserved = !string.IsNullOrEmpty(p.trialRunId) && data.runs.TryGetValue(p.trialRunId, out var trialRun) && !trialRun.completed && now.ToUnixTimeMilliseconds() - trialRun.startedAt < 190000;
            if (!reserved) { run.trialSkin = p.trialSkin; p.trialRunId = run.id; }
        }
        if (mode == "pve" || mode == "fixed-eval") run.startConfig = PveStartConfig.Capture(p, run.trialSkin);
        if (mode == "strength-eval") run.strengthStartConfig = StrengthEvalStartConfig.Capture(p);
        if (mode == "strength-local-eval") run.localStrengthStartConfig = new LocalStrengthEvalStartConfig { version = LocalStrengthEvalStartConfig.CurrentVersion, firstRun = !p.tutorialComplete };
        // This is a server-selected diagnostic snapshot, not the device's
        // local XP and not a production progression or reward rule.
        if (mode == "strength-growth-eval") run.localStrengthStartConfig = new LocalStrengthEvalStartConfig { version = LocalStrengthEvalStartConfig.GrowthVersion, firstRun = !p.tutorialComplete, level = StrengthLocalGrowth.Level(p.experience) };
        data.runs[run.id] = run;
        if (mode == "strength-local-eval" || mode == "strength-growth-eval")
            return Results.Json(new { ok = true, runId = run.id, token = RunToken(run), date, seed = run.seed, mode, rules = run.rules,
                localStrengthStartConfig = run.localStrengthStartConfig, serverTime = run.startedAt, expiresAt = run.expiresAt });
        if (mode == "strength-eval")
            return Results.Json(new { ok = true, runId = run.id, token = RunToken(run), date, seed = run.seed, mode, rules = run.rules,
                strengthStartConfig = run.strengthStartConfig, serverTime = run.startedAt, expiresAt = run.expiresAt });
        return Results.Json(new { ok = true, runId = run.id, token = RunToken(run), date, seed = run.seed, mode, rules = run.rules, trialSkin = run.trialSkin, startConfig = run.startConfig, serverTime = run.startedAt, expiresAt = run.expiresAt });
    }

    private IResult FinishPve(PlayerProgress p, MatchRequest request, DateTimeOffset now)
    {
        var run = FindRun(p, request.runId, request.token, "pve", now);
        if (run == null) return Fail("对局凭证无效或已过期");
        if (run.completed) return Results.Json(new { ok = true, profile = p, coins = run.coins, experience = run.experience, questCoins = run.questCoins, questExperience = run.questExperience, unlockedSkin = run.unlockedSkin });
        if (production) return Fail("普通对局奖励验证尚未开放，请先进行练习", 503);
        double elapsed = (now.ToUnixTimeMilliseconds() - run.startedAt) / 1000.0;
        if (request.seconds < 3 || request.seconds > 180 || request.seconds > elapsed + 2) return Fail("对局时长无效");
        if (request.actions < 1) return Fail("未检测到操作，本局不发放账号奖励");
        run.completed = true; run.coins = p.dailyRewardedMatches < 20 ? 35 : 0;
        if (run.trialSkin > 0 && p.trialRunId == run.id) { p.trialSkin = -1; p.trialRunId = ""; }
        if (run.coins > 0) p.dailyRewardedMatches++;
        if (p.dailyMatches < 3) { p.dailyMatches++; run.experience = 20; p.experience += 20; }
        p.coins += run.coins; RecordCompletion(p, run);
        if (p.dailyMatches >= 2 && !p.dailyQuestClaimed)
        {
            p.dailyQuestClaimed = true; run.questExperience = 20; run.questCoins = 40 * (100 + Progression.TaskBonusPercent(p)) / 100;
            p.experience += run.questExperience; p.coins += run.questCoins;
        }
        if (run.coins > 0) data.rewards[run.id] = new RewardSource { playerId = p.playerId, kind = "match", baseCoins = run.coins };
        return Results.Json(new { ok = true, profile = p, coins = run.coins, experience = run.experience, questCoins = run.questCoins, questExperience = run.questExperience, unlockedSkin = run.unlockedSkin });
    }

    private IResult VerifyFixedPve(PlayerProgress p, FixedPveEvalRequest request, DateTimeOffset now)
    {
        var run = FindRun(p, request.runId, request.token, "fixed-eval", now);
        if (run == null) return Fail("实验对局凭证无效或已过期");
        if (run.rules != FixedPveEvalRules || run.startConfig == null || !run.startConfig.Supported)
            return Fail("实验规则或开局快照不受支持");
        if (run.completed) return FixedPveReceipt(run);
        // Reject oversized text before allocating a decoded buffer.
        if (string.IsNullOrEmpty(request.inputs) || request.inputs.Length > ((PveFixedRecording.MaxTicks * 2 + 2) / 3) * 4)
            return Fail("实验回放长度无效");
        byte[] inputs;
        try { inputs = Convert.FromBase64String(request.inputs); }
        catch (FormatException) { return Fail("实验回放格式无效"); }
        if (!PveFixedRecording.TryReplay(run.seed, run.startConfig.firstRun, run.startConfig.MatchProfile(), inputs, out var world))
            return Fail("实验回放不完整或无效");
        if (now.ToUnixTimeMilliseconds() - run.startedAt + 2000 < world.Tick * 50L)
            return Fail("实验对局时长无效");
        run.completed = true; run.finishedAt = now.ToUnixTimeMilliseconds(); run.score = world.Tick;
        run.fixedWinner = world.Winner; run.fixedKills = world.Fighters[0].kills;
        run.fixedLength = world.Fighters[0].motion.Length; run.fixedEventPoints = world.Fighters[0].eventPoints;
        return FixedPveReceipt(run);
    }

    private IResult VerifyStrengthPve(PlayerProgress p, FixedPveEvalRequest request, DateTimeOffset now)
    {
        var run = FindRun(p, request.runId, request.token, "strength-eval", now);
        if (run == null) return Fail("强弱实验对局凭证无效或已过期");
        if (run.strengthStartConfig == null || !run.strengthStartConfig.Supported)
            return Fail("强弱实验规则或开局快照不受支持");
        // Old completed experiments retain their receipt, but incomplete old
        // recordings must never be replayed using changed rules.
        if (run.completed && (run.rules == StrengthPveEvalRules || run.rules == PveFixedRecording.PriorExperimentalStrengthRules || run.rules == PveFixedRecording.PreviousExperimentalStrengthRules || run.rules == PveFixedRecording.OldestExperimentalStrengthRules))
            return StrengthPveReceipt(run);
        if (run.rules != StrengthPveEvalRules) return Fail("强弱实验规则或开局快照不受支持");
        if (string.IsNullOrEmpty(request.inputs) || request.inputs.Length > ((PveFixedRecording.MaxTicks * 2 + 2) / 3) * 4)
            return Fail("强弱实验回放长度无效");
        byte[] inputs;
        try { inputs = Convert.FromBase64String(request.inputs); }
        catch (FormatException) { return Fail("强弱实验回放格式无效"); }
        if (!PveFixedRecording.TryReplayStrength(run.seed, run.strengthStartConfig, inputs, out var world))
            return Fail("强弱实验回放不完整或无效");
        if (now.ToUnixTimeMilliseconds() - run.startedAt + 2000 < world.Tick * 50L)
            return Fail("强弱实验对局时长无效");
        run.completed = true; run.finishedAt = now.ToUnixTimeMilliseconds(); run.score = world.Tick;
        run.fixedWinner = world.Winner; run.fixedKills = world.Fighters[0].kills; run.fixedLength = world.Fighters[0].motion.Length;
        run.strengthStateDigest = StrengthStateDigest.Compute(world);
        return StrengthPveReceipt(run);
    }

    private IResult VerifyLocalStrengthPve(PlayerProgress p, FixedPveEvalRequest request, DateTimeOffset now, string expectedRules = PveFixedRecording.LocalStrengthOpeningBoostRules)
    {
        bool growth = expectedRules == PveFixedRecording.LocalStrengthProtectedBiteRules;
        var run = FindRun(p, request.runId, request.token, growth ? "strength-growth-eval" : "strength-local-eval", now);
        if (run == null) return Fail("本机强弱试玩凭证无效或已过期");
        if (run.rules != expectedRules || run.localStrengthStartConfig == null || !(growth ? run.localStrengthStartConfig.GrowthSupported : run.localStrengthStartConfig.Supported))
            return Fail("本机强弱试玩规则或开局快照不受支持");
        if (run.completed) return StrengthPveReceipt(run);
        if (string.IsNullOrEmpty(request.inputs) || request.inputs.Length > ((PveFixedRecording.MaxTicks * 2 + 2) / 3) * 4)
            return Fail("本机强弱试玩回放长度无效");
        byte[] inputs;
        try { inputs = Convert.FromBase64String(request.inputs); }
        catch (FormatException) { return Fail("本机强弱试玩回放格式无效"); }
        if (inputs.Length % 2 != 0) return Fail("本机强弱试玩回放格式无效");
        // The current client starts to the right and does not change heading
        // before its first real steering input. The recorded steering bit is
        // persistent thereafter, including for a first drag to the right.
        for (int i = 0; i < inputs.Length; i += 2)
            if ((inputs[i + 1] & 2) == 0 && inputs[i] != 0) return Fail("本机强弱试玩初始方向无效");
        int maxSteps = (run.localStrengthStartConfig.firstRun!.Value ? 60 : 90) * PveFixedWorld.TickRate;
        if (inputs.Length == 0 || inputs.Length / 2 > maxSteps) return Fail("本机强弱试玩回放不完整或无效");
        // Like daily submissions, a recording cannot have taken less real
        // time than its fixed steps. Reject impossible early requests before
        // constructing and simulating a complete world.
        if (now.ToUnixTimeMilliseconds() - run.startedAt + 2000 < inputs.Length / 2L * 50L)
            return Fail("本机强弱试玩对局时长无效");
        PveFixedWorld world;
        bool replayed = growth ? PveFixedRecording.TryReplayLocalGrowth(run.rules, run.seed, run.localStrengthStartConfig.firstRun!.Value, run.localStrengthStartConfig.level!.Value, inputs, out world) :
            PveFixedRecording.TryReplayLocalStrength(run.rules, run.seed, run.localStrengthStartConfig.firstRun!.Value, inputs, out world);
        if (!replayed)
            return Fail("本机强弱试玩回放不完整或无效");
        run.completed = true; run.finishedAt = now.ToUnixTimeMilliseconds(); run.score = world.Tick;
        run.fixedWinner = world.Winner; run.fixedKills = world.Fighters[0].kills; run.fixedLength = world.Fighters[0].motion.Length;
        run.strengthStateDigest = StrengthStateDigest.Compute(world);
        if (run.rules == PveFixedRecording.LocalStrengthOpeningFruitRules || run.rules == PveFixedRecording.LocalStrengthBiteGuardRules || growth)
            run.strengthStateDigestV2 = StrengthStateDigest.ComputeV2(world);
        return StrengthPveReceipt(run);
    }

    private static IResult StrengthPveReceipt(RunRecord run)
    {
        if ((run.rules == PveFixedRecording.LocalStrengthOpeningFruitRules || run.rules == PveFixedRecording.LocalStrengthBiteGuardRules || run.rules == PveFixedRecording.LocalStrengthProtectedBiteRules) && !string.IsNullOrEmpty(run.strengthStateDigestV2))
            return Results.Json(new { ok = true, verified = true, experimental = true, rules = run.rules, ticks = run.score,
                winner = run.fixedWinner, kills = run.fixedKills, length = run.fixedLength, stateDigest = run.strengthStateDigest,
                stateDigestV2 = run.strengthStateDigestV2, rewards = 0 });
        return Results.Json(new { ok = true, verified = true, experimental = true, rules = run.rules, ticks = run.score,
            winner = run.fixedWinner, kills = run.fixedKills, length = run.fixedLength, stateDigest = run.strengthStateDigest, rewards = 0 });
    }

    private static IResult FixedPveReceipt(RunRecord run) => Results.Json(new { ok = true, verified = true, experimental = true,
        rules = run.rules, ticks = run.score, winner = run.fixedWinner, kills = run.fixedKills,
        length = run.fixedLength, eventPoints = run.fixedEventPoints, rewards = 0 });

    private IResult CreateFriendChallenge(PlayerProgress p, string? id, DateTimeOffset now)
    {
        // SQLite previously exposed only unexpired runs to sharing, whereas
        // the legacy JSON store retained all rows. Preserve both behaviors.
        if (string.IsNullOrEmpty(id) || !data.runs.TryGetValue(id, out var run) || run.playerId != p.playerId ||
            (store != null && run.expiresAt < now.ToUnixTimeMilliseconds()) ||
            run.mode != "daily" || !run.completed || run.date != Day(now) || !DailyMatch.SupportsFriendChallenge(run.rules) ||
            run.score < 0 || run.score > DailyMatch.MaxScoreFor(run.rules)) return Fail("没有可分享的已验证今日成绩");
        string token = FriendChallengeToken(run);
        return Results.Json(new { ok = true, shareToken = token, date = run.date, rules = run.rules, score = run.score });
    }

    private string FriendChallengeToken(RunRecord run) => Sign("friend-v1:" + run.date + ":" + run.rules + ":" + run.score.ToString(System.Globalization.CultureInfo.InvariantCulture));

    private IResult ResolveFriendChallenge(string token, DateTimeOffset now)
    {
        if (string.IsNullOrEmpty(token) || token.Length > 256) return Fail("好友挑战无效或已过期");
        string? payload = Verify(token);
        var parts = payload?.Split(':');
        if (parts == null || parts.Length != 4 || parts[0] != "friend-v1" || parts[1] != Day(now) ||
            !DailyMatch.SupportsFriendChallenge(parts[2]) || !int.TryParse(parts[3], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int score) || score < 0 || score > DailyMatch.MaxScoreFor(parts[2]))
            return Fail("好友挑战无效或已过期");
        return Results.Json(new { ok = true, date = parts[1], rules = parts[2], score });
    }

    private IResult SubmitChallenge(PlayerProgress p, ChallengeRequest request, DateTimeOffset now)
    {
        var run = FindRun(p, request.runId, request.token, "daily", now);
        if (run == null) return Fail("挑战凭证无效或已过期");
        if (run.completed) return Results.Json(new { ok = true, profile = p, score = run.score, verified = true, coins = run.coins, experience = run.experience, questCoins = run.questCoins, questExperience = run.questExperience, unlockedSkin = run.unlockedSkin, shareToken = run.date == Day(now) && DailyMatch.SupportsFriendChallenge(run.rules) ? FriendChallengeToken(run) : "" });
        if (!DailyMatch.SupportsRules(run.rules)) return Fail("挑战规则已更新，请重新开始");
        if (request.actions < 1) return Fail("未检测到操作，本局不发放账号奖励");
        // Base64 permits whitespace. Allow ample formatting overhead while
        // bounding the allocation made by FromBase64String. Completed runs
        // return their stored receipt above without inspecting the input.
        int maxBase64Chars = ((DailyMatch.MaxTicks * 2 + 2) / 3) * 4;
        if (request.inputs != null && request.inputs.Length > maxBase64Chars * 4)
            return Fail("回放长度无效");
        byte[] recording;
        try { recording = Convert.FromBase64String(request.inputs ?? ""); } catch (FormatException) { return Fail("回放格式无效"); }
        if (recording.Length == 0 || recording.Length > DailyMatch.MaxTicks * 2 || recording.Length % 2 != 0) return Fail("回放长度无效");
        for (int i = 1; i < recording.Length; i += 2)
            if (recording[i] > 1) return Fail("回放内容无效");
        // Every input pair represents one fixed 50 ms step. Reject recordings
        // that could not yet have elapsed before running the expensive replay.
        // This remains a retryable timing failure, never a completed receipt.
        if (now.ToUnixTimeMilliseconds() - run.startedAt + 2000 < recording.Length / 2L * 50L)
            return Fail("挑战时长无效");
        var match = new DailyMatch(run.seed, run.rules);
        for (int i = 0; i < recording.Length; i += 2)
        {
            if (match.Finished) return Fail("回放内容无效");
            match.Step(recording[i], recording[i + 1] == 1);
        }
        if (!match.Finished || match.Score != request.score || match.Score < 0 || match.Score > DailyMatch.MaxScoreFor(run.rules)) return Fail("成绩与回放不一致");
        run.completed = true; run.score = match.Score; run.finishedAt = now.ToUnixTimeMilliseconds(); run.coins = p.dailyRewardedMatches < 20 ? 35 : 0;
        if (run.coins > 0) p.dailyRewardedMatches++;
        p.coins += run.coins; RecordCompletion(p, run);
        if (p.dailyMatches < 3) { p.dailyMatches++; run.experience = 20; p.experience += 20; }
        if (p.dailyMatches >= 2 && !p.dailyQuestClaimed)
        {
            p.dailyQuestClaimed = true; run.questExperience = 20; run.questCoins = 40 * (100 + Progression.TaskBonusPercent(p)) / 100;
            p.experience += run.questExperience; p.coins += run.questCoins;
        }
        if (run.coins > 0) data.rewards[run.id] = new RewardSource { playerId = p.playerId, kind = "match", baseCoins = run.coins };
        return Results.Json(new { ok = true, profile = p, score = run.score, verified = true, coins = run.coins, experience = run.experience, questCoins = run.questCoins, questExperience = run.questExperience, unlockedSkin = run.unlockedSkin, shareToken = run.date == Day(now) && DailyMatch.SupportsFriendChallenge(run.rules) ? FriendChallengeToken(run) : "" });
    }

    private static void RecordCompletion(PlayerProgress p, RunRecord run)
    {
        p.tutorialComplete = true;
        if (p.completedMatches < int.MaxValue) p.completedMatches++;
        // Inventory is the permanent, idempotent record of this early reward.
        // Existing owners retain their purchase and never receive a duplicate.
        if (p.completedMatches >= 2 && !p.ownedSkins.Contains(1))
        {
            p.ownedSkins.Add(1);
            run.unlockedSkin = 1;
        }
    }

    private IResult Leaderboard(PlayerProgress p, string day, string rules, long serverTime)
    {
        if (store != null && activeConnection != null && activeTransaction != null)
            return store.Leaderboard(activeConnection, activeTransaction, p.playerId, day, rules, serverTime);
        var best = data.runs.Values.Where(r => r.mode == "daily" && r.completed && r.date == day && r.rules == rules)
            .GroupBy(r => r.playerId).Select(g => g.OrderByDescending(r => r.score).ThenBy(r => r.finishedAt).First())
            .OrderByDescending(r => r.score).ThenBy(r => r.finishedAt).ThenBy(r => r.playerId, StringComparer.Ordinal).ToList();
        var rows = best.Take(100).Select((r, i) => new { rank = i + 1, playerId = r.playerId, name = data.players.TryGetValue(r.playerId, out var player) ? player.displayName : "玩家", score = r.score }).ToList();
        int position = best.FindIndex(r => r.playerId == p.playerId);
        int gap = position > 0 ? best[position - 1].score - best[position].score : 0;
        return Results.Json(new { ok = true, date = day, rules, serverTime, rows, rank = position + 1, total = best.Count, gap });
    }

    private IResult CompleteAdForClient(HttpContext context, PlayerProgress p, string? id, DateTimeOffset now)
    {
        if (!string.IsNullOrEmpty(id) && data.ads.TryGetValue(id, out var ad) && ad.playerId == p.playerId &&
            ad.kind == "trial" && !SupportsSkin(context, ad.skin)) return UpgradeRequired();
        return CompleteAd(p, id ?? "", now);
    }

    private IResult PrepareAd(PlayerProgress p, AdRequest request, DateTimeOffset now)
    {
        // Production has no verified platform callback yet. Do not create
        // records that can never be completed until that integration exists.
        if (production) return Fail("广告奖励尚未接入", 503);
        if (!p.tutorialComplete) return Fail("完成首局后可选择广告奖励");
        RewardSource? source = null;
        bool trial = request.kind == "trial";
        if (trial)
        {
            if (request.index <= 0 || !SkinCatalog.IsOwnedSkin(request.index) || p.ownedSkins.Contains(request.index) || p.dailyTrialUsed) return Fail("今天暂不可试穿该皮肤");
        }
        else
        {
            if (!data.rewards.TryGetValue(request.sourceId ?? "", out source) || source.playerId != p.playerId || source.adClaimed) return Fail("当前奖励不可再次领取");
            if (source.kind != request.kind) return Fail("奖励类型不匹配");
        }
        string day = Day(now);
        var today = data.ads.Values.Where(a => a.playerId == p.playerId && a.day == day && a.completed).ToList();
        if (today.Count >= 5 || today.Any(a => now.ToUnixTimeMilliseconds() - a.completedAt < 180000)) return Fail("广告奖励暂时不可用");
        var ad = new AdRecord { id = Guid.NewGuid().ToString("N"), playerId = p.playerId, sourceId = request.sourceId ?? "", kind = request.kind ?? "", skin = trial ? request.index : -1, day = day, createdAt = now.ToUnixTimeMilliseconds() };
        data.ads[ad.id] = ad;
        return Results.Json(new { ok = true, id = ad.id, coins = source?.baseCoins ?? 0 });
    }

    private IResult CompleteAd(PlayerProgress p, string id, DateTimeOffset now)
    {
        // Until a verified platform callback is integrated this is explicitly
        // disabled, except for opt-in local development simulations.
        if (Environment.GetEnvironmentVariable("SNAKE_DEV_ADS") != "1") return Fail("广告奖励尚未接入", 503);
        if (!data.ads.TryGetValue(id, out var ad) || ad.playerId != p.playerId) return Fail("奖励记录不存在");
        bool trial = ad.kind == "trial";
        RewardSource? source = null;
        if (!trial && !data.rewards.TryGetValue(ad.sourceId, out source)) return Fail("奖励记录不存在");
        if (ad.completed) return Results.Json(new { ok = true, profile = p, coins = source?.baseCoins ?? 0 });
        if ((trial ? p.dailyTrialUsed : source!.adClaimed) || ad.day != Day(now) || now.ToUnixTimeMilliseconds() - ad.createdAt > 600000) return Fail("奖励已领取或已过期");
        var completed = data.ads.Values.Where(a => a.playerId == p.playerId && a.day == ad.day && a.completed).ToList();
        if (completed.Count >= 5 || completed.Any(a => now.ToUnixTimeMilliseconds() - a.completedAt < 180000)) return Fail("广告奖励暂时不可用");
        ad.completed = true; ad.completedAt = now.ToUnixTimeMilliseconds();
        if (trial) { p.dailyTrialUsed = true; p.trialSkin = ad.skin; p.trialRunId = ""; }
        else { source!.adClaimed = true; p.coins += source.baseCoins; }
        return Results.Json(new { ok = true, profile = p, coins = source?.baseCoins ?? 0 });
    }

    private RunRecord? FindRun(PlayerProgress p, string? id, string? token, string mode, DateTimeOffset now)
    {
        if (id == null || token == null || !data.runs.TryGetValue(id, out var run) || run.playerId != p.playerId || run.mode != mode ||
            (!run.completed && now.ToUnixTimeMilliseconds() > run.expiresAt)) return null;
        return Verify(token) == RunPayload(run) ? run : null;
    }
    private string RunToken(RunRecord run) => Sign(RunPayload(run));
    private static string RunPayload(RunRecord run)
    {
        string payload = run.id + ":" + run.playerId + ":" + run.mode + ":" + run.date + ":" + run.rules + ":" + run.seed + ":" + run.expiresAt;
        // Preserve all existing tokens byte-for-byte. The new mode also signs
        // time and the server-selected setup; changing either invalidates it.
        if (run.mode == "strength-local-eval") payload += ":" + run.startedAt + ":" + (run.localStrengthStartConfig?.version ?? "missing") + ":" + (run.localStrengthStartConfig?.firstRun == null ? "missing" : run.localStrengthStartConfig.firstRun.Value ? "1" : "0");
        if (run.mode == "strength-growth-eval") payload += ":" + run.startedAt + ":" + (run.localStrengthStartConfig?.version ?? "missing") + ":" + (run.localStrengthStartConfig?.firstRun == null ? "missing" : run.localStrengthStartConfig.firstRun.Value ? "1" : "0") + ":" + (run.localStrengthStartConfig?.level?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "missing");
        return payload;
    }
    private string Sign(string value)
    {
        string payload = Convert.ToBase64String(Encoding.UTF8.GetBytes(value)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        string signature = Convert.ToBase64String(HMACSHA256.HashData(secret, Encoding.UTF8.GetBytes(payload))).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return payload + "." + signature;
    }
    private string? Verify(string token)
    {
        var parts = token.Split('.');
        if (parts.Length != 2) return null;
        string expected = Convert.ToBase64String(HMACSHA256.HashData(secret, Encoding.UTF8.GetBytes(parts[0]))).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected), Encoding.ASCII.GetBytes(parts[1]))) return null;
        try { string encoded = parts[0].Replace('-', '+').Replace('_', '/'); return Encoding.UTF8.GetString(Convert.FromBase64String(encoded.PadRight((encoded.Length + 3) / 4 * 4, '='))); }
        catch (FormatException) { return null; }
    }
    private void Save()
    {
        string? directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        string temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(data, Json));
        File.Move(temporary, path, true);
    }
    private static IResult Fail(string message, int status = 400) => Results.Json(new { ok = false, error = message }, statusCode: status);
    private static string Day(DateTimeOffset now) => now.ToOffset(China).ToString("yyyy-MM-dd");
    private static DateTimeOffset EndOfDay(DateTimeOffset now) { var local = now.ToOffset(China); return new DateTimeOffset(local.Year, local.Month, local.Day, 0, 0, 0, China).AddDays(1); }
    private static int Seed(string date, string rules = DailyMatch.RulesVersion) => BitConverter.ToInt32(SHA256.HashData(Encoding.UTF8.GetBytes(rules + ":" + date)), 0);
    private static void ResetDay(PlayerProgress p, DateTimeOffset now)
    {
        string date = Day(now);
        if (p.dailyKey == date) return;
        p.dailyKey = date; p.dailyMatches = 0; p.dailyRewardedMatches = 0; p.dailyExpeditionXp = 0; p.dailyQuestClaimed = false; p.dailyTrialUsed = false; p.trialSkin = -1; p.trialRunId = "";
    }
}

sealed class GameData
{
    public Dictionary<string, PlayerProgress> players = new();
    public Dictionary<string, string> identityLinks = new();
    public Dictionary<string, RunRecord> runs = new();
    public Dictionary<string, RewardSource> rewards = new();
    public Dictionary<string, AdRecord> ads = new();
}
sealed class RunRecord
{
    // Records written before this field was persisted inherited daily-2 in the
    // previous server. New runs always assign their requested version explicitly.
    public string id = "", playerId = "", mode = "", date = "", rules = DailyMatch.PreviousRulesVersion;
    public int seed, score, coins, experience, questCoins, questExperience, trialSkin = -1, unlockedSkin = -1;
    public long startedAt, finishedAt, expiresAt;
    public bool completed;
    public PveStartConfig? startConfig;
    public StrengthEvalStartConfig? strengthStartConfig;
    public LocalStrengthEvalStartConfig? localStrengthStartConfig;
    public string fixedWinner = "", strengthStateDigest = "", strengthStateDigestV2 = "";
    public int fixedKills, fixedLength, fixedEventPoints;
}
sealed class LocalStrengthEvalStartConfig
{
    public const string CurrentVersion = "local-strength-eval-setup-1";
    public const string GrowthVersion = "strength-growth-eval-setup-1";
    public string version = "";
    public bool? firstRun;
    public int? level;
    // Unity JsonUtility cannot reliably distinguish a missing bool from false.
    // Derive an explicit code from the signed server-side snapshot.
    public int firstRunCode => !firstRun.HasValue ? 0 : firstRun.Value ? 1 : 2;
    public bool Supported => version == CurrentVersion && firstRun.HasValue;
    public bool GrowthSupported => version == GrowthVersion && firstRun.HasValue && level.HasValue && StrengthLocalGrowth.ValidLevel(level.Value);
}
sealed class RewardSource { public string playerId = "", kind = ""; public int baseCoins; public bool adClaimed; }
sealed class AdRecord { public string id = "", playerId = "", sourceId = "", kind = "", day = ""; public int skin = -1; public long createdAt, completedAt; public bool completed; }
sealed class AuthRequest { public string? code { get; set; } public string? anonymousCode { get; set; } public string? deviceId { get; set; } }
sealed class IndexRequest { public int index { get; set; } }
sealed class IdRequest { public string id { get; set; } = ""; }
sealed class FixedPveEvalRequest { public string? runId { get; set; } public string? token { get; set; } public string? inputs { get; set; } }
sealed class MatchRequest { public string? runId { get; set; } public string? token { get; set; } public int seconds { get; set; } public int actions { get; set; } }
sealed class ChallengeRequest { public string? runId { get; set; } public string? token { get; set; } public int score { get; set; } public int actions { get; set; } public string? inputs { get; set; } }
sealed class AdRequest { public string? sourceId { get; set; } public string? kind { get; set; } public int index { get; set; } }
