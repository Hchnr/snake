const { test, before, after } = require('node:test');
const assert = require('node:assert/strict');
const { spawn, spawnSync } = require('node:child_process');
const { createHash, createHmac } = require('node:crypto');
const fs = require('node:fs');
const net = require('node:net');
const os = require('node:os');
const path = require('node:path');

const root = path.join(__dirname, '../..');
const serverDll = path.join(root, 'server/bin/Debug/net10.0/Snake.Server.dll');
const sleep = ms => new Promise(resolve => setTimeout(resolve, ms));
const idFor = device => createHash('sha256').update(`dev:${device}`).digest('hex').slice(0, 24);
const day = () => new Date(Date.now() + 8 * 3600000).toISOString().slice(0, 10);
let temp, legacy, database, servers = [], user, endpoints = [], expiredReceipts;

async function freePort() {
  return new Promise((resolve, reject) => {
    const socket = net.createServer(); socket.once('error', reject);
    socket.listen(0, '127.0.0.1', () => { const port = socket.address().port; socket.close(() => resolve(port)); });
  });
}

async function start(port, limit = '10000', databaseFile = database, legacyFile = legacy, devAds = '0') {
  const child = spawn('dotnet', [serverDll], { cwd: root, env: {
    ...process.env, SNAKE_ENV: 'development', SNAKE_HOST: '127.0.0.1', SNAKE_PORT: String(port), SNAKE_DEV_AUTH: '1', SNAKE_DEV_ADS: devAds,
    SNAKE_DATA_FILE: legacyFile, SNAKE_SQLITE_FILE: databaseFile, SNAKE_SESSION_KEY: 'sqlite-isolated-test-key', SNAKE_RATE_LIMIT_PER_MIN: limit, DOTNET_CLI_TELEMETRY_OPTOUT: '1'
  }, stdio: ['ignore', 'pipe', 'pipe'] });
  let output = '';
  child.stdout.on('data', chunk => { output += chunk; });
  child.stderr.on('data', chunk => { output += chunk; });
  const endpoint = `http://127.0.0.1:${port}`;
  const deadline = Date.now() + 15000;
  while (Date.now() < deadline) {
    if (child.exitCode !== null) throw new Error(`server exited: ${output}`);
    try { if ((await fetch(`${endpoint}/health`)).ok) return { child, endpoint }; } catch { /* starting */ }
    await sleep(100);
  }
  child.kill('SIGTERM');
  throw new Error(`server did not start: ${output}`);
}

async function stop(server) {
  if (!server || server.child.exitCode !== null || server.child.signalCode !== null) return;
  await new Promise(resolve => { server.child.once('exit', resolve); server.child.kill('SIGTERM'); });
}

async function request(endpoint, route, token, body, catalog = false) {
  const reply = await fetch(`${endpoint}/api/v3/${route}`, {
    method: body === undefined ? 'GET' : 'POST',
    headers: { ...(token ? { Authorization: `Bearer ${token}` } : {}), ...(body === undefined ? {} : { 'Content-Type': 'application/json' }), ...(catalog ? { 'X-Snake-Catalog': '2' } : {}) },
    ...(body === undefined ? {} : { body: JSON.stringify(body) })
  });
  return { status: reply.status, data: await reply.json() };
}

before(async () => {
  temp = fs.mkdtempSync(path.join(os.tmpdir(), 'snake-sqlite-test-'));
  legacy = path.join(temp, 'legacy.json'); database = path.join(temp, 'game.sqlite');
  const playerId = idFor('sqlite-player'), otherId = idFor('sqlite-other'), receiptId = idFor('sqlite-receipt'), tidalId = idFor('sqlite-tidal');
  const base = { mode: 'daily', date: day(), completed: true, expiresAt: Date.now() - 1, finishedAt: Date.now() - 10000 };
  const receiptBase = { playerId: receiptId, date: '2000-01-01', rules: 'daily-3', seed: 1, startedAt: Date.now() - 120000, expiresAt: Date.now() - 60000 };
  expiredReceipts = {
    pve: { ...receiptBase, id: 'expired-pve', mode: 'pve', completed: true, coins: 35, experience: 20 },
    daily: { ...receiptBase, id: 'expired-daily', mode: 'daily', completed: true, coins: 35, experience: 20, score: 123 },
    pending: { ...receiptBase, id: 'expired-pending', mode: 'pve', completed: false }
  };
  fs.writeFileSync(legacy, JSON.stringify({
    players: {
      [tidalId]: { playerId: tidalId, coins: 2200, ownedSkins: [0], selectedSkin: 0, dailyKey: day() },
      [receiptId]: { playerId: receiptId, displayName: '回执玩家', tutorialComplete: true, coins: 73, experience: 29, dailyKey: day() },
      [playerId]: { playerId, displayName: '玩家甲', tutorialComplete: true, experience: 200, coins: 100, ownedSkins: [0, 2], selectedSkin: 2, dailyKey: day() },
      [otherId]: { playerId: otherId, displayName: '玩家乙', tutorialComplete: true }
    },
    runs: {
      'expired-pve': expiredReceipts.pve,
      'expired-daily': expiredReceipts.daily,
      'expired-pending': expiredReceipts.pending,
      old: { ...base, id: 'old', playerId, rules: 'daily-1', score: 900 },
      first: { ...base, id: 'first', playerId: otherId, rules: 'daily-2', score: 120 },
      second: { ...base, id: 'second', playerId, rules: 'daily-2', score: 80 },
      shareable: { ...base, id: 'shareable', playerId, rules: 'daily-3', score: 321, expiresAt: Date.now() + 300000 },
      expiredShare: { ...base, id: 'expiredShare', playerId, rules: 'daily-3', score: 50 }
    }
  }));
  const a = await freePort(); let b = await freePort(); while (b === a) b = await freePort();
  servers = [await start(a), await start(b)]; endpoints = servers.map(s => s.endpoint);
  const login = await request(endpoints[0], 'auth/dev', null, { deviceId: 'sqlite-player' });
  assert.equal(login.status, 200); user = login.data;
});

after(async () => {
  await Promise.all(servers.map(stop));
  if (temp) fs.rmSync(temp, { recursive: true, force: true });
});

test('legacy JSON imports once and a versioned leaderboard reads the shared database', async () => {
  const profile = await request(endpoints[1], 'bootstrap', user.session);
  assert.equal(profile.status, 200); assert.equal(profile.data.profile.coins, 100);
  assert.deepEqual(profile.data.profile.ownedSkins, [0, 2]);
  const newer = await request(endpoints[0], 'bootstrap', user.session);
  assert.ok(profile.data.profile.revision > 0);
  assert.ok(newer.data.profile.revision > profile.data.profile.revision);
  const board = await request(endpoints[1], 'challenge/leaderboard?rules=daily-2', user.session);
  assert.equal(board.data.rules, 'daily-2'); assert.ok(board.data.serverTime > 0);
  assert.equal(board.data.total, 2); assert.equal(board.data.rank, 2); assert.equal(board.data.gap, 40);
  assert.deepEqual(board.data.rows.map(row => row.score), [120, 80]);
  const oldBoard = await request(endpoints[1], 'challenge/leaderboard', user.session);
  assert.equal(oldBoard.data.total, 1); assert.equal(oldBoard.data.rows[0].score, 900);
});

test('SQLite touches only requested reward sources and retains ad and cave receipts', async () => {
  const fixture = path.join(temp, 'reward-scope.json'), db = path.join(temp, 'reward-scope.sqlite');
  const playerId = idFor('reward-scope'), otherId = idFor('reward-other');
  fs.writeFileSync(fixture, JSON.stringify({
    players: { [playerId]: { playerId, tutorialComplete: true, dailyKey: day(), coins: 10,
      expedition: { id: 'cave-scope', claimed: true, coins: 50, experience: 2 } } },
    rewards: {
      'cave-scope': { playerId, kind: 'cave', baseCoins: 20 },
      'match-scope': { playerId, kind: 'match', baseCoins: 35 },
      'prepare-scope': { playerId, kind: 'match', baseCoins: 12 },
      'unrelated': { playerId, kind: 'match', baseCoins: 19 },
      'foreign': { playerId: otherId, kind: 'match', baseCoins: 200 }
    },
    ads: { 'old-ad': { id: 'old-ad', playerId, sourceId: 'match-scope', kind: 'match', day: day(), createdAt: Date.now() } }
  }));
  const instance = await start(await freePort(), '10000', db, fixture, '1'); servers.push(instance);
  const login = await request(instance.endpoint, 'auth/dev', null, { deviceId: 'reward-scope' });
  assert.equal(login.status, 200); const token = login.data.session;
  const python = code => {
    const result = spawnSync('python3', ['-c', code, db], { encoding: 'utf8' });
    assert.equal(result.status, 0, result.stderr); return result.stdout.trim();
  };
  python('import sqlite3,sys; c=sqlite3.connect(sys.argv[1]); c.executescript("CREATE TABLE reward_updates(id TEXT); CREATE TRIGGER audit_reward_update AFTER UPDATE ON rewards BEGIN INSERT INTO reward_updates VALUES(NEW.id); END;"); c.commit()');
  assert.equal((await request(instance.endpoint, 'bootstrap', token)).status, 200);
  assert.equal(python('import sqlite3,sys; print(sqlite3.connect(sys.argv[1]).execute("SELECT COUNT(*) FROM reward_updates").fetchone()[0])'), '0');
  const cave = await request(instance.endpoint, 'expedition/claim', token, { id: 'cave-scope' });
  assert.equal(cave.status, 200); assert.equal(cave.data.baseCoins, 20); assert.equal(cave.data.profile.coins, 10);
  const prepared = await request(instance.endpoint, 'ad/prepare', token, { kind: 'match', sourceId: 'prepare-scope' });
  assert.equal(prepared.status, 200); assert.equal(prepared.data.coins, 12);
  assert.equal((await request(instance.endpoint, 'ad/prepare', token, { kind: 'match', sourceId: 'foreign' })).status, 400);
  const complete = await request(instance.endpoint, 'ad/complete', token, { id: 'old-ad' });
  assert.equal(complete.status, 200); assert.equal(complete.data.coins, 35); assert.equal(complete.data.profile.coins, 45);
  const again = await request(instance.endpoint, 'ad/complete', token, { id: 'old-ad' });
  assert.equal(again.status, 200); assert.equal(again.data.profile.coins, 45);
  const touched = python('import sqlite3,sys; print(",".join(r[0] for r in sqlite3.connect(sys.argv[1]).execute("SELECT DISTINCT id FROM reward_updates ORDER BY id")))');
  assert.equal(touched, 'cave-scope,match-scope,prepare-scope');
});

test('SQLite loads only needed runs and reserves a trial across concurrent servers', async () => {
  const fixture = path.join(temp, 'run-scope.json'), db = path.join(temp, 'run-scope.sqlite');
  const playerId = idFor('run-scope');
  const run = id => ({ id, playerId, mode: 'pve', date: day(), rules: 'daily-3', seed: 1,
    startedAt: Date.now() - 10000, expiresAt: Date.now() + 3600000, completed: false });
  fs.writeFileSync(fixture, JSON.stringify({
    players: { [playerId]: { playerId, tutorialComplete: true, dailyKey: day(), trialSkin: 1, trialRunId: '', selectedSkin: 0, ownedSkins: [0] } },
    runs: { 'unrelated-1': run('unrelated-1'), 'unrelated-2': run('unrelated-2') }
  }));
  const first = await start(await freePort(), '10000', db, fixture);
  const second = await start(await freePort(), '10000', db, fixture); servers.push(first, second);
  const login = await request(first.endpoint, 'auth/dev', null, { deviceId: 'run-scope' });
  assert.equal(login.status, 200); const token = login.data.session;
  const python = code => {
    const result = spawnSync('python3', ['-c', code, db], { encoding: 'utf8' });
    assert.equal(result.status, 0, result.stderr); return result.stdout.trim();
  };
  python('import sqlite3,sys; c=sqlite3.connect(sys.argv[1]); c.executescript("CREATE TABLE run_updates(id TEXT); CREATE TRIGGER audit_run_update AFTER UPDATE ON runs BEGIN INSERT INTO run_updates VALUES(NEW.id); END;"); c.commit()');
  assert.equal((await request(first.endpoint, 'bootstrap', token)).status, 200);
  assert.equal(python('import sqlite3,sys; print(sqlite3.connect(sys.argv[1]).execute("SELECT COUNT(*) FROM run_updates").fetchone()[0])'), '0', 'bootstrap rewrote unrelated runs');
  const replies = await Promise.all([request(first.endpoint, 'match/start', token, {}), request(second.endpoint, 'match/start', token, {})]);
  assert.ok(replies.every(reply => reply.status === 200));
  assert.deepEqual(replies.map(reply => reply.data.trialSkin).sort(), [-1, 1], 'trial was lost or reserved twice');
  const trial = replies.find(reply => reply.data.trialSkin === 1).data;
  const touched = python('import sqlite3,sys; print(",".join(r[0] for r in sqlite3.connect(sys.argv[1]).execute("SELECT DISTINCT id FROM run_updates ORDER BY id")))');
  assert.equal(touched, trial.runId, 'an unrelated run was rewritten or the reservation was not loaded');
  assert.equal(python('import sqlite3,sys; print(sqlite3.connect(sys.argv[1]).execute("SELECT COUNT(*) FROM runs").fetchone()[0])'), '4', 'existing runs were lost');
});

test('new original skin is purchased once across SQLite instances', async () => {
  const login = await request(endpoints[0], 'auth/dev', null, { deviceId: 'sqlite-tidal' });
  const token = login.data.session;
  const [a, b] = await Promise.all(endpoints.map(endpoint => request(endpoint, 'skin/buy', token, { index: 24 }, true)));
  assert.equal(a.status, 200); assert.equal(b.status, 200);
  assert.equal(b.data.profile.coins, 400);
  assert.equal((await request(endpoints[1], 'skin/equip', token, { index: 24 }, true)).status, 200);
  assert.equal((await request(endpoints[1], 'bootstrap', token)).status, 426);
  const profile = (await request(endpoints[0], 'bootstrap', token, undefined, true)).data.profile;
  assert.equal(profile.coins, 400); assert.deepEqual(profile.ownedSkins, [0, 24]); assert.equal(profile.selectedSkin, 24);
});

test('PvE start config survives SQLite writes from another instance', async () => {
  const start = await request(endpoints[0], 'match/start', user.session, {});
  assert.equal(start.status, 200); assert.equal(start.data.startConfig.skin, 2);
  assert.equal((await request(endpoints[1], 'skin/equip', user.session, { index: 0 })).status, 200);
  const script = 'import sqlite3,sys; c=sqlite3.connect(sys.argv[1]); print(c.execute("select payload from runs where id=?",(sys.argv[2],)).fetchone()[0])';
  const read = spawnSync('python3', ['-c', script, database, start.data.runId], { encoding: 'utf8' });
  assert.equal(read.status, 0, read.stderr);
  const stored = JSON.parse(read.stdout);
  assert.equal(stored.startConfig.version, 'pve-setup-1'); assert.equal(stored.startConfig.skin, 2);
  assert.equal((await request(endpoints[0], 'skin/equip', user.session, { index: 2 })).status, 200);
});

test('expired receipts recover across SQLite instances without duplicate rewards', async () => {
  const owner = (await request(endpoints[0], 'auth/dev', null, { deviceId: 'sqlite-receipt' })).data;
  const payload = run => {
    const body = Buffer.from([run.id, run.playerId, run.mode, run.date, run.rules, run.seed, run.expiresAt].join(':')).toString('base64url');
    const key = createHash('sha256').update('sqlite-isolated-test-key').digest();
    return { runId: run.id, token: body + '.' + createHmac('sha256', key).update(body).digest('base64url'), seconds: 3, actions: 3, score: 123 };
  };
  const pve = await request(endpoints[1], 'match/finish', owner.session, payload(expiredReceipts.pve));
  const daily = await request(endpoints[0], 'challenge/submit', owner.session, payload(expiredReceipts.daily));
  assert.equal(pve.status, 200); assert.equal(pve.data.coins, 35);
  assert.equal(daily.status, 200); assert.equal(daily.data.score, 123); assert.equal(daily.data.shareToken, '');
  assert.equal((await request(endpoints[0], 'match/finish', owner.session, payload(expiredReceipts.pending))).status, 400);
  assert.equal((await request(endpoints[1], 'match/finish', user.session, payload(expiredReceipts.pve))).status, 400);
  assert.equal((await request(endpoints[1], 'match/finish', owner.session, { ...payload(expiredReceipts.pve), token: 'bad' })).status, 400);
  const repeated = await request(endpoints[0], 'match/finish', owner.session, payload(expiredReceipts.pve));
  assert.equal(repeated.data.profile.coins, 73); assert.equal(repeated.data.profile.experience, 29);
});

test('verified friend challenge is shareable across SQLite server instances', async () => {
  assert.equal((await request(endpoints[0], 'challenge/share', user.session, { id: 'expiredShare' })).status, 400,
    'expired SQLite challenge must not become shareable when loading old receipts');
  const share = await request(endpoints[0], 'challenge/share', user.session, { id: 'shareable' });
  assert.equal(share.status, 200); assert.equal(share.data.score, 321);
  const resolved = await request(endpoints[1], 'challenge/shared?token=' + encodeURIComponent(share.data.shareToken), user.session);
  assert.equal(resolved.status, 200); assert.equal(resolved.data.score, 321); assert.equal(resolved.data.rules, 'daily-3');
  const invalid = await request(endpoints[1], 'challenge/shared?token=' + encodeURIComponent(share.data.shareToken + 'x'), user.session);
  assert.equal(invalid.status, 400);
});

test('concurrent servers settle each run exactly once and preserve both updates', async () => {
  const first = (await request(endpoints[0], 'match/start', user.session, {})).data;
  const second = (await request(endpoints[1], 'match/start', user.session, {})).data;
  await sleep(1300);
  const payload = run => ({ runId: run.runId, token: run.token, seconds: 3, actions: 3 });
  const results = await Promise.all(Array.from({ length: 12 }, (_, i) =>
    request(endpoints[i % 2], 'match/finish', user.session, payload(i % 3 === 0 ? second : first))));
  assert.ok(results.every(result => result.status === 200));
  assert.equal(new Set(results.map((result, i) => result.data.unlockedSkin === 1 ? (i % 3 === 0 ? second.runId : first.runId) : null).filter(Boolean)).size, 1);
  const profile = (await request(endpoints[0], 'bootstrap', user.session)).data.profile;
  assert.equal(profile.coins, 210); assert.equal(profile.experience, 260); assert.equal(profile.completedMatches, 3);
  assert.deepEqual(profile.ownedSkins, [0, 2, 1]);
});

test('online backup restores persisted accounts and rankings without touching the live database', async () => {
  const snapshot = path.join(temp, 'verified-backup.sqlite');
  const script = path.join(root, 'scripts/backup-sqlite.py');
  assert.ok(fs.existsSync(database + '-wal') && fs.statSync(database + '-wal').size > 0, 'test requires a live WAL');
  const backup = spawnSync('python3', [script, database, snapshot], { encoding: 'utf8' });
  assert.equal(backup.status, 0, backup.stderr);
  assert.equal(fs.statSync(snapshot).mode & 0o077, 0, 'backup is readable by other users');
  const before = fs.readFileSync(snapshot);
  const refused = spawnSync('python3', [script, database, snapshot], { encoding: 'utf8' });
  assert.notEqual(refused.status, 0); assert.deepEqual(fs.readFileSync(snapshot), before);
  const invalid = path.join(temp, 'invalid.sqlite'); fs.writeFileSync(invalid, 'not a SQLite database');
  const failed = path.join(temp, 'failed-backup.sqlite');
  assert.notEqual(spawnSync('python3', [script, invalid, failed]).status, 0);
  assert.equal(fs.existsSync(failed), false);
  assert.deepEqual(fs.readdirSync(temp).filter(name => name.startsWith('.snake-backup-')), []);

  // Start an independent server from the snapshot while the original remains live.
  const restored = await start(await freePort(), '10000', snapshot, path.join(temp, 'no-import.json'));
  try {
    const profile = (await request(restored.endpoint, 'bootstrap', user.session)).data.profile;
    assert.equal(profile.coins, 210); assert.equal(profile.experience, 260);
    assert.deepEqual(profile.ownedSkins, [0, 2, 1]);
    const board = await request(restored.endpoint, 'challenge/leaderboard?rules=daily-2', user.session);
    assert.equal(board.data.total, 2); assert.equal(board.data.rank, 2); assert.equal(board.data.gap, 40);
    const run = (await request(restored.endpoint, 'match/start', user.session, {})).data;
    await sleep(1300);
    const payload = { runId: run.runId, token: run.token, seconds: 3, actions: 3 };
    const first = await request(restored.endpoint, 'match/finish', user.session, payload);
    const duplicate = await request(restored.endpoint, 'match/finish', user.session, payload);
    assert.equal(first.status, 200); assert.equal(duplicate.status, 200);
    assert.equal((await request(restored.endpoint, 'bootstrap', user.session)).data.profile.coins, 245);
    assert.equal((await request(endpoints[0], 'bootstrap', user.session)).data.profile.coins, 210);
  } finally { await stop(restored); }
});

test('database survives restart without importing the old file again', async () => {
  fs.writeFileSync(legacy, JSON.stringify({ players: {} }));
  const port = Number(new URL(endpoints[1]).port);
  await stop(servers[1]); servers[1] = await start(port);
  const profile = (await request(servers[1].endpoint, 'bootstrap', user.session)).data.profile;
  assert.equal(profile.coins, 210); assert.equal(profile.experience, 260);
  const board = await request(servers[1].endpoint, 'challenge/leaderboard?rules=daily-2', user.session);
  assert.equal(board.data.total, 2); assert.equal(board.data.rank, 2);
});

test('rate limiting returns a usable error while health remains available', async () => {
  const isolated = await start(await freePort(), '3');
  try {
    for (let i = 0; i < 3; i++) assert.equal((await request(isolated.endpoint, 'bootstrap', user.session)).status, 200);
    const limited = await request(isolated.endpoint, 'bootstrap', user.session);
    assert.equal(limited.status, 429); assert.equal(limited.data.ok, false); assert.match(limited.data.error, /频繁/);
    assert.equal((await fetch(`${isolated.endpoint}/health`)).status, 200);
  } finally { await stop(isolated); }
});
