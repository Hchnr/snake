// Internal end-to-end probe for test-account-flow-e2e.py.
// Phase "start" dispatches an expedition through the real front page; phase "claim"
// reloads the same browser profile after the fixture backdated the server record.
const fs = require('node:fs');
const path = require('node:path');
const { spawn } = require('node:child_process');

const phase = process.argv[4];
const shots = process.env.SNAKE_E2E_SHOTS;
const profile = process.env.SNAKE_E2E_PROFILE;
if (!['start', 'claim', 'daily', 'daily2', 'board'].includes(phase) || !profile || !shots) {
  console.error('Usage: account-flow-e2e-probe.cjs <chrome> <url> <start|claim|daily|daily2|board> with SNAKE_E2E_PROFILE and SNAKE_E2E_SHOTS');
  process.exit(2);
}
try { fs.unlinkSync(path.join(profile, 'DevToolsActivePort')); } catch { /* Fresh profile. */ }
const chrome = spawn(process.argv[2], [
  '--headless=new', '--mute-audio', '--no-first-run', '--no-default-browser-check', '--disable-background-networking',
  '--enable-unsafe-swiftshader', '--use-gl=angle', '--use-angle=swiftshader', '--remote-debugging-port=0',
  '--user-data-dir=' + profile, 'about:blank'
], { stdio: 'ignore' });

let ws, finished = false;
const pending = new Map();
const lines = [];
const requests = new Map();
const responses = [];
let nextId = 0;

function call(method, params = {}) {
  return new Promise((resolve, reject) => {
    const n = ++nextId;
    pending.set(n, { resolve, reject });
    ws.send(JSON.stringify({ id: n, method, params }));
  });
}
const pause = ms => new Promise(r => setTimeout(r, ms));

async function finish(code, message) {
  if (finished) return;
  finished = true;
  if (message) (code ? console.error : console.log)(message);
  const exited = new Promise(r => {
    if (chrome.exitCode !== null || chrome.signalCode !== null) r();
    else chrome.once('exit', r);
  });
  try { await call('Browser.close'); } catch { /* Chrome may already be gone. */ }
  await Promise.race([exited, pause(4000)]);
  if (chrome.exitCode === null && chrome.signalCode === null) chrome.kill('SIGTERM');
  await Promise.race([exited, pause(2000)]);
  if (chrome.exitCode === null && chrome.signalCode === null) chrome.kill('SIGKILL');
  process.exit(code);
}
const fail = (message) => finish(1, 'FAIL ' + message).catch(() => process.exit(1));
chrome.on('error', e => fail(e.message));
chrome.on('exit', code => { if (!finished) fail('Chrome exited early: ' + code); });
setTimeout(() => fail('Timed out waiting for the real account flow'), 120000).unref();

async function tap(x, y) {
  await call('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [{ x, y, id: 1 }] });
  await pause(120);
  await call('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
}
async function swipe(x, y, endX, endY) {
  const point = (px, py) => [{ x: px, y: py, id: 1 }];
  await call('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: point(x, y) });
  for (let i = 1; i <= 8; i++) {
    await pause(50);
    await call('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: point(x + (endX - x) * i / 8, y + (endY - y) * i / 8) });
  }
  await call('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
}
async function shot(name) {
  const image = await call('Page.captureScreenshot', { format: 'png' });
  fs.writeFileSync(path.join(shots, name), Buffer.from(image.data, 'base64'));
}
async function waitFor(predicate, label, timeout = 30000) {
  const deadline = Date.now() + timeout;
  for (;;) {
    const value = predicate();
    if (value) return value;
    if (Date.now() > deadline) throw Error('Timed out waiting for ' + label + '; logs: ' + lines.slice(-12).join(' | ') + '; requests: ' + responses.map(r => r.method + ' ' + r.path + ' ' + r.status).join(', '));
    await pause(100);
  }
}
const findLine = prefix => lines.find(line => line.startsWith(prefix + ' '));
function waitLine(prefix, label = prefix, timeout = 30000) {
  return waitFor(() => findLine(prefix), label, timeout);
}
const waitFront = page => waitFor(() => lines.find(line => line === 'SNAKE_E2E_FRONT ' + page || line.startsWith('SNAKE_E2E_FRONT ' + page + ' ')), 'front ' + page);
function parseLine(line) {
  const fields = {};
  for (const part of line.split(' ').slice(1)) {
    const at = part.indexOf('=');
    if (at > 0 && !(part.slice(0, at) in fields)) fields[part.slice(0, at)] = part.slice(at + 1);
  }
  return fields;
}
const countResponses = (suffix, method, status) => responses.filter(r => r.path.endsWith(suffix) && r.method === method && r.status === status).length;
async function focusPage() {
  // Unity treats a headless page as unfocused and hidden, which blocks cave sync, so emulate both.
  await call('Runtime.evaluate', { returnByValue: true, expression:
    "Object.defineProperty(document,'visibilityState',{configurable:true,get:()=>'visible'});" +
    "Object.defineProperty(document,'hidden',{configurable:true,get:()=>false});" +
    "document.dispatchEvent(new Event('visibilitychange'));window.dispatchEvent(new Event('focus'));" });
}
const expect = (condition, message) => { if (!condition) throw Error(message); };

async function runStart() {
  await waitLine('SNAKE_E2E_LOGIN');
  const login = parseLine(findLine('SNAKE_E2E_LOGIN'));
  expect(login.ok === 'True' && login.connected === 'True' && login.player && login.http === '200',
    'The real dev login did not connect a profile: ' + findLine('SNAKE_E2E_LOGIN'));
  await waitFront('home');
  await focusPage();
  await pause(600);
  await shot('e2e-home.png');

  await tap(270, 759);
  await waitFront('caves');
  await pause(1000);
  await shot('e2e-caves-empty.png');

  // First cave card trade button: design (820, 482) / 2.
  await tap(410, 241);
  await waitLine('SNAKE_E2E_START');
  const start = parseLine(findLine('SNAKE_E2E_START'));
  expect(start.ok === 'True' && start.cave === '0' && start.duration === '120' && start.unclaimed === 'True',
    'The expedition did not start as a 120 minute first cave: ' + findLine('SNAKE_E2E_START'));
  expect(countResponses('/expedition/start', 'POST', 200) === 1, 'No 200 response for expedition start');
  expect(countResponses('/bootstrap', 'GET', 200) >= 2, 'Cave page did not resync bootstrap from the server');
  await pause(900);
  await shot('e2e-caves-running.png');
  await finish(0, `PASS start phase: player=${login.player} started two hour cave through the real server`);
}

async function runClaim() {
  const expectedPlayer = process.env.SNAKE_E2E_EXPECT_PLAYER;
  await waitLine('SNAKE_E2E_LOGIN');
  const login = parseLine(findLine('SNAKE_E2E_LOGIN'));
  expect(login.ok === 'True' && login.connected === 'True' && login.player === expectedPlayer,
    'Reload did not reconnect the same account: ' + findLine('SNAKE_E2E_LOGIN'));
  await waitFront('home');
  await focusPage();
  await pause(400);

  await tap(270, 759);
  await waitFront('caves');
  const syncDeadline = Date.now() + 10000;
  while (countResponses('/bootstrap', 'GET', 200) < 2 && Date.now() < syncDeadline) await pause(100);
  expect(countResponses('/bootstrap', 'GET', 200) >= 2, 'Cave page did not resync bootstrap from the server');
  await pause(700);
  await shot('e2e-caves-complete.png');

  // Claim button: design (540, 857) / 2.
  await tap(270, 428);
  await waitLine('SNAKE_E2E_CLAIM');
  const claim = parseLine(findLine('SNAKE_E2E_CLAIM'));
  expect(claim.ok === 'True' && claim.claimed === 'True', 'Claim was not accepted: ' + findLine('SNAKE_E2E_CLAIM'));
  expect(claim.coins === process.env.SNAKE_E2E_EXPECT_COINS && claim.experience === process.env.SNAKE_E2E_EXPECT_XP &&
    claim.fragments === process.env.SNAKE_E2E_EXPECT_FRAGMENTS && claim.totalCoins === claim.coins && claim.totalXp === claim.experience,
    'Claim reward did not match the settled two hour cave: ' + findLine('SNAKE_E2E_CLAIM'));
  expect(countResponses('/expedition/claim', 'POST', 200) === 1, 'No 200 response for expedition claim');
  await pause(700);
  await shot('e2e-caves-claimed.png');

  await tap(88, 58);
  await waitFront('home');
  await pause(500);
  await shot('e2e-home-after.png');

  await tap(425, 759);
  await waitFront('more');
  await pause(350);
  await tap(270, 410);
  await waitFront('leaderboard');
  await waitLine('SNAKE_E2E_BOARD');
  const board = parseLine(findLine('SNAKE_E2E_BOARD'));
  expect(board.ok === 'True' && board.connected === 'True' && board.rows === '0' && board.rank === '0' && board.total === '0',
    'Empty leaderboard did not load from the real server: ' + findLine('SNAKE_E2E_BOARD'));
  expect(countResponses('/leaderboard', 'GET', 200) === 1, 'No 200 response for the leaderboard request');
  await pause(500);
  await shot('e2e-board-empty.png');
  await finish(0, `PASS claim phase: claimed +${claim.coins} coins +${claim.experience} experience +${claim.fragments} fragment; empty board loaded`);
}

async function runDaily(second = false) {
  const expectedPlayer = process.env.SNAKE_E2E_EXPECT_PLAYER;
  await waitLine('SNAKE_E2E_LOGIN');
  const login = parseLine(findLine('SNAKE_E2E_LOGIN'));
  expect(login.ok === 'True' && login.connected === 'True' && login.player === expectedPlayer,
    'Daily phase did not reconnect the same account: ' + findLine('SNAKE_E2E_LOGIN'));
  await waitFront('home');
  await focusPage();
  await pause(500);

  await tap(425, 759);
  await waitFront('more');
  await pause(400);
  // Daily challenge button on the more page: design (540, 640) / 2.
  await tap(270, 320);
  await waitLine('SNAKE_E2E_DAILY_START');
  const start = parseLine(findLine('SNAKE_E2E_DAILY_START'));
  expect(start.ok === 'True' && start.runId === 'set' && start.rules && start.error === '',
    'The real daily challenge did not start: ' + findLine('SNAKE_E2E_DAILY_START'));
  expect(countResponses('/challenge/start', 'POST', 200) === 1, 'No 200 response for challenge start');

  await pause(600);
  await swipe(270, 620, 270, 800);
  await pause(900);
  await swipe(270, 620, 140, 620);
  await waitLine('SNAKE_E2E_SUBMIT', 'daily replay verification', 260000);
  const submit = parseLine(findLine('SNAKE_E2E_SUBMIT'));
  expect(submit.ok === 'True' && submit.verified === 'True' && /^\d+$/.test(submit.score || '') && submit.error === '',
    'The real server did not verify the daily replay: ' + findLine('SNAKE_E2E_SUBMIT'));
  expect(countResponses('/challenge/submit', 'POST', 200) === 1, 'No 200 response for challenge submit');
  await waitLine('SNAKE_E2E_RANK');
  const rank = parseLine(findLine('SNAKE_E2E_RANK'));
  if (second) {
    expect(rank.ok === 'True' && rank.total === '2' && rank.rows === '2' && ['1', '2'].includes(rank.rank) &&
      (rank.rank === '1' ? rank.gap === '0' : /^\d+$/.test(rank.gap || '')),
      'The second verified result did not see the two-player board: ' + findLine('SNAKE_E2E_RANK'));
    for (const [key, envKey] of [['coins', 'SNAKE_E2E_EXPECT_COINS'], ['experience', 'SNAKE_E2E_EXPECT_XP'],
      ['questCoins', 'SNAKE_E2E_EXPECT_QUEST_COINS'], ['questExperience', 'SNAKE_E2E_EXPECT_QUEST_XP'],
      ['unlockedSkin', 'SNAKE_E2E_EXPECT_SKIN']]) {
      const expected = process.env[envKey];
      if (expected !== undefined) expect(submit[key] === expected,
        `The second daily reward ${key} was ${submit[key]} instead of ${expected}: ` + findLine('SNAKE_E2E_SUBMIT'));
    }
    await pause(700);
    await shot('e2e-daily-result-second.png');
    // The WebGL build has no Douyin share target, so tapping 挑战好友 must still answer
    // inside the result details instead of looking like a dead button.
    // Share sits inside the result card: card at (75,270), button local (480,1155)+(325,100) -> (359,738).
    await tap(359, 738);
    await waitLine('SNAKE_E2E_SHARE', 'share feedback', 15000);
    const share = parseLine(findLine('SNAKE_E2E_SHARE'));
    expect(share.notice === '当前平台暂不支持分享', 'Tapping share gave no usable feedback: ' + findLine('SNAKE_E2E_SHARE'));
    await pause(600);
    await shot('e2e-daily-result-share.png');
    await finish(0, `PASS daily2 phase: score=${submit.score} verified coins=${submit.coins} experience=${submit.experience} questCoins=${submit.questCoins} questExperience=${submit.questExperience} unlockedSkin=${submit.unlockedSkin} rank=${rank.rank}/${rank.total} share=unsupported`);
    return;
  }
  expect(rank.ok === 'True' && rank.rank === '1' && rank.total === '1' && rank.rows === '1' && rank.gap === '0',
    'The verified result did not see itself ranked alone on the fresh board: ' + findLine('SNAKE_E2E_RANK'));
  await pause(700);
  await shot('e2e-daily-result.png');

  // Reload to prove the populated leaderboard is persisted server side and rendered again.
  const base = lines.length;
  await call('Page.navigate', { url: process.argv[3] });
  await waitFor(() => lines.slice(base).some(l => l.startsWith('SNAKE_E2E_LOGIN ok=True connected=True')), 'login after reload');
  await waitFor(() => lines.slice(base).includes('SNAKE_E2E_FRONT home'), 'home after reload');
  await focusPage();
  await pause(500);
  await tap(425, 759);
  await waitFor(() => lines.slice(base).includes('SNAKE_E2E_FRONT more'), 'more page after reload');
  await pause(400);
  await tap(270, 410);
  await waitFor(() => lines.slice(base).includes('SNAKE_E2E_FRONT leaderboard'), 'leaderboard page after reload');
  await waitFor(() => lines.slice(base).some(l => l.startsWith('SNAKE_E2E_BOARD ')), 'populated leaderboard reply');
  const board = parseLine(lines.slice(base).find(l => l.startsWith('SNAKE_E2E_BOARD ')));
  expect(board.ok === 'True' && board.connected === 'True' && board.rows === '1' && board.rank === '1' && board.total === '1',
    'The reloaded leaderboard did not show the verified daily row: ' + lines.slice(base).find(l => l.startsWith('SNAKE_E2E_BOARD ')));
  await pause(600);
  await shot('e2e-board-one.png');
  await finish(0, `PASS daily phase: score=${submit.score} verified coins=${submit.coins} experience=${submit.experience} rank=1/1 rows=1`);
}

async function runBoard() {
  const expectedPlayer = process.env.SNAKE_E2E_EXPECT_PLAYER;
  const expectedRank = process.env.SNAKE_E2E_EXPECT_RANK;
  const expectedRows = process.env.SNAKE_E2E_EXPECT_ROWS;
  const expectedTotal = process.env.SNAKE_E2E_EXPECT_TOTAL;
  const expectedGap = process.env.SNAKE_E2E_EXPECT_GAP;
  await waitLine('SNAKE_E2E_LOGIN');
  const login = parseLine(findLine('SNAKE_E2E_LOGIN'));
  expect(login.ok === 'True' && login.connected === 'True' && login.player === expectedPlayer,
    'Board phase did not reconnect the same account: ' + findLine('SNAKE_E2E_LOGIN'));
  if (process.env.SNAKE_E2E_EXPECT_SAVED_COINS) {
    expect(login.coins === process.env.SNAKE_E2E_EXPECT_SAVED_COINS && login.experience === process.env.SNAKE_E2E_EXPECT_SAVED_XP &&
      login.completed === process.env.SNAKE_E2E_EXPECT_SAVED_COMPLETED && login.daily === process.env.SNAKE_E2E_EXPECT_SAVED_DAILY &&
      login.quest === 'True' && login.skin1 === 'True',
      'Restarted server did not restore the saved profile on login: ' + findLine('SNAKE_E2E_LOGIN'));
  }
  await waitFront('home');
  await focusPage();
  await pause(500);
  if (process.env.SNAKE_E2E_HOME_SHOT) await shot(process.env.SNAKE_E2E_HOME_SHOT);
  await tap(425, 759);
  await waitFront('more');
  await pause(400);
  await tap(270, 410);
  await waitFront('leaderboard');
  await waitLine('SNAKE_E2E_BOARD');
  const board = parseLine(findLine('SNAKE_E2E_BOARD'));
  expect(board.ok === 'True' && board.connected === 'True' && board.rows === expectedRows && board.total === expectedTotal && board.rank === expectedRank,
    'Two-player board header did not match the verified server state: ' + findLine('SNAKE_E2E_BOARD'));
  await waitLine('SNAKE_E2E_BOARD_SELF');
  const self = parseLine(findLine('SNAKE_E2E_BOARD_SELF'));
  expect(self.rows === expectedRows && self.rank === expectedRank && self.selfRank === expectedRank && self.total === expectedTotal && self.gap === expectedGap,
    'The current player row was not matched on the two-player board: ' + findLine('SNAKE_E2E_BOARD_SELF'));
  await pause(700);
  await shot('e2e-board-two.png');
  // The board has no verified run token of its own; its share button must point the
  // player back to a verified result instead of looking inert.
  await tap(270, 772);
  await waitLine('SNAKE_E2E_BOARD_SHARE', 'board share guidance', 15000);
  const guidance = parseLine(findLine('SNAKE_E2E_BOARD_SHARE'));
  expect(guidance.notice === '请在已验证的每日挑战结果页分享', 'Board share guidance missing: ' + findLine('SNAKE_E2E_BOARD_SHARE'));
  await pause(600);
  await shot('e2e-board-share-guidance.png');
  await finish(0, `PASS board phase: rows=${self.rows} rank=${self.rank} selfRank=${self.selfRank} total=${self.total} gap=${self.gap} shareGuidance=ok`);
}

(async () => {
  fs.mkdirSync(shots, { recursive: true });
  let port;
  for (let i = 0; i < 200; i++) {
    try { port = fs.readFileSync(path.join(profile, 'DevToolsActivePort'), 'utf8').split('\n')[0]; break; }
    catch { await pause(100); }
  }
  if (!port) throw Error('Chrome did not expose DevTools');
  const tabs = await (await fetch('http://127.0.0.1:' + port + '/json')).json();
  const tab = tabs.find(t => t.type === 'page');
  if (!tab) throw Error('No browser page');
  ws = new WebSocket(tab.webSocketDebuggerUrl);
  await new Promise((resolve, reject) => { ws.onopen = resolve; ws.onerror = reject; });
  ws.onmessage = event => {
    const message = JSON.parse(event.data);
    if (message.id && pending.has(message.id)) {
      const p = pending.get(message.id); pending.delete(message.id);
      message.error ? p.reject(Error(message.error.message)) : p.resolve(message.result);
    }
    if (message.method === 'Runtime.exceptionThrown') { fail('Browser exception: ' + message.params.exceptionDetails.text); return; }
    if (message.method === 'Runtime.consoleAPICalled') {
      const text = message.params.args.map(a => a.value !== undefined ? String(a.value) : (a.description || '')).join(' ');
      if (text.includes('SNAKE_E2E')) lines.push(text.trim());
    }
    if (message.method === 'Network.requestWillBeSent') {
      const request = message.params.request;
      if (request.url.includes('/api/v3/')) requests.set(message.params.requestId, { path: new URL(request.url).pathname, method: request.method });
    }
    if (message.method === 'Network.responseReceived') {
      const entry = requests.get(message.params.requestId);
      if (entry) responses.push({ path: entry.path, method: entry.method, status: message.params.response.status });
    }
  };
  await call('Page.enable');
  await call('Runtime.enable');
  await call('Network.enable');
  await call('Network.setUserAgentOverride', { userAgent: 'Mozilla/5.0 (Linux; Android 13; Pixel 7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/125.0 Mobile Safari/537.36' });
  await call('Emulation.setTouchEmulationEnabled', { enabled: true, maxTouchPoints: 2 });
  await call('Emulation.setDeviceMetricsOverride', { width: 540, height: 960, deviceScaleFactor: 1, mobile: true });
  await call('Page.navigate', { url: process.argv[3] });
  if (phase === 'start') await runStart();
  else if (phase === 'claim') await runClaim();
  else if (phase === 'daily') await runDaily();
  else if (phase === 'daily2') await runDaily(true);
  else await runBoard();
})().catch(async e => { try { if (ws) await shot('e2e-failed.png'); } catch {} await fail(String(e && e.stack || e)); });
