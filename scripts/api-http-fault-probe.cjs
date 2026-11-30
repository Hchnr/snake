// Browser driver for the isolated API fault fixture; no real account or audio.
const fs = require('node:fs'), os = require('node:os'), path = require('node:path');
const { spawn } = require('node:child_process');
const profile = fs.mkdtempSync(path.join(os.tmpdir(), 'snake-api-fault-chrome-'));
const chrome = spawn(process.argv[2], ['--headless=new', '--mute-audio', '--no-first-run', '--no-default-browser-check',
  '--disable-background-networking', '--enable-unsafe-swiftshader', '--use-gl=angle', '--use-angle=swiftshader',
  '--remote-debugging-port=0', '--user-data-dir=' + profile, 'about:blank'], { stdio: 'ignore' });
let ws, stopped = false, seq = 0; const pending = new Map();
function done(code, message) {
  if (stopped) return; stopped = true; (code ? console.error : console.log)(message);
  if (ws) ws.close();
  const cleanup = () => { fs.rmSync(profile, {recursive:true, force:true}); process.exit(code); };
  if (chrome.exitCode !== null || chrome.signalCode !== null) return cleanup();
  chrome.once('exit', cleanup); chrome.kill('SIGTERM'); setTimeout(() => { chrome.kill('SIGKILL'); cleanup(); }, 3000).unref();
}
chrome.on('error', e => done(1, String(e)));
chrome.on('exit', code => { if (!stopped) done(1, 'Chrome exited: ' + code); });
setTimeout(() => done(1, 'Timed out waiting for HTTP fault fixture'), 60000).unref();
const sleep = ms => new Promise(resolve => setTimeout(resolve, ms));
function call(method, params = {}) { return new Promise((resolve, reject) => { const id = ++seq; pending.set(id, {resolve, reject}); ws.send(JSON.stringify({id, method, params})); }); }
(async () => {
  let port;
  for (let i = 0; i < 200; i++) { try { port = fs.readFileSync(path.join(profile, 'DevToolsActivePort'), 'utf8').split('\n')[0]; break; } catch { await sleep(100); } }
  if (!port) throw Error('Chrome did not expose DevTools');
  const tab = (await (await fetch('http://127.0.0.1:' + port + '/json')).json()).find(t => t.type === 'page');
  if (!tab) throw Error('No browser page');
  ws = new WebSocket(tab.webSocketDebuggerUrl);
  await new Promise((resolve, reject) => { ws.onopen = resolve; ws.onerror = reject; });
  ws.onmessage = e => {
    const event = JSON.parse(e.data);
    if (event.id && pending.has(event.id)) { const p = pending.get(event.id); pending.delete(event.id); event.error ? p.reject(Error(event.error.message)) : p.resolve(event.result); }
    if (event.method === 'Runtime.consoleAPICalled') {
      const text = event.params.args.map(a => a.value || a.description || '').join(' ');
      if (text.includes('SNAKE_API_FAULT_PASS')) done(0, 'PASS: HTTP 502 rejected; profile and pending settlement retained; recovery and actual retry succeeded.');
      else if (text.includes('SNAKE_API_FAULT_FAIL')) done(1, text);
    }
  };
  await call('Page.enable'); await call('Runtime.enable');
  await call('Page.navigate', {url: process.argv[3]});
})().catch(e => done(1, String(e)));
