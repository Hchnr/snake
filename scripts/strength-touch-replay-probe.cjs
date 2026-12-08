// Headless actual-touch match and local replay; logs come from an isolated diagnostic build.
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');
const { spawn } = require('node:child_process');
const { CdpRequests } = require('./cdp-requests.cjs');
// Keep existing probe callers on the original upward drag unless opted in.
const openingLeft = process.env.SNAKE_STRENGTH_OPENING_LEFT === '1';
// Default remains strict: recovery must follow an actual bite.
const requireRecovery = process.env.SNAKE_STRENGTH_REQUIRE_RECOVERY !== '0';
const requireProtectionCue = process.env.SNAKE_STRENGTH_REQUIRE_PROTECTION_CUE !== '0';
const pinOpening = process.env.SNAKE_STRENGTH_PIN_OPENING === '1';
const expectFirstInputGate = process.env.SNAKE_STRENGTH_EXPECT_FIRST_INPUT === '1';
const matchTimeoutSeconds = Number(process.argv[4] || 600);
if (!Number.isInteger(matchTimeoutSeconds) || matchTimeoutSeconds < 60 || matchTimeoutSeconds > 900) {
  throw Error('Match timeout must be an integer from 60 to 900 seconds');
}
const profile = fs.mkdtempSync(path.join(os.tmpdir(), 'snake-touch-chrome-'));
const chrome = spawn(process.argv[2], [
  '--headless=new', '--mute-audio', '--no-first-run', '--no-default-browser-check',
  '--disable-background-networking', '--enable-unsafe-swiftshader', '--use-gl=angle', '--use-angle=swiftshader',
  '--remote-debugging-port=0', '--user-data-dir=' + profile, 'about:blank'
], { stdio: 'ignore' });
const delay = ms => new Promise(resolve => setTimeout(resolve, ms));
let ws, cdp, events = [], failure, multiFruitCapture, firstBiteCapture, headThreatCapture, recentHeadCapture, suppressedHeadCapture, protectedBiteCapture;
chrome.on('error', error => { failure = 'Chrome failed to start: ' + error.message; if (cdp) cdp.fail(Error(failure)); });
function stopChrome() {
  if (chrome.exitCode !== null || chrome.signalCode !== null) return;
  chrome.kill('SIGTERM');
  const timer = setTimeout(() => { if (chrome.exitCode === null && chrome.signalCode === null) chrome.kill('SIGKILL'); }, 3000);
  timer.unref();
}
function call(method, params = {}) { return cdp.call(method, params); }
async function waitFor(predicate, description, timeout = 12000) {
  const until = Date.now() + timeout;
  while (Date.now() < until) {
    if (failure) throw Error(failure);
    const result = predicate(); if (result) return result;
    await delay(30);
  }
  throw Error('Timed out: ' + description + '; recent events: ' + events.slice(-12).join(' | '));
}
function hasSince(index, fragment) { return events.slice(index).some(e => e.includes(fragment)); }
async function touch(type, points) { await call('Input.dispatchTouchEvent', { type, touchPoints: points }); }
function point(x, y, id = 1) { return { x, y, id }; }
async function tap(x, y) {
  await touch('touchStart', [point(x, y)]); await delay(120); await touch('touchEnd', []);
}
async function capture(name) {
  const directory = process.env.SNAKE_STRENGTH_CAPTURE_DIR || process.env.SNAKE_BODY_THREAT_CAPTURE_DIR || process.env.SNAKE_WEAK_EDGE_CAPTURE_DIR;
  if (!directory) return;
  fs.mkdirSync(directory, { recursive: true });
  const result = await call('Page.captureScreenshot', { format: 'png' });
  fs.writeFileSync(path.join(directory, name + '.png'), Buffer.from(result.data, 'base64'));
}
async function drag(label, x, y, endX, endY, expected) {
  const index = events.length;
  await touch('touchStart', [point(x, y)]);
  for (let i = 1; i <= 8; i++) {
    await delay(50);
    await touch('touchMove', [point(x + (endX - x) * i / 8, y + (endY - y) * i / 8)]);
  }
  await waitFor(() => events.slice(index).some(e => new RegExp('SNAKE_TOUCH_TICK \\d+ ' + expected + ' 0(?:\\s|$)').test(e)), label + ' direction');
  await touch('touchEnd', []); await delay(300);
  if (hasSince(index, 'SNAKE_TOUCH_PAUSED 1')) throw Error(label + ' unexpectedly paused the game');
  await waitFor(() => events.slice(index).filter(e => e.includes('SNAKE_TOUCH_TICK')).length >= 2, label + ' simulation');
  console.log('PASS ' + label + ' -> heading ' + expected);
}
async function main() {
  let port;
  for (let i = 0; i < 200; i++) {
    if (failure) throw Error(failure);
    try { port = fs.readFileSync(path.join(profile, 'DevToolsActivePort'), 'utf8').split('\n')[0]; break; }
    catch { await delay(100); }
  }
  if (!port) throw Error('Chrome did not expose DevTools');
  const tabs = await (await fetch('http://127.0.0.1:' + port + '/json', { signal: AbortSignal.timeout(15000) })).json();
  const tab = tabs.find(t => t.type === 'page');
  if (!tab) throw Error('Chrome did not expose a page');
  ws = new WebSocket(tab.webSocketDebuggerUrl);
  await new Promise((resolve, reject) => {
    const timer = setTimeout(() => reject(Error('DevTools socket open timed out')), 15000);
    ws.onopen = () => { clearTimeout(timer); resolve(); };
    ws.onerror = () => { clearTimeout(timer); reject(Error('DevTools socket open failed')); };
  });
  cdp = new CdpRequests(ws);
  ws.onclose = () => { failure = 'DevTools socket closed'; cdp.fail(Error(failure)); };
  ws.onerror = () => { failure = 'DevTools socket error'; cdp.fail(Error(failure)); };
  ws.onmessage = event => {
    let message;
    try { message = JSON.parse(event.data); }
    catch { failure = 'Invalid DevTools message'; cdp.fail(Error(failure)); return; }
    if (message.id) cdp.receive(message);
    if (message.method === 'Runtime.exceptionThrown') failure = 'Browser exception: ' + message.params.exceptionDetails.text;
    if (message.method === 'Runtime.consoleAPICalled') {
      const text = message.params.args.map(a => a.value || a.description || '').join(' ');
      if (text.includes('SNAKE_TOUCH_') || text.includes('SNAKE_STRENGTH_E2E ')) events.push(text);
      if (process.env.SNAKE_STRENGTH_REQUIRE_PROTECTED_BITE === '1' && text.includes('SNAKE_TOUCH_PROTECTED_BITE ') && !protectedBiteCapture)
        protectedBiteCapture = (async () => { await delay(40); await capture('actual-protected-bite'); })();
      if (process.env.SNAKE_STRENGTH_CAPTURE_MULTI_FRUIT === '1' && text.includes('SNAKE_TOUCH_REAL_MULTI_FRUIT ') && !multiFruitCapture)
        multiFruitCapture = (async () => { await delay(40); await capture('actual-multi-fruit'); })();
      if (process.env.SNAKE_STRENGTH_CAPTURE_FIRST_BITE === '1' && text.includes('SNAKE_TOUCH_REAL_FIRST_BITE ') && !firstBiteCapture)
        firstBiteCapture = (async () => { await delay(40); await capture('actual-first-bite-guide'); })();
      if (process.env.SNAKE_STRENGTH_CAPTURE_HEAD_THREAT === '1' && text.includes('SNAKE_TOUCH_REAL_HEAD_THREAT ') && !headThreatCapture)
        headThreatCapture = (async () => { await delay(40); await capture('actual-head-threat'); })();
      if (process.env.SNAKE_STRENGTH_CAPTURE_RECENT_HEAD === '1' && text.includes('SNAKE_TOUCH_RECENT_HEAD ') && !recentHeadCapture)
        recentHeadCapture = (async () => { await delay(40); await capture('recent-head-threat'); })();
      if (process.env.SNAKE_STRENGTH_CAPTURE_SUPPRESSED_HEAD === '1' && text.includes('SNAKE_TOUCH_SUPPRESSED_HEAD ') && !suppressedHeadCapture)
        suppressedHeadCapture = (async () => { await delay(40); await capture('suppressed-recent-head-threat'); })();
    }
  };
  await call('Page.enable'); await call('Runtime.enable');
  await call('Network.setUserAgentOverride', { userAgent: 'Mozilla/5.0 (Linux; Android 13; Pixel 7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/125.0 Mobile Safari/537.36' });
  await call('Emulation.setDeviceMetricsOverride', { width: 540, height: 960, deviceScaleFactor: 1, mobile: true });
  await call('Emulation.setTouchEmulationEnabled', { enabled: true, maxTouchPoints: 5 });
  // CDP implementations differ on partial touchEnd arguments. Record the DOM's
  // changed and remaining IDs so a wrong release cannot produce a false pass.
  await call('Page.addScriptToEvaluateOnNewDocument', { source: `for (const type of ['touchstart','touchend','touchcancel']) document.addEventListener(type, e => console.log('SNAKE_TOUCH_DOM ' + type + ' ' + [...e.changedTouches].map(t => t.identifier).join(',') + ' ' + [...e.touches].map(t => t.identifier).join(',')), true);` });
  await call('Page.navigate', { url: process.argv[3] });
  await waitFor(() => hasSince(0, 'SNAKE_TOUCH_HOME'), 'Unity home', 50000);
  await delay(600); await capture('home');
  if (process.env.SNAKE_STRENGTH_REPLAY_PROTECTED === '1') {
    await tap(270, 912); await delay(400); await capture('first-replay-settings');
    await tap(270, 650); await waitFor(() => hasSince(0, 'SNAKE_TOUCH_REPLAY_ARM True'), 'arm first-run practice');
    await delay(200); await capture('first-replay-armed'); await tap(270, 710);
  }
  await tap(270, 640);
  await waitFor(() => hasSince(0, 'SNAKE_TOUCH_READY'), 'start match');
  if (process.env.SNAKE_STRENGTH_REPLAY_PROTECTED === '1') await waitFor(() => hasSince(0, 'SNAKE_TOUCH_REPLAY_READY'), 'first-run practice selected');
  if (expectFirstInputGate) {
    await waitFor(() => hasSince(0, '拖动任意位置开始'), 'first-input instruction');
    await capture('waiting-for-input');
    await delay(1200);
    if (hasSince(0, 'SNAKE_TOUCH_TICK')) throw Error('Match advanced before the first gameplay input');
    await drag('first-input gate', 250, 920, 250, 840, 64);
    console.log('PASS first-input gate preserved the opening until a real drag');
  }
  await waitFor(() => hasSince(0, 'SNAKE_TOUCH_TICK'), 'first simulation tick');
  await waitFor(() => events.some(e => e.includes('SNAKE_TOUCH_CUE') && (e.includes('暂不能与对手互吃') || (process.env.SNAKE_STRENGTH_PROTECTED_BITE === '1' && e.includes('对手也有保护'))) && e.includes('全屏拖动转向') && e.includes('双指加速')), 'visible protection and control explanation');
  await capture('ready');
  if (process.env.SNAKE_STRENGTH_CAPTURE_FRUIT === '1') {
    const line = await waitFor(() => events.find(e => /SNAKE_TOUCH_FRUIT \d+ \d+/.test(e)), 'actual attracted fruit', 60000);
    await delay(150); await capture('opening-fruit');
    console.log('PASS actual opening fruit attraction (diagnostic freeze): ' + line);
  }
  if (process.env.SNAKE_WEAK_EDGE_CAPTURE_DIR) {
    const line = await waitFor(() => events.find(e => /SNAKE_TOUCH_WEAK_EDGE \d+ [^ ]+ \d+ [-0-9.]+ [-0-9.]+/.test(e)), 'actual off-screen weak-body pointer', 120000);
    const match = line.match(/SNAKE_TOUCH_WEAK_EDGE (\d+) ([^ ]+) (\d+) ([-0-9.]+) ([-0-9.]+)/);
    if (!match) throw Error('Malformed weak-body pointer diagnostic');
    await capture('weak-body-edge');
    const x = (Number(match[4]) + 70) / 2, y = (Number(match[5]) + 27) / 2;
    await drag('weak body indicator', x, y, x, y + 60, 192);
    console.log('PASS pointer referred to a marked live segment at tick ' + match[1]);
  }
  if (process.env.SNAKE_BODY_THREAT_CAPTURE_DIR) {
    const line = await waitFor(() => events.find(e => /SNAKE_TOUCH_BODY_EDGE \d+ \d+ [-0-9.]+ [-0-9.]+/.test(e)), 'actual offscreen body danger pointer', 120000);
    const match = line.match(/SNAKE_TOUCH_BODY_EDGE (\d+) (\d+) ([-0-9.]+) ([-0-9.]+)/);
    if (!match) throw Error('Malformed body danger pointer diagnostic');
    await delay(150); await capture('body-danger-edge');
    const x = (Number(match[3]) + 100) / 2, y = (Number(match[4]) + 27) / 2;
    await drag('body danger indicator', x, y, x, y + 60, 192);
    console.log('PASS body pointer referred to a marked player segment at tick ' + match[1]);
  }
  // The default recovery fixture pauses only its disposable simulation at tick 9.
  const openingTick = pinOpening ? 9 : 6;
  await waitFor(() => events.some(e => { const m = e.match(/SNAKE_TOUCH_TICK (\d+) /); return m && Number(m[1]) >= openingTick; }), 'opening ticks');
  if (pinOpening) await waitFor(() => hasSince(0, 'SNAKE_TOUCH_OPENING_GATE 9'), 'diagnostic opening gate');
  let index = events.length;
  // The explanation is not a control pad: drag from inside it.
  await touch('touchStart', [point(250, 920, 1)]); await delay(100);
  const steeredPoint = openingLeft ? point(170, 920, 1) : point(250, 840, 1);
  await touch('touchMove', [steeredPoint]);
  const expectedHeading = openingLeft ? 128 : 64;
  await waitFor(() => events.slice(index).some(e => new RegExp(`SNAKE_TOUCH_TICK \\d+ ${expectedHeading} 0(?:\\s|$)`).test(e)), 'actual steering');
  console.log('PASS protection guidance drag -> heading ' + expectedHeading);
  if (pinOpening) {
    const line = await waitFor(() => events.slice(index).find(e => /SNAKE_TOUCH_OPENING \d+ 64 /.test(e)), 'pinned recovery steering');
    if (!/SNAKE_TOUCH_OPENING 10 64 /.test(line)) throw Error('Recovery steering missed the diagnostic gate: ' + line);
    console.log('PASS recovery fixture resumed on real steering at tick 10');
  }
  if (openingLeft) {
    const line = await waitFor(() => events.slice(index).find(e => /SNAKE_TOUCH_OPENING \d+ 128 1 \d+/.test(e)), 'actual capped opening assist');
    const m = line.match(/SNAKE_TOUCH_OPENING (\d+) 128 1 (\d+)/);
    const tick = Number(m[1]), angle = Number(m[2]);
    const remaining = Math.abs(((128 * 256 - angle + 98304) & 65535) - 32768);
    if (tick > 40 || remaining < 10000 || remaining > 16384)
      throw Error('First left input did not retain the capped opening turn: ' + line);
    console.log('PASS actual left drag triggered the capped opening turn');
  }
  index = events.length;
  await touch('touchStart', [steeredPoint, point(350, 500, 2)]);
  await waitFor(() => events.slice(index).some(e => /SNAKE_TOUCH_TICK \d+ \d+ 1(?:\s|$)/.test(e)), 'actual boost');
  await waitFor(() => events.slice(index).some(e => e.includes('SNAKE_TOUCH_BOOST_NOTICE') && e.includes('免耗加速 · 剩余')), 'actual free boost notice');
  await capture('boost-active');
  console.log('PASS actual second-finger boost used the free allowance and displayed the notice');
  await touch('touchEnd', [point(350, 500, 2)]); await delay(150); await touch('touchEnd', []);
  await capture('protection'); await capture('battle');
  if (process.env.SNAKE_STRENGTH_CAPTURE_TURNS === '1') {
    async function captureTurn(heading, name) {
      if (process.env.SNAKE_STRENGTH_FREEZE_TURNS === '1') {
        const frozen = await waitFor(() => events.find(e => new RegExp('SNAKE_TOUCH_FROZEN_TURN (\\d+) ' + heading + '(?:\\s|$)').test(e)), name + ' frozen turn', 30000);
        const tick = Number(frozen.match(/SNAKE_TOUCH_FROZEN_TURN (\d+)/)[1]);
        const advanced = () => events.some(e => { const m = e.match(/SNAKE_TOUCH_TICK (\d+) /); return m && Number(m[1]) > tick; });
        await delay(200); await capture(name);
        if (advanced()) throw Error(name + ' screenshot missed the frozen simulation tick');
        await waitFor(advanced, name + ' resume', 30000);
        console.log('PASS ' + name + ' frozen at tick ' + tick + ' and resumed');
      } else { await delay(700); await capture(name); }
    }
    await drag('turn left', 270, 700, 180, 700, 128);
    await captureTurn(128, 'turn-left');
    await drag('turn down', 270, 700, 270, 790, 192);
    await captureTurn(192, 'turn-down');
    console.log('PASS turn capture completed');
  }
  if (process.env.SNAKE_STRENGTH_CAPTURE_PROTECTION_TRANSITION === '1') {
    const initial = events.find(e => /SNAKE_TOUCH_CUE \d+ .*对手也有保护/.test(e));
    if (!initial) throw Error('Did not show protected-opponent guidance');
    const line = await waitFor(() => events.find(e => /SNAKE_TOUCH_CUE \d+ .*金点可尝试吞食/.test(e)), 'opponent protection transition');
    const match = line.match(/SNAKE_TOUCH_CUE (\d+) /);
    if (!match || Number(match[1]) < 60 || Number(match[1]) >= 80) throw Error('Protection transition outside actual shield window: ' + line);
    await capture('opponents-unprotected');
    console.log('PASS actual opponent protection transition: tick ' + match[1]);
  }
  if (!requireProtectionCue) {
    console.log('SKIP protection-expiry text assertion (explicit opt-out)');
  } else {
    await waitFor(() => events.some(e => e.includes('SNAKE_TOUCH_CUE') && e.includes('保护结束')), 'visible protection expiry', 60000);
    await capture('protection-ended');
    console.log('PASS actual protection expiry notice');
  }
  if (process.env.SNAKE_STRENGTH_CAPTURE_FADE === '1') {
    const line = await waitFor(() => events.find(e => /SNAKE_TOUCH_FADE \d+ \d+ 吸果 · 防御渐弱 [123]秒/.test(e)), 'visible opening defense fade', 120000);
    const match = line.match(/SNAKE_TOUCH_FADE (\d+) (\d+) 吸果 · 防御渐弱 ([123])秒/);
    const tick = Number(match[1]), hardness = Number(match[2]);
    if (tick < 250 || tick > 280 || hardness !== 80 + Math.floor(170 * (300 - tick) / 60))
      throw Error('Opening defense fade did not match simulation: ' + line);
    await capture('opening-defense-fade');
    console.log('PASS actual opening defense fade notice at tick ' + tick + ' hardness ' + hardness);
  }
  let recoveryMissing = false;
  if (requireRecovery) {
    // A valid complete match may never create recovery. Stop waiting when
    // it ends, but still emit its recording for independent desktop replay.
    const observed = await waitFor(() => events.find(e => /SNAKE_TOUCH_RECOVERY \d+ marked=[1234] .*回追补给/.test(e)) ||
      events.find(e => e.includes('SNAKE_STRENGTH_E2E ')), 'visible recovery or completed match', 120000);
    if (observed.includes('SNAKE_TOUCH_RECOVERY ')) {
      await capture('recovery-supply');
      console.log('PASS actual recovery: ' + observed);
    } else {
      recoveryMissing = true;
      console.log('RECOVERY_NOT_OBSERVED');
    }
  } else {
    console.log('SKIP recovery assertion: this run verifies steering and replay only');
  }
  if (process.env.SNAKE_STRENGTH_CAPTURE_TIMER === '1') {
    const timer = await waitFor(() => events.find(e => e.includes('SNAKE_TOUCH_REAL_TIMER ')) || events.find(e => e.includes('SNAKE_STRENGTH_E2E ')), 'real timer or match end', matchTimeoutSeconds * 1000);
    if (!timer.includes('SNAKE_TOUCH_REAL_TIMER ')) throw Error('Match ended before the real five-second timer');
    await capture('real-five-second-timer');
    console.log('PASS actual timer display: ' + timer);
  }
  await waitFor(() => hasSince(0, 'SNAKE_STRENGTH_E2E '), 'complete actual-touch match and local replay', matchTimeoutSeconds * 1000);
  if (process.env.SNAKE_STRENGTH_REQUIRE_PROTECTED_BITE === '1') {
    const line = events.find(e => /SNAKE_TOUCH_PROTECTED_BITE \d+ \d+ \d+ -?\d+/.test(e));
    const match = line && line.match(/SNAKE_TOUCH_PROTECTED_BITE (\d+) (\d+) (\d+) (-?\d+)/);
    if (!match || Number(match[1]) < 60 || Number(match[1]) >= 80 || Number(match[2]) < 1 ||
        Number(match[3]) < 1 || Number(match[4]) >= Number(match[1])) throw Error('Missing or invalid actual protected bite: ' + line);
    if (protectedBiteCapture) await protectedBiteCapture;
    console.log('PASS actual protected bite: tick ' + match[1] + ', shield ticks ' + match[2] + ', segments ' + match[3]);
  }
  let headThreatMissing = false, recentHeadMissing = false, suppressedHeadMissing = false;
  if (process.env.SNAKE_STRENGTH_CAPTURE_HEAD_THREAT === '1') {
    const headThreat = events.find(e => /SNAKE_TOUCH_REAL_HEAD_THREAT \d+ \S+/.test(e));
    if (!headThreat || !headThreatCapture) {
      headThreatMissing = true;
      console.log('HEAD_THREAT_NOT_OBSERVED');
    } else {
      await headThreatCapture;
      console.log('PASS actual head threat: ' + headThreat);
    }
  }
  if (process.env.SNAKE_STRENGTH_CAPTURE_RECENT_HEAD === '1') {
    const recentHead = events.find(e => /SNAKE_TOUCH_RECENT_HEAD \d+/.test(e));
    if (!recentHead || !recentHeadCapture) {
      recentHeadMissing = true;
      console.log('RECENT_HEAD_NOT_OBSERVED');
    } else {
      await recentHeadCapture;
      console.log('PASS recent head threat: ' + recentHead);
    }
  }
  if (process.env.SNAKE_STRENGTH_CAPTURE_SUPPRESSED_HEAD === '1') {
    const suppressedHead = events.find(e => /SNAKE_TOUCH_SUPPRESSED_HEAD \d+ .*?(?:recovery|contact|body)=True/.test(e));
    if (!suppressedHead || !suppressedHeadCapture) {
      suppressedHeadMissing = true;
      console.log('SUPPRESSED_HEAD_NOT_OBSERVED');
    } else {
      await suppressedHeadCapture;
      console.log('PASS suppressed recent head threat: ' + suppressedHead);
    }
  }
  if (process.env.SNAKE_STRENGTH_REQUIRE_DAMAGE_WITH_RECOVERY === '1') {
    const simultaneous = events.find(e => /SNAKE_TOUCH_RECOVERY \d+ marked=[1234] .*回追补给.*contact=身体被吃掉 \d+ 节/.test(e));
    if (!simultaneous) throw Error('No concurrent actual body damage and recovery guidance observed');
    console.log('PASS concurrent damage and recovery: ' + simultaneous);
  }
  if (process.env.SNAKE_STRENGTH_CHECK_BODY_SMOOTHING === '1') {
    const body = events.find(e => /SNAKE_TOUCH_BODY_SMOOTH \d+ \d+ \d+ \d+/.test(e));
    const values = body && body.match(/SNAKE_TOUCH_BODY_SMOOTH (\d+) (\d+) (\d+) (\d+)/);
    if (!values || Number(values[1]) < 1 || Number(values[2]) < 1 || Number(values[3]) > 120100 || Number(values[4]) !== 0)
      throw Error('Actual body smoothing missing, outside its bound, or head moved: ' + body);
    console.log('PASS actual body smoothing: ' + body);
  }
  if (process.env.SNAKE_STRENGTH_CAPTURE_FIRST_BITE === '1') {
    const firstBite = events.find(e => /SNAKE_TOUCH_REAL_FIRST_BITE \d+ \S+/.test(e));
    if (!firstBite || !firstBiteCapture) throw Error('No actual first-bite guide observed');
    await firstBiteCapture;
    console.log('PASS actual first-bite guide: ' + firstBite);
  }
  if (process.env.SNAKE_STRENGTH_CAPTURE_MULTI_FRUIT === '1') {
    const multi = events.find(e => /SNAKE_TOUCH_REAL_MULTI_FRUIT \d+ [23]/.test(e));
    if (!multi || !multiFruitCapture) throw Error('No actual same-step multi-fruit effect observed');
    await multiFruitCapture;
    console.log('PASS actual simultaneous fruit effect: ' + multi);
  }
  let expectedBest = 0;
  if (process.env.SNAKE_STRENGTH_NORMAL_BEST === '1') {
    const best = await waitFor(() => events.find(e => /SNAKE_TOUCH_REAL_BEST \d+ \d+ /.test(e)), 'actual local best');
    const values = best.match(/SNAKE_TOUCH_REAL_BEST (\d+) (\d+) (.*)/);
    const label = process.env.SNAKE_STRENGTH_MULTI_OPENING === '1' ? '四向开局本机最高吞食' : '本机普通局最高吞食';
    if (!values || Number(values[1]) <= 0 || values[1] !== values[2] || !values[3].includes(label))
      throw Error('Real run did not save its actual positive bite count: ' + best);
    expectedBest = Number(values[1]);
    console.log('PASS real normal match local best: ' + values[1] + ' segments');
  }
  let expectedGrowth = 0;
  if (process.env.SNAKE_STRENGTH_LOCAL_GROWTH === '1') {
    const initialXp = process.env.SNAKE_STRENGTH_FRESH_GROWTH === '1' ? 0 : 1049;
    const initialLevel = 1 + Math.floor(initialXp / 50);
    const growthResult = new RegExp('SNAKE_TOUCH_GROWTH_RESULT ' + initialLevel + ' (\\d+) (.*)');
    const line = await waitFor(() => events.find(e => growthResult.test(e)), 'actual local growth settlement');
    const values = line.match(growthResult);
    expectedGrowth = values ? Number(values[1]) : 0;
    if (process.env.SNAKE_STRENGTH_REPLAY_PROTECTED === '1') {
      if (!values || expectedGrowth !== initialXp || !values[2].includes('首局练习 · 不增加本机经验'))
        throw Error('First-run practice did not preserve local experience: ' + line);
      console.log('PASS first-run practice preserved local experience: ' + expectedGrowth);
    } else {
      if (!values || expectedGrowth < initialXp + 5 || expectedGrowth > initialXp + 40 || !values[2].includes('本机经验 +') || (initialXp === 1049 && !values[2].includes('22级')))
        throw Error('Actual match did not apply bounded local growth: ' + line);
      console.log('PASS actual match settled local growth: ' + expectedGrowth);
    }
  }
  if (process.env.SNAKE_STRENGTH_CAPTURE_TIMER === '1') {
    const sounds = events.filter(e => e.includes('SNAKE_TOUCH_COUNTDOWN '));
    if (!sounds.length || sounds.length > 3) throw Error('Unexpected countdown cue count: ' + sounds.length);
    console.log('PASS actual countdown cue count: ' + sounds.length);
  }
  await delay(1000); await capture('result');
  if (expectedBest > 0 || expectedGrowth > 0) {
    const reloadStart = events.length;
    await call('Page.reload');
    if (expectedBest > 0) {
      await waitFor(() => events.slice(reloadStart).some(e => e.includes('SNAKE_TOUCH_STORED_BEST ' + expectedBest)), 'local best after page reload', 50000);
      console.log('PASS local best persisted across page reload: ' + expectedBest);
    }
    if (expectedGrowth > 0) {
      await waitFor(() => events.slice(reloadStart).some(e => e.includes('SNAKE_TOUCH_STORED_GROWTH ' + expectedGrowth)), 'local growth after page reload', 50000);
      console.log('PASS local growth persisted across page reload: ' + expectedGrowth);
    }
  }
  const line = events.find(e => e.includes('SNAKE_STRENGTH_E2E '));
  const match = line.match(/SNAKE_STRENGTH_E2E (?:MATCH|FAIL) -?\d+ [01] \d+ s1-[0-9a-f]{16} [A-Za-z0-9+/=]+/);
  if (!match) throw Error('Malformed strength replay result');
  console.log(match[0]);
  if (recoveryMissing || headThreatMissing || recentHeadMissing || suppressedHeadMissing) process.exitCode = 1;
}
main().then(() => { ws.close(); stopChrome(); }).catch(async error => {
  console.error(error.message); process.exitCode = 1;
  let lastInput = '';
  const changes = [];
  for (const event of events) {
    const match = event.match(/SNAKE_TOUCH_TICK (\d+) (\d+) ([01])/);
    if (match && match[2] + ':' + match[3] !== lastInput) {
      lastInput = match[2] + ':' + match[3]; changes.push(match[1] + ':' + lastInput);
    }
  }
  console.error('Observed input changes (tick:heading:boost): ' + changes.slice(0, 30).join(', '));
  console.error('Recovery notices: ' + events.filter(e => e.includes('SNAKE_TOUCH_RECOVERY')).slice(0, 12).join(' | '));
  try {
    if (ws && ws.readyState === WebSocket.OPEN) {
      const screenshot = await call('Page.captureScreenshot', { format: 'png' });
      const filename = path.join(os.tmpdir(), 'snake-touch-diagnostic-failure.png');
      fs.writeFileSync(filename, Buffer.from(screenshot.data, 'base64'));
      console.error('Failure screenshot: ' + filename);
    }
  } catch {}
  if (ws) ws.close(); stopChrome();
});
// close also fires on spawn failure, after Chrome has released its handles.
chrome.on('close', () => { try { fs.rmSync(profile, { recursive: true, force: true, maxRetries: 10, retryDelay: 100 }); } catch {} });
for (const signal of ['SIGTERM', 'SIGINT']) process.on(signal, () => {
  failure = 'Interrupted: ' + signal;
  if (cdp) cdp.fail(Error(failure));
  if (ws) ws.close();
  stopChrome();
  process.exitCode = signal === 'SIGINT' ? 130 : 143;
});
