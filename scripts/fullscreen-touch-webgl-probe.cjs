// Headless CDP touch test; Unity logs come from an isolated diagnostic build.
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');
const { spawn } = require('node:child_process');
const profile = fs.mkdtempSync(path.join(os.tmpdir(), 'snake-touch-chrome-'));
const chrome = spawn(process.argv[2], [
  '--headless=new', '--mute-audio', '--no-first-run', '--no-default-browser-check',
  '--disable-background-networking', '--enable-unsafe-swiftshader', '--use-gl=angle', '--use-angle=swiftshader',
  '--remote-debugging-port=0', '--user-data-dir=' + profile, 'about:blank'
], { stdio: 'ignore' });
const delay = ms => new Promise(resolve => setTimeout(resolve, ms));
// Coordinates below are authored for the 540 x 960 reference viewport.
// Map them into the centered 1080 x 1920 Unity safe layout for other sizes.
const viewportWidth = Number(process.env.SNAKE_TOUCH_VIEWPORT_WIDTH || 540);
const viewportHeight = Number(process.env.SNAKE_TOUCH_VIEWPORT_HEIGHT || 960);
if (!Number.isInteger(viewportWidth) || !Number.isInteger(viewportHeight) ||
    viewportWidth < 240 || viewportWidth > 1440 || viewportHeight < 400 || viewportHeight > 3200)
  throw Error('Invalid touch viewport size');
const viewportScale = Math.min(viewportWidth / 540, viewportHeight / 960);
const viewportLeft = (viewportWidth - 540 * viewportScale) / 2;
const viewportTop = (viewportHeight - 960 * viewportScale) / 2;
let ws, sequence = 0, pending = new Map(), events = [], failure, consoleErrors = [];
function call(method, params = {}) {
  const id = ++sequence;
  return new Promise((resolve, reject) => { pending.set(id, { resolve, reject }); ws.send(JSON.stringify({ id, method, params })); });
}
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
function point(x, y, id = 1) { return { x: viewportLeft + x * viewportScale, y: viewportTop + y * viewportScale, id }; }
async function tap(x, y) {
  await touch('touchStart', [point(x, y)]); await delay(120); await touch('touchEnd', []);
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
    try { port = fs.readFileSync(path.join(profile, 'DevToolsActivePort'), 'utf8').split('\n')[0]; break; }
    catch { await delay(100); }
  }
  if (!port) throw Error('Chrome did not expose DevTools');
  const tabs = await (await fetch('http://127.0.0.1:' + port + '/json')).json();
  const tab = tabs.find(t => t.type === 'page');
  ws = new WebSocket(tab.webSocketDebuggerUrl);
  await new Promise((resolve, reject) => { ws.onopen = resolve; ws.onerror = reject; });
  ws.onmessage = event => {
    const message = JSON.parse(event.data);
    if (message.id && pending.has(message.id)) {
      const p = pending.get(message.id); pending.delete(message.id);
      message.error ? p.reject(Error(message.error.message)) : p.resolve(message.result);
    }
    if (message.method === 'Runtime.exceptionThrown') failure = 'Browser exception: ' + message.params.exceptionDetails.text;
    if (message.method === 'Runtime.consoleAPICalled') {
      const text = message.params.args.map(a => a.value || a.description || '').join(' ');
      if (text.includes('SNAKE_TOUCH_')) events.push(text);
      if (message.params.type === 'error') consoleErrors.push(text);
    }
  };
  await call('Page.enable'); await call('Runtime.enable');
  await call('Network.setUserAgentOverride', { userAgent: 'Mozilla/5.0 (Linux; Android 13; Pixel 7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/125.0 Mobile Safari/537.36' });
  await call('Emulation.setDeviceMetricsOverride', { width: viewportWidth, height: viewportHeight, deviceScaleFactor: 1, mobile: true });
  await call('Emulation.setTouchEmulationEnabled', { enabled: true, maxTouchPoints: 5 });
  // CDP implementations differ on partial touchEnd arguments. Record the DOM's
  // changed and remaining IDs so a wrong release cannot produce a false pass.
  await call('Page.addScriptToEvaluateOnNewDocument', { source: `for (const type of ['touchstart','touchend','touchcancel']) document.addEventListener(type, e => console.log('SNAKE_TOUCH_DOM ' + type + ' ' + [...e.changedTouches].map(t => t.identifier).join(',') + ' ' + [...e.touches].map(t => t.identifier).join(',')), true);` });
  await call('Page.navigate', { url: process.argv[3] });
  await waitFor(() => hasSince(0, 'SNAKE_TOUCH_HOME'), 'Unity home', 50000);
  if (process.env.SNAKE_TOUCH_GROWTH_HOME_SCREENSHOT) {
    await waitFor(() => hasSince(0, 'SNAKE_TOUCH_GROWTH_HOME 本机成长 2级 | 下级 14/50'), 'local growth home state');
    await delay(300);
    const shot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_GROWTH_HOME_SCREENSHOT, Buffer.from(shot.data, 'base64'));
    console.log('PASS home shows loaded local growth level and progress');
    return;
  }
  if (process.env.SNAKE_TOUCH_ACCOUNT_SCREENSHOTS) {
    // The fixture seeds a connected profile (no login/network); every label below is drawn by
    // the production HomeScreen / DrawCaves code for a connected account.
    await waitFor(() => hasSince(0, 'SNAKE_TOUCH_FRONT home'), 'connected home front log');
    await delay(500);
    let accountShot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_ACCOUNT_HOME_SCREENSHOT, Buffer.from(accountShot.data, 'base64'));
    console.log('PASS connected home shows the growth strip and the unlock progress');
    let accountIndex = events.length;
    await tap(270, 759);
    await waitFor(() => hasSince(accountIndex, 'SNAKE_TOUCH_FRONT caves'), 'connected caves page');
    await delay(400);
    accountShot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_ACCOUNT_CAVES_SCREENSHOT, Buffer.from(accountShot.data, 'base64'));
    console.log('PASS connected caves page shows a finished expedition ready to claim');
    accountIndex = events.length;
    await tap(88, 58);
    await waitFor(() => hasSince(accountIndex, 'SNAKE_TOUCH_FRONT home'), 'connected home after caves');
    await delay(400);
    accountShot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_ACCOUNT_HOME_READY_SCREENSHOT, Buffer.from(accountShot.data, 'base64'));
    console.log('PASS connected home after caves shows the in-progress expedition line');
    return;
  }
  if (process.env.SNAKE_TOUCH_GUARD_COMPARISON_SCREENSHOT || process.env.SNAKE_TOUCH_BOOST_COMPARISON_SCREENSHOT) {
    const boostComparison = !!process.env.SNAKE_TOUCH_BOOST_COMPARISON_SCREENSHOT;
    const comparisonScreenshot = process.env.SNAKE_TOUCH_BOOST_COMPARISON_SCREENSHOT || process.env.SNAKE_TOUCH_GUARD_COMPARISON_SCREENSHOT;
    await delay(500); await tap(270, 640); await delay(500);
    const chooser = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(comparisonScreenshot, Buffer.from(chooser.data, 'base64'));
    await tap(270, 400);
    const first = await waitFor(() => events.find(e => e.includes('SNAKE_TOUCH_GUARD_CHOICE 0 ')), 'start comparison A');
    await touch('touchStart', [point(250, 920)]); await delay(100);
    await touch('touchMove', [point(250, 840)]); await delay(100); await touch('touchEnd', []);
    await waitFor(() => events.find(e => e.includes('SNAKE_TOUCH_GUARD_RESULT 方案 A · 结束 | ' + (boostComparison ? '加速对照' : '护尾对照') + ' · 不计账号奖励或排行')), 'comparison A result');
    await delay(300); await tap(180, 738);
    await waitFor(() => events.find(e => e.includes('SNAKE_TOUCH_GUARD_SUMMARY 吃 0 节 · 失 0 节 · 存活 0 秒 |')), 'comparison summary after return');
    await delay(200);
    const after = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(comparisonScreenshot + '.after.png', Buffer.from(after.data, 'base64'));
    await tap(270, 480);
    const second = await waitFor(() => events.find(e => e.includes('SNAKE_TOUCH_GUARD_CHOICE 1 ')), 'start comparison B');
    const parse = line => line.match(/SNAKE_TOUCH_GUARD_CHOICE (\d) (-?\d+) (True|False) (\S+) (-?\d+) (-?\d+)/);
    const a = parse(first), b = parse(second);
    if (!a || !b || a[2] !== b[2] || a[3] !== b[3] || a[5] !== b[5] || a[6] !== b[6] ||
        a[4] !== (boostComparison ? 'strength-local-multi-growth-protected-bite-1' : 'strength-local-advantage-16') || b[4] !== (boostComparison ? 'strength-local-protected-boost-reserve-1' : 'strength-local-advantage-17'))
      throw Error('comparison variants do not share initial setup: ' + first + ' / ' + second);
    console.log('PASS chooser, controlled A result and B start share the initial setup');
    return;
  }
  if (process.env.SNAKE_TOUCH_OFFLINE_MORE_SCREENSHOT) {
    await waitFor(() => events.find(e => e.includes('SNAKE_TOUCH_OFFLINE_HOME 试玩模式 | 不计奖励')), 'offline-only home');
    await delay(300); await tap(425, 755);
    await waitFor(() => events.find(e => e.includes('SNAKE_TOUCH_OFFLINE_MORE 旧版每日练习  ·  60 秒')), 'offline daily practice label');
    const moreShot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_OFFLINE_MORE_SCREENSHOT, Buffer.from(moreShot.data, 'base64'));
    await tap(270, 410);
    await waitFor(() => events.find(e => e.includes('SNAKE_TOUCH_OFFLINE_BOARD 试玩版暂不开放排行榜')), 'offline ranking explanation');
    const boardShot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_OFFLINE_MORE_SCREENSHOT + '.board.png', Buffer.from(boardShot.data, 'base64'));
    let actionIndex = events.length;
    await tap(75, 70);
    await waitFor(() => hasSince(actionIndex, 'SNAKE_TOUCH_OFFLINE_HOME 试玩模式 | 不计奖励'), 'return to offline home');
    actionIndex = events.length; await tap(425, 755);
    await waitFor(() => hasSince(actionIndex, 'SNAKE_TOUCH_OFFLINE_MORE 旧版每日练习  ·  60 秒'), 'return to offline more');
    actionIndex = events.length; await tap(270, 320);
    await waitFor(() => hasSince(actionIndex, 'SNAKE_TOUCH_OFFLINE_DAILY practice=True | 离线练习不计账号奖励'), 'actual offline daily practice');
    console.log('PASS offline daily practice starts without a signed run; unavailable ranking is clearly labelled');
    return;
  }
  if (process.env.SNAKE_TOUCH_OFFLINE_HOME_SCREENSHOT) {
    await waitFor(() => events.find(e => e.includes('SNAKE_TOUCH_OFFLINE_HOME 试玩模式 | 不计奖励 | 试玩暂不开放 | 离线试玩 · 不计账号奖励 | reconnect=False')), 'offline-only home');
    const homeShot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_OFFLINE_HOME_SCREENSHOT, Buffer.from(homeShot.data, 'base64'));
    await delay(300); await tap(270, 755);
    await waitFor(() => events.find(e => e.includes('SNAKE_TOUCH_OFFLINE_CAVES 试玩版暂不开放探洞 | 可以继续体验吞食对战')), 'offline caves explanation');
    const caveShot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_OFFLINE_HOME_SCREENSHOT + '.caves.png', Buffer.from(caveShot.data, 'base64'));
    console.log('PASS offline home and caves accurately describe unavailable account features');
    return;
  }
  if (process.env.SNAKE_TOUCH_CONNECTED_TRIAL === '1') {
    await delay(600); await tap(115, 755); await delay(400);
    let index = events.length; await tap(385, 500);
    await waitFor(() => hasSince(index, 'SNAKE_TOUCH_CONNECTED_SELECTED 1'), 'select unowned skin');
    index = events.length; await tap(270, 846);
    await waitFor(() => hasSince(index, 'SNAKE_TOUCH_CONNECTED_TRIAL skin=1 owned=False'), 'enable free practice trial');
    await delay(400);
    if (process.env.SNAKE_TOUCH_CONNECTED_TRIAL_SCREENSHOT) {
      const screenshot = await call('Page.captureScreenshot', { format: 'png' });
      fs.writeFileSync(process.env.SNAKE_TOUCH_CONNECTED_TRIAL_SCREENSHOT, Buffer.from(screenshot.data, 'base64'));
    }
    index = events.length; await tap(270, 846);
    await waitFor(() => hasSince(index, 'SNAKE_TOUCH_CONNECTED_TRIAL skin=-1 owned=False'), 'restore account skin');
    index = events.length; await tap(270, 846);
    await waitFor(() => hasSince(index, 'SNAKE_TOUCH_CONNECTED_TRIAL skin=1 owned=False'), 're-enable practice trial');
    await tap(88, 58); await delay(400);
    index = events.length; await tap(270, 640);
    await waitFor(() => hasSince(index, 'SNAKE_TOUCH_CONNECTED_MATCH skin=1 owned=False'), 'start trial with selected visual');
    console.log('PASS synthetic connected account: free trial, restore, and strength match visual');
    return;
  }
  if (process.env.SNAKE_TOUCH_SKIN_CHECK === '1') {
    const skin = process.env.SNAKE_TOUCH_SKIN_ID === '25' ? 25 : 1;
    await delay(600);
    let index = events.length;
    await tap(115, 755);
    await waitFor(() => hasSince(index, 'SNAKE_TOUCH_FRONT skins'), 'open wardrobe');
    await delay(300);
    index = events.length; await tap(385, skin === 25 ? 675 : 500);
    await waitFor(() => hasSince(index, 'SNAKE_TOUCH_SKIN_SELECTED ' + skin), 'select skin');
    index = events.length; await tap(270, 790);
    await waitFor(() => hasSince(index, 'SNAKE_TOUCH_SKIN_EQUIPPED ' + skin), 'apply skin');
    await delay(300);
    if (process.env.SNAKE_TOUCH_SKIN_SCREENSHOT) {
      const screenshot = await call('Page.captureScreenshot', { format: 'png' });
      fs.writeFileSync(process.env.SNAKE_TOUCH_SKIN_SCREENSHOT, Buffer.from(screenshot.data, 'base64'));
    }
    index = events.length; await tap(88, 58);
    await waitFor(() => hasSince(index, 'SNAKE_TOUCH_FRONT home skin=' + skin), 'return with selected skin');
    if (process.env.SNAKE_TOUCH_SKIN_PERSIST_CHECK === '1') {
      index = events.length;
      await call('Page.reload', { ignoreCache: true });
      await waitFor(() => hasSince(index, 'SNAKE_TOUCH_FRONT home skin=' + skin), 'restore selected skin after reload');
      console.log('PASS offline cosmetic survives page reload');
    }
    console.log('PASS wardrobe selection, apply and return to home');
  }
  if (process.env.SNAKE_TOUCH_WARDROBE_SCREENSHOT) {
    await delay(600);
    let index = events.length;
    await tap(270, 400);
    await waitFor(() => hasSince(index, 'SNAKE_TOUCH_FRONT skins'), 'open wardrobe');
    await delay(300);
    const wardrobeShot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_WARDROBE_SCREENSHOT, Buffer.from(wardrobeShot.data, 'base64'));
    console.log('PASS wardrobe page opened at this viewport');
    index = events.length; await tap(88, 58);
    await waitFor(() => hasSince(index, 'SNAKE_TOUCH_FRONT home'), 'return from the wardrobe capture');
  }
  if (process.env.SNAKE_TOUCH_CAVES_SCREENSHOT) {
    await delay(300);
    let index = events.length;
    await tap(270, 759);
    await waitFor(() => hasSince(index, 'SNAKE_TOUCH_FRONT caves'), 'open cave album');
    await delay(300);
    const cavesShot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_CAVES_SCREENSHOT, Buffer.from(cavesShot.data, 'base64'));
    console.log('PASS cave album opened at this viewport');
    index = events.length; await tap(88, 58);
    await waitFor(() => hasSince(index, 'SNAKE_TOUCH_FRONT home'), 'return from the cave album');
  }
  if (process.env.SNAKE_TOUCH_MORE_SCREENSHOT) {
    await delay(300);
    let index = events.length;
    await tap(425, 759);
    await waitFor(() => hasSince(index, 'SNAKE_TOUCH_FRONT more'), 'open the more page');
    await delay(300);
    const moreShot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_MORE_SCREENSHOT, Buffer.from(moreShot.data, 'base64'));
    console.log('PASS more page opened at this viewport');
    index = events.length; await tap(88, 58);
    await waitFor(() => hasSince(index, 'SNAKE_TOUCH_FRONT home'), 'return from the more page');
  }
  if (process.env.SNAKE_TOUCH_BOARD_SCREENSHOT) {
    await delay(300);
    let index = events.length;
    await tap(425, 759);
    await waitFor(() => hasSince(index, 'SNAKE_TOUCH_FRONT more'), 'open the more page for the ranking');
    index = events.length; await tap(270, 410);
    await waitFor(() => hasSince(index, 'SNAKE_TOUCH_OFFLINE_BOARD 试玩版暂不开放排行榜'), 'open the unavailable ranking');
    await delay(300);
    const boardShot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_BOARD_SCREENSHOT, Buffer.from(boardShot.data, 'base64'));
    console.log('PASS offline ranking page captured at this viewport');
    index = events.length; await tap(88, 58);
    await waitFor(() => hasSince(index, 'SNAKE_TOUCH_FRONT home'), 'return from the offline ranking');
  }
  if (process.env.SNAKE_TOUCH_CAVES_STATE_SCREENSHOTS) {
    await delay(300);
    let index = events.length;
    await tap(270, 759);
    await waitFor(() => hasSince(index, 'SNAKE_TOUCH_FRONT caves'), 'open the caves page for the dispatched frame');
    await delay(300);
    let shot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_CAVES_DISPATCHED_SCREENSHOT, Buffer.from(shot.data, 'base64'));
    console.log('PASS dispatched cave page captured at this viewport');
    index = events.length; await tap(88, 58);
    await waitFor(() => hasSince(index, 'SNAKE_TOUCH_FRONT home'), 'return from the dispatched cave page');
    index = events.length; await tap(270, 759);
    await waitFor(() => hasSince(index, 'SNAKE_TOUCH_FRONT caves'), 'open the caves page for the cave list');
    await delay(300);
    shot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_CAVES_IDLE_SCREENSHOT, Buffer.from(shot.data, 'base64'));
    console.log('PASS cave list page captured at this viewport');
    index = events.length; await tap(270, 592);
    await waitFor(() => hasSince(index, 'SNAKE_TOUCH_FRONT cave-album'), 'open the cave album');
    await delay(300);
    shot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_CAVE_ALBUM_SCREENSHOT, Buffer.from(shot.data, 'base64'));
    console.log('PASS cave album page captured at this viewport');
    index = events.length; await tap(88, 58);
    await waitFor(() => hasSince(index, 'SNAKE_TOUCH_FRONT caves'), 'return from the cave album');
    index = events.length; await tap(88, 58);
    await waitFor(() => hasSince(index, 'SNAKE_TOUCH_FRONT home'), 'return from the cave list');
  }
  if (process.env.SNAKE_TOUCH_BOARD_ROWS_SCREENSHOT) {
    await delay(300);
    let index = events.length;
    await tap(425, 759);
    await waitFor(() => hasSince(index, 'SNAKE_TOUCH_FRONT more'), 'open the more page for the populated ranking');
    index = events.length; await tap(270, 410);
    await waitFor(() => hasSince(index, 'SNAKE_TOUCH_FRONT leaderboard'), 'open the populated ranking');
    await delay(300);
    const rowsShot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_BOARD_ROWS_SCREENSHOT, Buffer.from(rowsShot.data, 'base64'));
    console.log('PASS populated ranking page captured at this viewport');
    index = events.length; await tap(88, 58);
    await waitFor(() => hasSince(index, 'SNAKE_TOUCH_FRONT home'), 'return from the populated ranking');
  }
  if (process.env.SNAKE_TOUCH_TALENTS_SCREENSHOT) {
    await delay(300);
    let index = events.length;
    await tap(425, 759);
    await waitFor(() => hasSince(index, 'SNAKE_TOUCH_FRONT more'), 'open the more page for the talents');
    index = events.length; await tap(270, 500);
    await waitFor(() => hasSince(index, 'SNAKE_TOUCH_FRONT talents'), 'open the talent page');
    await delay(300);
    const talentsShot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_TALENTS_SCREENSHOT, Buffer.from(talentsShot.data, 'base64'));
    console.log('PASS talent page captured at this viewport');
    // The talent page is reachable from both the home tiles and the more page, so its
    // back button always lands on the home hub instead of unwinding one page at a time.
    index = events.length; await tap(88, 58);
    await waitFor(() => hasSince(index, 'SNAKE_TOUCH_FRONT home'), 'return from the talent page');
  }
  if (process.env.SNAKE_TOUCH_HOME_SCREENSHOT) {
    await delay(300);
    const homeShot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_HOME_SCREENSHOT, Buffer.from(homeShot.data, 'base64'));
    console.log('PASS home page captured at this viewport');
  }
  const readFrontLayout = (width, height) => {
    const line = events.filter(e => e.includes('SNAKE_TOUCH_FRONT_LAYOUT ')).pop() || '';
    const numbers = (line.match(/-?[0-9.]+/g) || []).map(Number);
    if (numbers.length !== 5 || numbers[0] !== width || numbers[1] !== height)
      throw new Error('the front page did not re-fit ' + width + 'x' + height + ': ' + line);
    const [w, h, scale, left, top] = numbers;
    const expected = Math.min((w - 2 * left) / 1080, (h - 2 * top) / 1920);
    if (Math.abs(scale - expected) > 0.002 || 1080 * scale > w - 2 * left + 1 || 1920 * scale > h - 2 * top + 1)
      throw new Error('the front page layout no longer fits the safe area: ' + line);
    return line;
  };
  if (process.env.SNAKE_TOUCH_RESIZE_HOME_SCREENSHOT) {
    // Mobile browsers shrink the canvas when the address bar collapses, so the IMGUI front
    // pages have to re-derive their 1080x1920 box from the new safe area.
    let resizeIndex = events.length;
    const shrunkenHeight = Math.round(viewportHeight * 0.82);
    await call('Emulation.setDeviceMetricsOverride', { width: viewportWidth, height: shrunkenHeight, deviceScaleFactor: 1, mobile: true });
    await waitFor(() => events.slice(resizeIndex).some(e => e.includes('SNAKE_TOUCH_FRONT_LAYOUT ' + viewportWidth + ' ' + shrunkenHeight + ' ')), 'front page re-fits after the canvas resize');
    readFrontLayout(viewportWidth, shrunkenHeight);
    await delay(400);
    const resizedHomeShot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_RESIZE_HOME_SCREENSHOT, Buffer.from(resizedHomeShot.data, 'base64'));
    console.log('PASS front page still fits the safe area after the canvas shrinks to ' + viewportWidth + 'x' + shrunkenHeight);
    resizeIndex = events.length;
    await call('Emulation.setDeviceMetricsOverride', { width: viewportWidth, height: viewportHeight, deviceScaleFactor: 1, mobile: true });
    await waitFor(() => events.slice(resizeIndex).some(e => e.includes('SNAKE_TOUCH_FRONT_LAYOUT ' + viewportWidth + ' ' + viewportHeight + ' ')), 'front page re-fits after the canvas is restored');
    readFrontLayout(viewportWidth, viewportHeight);
    await delay(400);
  }
  await delay(600); await tap(270, 910); await delay(300);
  if (process.env.SNAKE_TOUCH_SETTINGS_SCREENSHOT) {
    await delay(250);
    const settingsShot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_SETTINGS_SCREENSHOT, Buffer.from(settingsShot.data, 'base64'));
    console.log('PASS home settings modal opened at this viewport');
  }
  if (process.env.SNAKE_TOUCH_SETTINGS_MUTED_SCREENSHOT) {
    // Every settings row writes a PlayerPrefs key, but nothing proved the labels follow that
    // storage instead of a freshly repainted string. The modal reports its live state together
    // with each row's own screen centre, converted back into the 540x960 reference frame.
    const rowCentres = () => {
      const line = events.filter(e => e.includes('SNAKE_TOUCH_SETTINGS_ROWS ')).pop() || '';
      const numbers = (line.match(/\d+/g) || []).map(Number);
      if (numbers.length !== 10) throw new Error('the settings modal did not report its row centres: ' + line);
      const read = i => ({ x: (numbers[i] - viewportLeft) / viewportScale,
        y: (viewportHeight - numbers[i + 1] - viewportTop) / viewportScale });
      return { sound: read(0), music: read(2), effects: read(4), hints: read(6), fxVol: read(8) };
    };
    const readSettings = () => {
      const line = events.filter(e => e.includes('SNAKE_TOUCH_SETTINGS ')).pop() || '';
      const match = line.match(/sound=(\d) music=(\d) view=(-?\d+) effects=(\d) hints=(\d) fxVol=(\d+) \| storedSound=(\d) storedMusic=(\d) storedEffects=(\d) storedHints=(\d) storedFxVol=(\d+)\s*$/);
      if (!match) throw new Error('the settings modal did not report its state: ' + line);
      return { line, sound: Number(match[1]), music: Number(match[2]), view: Number(match[3]),
        effects: Number(match[4]), hints: Number(match[5]),
        fxVol: Number(match[6]), storedSound: Number(match[7]), storedMusic: Number(match[8]),
        storedEffects: Number(match[9]), storedHints: Number(match[10]), storedFxVol: Number(match[11]) };
    };
    const expectSettings = (label, expected) => {
      const state = readSettings();
      for (const key of Object.keys(expected))
        if (state[key] !== expected[key]) throw new Error(label + ' expected ' + key + '=' + expected[key] + ': ' + state.line);
      return state;
    };
    const tapRow = async row => { await tap(row.x, row.y); await delay(350); };
    // Field names repeat inside the stored block (storedEffects ends with effects), so the waits
    // match the reported line with a pattern that pins the live fields to the "|" separator.
    const waitState = (index, pattern, label) =>
      waitFor(() => events.slice(index).some(e => e.includes('SNAKE_TOUCH_SETTINGS ') && pattern.test(e)), label);
    const live = (fields, storedFields) => new RegExp('SNAKE_TOUCH_SETTINGS ' + fields + ' \\| ' + storedFields + '\\s*$');
    await waitState(0, live('sound=1 music=1 view=-?\\d effects=0 hints=1 fxVol=100',
      'storedSound=1 storedMusic=1 storedEffects=0 storedHints=1 storedFxVol=100'), 'settings modal reports its defaults');
    const rows = rowCentres();
    let settingsIndex = events.length;
    await tapRow(rows.sound);
    await waitState(settingsIndex, live('sound=0 music=1 view=-?\\d effects=0 hints=1 fxVol=100',
      'storedSound=0 storedMusic=1 storedEffects=0 storedHints=1 storedFxVol=100'), 'the sound row mutes');
    expectSettings('muted settings state', { sound: 0, storedSound: 0 });
    await delay(250);
    const mutedShot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_SETTINGS_MUTED_SCREENSHOT, Buffer.from(mutedShot.data, 'base64'));
    console.log('PASS settings sound row mutes and writes the preference');
    // Re-opening the modal reads the preference again, so the muted state has to come back from
    // storage instead of from the label that was drawn before the modal closed.
    await tap(270, 710); await delay(400);
    settingsIndex = events.length;
    await tap(270, 910); await delay(400);
    expectSettings('muted settings state after reopening', { sound: 0, storedSound: 0 });
    console.log('PASS settings sound stays muted after the modal is reopened');
    settingsIndex = events.length; await tapRow(rows.music);
    await waitState(settingsIndex, live('sound=0 music=0 view=-?\\d effects=0 hints=1 fxVol=100',
      'storedSound=0 storedMusic=0 storedEffects=0 storedHints=1 storedFxVol=100'), 'the music row turns music off');
    expectSettings('music settings state', { music: 0, storedMusic: 0 });
    settingsIndex = events.length; await tapRow(rows.effects);
    await waitState(settingsIndex, live('sound=0 music=0 view=-?\\d effects=1 hints=1 fxVol=100',
      'storedSound=0 storedMusic=0 storedEffects=1 storedHints=1 storedFxVol=100'), 'the effects row switches to the simple look');
    expectSettings('effects settings state', { effects: 1, storedEffects: 1 });
    settingsIndex = events.length; await tapRow(rows.hints);
    await waitState(settingsIndex, live('sound=0 music=0 view=-?\\d effects=1 hints=0 fxVol=100',
      'storedSound=0 storedMusic=0 storedEffects=1 storedHints=0 storedFxVol=100'), 'the hints row turns coaching off');
    expectSettings('hint settings state', { hints: 0, storedHints: 0 });
    await delay(250);
    const simpleShot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_SETTINGS_SIMPLE_SCREENSHOT, Buffer.from(simpleShot.data, 'base64'));
    console.log('PASS settings captured with every visual row switched off');
    // The volume row walks five explicit levels (100 -> 75 -> 50 -> 25 -> 0 -> 100), so one step
    // proves the stored level follows the label and the remaining four return it to default.
    for (const level of [75, 50, 25, 0, 100]) {
      settingsIndex = events.length; await tapRow(rows.fxVol);
      await waitState(settingsIndex, live('sound=0 music=0 view=-?\\d effects=1 hints=0 fxVol=' + level,
        'storedSound=0 storedMusic=0 storedEffects=1 storedHints=0 storedFxVol=' + level), 'the volume row reaches ' + level);
      expectSettings('volume level ' + level, { fxVol: level, storedFxVol: level });
    }
    console.log('PASS settings volume row cycles its levels and stores each one');
    settingsIndex = events.length; await tapRow(rows.effects);
    await waitState(settingsIndex, live('sound=0 music=0 view=-?\\d effects=0 hints=0 fxVol=100',
      'storedSound=0 storedMusic=0 storedEffects=0 storedHints=0 storedFxVol=100'), 'the effects row returns to the rich look');
    expectSettings('restored effects state', { effects: 0, storedEffects: 0 });
    settingsIndex = events.length; await tapRow(rows.hints);
    await waitState(settingsIndex, live('sound=0 music=0 view=-?\\d effects=0 hints=1 fxVol=100',
      'storedSound=0 storedMusic=0 storedEffects=0 storedHints=1 storedFxVol=100'), 'the hints row turns coaching back on');
    expectSettings('restored hint state', { hints: 1, storedHints: 1 });
    settingsIndex = events.length; await tapRow(rows.music);
    await waitState(settingsIndex, live('sound=0 music=1 view=-?\\d effects=0 hints=1 fxVol=100',
      'storedSound=0 storedMusic=1 storedEffects=0 storedHints=1 storedFxVol=100'), 'the music row turns music back on');
    expectSettings('restored music state', { music: 1, storedMusic: 1 });
    settingsIndex = events.length; await tapRow(rows.sound);
    await waitState(settingsIndex, live('sound=1 music=1 view=-?\\d effects=0 hints=1 fxVol=100',
      'storedSound=1 storedMusic=1 storedEffects=0 storedHints=1 storedFxVol=100'), 'the sound row unmutes again');
    expectSettings('restored settings state', { sound: 1, storedSound: 1, view: 0 });
  }
  let homeViewIndex = events.length;
  await tap(270, 600); await waitFor(() => hasSince(homeViewIndex, 'SNAKE_TOUCH_VIEW 1'), 'home view preference');
  homeViewIndex = events.length; await tap(270, 600); await waitFor(() => hasSince(homeViewIndex, 'SNAKE_TOUCH_VIEW -1'), 'home view preference cycle');
  homeViewIndex = events.length; await tap(270, 600); await waitFor(() => hasSince(homeViewIndex, 'SNAKE_TOUCH_VIEW 0'), 'restore default view');
  await tap(270, 710); await delay(300); await tap(270, 640);
  await waitFor(() => hasSince(0, 'SNAKE_TOUCH_READY'), 'start match');
  if (process.env.SNAKE_TOUCH_COACH_SCREENSHOT) {
    // The first practice match opens on the strength-preview guidance card, and until now no frame
    // in the matrix ever showed that in-match HUD. The card reports which one it drew, so the
    // probe can prove the coaching panel (not the plain first-run strip) is what got captured.
    await waitFor(() => hasSince(0, 'SNAKE_TOUCH_COACH visible=1 card=guidance tick='), 'in-match coaching card');
    if (!events.some(e => e.includes('SNAKE_TOUCH_COACH visible=1 card=guidance') && e.includes('hints=1 first=1')))
      throw new Error('the coaching card was drawn without the first-run state: ' +
        events.filter(e => e.includes('SNAKE_TOUCH_COACH')).join(' | '));
    await delay(250);
    const coachShot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_COACH_SCREENSHOT, Buffer.from(coachShot.data, 'base64'));
    console.log('PASS the first match opens on the strength guidance card');
  }
  if (process.env.SNAKE_TOUCH_REFERENCE === '1') {
    await waitFor(() => hasSince(0, 'SNAKE_TOUCH_REFERENCE_READY'), 'reference character selected for match');
    console.log('PASS local reference character selected for match');
  }
  if (process.env.SNAKE_TOUCH_REFERENCE_3D === '1') {
    await waitFor(() => hasSince(0, 'SNAKE_TOUCH_REFERENCE_MESH_LIFECYCLE_OK'), 'runtime reference mesh lifecycle; stages: ' + events.filter(e => e.includes('SNAKE_TOUCH_REFERENCE_MESH_STAGE')).join(', '));
    console.log('PASS shared reference meshes survive partial destruction and recreate after final destruction');
    await waitFor(() => hasSince(0, 'SNAKE_TOUCH_REFERENCE_3D_READY you'), '3D reference prototype created');
    await waitFor(() => hasSince(0, 'SNAKE_TOUCH_REFERENCE_3D_BOUNDS'), '3D reference projected bounds');
    console.log('PASS experimental 3D reference prototype created (inspect screenshot for appearance)');
    console.log('PASS 3D reference reports projected bounds for character UI');
  }
  if (process.env.SNAKE_TOUCH_BOOST_RESERVE_SCREENSHOT) {
    await touch('touchStart', [point(250, 920)]); await delay(100);
    await touch('touchMove', [point(330, 920)]); await delay(100);
    await touch('touchEnd', []);
    await waitFor(() => hasSince(0, 'SNAKE_TOUCH_BOOST_RESERVE_BITE'), 'actual bite awarded reserve');
    await waitFor(() => hasSince(0, 'SNAKE_TOUCH_BOOST_RESERVE_HUD'), 'reserve HUD rendered');
    const shot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_BOOST_RESERVE_SCREENSHOT, Buffer.from(shot.data, 'base64'));
    console.log('PASS controlled real bite awarded reserve and rendered its HUD');
    return;
  }
  if (process.env.SNAKE_TOUCH_REFERENCE_EXIT) {
    await waitFor(() => hasSince(0, 'SNAKE_TOUCH_REFERENCE_EXIT_MID'), '3D elimination midpoint');
    if (process.env.SNAKE_TOUCH_REFERENCE_EXIT_SEGMENTED === '1')
      await waitFor(() => hasSince(0, 'SNAKE_TOUCH_REFERENCE_EXIT_SEGMENTS '), 'segmented body in 3D elimination');
    const shot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_REFERENCE_EXIT, Buffer.from(shot.data, 'base64'));
    await waitFor(() => hasSince(0, 'SNAKE_TOUCH_REFERENCE_EXIT_END'), '3D elimination finished');
    console.log('PASS controlled 3D elimination reaches midpoint and finishes');
    return;
  }
  if (process.env.SNAKE_TOUCH_STRENGTH_GLOW_DIR) {
    const directory = process.env.SNAKE_TOUCH_STRENGTH_GLOW_DIR;
    fs.mkdirSync(directory, { recursive: true });
    await waitFor(() => hasSince(0, 'SNAKE_TOUCH_GLOW_STAGE 0'), 'controlled neutral appearance');
    const before = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(path.join(directory, 'neutral.png'), Buffer.from(before.data, 'base64'));
    await waitFor(() => hasSince(0, 'SNAKE_TOUCH_GLOW_STAGE 1'), 'controlled stronger appearance');
    await delay(200);
    const after = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(path.join(directory, 'stronger.png'), Buffer.from(after.data, 'base64'));
    console.log('PASS controlled defense appearance comparison');
    return;
  }
  if (process.env.SNAKE_TOUCH_BOUNDARY_SCREENSHOT) {
    await waitFor(() => hasSince(0, 'SNAKE_TOUCH_BOUNDARY_FIXTURE'), 'controlled boundary fixture');
    await delay(500);
    const screenshot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_BOUNDARY_SCREENSHOT, Buffer.from(screenshot.data, 'base64'));
    console.log('PASS controlled boundary fixture rendered');
    return;
  }
  if (process.env.SNAKE_TOUCH_HEAD_THREAT_SCREENSHOT) {
    const line = await waitFor(() => events.find(e => e.includes('SNAKE_TOUCH_REAL_HEAD_THREAT bot-1 arrow=True')), 'actual nearby head threat');
    await delay(200);
    const screenshot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_HEAD_THREAT_SCREENSHOT, Buffer.from(screenshot.data, 'base64'));
    console.log('PASS actual head-threat warning in controlled scene: ' + line);
    return;
  }
  if (process.env.SNAKE_TOUCH_GUARD_CONSUME_SCREENSHOT) {
    const line = await waitFor(() => events.find(e => e.includes('SNAKE_TOUCH_GUARD_CONSUME 护尾生效 · 失 2 节')), 'real guard consumption');
    if (process.env.SNAKE_TOUCH_MUSIC_DUCK === '1') {
      await waitFor(() => events.find(e => e.includes('SNAKE_TOUCH_MUSIC_DUCK 0.62')), 'actual damage ducking');
      console.log('PASS actual damage temporarily reduces music gain');
    }
    await delay(150);
    const screenshot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_GUARD_CONSUME_SCREENSHOT, Buffer.from(screenshot.data, 'base64'));
    console.log('PASS actual guard consumption in controlled scene: ' + line);
    return;
  }
  if (process.env.SNAKE_TOUCH_FIRST_BITE_SCREENSHOT) {
    await touch('touchStart', [point(250, 920)]); await delay(100);
    await touch('touchMove', [point(250, 840)]); await delay(100); await touch('touchEnd', []);
    const line = await waitFor(() => events.find(e => e.includes('SNAKE_TOUCH_FIRST_BITE ')), 'eligible nearby weak-body guide');
    // A distant body's head can be outside the viewport even when the ring is visible.
    if (process.env.SNAKE_TOUCH_TOPBAR_PRIORITY !== '1' && process.env.SNAKE_TOUCH_FIRST_BITE_DISTANT !== '1')
      await waitFor(() => hasSince(0, 'SNAKE_TOUCH_FIRST_BITE_LABEL AI · 弱点'), 'matching opponent label');
    await waitFor(() => hasSince(0, 'SNAKE_TOUCH_FIRST_BITE_COACH'), 'matching first-bite coaching');
    if (process.env.SNAKE_TOUCH_TOPBAR_PRIORITY === '1')
      await waitFor(() => hasSince(0, 'SNAKE_TOUCH_TOPBAR_PRIORITY '), 'priority opponent under faded top bar');
    await delay(150);
    const screenshot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_FIRST_BITE_SCREENSHOT, Buffer.from(screenshot.data, 'base64'));
    console.log('PASS eligible weak-body guide in controlled scene: ' + line);
    return;
  }
  if (process.env.SNAKE_TOUCH_FRUIT_SCREENSHOT) {
    await touch('touchStart', [point(250, 920)]); await delay(100);
    await touch('touchMove', [point(250, 840)]); await delay(100); await touch('touchEnd', []);
    const line = await waitFor(() => events.find(e => /SNAKE_TOUCH_FRUIT_REAL tick=\d+/.test(e)), 'actual fruit pickup', 15000);
    if (process.env.SNAKE_TOUCH_FRUIT_MULTIPLE === '1' && !line.includes('additional=2')) throw Error('Missing same-step pickup positions: ' + line);
    if (process.env.SNAKE_TOUCH_LEVEL_SPARKS === '1')
      await waitFor(() => hasSince(0, 'SNAKE_TOUCH_LEVEL_SPARKS 1 18'), 'actual level-up and six extra sparks');
    await delay(150);
    const screenshot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_FRUIT_SCREENSHOT, Buffer.from(screenshot.data, 'base64'));
    console.log('PASS actual player fruit pickup rendered in a controlled scene: ' + line);
    return;
  }
  if (process.env.SNAKE_TOUCH_STREAK_SCREENSHOT) {
    const line = await waitFor(() => events.find(e => /SNAKE_TOUCH_STREAK \d+ attack=234 .*2 连吃/.test(e)), 'actual two-bite streak', 90000);
    if (process.env.SNAKE_TOUCH_BITE_GUARD === '1') {
      await waitFor(() => events.find(e => /SNAKE_TOUCH_GUARD [1-9]\d* 护尾 [1-3]秒\n每位对手最多吃1节/.test(e)), 'active guard HUD');
      await waitFor(() => events.find(e => /SNAKE_TOUCH_BOOST_LINES 吸果 · 攻防强化 [0-9]+秒 \| 免耗加速剩 [0-9]+ 秒/.test(e)), 'separate opening and free boost status');
    }
    await delay(150);
    const screenshot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_STREAK_SCREENSHOT, Buffer.from(screenshot.data, 'base64'));
    console.log('PASS actual scripted bite streak rendered: ' + line);
    return;
  }
  if (process.env.SNAKE_TOUCH_COACHING_SCREENSHOT) {
    if (process.env.SNAKE_TOUCH_LOCAL_GROWTH === '1') {
      await delay(300);
      const live = await call('Page.captureScreenshot', { format: 'png' });
      fs.writeFileSync(process.env.SNAKE_TOUCH_COACHING_SCREENSHOT + '.battle.png', Buffer.from(live.data, 'base64'));
    }
    await touch('touchStart', [point(250, 920)]); await delay(100);
    await touch('touchMove', [point(250, 840)]); await delay(100); await touch('touchEnd', []);
    if (process.env.SNAKE_TOUCH_GROWTH_INVALID === '1') {
      await waitFor(() => hasSince(0, 'SNAKE_TOUCH_GROWTH_INVALID_STORED 2500'), 'invalid local XP preserved');
      await waitFor(() => events.some(e => e.includes('SNAKE_TOUCH_COACHING 本机成长加攻防 · 不计账号奖励/排行 | 本机进度异常 · 本局未保存') && e.includes(' | 下局试试：留意金点，从尾部接近')), 'invalid growth warning and no-bite coaching');
    } else if (process.env.SNAKE_TOUCH_GROWTH_READ_FAILURE === '1')
      await waitFor(() => events.some(e => e.includes('SNAKE_TOUCH_COACHING 本机成长加攻防 · 不计账号奖励/排行 | 本机进度读取失败 · 本局未保存') && e.includes(' | 下局试试：留意金点，从尾部接近')), 'growth read failure and no-bite coaching');
    else if (process.env.SNAKE_TOUCH_LOCAL_GROWTH === '1')
      await waitFor(() => events.some(e => e.includes('SNAKE_TOUCH_COACHING 本机成长加攻防 · 不计账号奖励/排行 | 本机经验 +') && e.includes(' | 下局试试：留意金点，从尾部接近')), 'local growth and no-bite coaching');
    else
      await waitFor(() => hasSince(0, 'SNAKE_TOUCH_COACHING 试玩 · 不计账号奖励或排行 | 下局试试：留意金点，从尾部接近'), 'artificial no-bite result');
    await delay(300);
    const screenshot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_COACHING_SCREENSHOT, Buffer.from(screenshot.data, 'base64'));
    console.log('PASS artificial no-bite result shows coaching and practice status');
    return;
  }
  if (process.env.SNAKE_TOUCH_LOCAL_BEST_SCREENSHOT) {
    await touch('touchStart', [point(250, 920)]); await delay(100);
    await touch('touchMove', [point(250, 840)]); await delay(100); await touch('touchEnd', []);
    const expected = process.env.SNAKE_TOUCH_GROWTH_BEST_EXISTING === '1'
      ? 'SNAKE_TOUCH_LOCAL_BEST 四向成长试玩 · 不计账号奖励/排行 | 本机经验 +5 · 1级 5/50 | 本机1级最高吞食 7 节 | 下局试试：留意金点，从尾部接近 stored=7'
      : process.env.SNAKE_TOUCH_GROWTH_BEST === '1'
      ? 'SNAKE_TOUCH_LOCAL_BEST 四向成长试玩 · 不计账号奖励/排行 | 本机经验 +12 · 1级 12/50 | 新纪录 · 本机1级最高吞食 7 节 stored=7'
      : process.env.SNAKE_TOUCH_MULTI_OPENING === '1'
      ? 'SNAKE_TOUCH_LOCAL_BEST 开局候选试玩 · 不计账号奖励或排行 | 新纪录 · 四向开局本机最高吞食 7 节 stored=7'
      : 'SNAKE_TOUCH_LOCAL_BEST 试玩 · 不计账号奖励或排行 | 新纪录 · 本机普通局最高吞食 7 节 stored=7';
    await waitFor(() => hasSince(0, expected), 'local best result');
    await delay(300);
    const screenshot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_LOCAL_BEST_SCREENSHOT, Buffer.from(screenshot.data, 'base64'));
    console.log('PASS controlled local best result persisted and displayed');
    return;
  }
  if (process.env.SNAKE_TOUCH_HEAD_LOSS_SCREENSHOT) {
    await touch('touchStart', [point(250, 920)]); await delay(100);
    await touch('touchMove', [point(250, 840)]); await delay(100); await touch('touchEnd', []);
    const expected = process.env.SNAKE_TOUCH_SHARE_LAYOUT === '1'
      ? 'SNAKE_TOUCH_HEAD_LOSS 正面攻防较弱，被淘汰 | 成绩已验证 · 金币 +35 | 下局试试：避开正面，寻找尾巴 | 分享暂不可用'
      : 'SNAKE_TOUCH_HEAD_LOSS 正面攻防较弱，被淘汰 | 试玩 · 不计账号奖励或排行 | 本机普通局最高吞食 9 节 | 下局试试：避开正面，寻找尾巴';
    await waitFor(() => hasSince(0, expected), 'actual head loss result');
    await delay(300);
    const screenshot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_HEAD_LOSS_SCREENSHOT, Buffer.from(screenshot.data, 'base64'));
    const next = events.length;
    await tap(270, 655);
    await waitFor(() => hasSince(next, 'SNAKE_TOUCH_READY'), 'retry after head loss');
    if (process.env.SNAKE_TOUCH_RETRY_WAIT === '1') {
      await delay(700);
      if (events.slice(next).some(e => e.includes('SNAKE_TOUCH_TICK'))) throw Error('retry advanced before input');
      let pauseIndex = events.length;
      await tap(80, 160);
      await waitFor(() => hasSince(pauseIndex, 'SNAKE_TOUCH_PAUSED 1'), 'pause before retry input');
      await delay(200); await tap(270, 525); await delay(500);
      if (events.slice(next).some(e => e.includes('SNAKE_TOUCH_TICK'))) throw Error('retry advanced after pause without input');
      const startIndex = events.length;
      await touch('touchStart', [point(250, 920)]); await delay(100);
      await touch('touchMove', [point(250, 840)]); await delay(100); await touch('touchEnd', []);
      await waitFor(() => events.slice(startIndex).some(e => /SNAKE_TOUCH_TICK 1 64 0(?:\s|$)/.test(e)), 'retry starts with actual drag');
      console.log('PASS retry waits through pause and resumes only on a real drag');
    }
    console.log('PASS controlled actual head loss explains the outcome and next step');
    return;
  }
  // First-time practice intentionally waits for real gameplay input. Start
  // at the physical corner, including any margin outside the centered UI.
  await drag('first-input physical top-left', (8 - viewportLeft) / viewportScale,
    (8 - viewportTop) / viewportScale, (8 - viewportLeft) / viewportScale,
    (58 - viewportTop) / viewportScale, 192);
  await waitFor(() => hasSince(0, 'SNAKE_TOUCH_TICK'), 'first simulation tick');
  if (process.env.SNAKE_TOUCH_TIMER_SCREENSHOT) {
    await waitFor(() => hasSince(0, 'SNAKE_TOUCH_TIMER five seconds'), 'forced timer display');
    const screenshot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_TIMER_SCREENSHOT, Buffer.from(screenshot.data, 'base64'));
    console.log('PASS controlled five-second timer display');
  }
  if (process.env.SNAKE_TOUCH_STYLE_AUDIT === '1') {
    await waitFor(() => hasSince(0, 'SNAKE_TOUCH_STYLE labels=200 creates=1'), 'label style reuse');
    console.log('PASS 200 label draws reused one style under a stable GUI skin');
  }
  if (process.env.SNAKE_TOUCH_POWER_SCREENSHOT) {
    await waitFor(() => hasSince(0, 'SNAKE_TOUCH_POWER 围猎 +10% 3秒 | 能量出现 · 拾取后攻防强化'), 'forced power notice');
    const screenshot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_POWER_SCREENSHOT, Buffer.from(screenshot.data, 'base64'));
    console.log('PASS controlled loop buff and pickup notice rendered');
  }
  if (process.env.SNAKE_TOUCH_NAMEPLATE_CHECK === '1') {
    try { await waitFor(() => hasSince(0, 'SNAKE_TOUCH_NAMEPLATE_AVOID '), 'player nameplate avoids moved opponent artwork'); }
    catch (error) { throw Error(error.message + '; geometry: ' + events.filter(e => e.includes('SNAKE_TOUCH_NAMEPLATE_PROBE ')).slice(-3).join(' | ')); }
    await delay(100);
    if (process.env.SNAKE_TOUCH_NAMEPLATE_SCREENSHOT) {
      const screenshot = await call('Page.captureScreenshot', { format: 'png' });
      fs.writeFileSync(process.env.SNAKE_TOUCH_NAMEPLATE_SCREENSHOT, Buffer.from(screenshot.data, 'base64'));
    }
    console.log('PASS player nameplate and routed leader avoid opponent artwork in a controlled scene');
  }
  if (process.env.SNAKE_GROWTH_CAPTURE_DIR) {
    const directory = process.env.SNAKE_GROWTH_CAPTURE_DIR;
    fs.mkdirSync(directory, { recursive: true });
    if (process.env.SNAKE_TOUCH_MULTI_OPENING === '1' && !hasSince(0, 'SNAKE_TOUCH_MULTI_OPENING_OK'))
      throw Error('growth fixture did not start the multi-opening candidate');
    let result = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(path.join(directory, 'before.png'), Buffer.from(result.data, 'base64'));
    await waitFor(() => hasSince(0, 'SNAKE_TOUCH_GROWN'), 'diagnostic growth');
    await waitFor(() => hasSince(0, 'SNAKE_TOUCH_GROWTH_ZOOM 100 '), 'grown camera');
    if (process.env.SNAKE_TOUCH_LONG_CURVE === '1') {
      await waitFor(() => hasSince(0, 'SNAKE_TOUCH_LONG_CURVE_DRAWN'), 'artificial long curve drawn');
      console.log('PASS artificial long-curve fixture reached the renderer (inspect screenshot for appearance)');
    }
    const zoomAt = tick => Number(events.find(e => e.includes('SNAKE_TOUCH_GROWTH_ZOOM ' + tick + ' ')).match(/SNAKE_TOUCH_GROWTH_ZOOM \d+ ([0-9.]+)/)[1]);
    if (zoomAt(100) - zoomAt(1) < 1) throw Error('camera did not zoom out after diagnostic growth');
    result = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(path.join(directory, 'after.png'), Buffer.from(result.data, 'base64'));
    await waitFor(() => hasSince(0, 'SNAKE_TOUCH_SHRUNK'), 'diagnostic shrink', 40000);
    await waitFor(() => hasSince(0, 'SNAKE_TOUCH_GROWTH_ZOOM 280 '), 'camera after shrink', 40000);
    if (zoomAt(100) - zoomAt(280) < 1) throw Error('camera did not zoom back after diagnostic shrink');
    result = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(path.join(directory, 'shrunk.png'), Buffer.from(result.data, 'base64'));
    console.log('PASS actual renderer zooms out and back after injected growth and shrink: ' + [zoomAt(1), zoomAt(100), zoomAt(280)].join(' -> '));
  }
  async function captureReferenceTurn(name) {
    if (process.env.SNAKE_TOUCH_REFERENCE_3D !== '1' || !process.env.SNAKE_GROWTH_CAPTURE_DIR) return;
    await delay(150);
    const screenshot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(path.join(process.env.SNAKE_GROWTH_CAPTURE_DIR, name + '.png'), Buffer.from(screenshot.data, 'base64'));
  }
  await drag('top-left', 10, 20, 10, 100, 192);
  await captureReferenceTurn('drag-down');
  const pitch = Number(process.env.SNAKE_TOUCH_CAMERA_PITCH || '35') * Math.PI / 180;
  const diagonal = Math.round(Math.atan2(1 / Math.sin(pitch), 1) * 128 / Math.PI);
  await drag('diagonal up-right', 200, 400, 280, 320, diagonal);
  await drag('diagonal down-left', 280, 320, 200, 400, 128 + diagonal);
  await drag('top status text', 120, 80, 180, 80, 0);
  await drag('top-right', 530, 20, 450, 20, 128);
  await captureReferenceTurn('drag-left');
  await drag('bottom-left', 10, 940, 10, 860, 64);
  await drag('bottom-right', 530, 940, 450, 940, 128);
  if (viewportWidth !== 540 || viewportHeight !== 960) {
    // The reference-layout corners can be inset on a tall or wide screen.
    // Exercise the physical viewport edges separately, including those margins.
    const rx = x => (x - viewportLeft) / viewportScale;
    const ry = y => (y - viewportTop) / viewportScale;
    await drag('physical top-left', rx(8), ry(8), rx(8), ry(58), 192);
    await drag('physical top-right', rx(viewportWidth - 8), ry(8), rx(viewportWidth - 58), ry(8), 128);
    await drag('physical bottom-left', rx(8), ry(viewportHeight - 8), rx(8), ry(viewportHeight - 58), 64);
    await drag('physical bottom-right', rx(viewportWidth - 8), ry(viewportHeight - 8), rx(viewportWidth - 58), ry(viewportHeight - 8), 128);
  }
  await drag('minimap', 450, 175, 450, 235, 192);
  await drag('pause button', 115, 160, 55, 160, 128);
  if (process.env.SNAKE_TOUCH_STALL_SCREENSHOT) {
    // A stalled main thread (long GC, throttled timer, a blocking ad load) is the mobile
    // equivalent of a frame hitch: the match has to clamp the frame delta instead of fast
    // forwarding three seconds of simulation into the next frame.
    const tickOf = () => {
      const line = events.filter(e => e.includes('SNAKE_TOUCH_TICK ')).pop() || '';
      return Number((line.match(/SNAKE_TOUCH_TICK (\d+)/) || [0, 0])[1]);
    };
    const tickBefore = tickOf();
    const stalledAt = Date.now();
    await call('Runtime.evaluate', { expression: 'const stall = performance.now(); while (performance.now() - stall < 3000) {}', returnByValue: true });
    await delay(600);
    const stallShot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_STALL_SCREENSHOT, Buffer.from(stallShot.data, 'base64'));
    const tickResumed = tickOf();
    await delay(1200);
    const tickLater = tickOf();
    const burst = tickResumed - tickBefore;
    const steady = tickLater - tickResumed;
    // Steady state is what the match advances in 1.2s of wall time with no input; the frame
    // that resumes after the stall must not add three seconds of simulation on top of it.
    if (steady <= 0)
      throw new Error('the match stopped ticking after a three second stall: ' + tickBefore + ' -> ' + tickLater);
    if (burst > steady * 2 + 20)
      throw new Error('a three second stall fast forwarded the match by ' + burst +
        ' ticks while the steady rate is ' + steady + ' ticks per 1.2s (' + (Date.now() - stalledAt) + 'ms wall time)');
    await drag('after the stall', 10, 20, 10, 100, 192);
    console.log('PASS a three second stall resumed with ' + burst + ' ticks while the steady rate is ' + steady +
      ' ticks per 1.2s, so the match did not fast forward');
  }
  let index = events.length;
  const boosted = () => events.slice(index).some(e => /SNAKE_TOUCH_TICK \d+ \d+ 1(?:\s|$)/.test(e));
  // Unity's WebGL touch list occasionally misses the second point of a synthetic
  // touchstart (one 393 run kept reporting a single finger), so the sequence nudges the
  // finger once and retries instead of blaming the game for a dropped synthetic event.
  for (let attempt = 0; attempt < 3 && !boosted(); attempt++)
  {
    if (attempt > 0) { await touch('touchEnd', []); await delay(250); index = events.length; }
    await touch('touchStart', [point(200, 500, 1)]); await delay(150);
    await touch('touchStart', [point(200, 500, 1), point(80, 160, 2)]);
    await touch('touchMove', [point(200, 500, 1), point(80, 164, 2)]);
    try { await waitFor(boosted, 'second finger boosts', 3000); }
    catch (error) {
      if (attempt === 2) throw error;
      console.log('note: second finger was not registered on attempt ' + (attempt + 1) + ', retrying');
    }
  }
  if (process.env.SNAKE_TOUCH_ACTIVE_SCREENSHOT) {
    await delay(150);
    const screenshot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_ACTIVE_SCREENSHOT, Buffer.from(screenshot.data, 'base64'));
  }
  const releaseIndex = events.length;
  await touch('touchEnd', [point(80, 160, 2)]);
  await waitFor(() => hasSince(releaseIndex, 'SNAKE_TOUCH_DOM touchend 2 1'), 'actual second-finger release');
  await waitFor(() => events.slice(releaseIndex).some(e => /SNAKE_TOUCH_TICK \d+ \d+ 0(?:\s|$)/.test(e)), 'release second finger');
  await touch('touchEnd', []); await delay(200);
  if (hasSince(index, 'SNAKE_TOUCH_PAUSED 1')) throw Error('second finger unexpectedly paused game');
  console.log('PASS second finger on pause button boosts without pausing');
  index = events.length;
  await touch('touchStart', [point(250, 500, 1)]); await delay(100);
  await touch('touchMove', [point(310, 500, 1)]);
  await waitFor(() => events.slice(index).some(e => /SNAKE_TOUCH_TICK \d+ 0 0(?:\s|$)/.test(e)), 'first finger direction before handoff');
  await touch('touchStart', [point(310, 500, 1), point(80, 160, 2)]);
  await waitFor(() => events.slice(index).some(e => /SNAKE_TOUCH_TICK \d+ \d+ 1(?:\s|$)/.test(e)), 'boost before handoff');
  const primaryReleaseIndex = events.length;
  await touch('touchEnd', [point(310, 500, 1)]);
  await waitFor(() => hasSince(primaryReleaseIndex, 'SNAKE_TOUCH_DOM touchend 1 2'), 'actual primary-finger release');
  await delay(150);
  const handoffIndex = events.length;
  await touch('touchMove', [point(80, 220, 2)]);
  await waitFor(() => events.slice(handoffIndex).some(e => /SNAKE_TOUCH_TICK \d+ 192 0(?:\s|$)/.test(e)), 'remaining finger takes steering');
  await touch('touchEnd', []); await delay(200);
  if (hasSince(index, 'SNAKE_TOUCH_PAUSED 1')) throw Error('finger handoff unexpectedly paused game');
  console.log('PASS remaining finger takes steering after handoff');
  index = events.length;
  await touch('touchStart', [point(200, 500, 1)]); await delay(100);
  await touch('touchMove', [point(260, 500, 1)]);
  await waitFor(() => events.slice(index).some(e => /SNAKE_TOUCH_TICK \d+ 0 0(?:\s|$)/.test(e)), 'direction before cancellation');
  if (process.env.SNAKE_TOUCH_TRACE === '1')
    await waitFor(() => events.slice(index).some(e => /SNAKE_TOUCH_TRACE_PHASE \d+ \d+ Moved\b/.test(e)), 'Unity observed movement before cancellation');
  await touch('touchCancel', []); await delay(250);
  console.log('PASS drag cancellation');
  index = events.length; await tap(80, 160);
  await waitFor(() => hasSince(index, 'SNAKE_TOUCH_PAUSED 1'), 'pause tap');
  if (process.env.SNAKE_TOUCH_VARY_LABELS === '1')
    await waitFor(() => hasSince(index, 'SNAKE_TOUCH_LAYOUT_VARIATION'), 'HUD variation on pause release');
  await delay(200); const pauseIndex = events.length; await delay(300);
  if (events.slice(pauseIndex).some(e => e.includes('SNAKE_TOUCH_TICK'))) throw Error('simulation advanced while paused');
  if (process.env.SNAKE_TOUCH_REFERENCE_3D === '1') {
    const poses = (source, paused) => source.map(e => e.match(/SNAKE_TOUCH_3D_POSE ([01]) (-?[0-9.]+) (-?[0-9.]+)/))
      .filter(m => m && Number(m[1]) === paused).map(m => [Number(m[2]), Number(m[3])]);
    await waitFor(() => poses(events.slice(pauseIndex), 1).length >= 2, 'paused 3D pose samples');
    const stopped = poses(events.slice(pauseIndex), 1);
    if (stopped.some(p => Math.abs(p[0] - stopped[0][0]) > .001 || Math.abs(p[1] - stopped[0][1]) > .001))
      throw Error('3D character pose changed during pause');
    const playing = poses(events.slice(0, index), 0).map(p => p[0]);
    if (playing.length < 2 || Math.max(...playing) - Math.min(...playing) < .2)
      throw Error('3D head did not animate during gameplay');
    console.log('PASS 3D head animates during play and holds pose while paused');
  }
  // Narrow screens use a compact pause guide whose rows sit lower, so aim at the
  // centres Unity reports for the live layout instead of a fixed reference spot.
  // Unity reports design-space points; this probe works in 540 x 960, so halve.
  const reported = events.filter(e => e.includes('SNAKE_TOUCH_PAUSE_BUTTONS ')).pop();
  const reportedMatch = reported && reported.match(/SNAKE_TOUCH_PAUSE_BUTTONS (\d+) (\d+) (\d+) (\d+)(?: (\d+) (\d+))?/);
  const pauseResumePoint = reportedMatch
    ? [Number(reportedMatch[1]) / 2, Number(reportedMatch[2]) / 2] : [270, 525];
  const pauseViewPoint = reportedMatch
    ? [Number(reportedMatch[3]) / 2, Number(reportedMatch[4]) / 2] : [350, 579];
  const pauseMenuPoint = reportedMatch && reportedMatch[5]
    ? [Number(reportedMatch[5]) / 2, Number(reportedMatch[6]) / 2] : [170, 591];
  const viewIndex = events.length; await tap(pauseViewPoint[0], pauseViewPoint[1]);
  await waitFor(() => hasSince(viewIndex, 'SNAKE_TOUCH_VIEW 1'), 'paused view preference');
  await delay(600);
  const zooms = events.slice(viewIndex).map(e => e.match(/SNAKE_TOUCH_ZOOM ([0-9.]+)/)).filter(Boolean).map(m => Number(m[1]));
  if (zooms.length < 2 || zooms[zooms.length - 1] - zooms[0] < .05) throw Error('camera did not smoothly zoom out while paused');
  if (events.slice(pauseIndex).some(e => e.includes('SNAKE_TOUCH_TICK'))) throw Error('view adjustment advanced paused simulation');
  if (process.env.SNAKE_TOUCH_PAUSE_SCREENSHOT) {
    const screenshot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_PAUSE_SCREENSHOT, Buffer.from(screenshot.data, 'base64'));
  }
  index = events.length; await tap(pauseResumePoint[0], pauseResumePoint[1]);
  await waitFor(() => hasSince(index, 'SNAKE_TOUCH_TICK'), 'simulation resumes');
  console.log('PASS home and pause view settings, paused zoom, and resume');
  const cancelLoops = Number(process.env.SNAKE_TOUCH_CANCEL_LOOPS || 0);
  if (!Number.isInteger(cancelLoops) || cancelLoops < 0 || cancelLoops > 20) throw Error('Invalid cancellation loop count');
  for (let loop = 0; loop < cancelLoops; loop++) {
    index = events.length;
    await touch('touchStart', [point(200, 500, 1)]); await delay(100);
    await touch('touchMove', [point(260, 500, 1)]);
    await waitFor(() => events.slice(index).some(e => /SNAKE_TOUCH_TICK \d+ 0 0(?:\s|$)/.test(e)), 'direction before cancellation loop ' + loop);
    if (process.env.SNAKE_TOUCH_TRACE === '1')
      await waitFor(() => events.slice(index).some(e => /SNAKE_TOUCH_TRACE_PHASE \d+ \d+ Moved\b/.test(e)), 'Unity observed movement before cancellation loop ' + loop);
    await touch('touchCancel', []); await delay(250);
    index = events.length; await tap(80, 160);
    await waitFor(() => hasSince(index, 'SNAKE_TOUCH_PAUSED 1'), 'pause after cancellation loop ' + loop);
    if (process.env.SNAKE_TOUCH_VARY_LABELS === '1')
      await waitFor(() => hasSince(index, 'SNAKE_TOUCH_LAYOUT_VARIATION'), 'HUD variation after cancellation loop ' + loop);
    index = events.length; await tap(pauseResumePoint[0], pauseResumePoint[1]);
    await waitFor(() => hasSince(index, 'SNAKE_TOUCH_TICK'), 'resume after cancellation loop ' + loop);
  }
  if (cancelLoops) console.log('PASS ' + cancelLoops + ' cancellation, pause and resume loops');
  if (process.env.SNAKE_TOUCH_EXHAUSTED_SCREENSHOT) {
    index = events.length;
    await touch('touchStart', [point(200, 500, 1)]); await delay(100);
    await touch('touchStart', [point(200, 500, 1), point(350, 500, 2)]);
    await waitFor(() => events.slice(index).filter(e => /SNAKE_TOUCH_TICK \d+ \d+ 1(?:\s|$)/.test(e)).length >= 165, 'free boost allowance exhausted', 120000);
    await delay(150);
    const screenshot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_EXHAUSTED_SCREENSHOT, Buffer.from(screenshot.data, 'base64'));
    await touch('touchEnd', []);
    console.log('PASS held second finger for at least 165 boosted simulation steps');
  }
  if (process.env.SNAKE_TOUCH_RESULT_SCREENSHOT) {
    // Every real run ends on the result page, so it deserves permanent frames at every
    // viewport. Leave the first match through the pause menu (a path the gate otherwise
    // never walks) and start the fixture's second match, which ends on its first tick.
    index = events.length; await tap(80, 160);
    await waitFor(() => hasSince(index, 'SNAKE_TOUCH_PAUSED 1'), 'pause before leaving the match');
    index = events.length; await tap(pauseMenuPoint[0], pauseMenuPoint[1]);
    await delay(800);
    await tap(270, 710); await delay(300); await tap(270, 640);
    await waitFor(() => hasSince(index, 'SNAKE_TOUCH_READY'), 'second match starts after leaving');
    // A match only steps once the player gives the first drag, so the synthetic finish
    // would never be reached by waiting alone.
    await touch('touchStart', [point(200, 500, 1)]); await delay(100);
    await touch('touchMove', [point(200, 460, 1)]);
    await waitFor(() => hasSince(index, 'SNAKE_TOUCH_TICK'), 'second match steps');
    await touch('touchEnd', []);
    await waitFor(() => hasSince(index, 'SNAKE_TOUCH_RESULT '), 'result page of the finished match');
    await delay(500);
    const resultScreenshot = await call('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(process.env.SNAKE_TOUCH_RESULT_SCREENSHOT, Buffer.from(resultScreenshot.data, 'base64'));
    console.log('PASS result page reached from the hub after leaving a match');
    // Replays one more result layout from the page's own retry button. The button centre is
    // reported by the page itself (screen pixels, origin bottom-left) because the uGUI canvas
    // does not scale like the IMGUI overlay the other taps speak; convert to that 540x960
    // reference frame instead of assuming the two coincide.
    const replayResultMatch = async (description) => {
      const resultReport = events.filter(e => e.includes('SNAKE_TOUCH_RESULT ')).pop() || '';
      const retryReport = resultReport.match(/\| (\d+) (\d+) \| (\d+) (\d+)\s*$/);
      if (!retryReport) throw new Error('result page did not report its retry button: ' + resultReport);
      index = events.length;
      await tap((Number(retryReport[1]) - viewportLeft) / viewportScale,
        (viewportHeight - Number(retryReport[2]) - viewportTop) / viewportScale);
      await waitFor(() => hasSince(index, 'SNAKE_TOUCH_READY'), description + ' starts');
      // A match only steps once the player drags, so waiting alone never reaches the finish.
      await touch('touchStart', [point(200, 500, 1)]); await delay(100);
      await touch('touchMove', [point(200, 460, 1)]);
      await waitFor(() => hasSince(index, 'SNAKE_TOUCH_TICK'), description + ' steps');
      await touch('touchEnd', []);
      await waitFor(() => hasSince(index, 'SNAKE_TOUCH_RESULT '), description + ' result page');
      await delay(500);
      return call('Page.captureScreenshot', { format: 'png' });
    };
    if (process.env.SNAKE_TOUCH_RESULT_WIN_SCREENSHOT) {
      // The victory layout is the other half of the same page: the fixture ends match 3 with
      // the opponents down instead of the player.
      const winScreenshot = await replayResultMatch('third match');
      fs.writeFileSync(process.env.SNAKE_TOUCH_RESULT_WIN_SCREENSHOT, Buffer.from(winScreenshot.data, 'base64'));
      console.log('PASS victory result page captured at this viewport');
    }
    if (process.env.SNAKE_TOUCH_RESULT_SHARE_SCREENSHOT) {
      // The third action row (挑战好友 + 看广告再得金币) only exists when the account can share
      // and an ad reward is pending, so the fixture grants both for match 4.
      const shareScreenshot = await replayResultMatch('fourth match');
      fs.writeFileSync(process.env.SNAKE_TOUCH_RESULT_SHARE_SCREENSHOT, Buffer.from(shareScreenshot.data, 'base64'));
      console.log('PASS result page with share and ad rows captured at this viewport');
    }
    if (process.env.SNAKE_TOUCH_RESULT_RECORD_SCREENSHOT) {
      // The "新纪录" line is printed by the local best note only when the match beats the
      // stored best, so the fixture lets match 5 eat seven segments before the elimination.
      const recordScreenshot = await replayResultMatch('fifth match');
      const recordReport = events.filter(e => e.includes('SNAKE_TOUCH_RESULT ')).pop() || '';
      if (!recordReport.includes('新纪录'))
        throw new Error('the new record line did not show on the result page: ' + recordReport);
      fs.writeFileSync(process.env.SNAKE_TOUCH_RESULT_RECORD_SCREENSHOT, Buffer.from(recordScreenshot.data, 'base64'));
      console.log('PASS result page with the new record line captured at this viewport');
    }
    if (process.env.SNAKE_TOUCH_RESIZE_SCREENSHOT) {
      // Mobile browsers shrink the canvas when the URL bar collapses, so the portrait
      // layout has to re-fit the new safe area instead of keeping its old scale. The page
      // reports the screen, the safe area and its own page rect in screen pixels.
      index = events.length;
      const shrunkenHeight = Math.round(viewportHeight * 0.82);
      await call('Emulation.setDeviceMetricsOverride', { width: viewportWidth, height: shrunkenHeight, deviceScaleFactor: 1, mobile: true });
      await waitFor(() => events.slice(index).some(e => e.includes('SNAKE_TOUCH_RESIZE ')), 'layout re-fits after the canvas resize');
      const resizeReport = events.filter(e => e.includes('SNAKE_TOUCH_RESIZE ')).pop() || '';
      const numbers = (resizeReport.match(/-?\d+/g) || []).map(Number);
      const [width, height, safeLeft, safeBottom, safeRight, safeTop, pageLeft, pageBottom, pageRight, pageTop] = numbers;
      if (numbers.length !== 10 || width !== viewportWidth || height !== shrunkenHeight)
        throw new Error('the canvas resize did not reach the game: ' + resizeReport);
      if (pageLeft < safeLeft - 1 || pageBottom < safeBottom - 1 || pageRight > safeRight + 1 || pageTop > safeTop + 1)
        throw new Error('the portrait layout no longer fits the safe area after the resize: ' + resizeReport);
      await delay(500);
      const resizedScreenshot = await call('Page.captureScreenshot', { format: 'png' });
      fs.writeFileSync(process.env.SNAKE_TOUCH_RESIZE_SCREENSHOT, Buffer.from(resizedScreenshot.data, 'base64'));
      console.log('PASS result page still fits the safe area after the canvas shrinks to ' + viewportWidth + 'x' + shrunkenHeight);
      // Restore the viewport before anything else runs, so the remaining taps keep speaking
      // the same 540x960 reference frame the rest of the probe uses.
      await call('Emulation.setDeviceMetricsOverride', { width: viewportWidth, height: viewportHeight, deviceScaleFactor: 1, mobile: true });
      await delay(600);
    }
    if (process.env.SNAKE_TOUCH_DEPTH_SCREENSHOT) {
      // 秘境深潜 is the only mode whose result page is drawn by the IMGUI overlay instead of
      // the uGUI home screen, and nothing above reaches it. Leave the result page through its
      // own hall button, open 更多玩法 and start the mode; the fixture ends room 1 with an
      // elimination and room 2 with the room goal, so both layouts come from the real rules.
      const depthReport = events.filter(e => e.includes('SNAKE_TOUCH_RESULT ')).pop() || '';
      const hallReport = depthReport.match(/\| (\d+) (\d+) \| (\d+) (\d+)\s*$/);
      if (!hallReport) throw new Error('result page did not report its hall button: ' + depthReport);
      index = events.length;
      await tap((Number(hallReport[3]) - viewportLeft) / viewportScale,
        (viewportHeight - Number(hallReport[4]) - viewportTop) / viewportScale);
      // The front log only fires when the page changes, and the hall page is already the
      // last one it reported, so this step waits for the tap to settle instead.
      await delay(900);
      index = events.length; await tap(425, 759);
      await waitFor(() => hasSince(index, 'SNAKE_TOUCH_FRONT more'), 'open the more page for the depth mode');
      index = events.length; await tap(270, 590);
      await waitFor(() => hasSince(index, 'SNAKE_TOUCH_DEPTH_START room=1'), 'first depth room starts');
      await waitFor(() => events.slice(index).some(e => e.includes('SNAKE_TOUCH_DEPTH_RESULT won=False room=1 shield=0 rebound=0 growth=0')),
        'depth loss page after the first room');
      await delay(500);
      const depthScreenshot = await call('Page.captureScreenshot', { format: 'png' });
      fs.writeFileSync(process.env.SNAKE_TOUCH_DEPTH_SCREENSHOT, Buffer.from(depthScreenshot.data, 'base64'));
      console.log('PASS depth loss page captured at this viewport');
      // The page's own retry starts the run over from room 1, which the fixture then clears.
      index = events.length; await tap(270, 516);
      await waitFor(() => hasSince(index, 'SNAKE_TOUCH_DEPTH_START room=1'), 'restarted depth room starts');
      await waitFor(() => events.slice(index).some(e => e.includes('SNAKE_TOUCH_DEPTH_RESULT won=True room=1 shield=0 rebound=0 growth=0')),
        'room complete page after the room goal');
      await delay(500);
      const depthBonusScreenshot = await call('Page.captureScreenshot', { format: 'png' });
      fs.writeFileSync(process.env.SNAKE_TOUCH_DEPTH_BONUS_SCREENSHOT, Buffer.from(depthBonusScreenshot.data, 'base64'));
      console.log('PASS depth room complete page captured at this viewport');
      // Pick the first bonus and prove it rides into the next room's page instead of just
      // trusting the picture: the counter shows up in the report of room 2.
      index = events.length; await tap(270, 475);
      await waitFor(() => hasSince(index, 'SNAKE_TOUCH_DEPTH_START room=2'), 'second depth room starts');
      if (process.env.SNAKE_TOUCH_COACH_FIRST_SCREENSHOT) {
        // Synthetic state, kept for layout evidence only: the fixture unlocks 秘境深潜 by writing
        // completedMatches without touching tutorialComplete, so firstRun is still set here. In a
        // real run the counter and the tutorial flag move together and this card cannot appear.
        await waitFor(() => events.slice(index).some(e => e.includes('SNAKE_TOUCH_COACH visible=1 card=first ') &&
          e.includes('hints=1 first=1')), 'the depth room draws the first-run coaching card');
        await delay(250);
        const coachFirstShot = await call('Page.captureScreenshot', { format: 'png' });
        fs.writeFileSync(process.env.SNAKE_TOUCH_COACH_FIRST_SCREENSHOT, Buffer.from(coachFirstShot.data, 'base64'));
        console.log('PASS the first-run coaching card with its own 关闭提示 button is captured');
        const coachOffIndex = events.length; await tap(438, 300); await delay(400);
        await waitFor(() => events.slice(coachOffIndex).some(e => e.includes('SNAKE_TOUCH_COACH visible=0 card=none ') &&
          e.includes('hints=0')), '关闭提示 turns the in-match hints off');
        console.log('PASS the 关闭提示 button really switches the in-match hints off');
      }
      if (process.env.SNAKE_TOUCH_DEPTH_STEAL_SCREENSHOT) {
        // Both HUD states here are rule text; only the star's holder is fixture-assigned. 对手携带
        // proves the HUD distinguishes "someone else carries it" from "no one does"; 星核出现
        // proves an eliminated carrier drops the star back onto the field instead of the
        // countdown silently continuing.
        await waitFor(() => events.slice(index).some(e => e.startsWith('SNAKE_TOUCH_DEPTH_STEAL stage=1 ') &&
          e.includes('hint=对手携带星核 · 围猎后争夺')), 'a bot carries the star and the HUD says so');
        await delay(250);
        const depthStealShot = await call('Page.captureScreenshot', { format: 'png' });
        fs.writeFileSync(process.env.SNAKE_TOUCH_DEPTH_STEAL_SCREENSHOT, Buffer.from(depthStealShot.data, 'base64'));
        console.log('PASS the 对手携带星核 · 围猎后争夺 HUD is captured while a bot carries the star');
        await waitFor(() => events.slice(index).some(e => e.startsWith('SNAKE_TOUCH_DEPTH_STEAL stage=2 ') &&
          e.includes('hint=星核出现 · 靠近自动拾取')), 'the eliminated carrier drops the star back on the field');
        await delay(250);
        const depthDroppedShot = await call('Page.captureScreenshot', { format: 'png' });
        fs.writeFileSync(process.env.SNAKE_TOUCH_DEPTH_DROPPED_SCREENSHOT, Buffer.from(depthDroppedShot.data, 'base64'));
        console.log('PASS the dropped star stays on the field after its carrier was eliminated');
      }
      if (process.env.SNAKE_TOUCH_DEPTH_STAR_SCREENSHOT) {
        // 星核守持 is a rule-driven countdown, so the frame is only worth keeping once the log says
        // the player is the live holder and the hint still has seconds left on it.
        await waitFor(() => events.slice(index).some(e => e.startsWith('SNAKE_TOUCH_DEPTH_HOLD room=2 ') &&
          e.includes(' star=1 holder=me ') && / left=([1-9]|10) /.test(e)),
          'the player picks up and carries the depth star');
        await delay(250);
        const depthStarShot = await call('Page.captureScreenshot', { format: 'png' });
        fs.writeFileSync(process.env.SNAKE_TOUCH_DEPTH_STAR_SCREENSHOT, Buffer.from(depthStarShot.data, 'base64'));
        console.log('PASS the depth star-holder countdown is captured while the star is still carried');
      }
      await waitFor(() => events.slice(index).some(e => e.includes('SNAKE_TOUCH_DEPTH_RESULT won=True room=2 shield=1 rebound=0 growth=0')),
        'the picked shield bonus reaches the second room');
      index = events.length; await tap(270, 535);
      await waitFor(() => hasSince(index, 'SNAKE_TOUCH_DEPTH_START room=3'), 'third depth room starts');
      if (process.env.SNAKE_TOUCH_REBOUND_SCREENSHOT) {
        // 反弹蓄能/免费加速中 both sit in the first seconds of room 3 (a fixture-opened window,
        // labeled synthetic there), so they have to be captured before the boss block waits for
        // the much later windup. The hint text itself still comes from ReboundBoostHint.
        await waitFor(() => events.slice(index).some(e => e.startsWith('SNAKE_TOUCH_REBOUND hint=反弹蓄能 · 下次加速免消耗')),
          'the banked free boost shows its hint in the boss room');
        await delay(250);
        const reboundReadyShot = await call('Page.captureScreenshot', { format: 'png' });
        fs.writeFileSync(process.env.SNAKE_TOUCH_REBOUND_READY_SCREENSHOT, Buffer.from(reboundReadyShot.data, 'base64'));
        console.log('PASS the 反弹蓄能 · 下次加速免消耗 hint is captured in the boss room');
        await waitFor(() => events.slice(index).some(e => e.startsWith('SNAKE_TOUCH_REBOUND hint=免费加速中 · 3 秒')),
          'the free-boost window shows its countdown');
        await delay(250);
        const reboundFreeShot = await call('Page.captureScreenshot', { format: 'png' });
        fs.writeFileSync(process.env.SNAKE_TOUCH_REBOUND_FREE_SCREENSHOT, Buffer.from(reboundFreeShot.data, 'base64'));
        console.log('PASS the 免费加速中 · 3 秒 hint is captured while the free boost is running');
      }
      if (process.env.SNAKE_TOUCH_DEPTH_BOSS_SCREENSHOT) {
        // The boss windup is a 1.2 s window on a short cycle, so the probe waits for the frame the
        // rules actually raise it instead of poking the boss state itself.
        await waitFor(() => events.slice(index).some(e => e.startsWith('SNAKE_TOUCH_DEPTH_HOLD room=3 ') &&
          e.includes(' windup=1 ') && !e.includes(' shield=0 ')),
          'the depth boss winds up with its shield up');
        await delay(120);
        const depthBossShot = await call('Page.captureScreenshot', { format: 'png' });
        fs.writeFileSync(process.env.SNAKE_TOUCH_DEPTH_BOSS_SCREENSHOT, Buffer.from(depthBossShot.data, 'base64'));
        console.log('PASS the depth boss-windup warning is captured while the shield is up');
      }
      await waitFor(() => events.slice(index).some(e => e.includes('SNAKE_TOUCH_DEPTH_RESULT won=True room=3 shield=1 rebound=1 growth=0')),
        'depth complete page after the boss room');
      await delay(500);
      const depthCompleteScreenshot = await call('Page.captureScreenshot', { format: 'png' });
      fs.writeFileSync(process.env.SNAKE_TOUCH_DEPTH_COMPLETE_SCREENSHOT, Buffer.from(depthCompleteScreenshot.data, 'base64'));
      console.log('PASS depth complete page captured at this viewport');
      index = events.length; await tap(270, 580);
      await waitFor(() => hasSince(index, 'SNAKE_TOUCH_FRONT home'), 'leave the depth mode through its exit button');
    }
    if (process.env.SNAKE_TOUCH_REDUCED_MATCH_SCREENSHOT) {
      // 画面特效：简洁 was only proven inside the settings modal, so walk the preference into a
      // real match and read the flag back off the live renderer before keeping the frame.
      index = events.length; await tap(270, 910);
      await waitFor(() => hasSince(index, 'SNAKE_TOUCH_SETTINGS_ROWS '), 'settings rows for the simple look');
      const simpleRowLine = events.filter(e => e.includes('SNAKE_TOUCH_SETTINGS_ROWS ')).pop() || '';
      const simpleRowNumbers = (simpleRowLine.match(/\d+/g) || []).map(Number);
      if (simpleRowNumbers.length !== 10)
        throw new Error('the settings modal did not report its row centres: ' + simpleRowLine);
      index = events.length;
      await tap((simpleRowNumbers[4] - viewportLeft) / viewportScale,
        (viewportHeight - simpleRowNumbers[5] - viewportTop) / viewportScale);
      await delay(350);
      // 新手提示 may already be off because the depth room dismissed its coaching card, so the
      // hint row is held to "label follows storage" instead of a hard-coded value.
      await waitFor(() => events.slice(index).some(e => e.includes('SNAKE_TOUCH_SETTINGS ') &&
        /sound=\d music=\d view=-?\d effects=1 hints=(\d) fxVol=100 \| storedSound=\d storedMusic=\d storedEffects=1 storedHints=\1 storedFxVol=100\s*$/.test(e)),
        'the effects row switches to the simple look before a match');
      index = events.length; await tap(270, 710); await delay(400);
      await tap(270, 710); await delay(300); await tap(270, 640);
      await waitFor(() => hasSince(index, 'SNAKE_TOUCH_READY'), 'simple-look match starts');
      await waitFor(() => hasSince(index, 'SNAKE_TOUCH_REDUCED inMatch=1 renderer=1 hud=1'), 'the simple look reaches the in-match renderer');
      await delay(400);
      const simpleMatchShot = await call('Page.captureScreenshot', { format: 'png' });
      fs.writeFileSync(process.env.SNAKE_TOUCH_REDUCED_MATCH_SCREENSHOT, Buffer.from(simpleMatchShot.data, 'base64'));
      console.log('PASS the simple-effects preference reaches the in-match renderer and is captured');
    }
    if (process.env.SNAKE_TOUCH_FOCUS_SCREENSHOT) {
      // 切后台/失焦时对局必须停住。The proof is the tick, not the wiring: it has to sit still for
      // over a second of wall clock while the page is unfocused and then keep counting after it
      // comes back, otherwise the player returns to a dead snake.
      const focusTick = line => Number((String(line).match(/tick=(-?\d+)/) || [])[1]);
      const focusWait = async (predicate, label) => {
        try { await waitFor(predicate, label); }
        catch (error) {
          // The in-game HUD spams its own diagnostic every frame, so restate the focus events.
          throw new Error(error.message + ' | focus events: ' + events.filter(e => e.includes('SNAKE_TOUCH_FOCUS')).slice(-6).join(' | '));
        }
      };
      const setPageVisible = async visible => {
        // Unity also tracks page visibility, and blur alone leaves the game suspended for good, so
        // the visibility pair has to be emulated together with the focus event.
        await call('Runtime.evaluate', { expression:
          "Object.defineProperty(document,'visibilityState',{configurable:true,get:()=>'" + (visible ? 'visible' : 'hidden') + "'});" +
          "Object.defineProperty(document,'hidden',{configurable:true,get:()=>" + (visible ? 'false' : 'true') + "});" +
          "document.dispatchEvent(new Event('visibilitychange'));", returnByValue: true });
      };
      const setPageFocus = async focused => {
        // Unity decides focus from document.hasFocus(), which stays false in a headless page unless
        // the emulation is switched too - a synthetic event alone never reaches the game.
        await call('Emulation.setFocusEmulationEnabled', { enabled: focused });
        await setPageVisible(focused);
        await call('Runtime.evaluate', { expression: "window.dispatchEvent(new Event('" + (focused ? 'focus' : 'blur') + "'))", returnByValue: true });
      };
      const roundTick = line => Number((String(line).match(/SNAKE_TOUCH_TICK (\d+)/) || [])[1]);
      await delay(400);
      // The simple-effects match above is still waiting for its first drag (tick 0), so a freeze
      // check against tick 0 would prove nothing. One drag starts it and steps a few ticks.
      index = events.length;
      await drag('focus baseline', 270, 500, 270, 600, 192);
      await focusWait(() => hasSince(index, 'SNAKE_TOUCH_TICK'), 'the practice round starts stepping');
      index = events.length;
      await setPageFocus(false);
      await focusWait(() => hasSince(index, 'SNAKE_TOUCH_FOCUS focused=0 suspended=1'), 'the page reports losing focus');
      const blurredLine = events.slice(index).filter(e => e.includes('SNAKE_TOUCH_FOCUS focused=0 suspended=1')).pop();
      if (!blurredLine.includes('inGame=1'))
        throw new Error('the focus check needs a running round, got: ' + blurredLine);
      const blurTick = focusTick(blurredLine);
      if (blurTick < 1)
        throw new Error('the round was not stepping before the blur: ' + blurredLine);
      await delay(1400);
      index = events.length;
      await setPageFocus(true);
      await focusWait(() => hasSince(index, 'SNAKE_TOUCH_FOCUS focused=1 '), 'the page reports regaining focus');
      const focusedLine = events.slice(index).filter(e => e.includes('SNAKE_TOUCH_FOCUS focused=1 ')).pop();
      if (!focusedLine.includes('inGame=1'))
        throw new Error('the round did not survive the focus loss: ' + focusedLine);
      const tickWhileBlurred = focusTick(focusedLine) - blurTick;
      if (tickWhileBlurred !== 0)
        throw new Error('the round kept running while the page was unfocused: tick advanced by ' + tickWhileBlurred +
          ' (' + blurredLine + ' -> ' + focusedLine + ')');
      // 切回来时对局停在暂停态（SuspendInput 里 paused = true），玩家按「继续」才动，
      // 而不是回来就发现蛇已经撞死。
      if (!focusedLine.includes('suspended=1'))
        throw new Error('the returning round resumed on its own: ' + focusedLine);
      index = events.length;
      await tap(pauseResumePoint[0], pauseResumePoint[1]);
      console.log('PASS the round freezes while the page is unfocused and waits for 继续 after it returns');
    }
  }
}
main().then(() => {
  ws.close(); chrome.kill('SIGTERM');
  // Unity surfaces runtime problems through the browser console, and a green frame with a
  // silent error behind it is not a passing gate. Resource load failures are expected in the
  // offline fixture build, so they stay out of the assertion.
  const fatal = consoleErrors.filter(text => !/Failed to load resource|net::|ERR_|Failed to fetch/.test(text));
  if (fatal.length) {
    console.error('Browser console errors: ' + fatal.slice(0, 8).join(' | '));
    process.exitCode = 1;
  } else {
    console.log('PASS no browser console errors at this viewport');
  }
}).catch(async error => {
  console.error(error.message); process.exitCode = 1;
  if (process.env.SNAKE_TOUCH_TRACE === '1')
    console.error('Touch trace: ' + events.filter(e => e.includes('SNAKE_TOUCH_DOM') || e.includes('SNAKE_TOUCH_TRACE_')).slice(-70).join(' | '));
  try {
    if (ws && ws.readyState === WebSocket.OPEN) {
      const screenshot = await call('Page.captureScreenshot', { format: 'png' });
      const filename = path.join(os.tmpdir(), 'snake-touch-diagnostic-failure.png');
      fs.writeFileSync(filename, Buffer.from(screenshot.data, 'base64'));
      console.error('Failure screenshot: ' + filename);
    }
  } catch {}
  if (ws) ws.close(); chrome.kill('SIGTERM');
});
chrome.on('exit', () => { try { fs.rmSync(profile, { recursive: true, force: true, maxRetries: 10, retryDelay: 100 }); } catch {} });
