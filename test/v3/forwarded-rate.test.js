const { test } = require('node:test');
const assert = require('node:assert/strict');
const { spawn, spawnSync } = require('node:child_process');
const fs = require('node:fs');
const net = require('node:net');
const os = require('node:os');
const path = require('node:path');

const root = path.join(__dirname, '../..');
const dll = path.join(root, 'server/bin/Debug/net10.0/Snake.Server.dll');
const sleep = ms => new Promise(resolve => setTimeout(resolve, ms));
async function port() {
  return new Promise((resolve, reject) => {
    const s = net.createServer(); s.once('error', reject);
    s.listen(0, '127.0.0.1', () => { const n = s.address().port; s.close(() => resolve(n)); });
  });
}
async function start(proxy) {
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'snake-proxy-test-'));
  const p = await port();
  const env = { ...process.env, SNAKE_ENV: 'production', SNAKE_HOST: '127.0.0.1', SNAKE_PORT: String(p),
    SNAKE_SQLITE_FILE: path.join(dir, 'state.sqlite'), SNAKE_SESSION_KEY: 'x'.repeat(32),
    SNAKE_DOUYIN_APPID: 'test', SNAKE_DOUYIN_SECRET: 'test', SNAKE_RATE_LIMIT_PER_MIN: '2', SNAKE_DEV_AUTH: '0', SNAKE_DEV_ADS: '0' };
  delete env.SNAKE_TRUSTED_PROXY_IP;
  delete env.ASPNETCORE_FORWARDEDHEADERS_ENABLED;
  if (proxy !== undefined) env.SNAKE_TRUSTED_PROXY_IP = proxy;
  const child = spawn('dotnet', [dll], { cwd: root, env, stdio: ['ignore', 'pipe', 'pipe'] });
  let log = ''; child.stdout.on('data', x => { log += x; }); child.stderr.on('data', x => { log += x; });
  const url = `http://127.0.0.1:${p}`;
  for (let i = 0; i < 150; i++) {
    if (child.exitCode !== null) throw new Error(`server exited: ${log}`);
    try { if ((await fetch(`${url}/health`)).ok) return { child, url, dir }; } catch { /* starting */ }
    await sleep(100);
  }
  child.kill('SIGTERM'); throw new Error(`server did not start: ${log}`);
}
async function stop(server) {
  if (server.child.exitCode === null && server.child.signalCode === null)
    await new Promise(resolve => { server.child.once('exit', resolve); server.child.kill('SIGTERM'); });
  fs.rmSync(server.dir, { recursive: true, force: true });
}
async function request(server, address) {
  return (await fetch(`${server.url}/api/v3/bootstrap`, { headers: { 'X-Forwarded-For': address } })).status;
}
test('rate limit uses forwarded client only from the explicitly trusted proxy', async () => {
  for (const proxy of [undefined, '192.0.2.9', '127.0.0.1']) {
    const server = await start(proxy);
    try {
      assert.equal(await request(server, '198.51.100.1'), 401);
      assert.equal(await request(server, '198.51.100.1'), 401);
      assert.equal(await request(server, '198.51.100.1'), 429);
      // A proxy appending the actual client leaves attacker-supplied entries
      // to the left; only the rightmost address may identify the client.
      assert.equal(await request(server, '203.0.113.8, 198.51.100.2'), proxy === '127.0.0.1' ? 401 : 429);
      if (proxy === '127.0.0.1') {
        assert.equal(await request(server, '203.0.113.9, 198.51.100.2'), 401);
        assert.equal(await request(server, '203.0.113.10, 198.51.100.2'), 429);
      }
      const limited = await fetch(`${server.url}/api/v3/bootstrap`, { headers: { 'X-Forwarded-For': '198.51.100.1' } });
      assert.equal(limited.status, 429);
      assert.equal(limited.headers.get('retry-after'), '60', 'rate-limited responses should tell clients when to retry');
      assert.equal((await fetch(`${server.url}/health`)).status, 200);
    } finally { await stop(server); }
  }
});

test('invalid proxy settings fail before opening storage', () => {
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'snake-proxy-invalid-'));
  try {
    for (const [environment, proxy] of [['production', ''], ['production', '127.0.0.1/8'],
      ['production', '0.0.0.0'], ['production', ' 127.0.0.1'], ['development', '127.0.0.1']]) {
      const db = path.join(dir, 'should-not-exist.sqlite');
      const env = { ...process.env, SNAKE_ENV: environment, SNAKE_TRUSTED_PROXY_IP: proxy,
        SNAKE_SQLITE_FILE: db, SNAKE_SESSION_KEY: 'x'.repeat(32), SNAKE_DOUYIN_APPID: 'test', SNAKE_DOUYIN_SECRET: 'test' };
      delete env.ASPNETCORE_FORWARDEDHEADERS_ENABLED;
      const result = spawnSync('dotnet', [dll], { cwd: root, env, encoding: 'utf8', timeout: 10000 });
      assert.notEqual(result.status, 0);
      assert.match(result.stderr + result.stdout, /SNAKE_TRUSTED_PROXY_IP/);
      assert.equal(fs.existsSync(db), false);
    }
    for (const environment of ['production', 'development']) {
      const db = path.join(dir, 'should-not-exist.sqlite');
      const env = { ...process.env, SNAKE_ENV: environment, ASPNETCORE_FORWARDEDHEADERS_ENABLED: 'true',
        SNAKE_SQLITE_FILE: db, SNAKE_SESSION_KEY: 'x'.repeat(32), SNAKE_DOUYIN_APPID: 'test', SNAKE_DOUYIN_SECRET: 'test' };
      delete env.SNAKE_TRUSTED_PROXY_IP;
      const result = spawnSync('dotnet', [dll], { cwd: root, env, encoding: 'utf8', timeout: 10000 });
      assert.notEqual(result.status, 0);
      assert.match(result.stderr + result.stdout, /ASPNETCORE_FORWARDEDHEADERS_ENABLED/);
      assert.equal(fs.existsSync(db), false);
    }
    const env = { ...process.env, SNAKE_ENV: 'development', SNAKE_SQLITE_FILE: path.join(dir, 'should-not-exist.sqlite') };
    delete env.SNAKE_TRUSTED_PROXY_IP;
    delete env.ASPNETCORE_FORWARDEDHEADERS_ENABLED;
    const configured = spawnSync('dotnet', [dll, '--forwardedHeaders_Enabled=true'], { cwd: root, env, encoding: 'utf8', timeout: 10000 });
    assert.notEqual(configured.status, 0);
    assert.match(configured.stderr + configured.stdout, /ASPNETCORE_FORWARDEDHEADERS_ENABLED/);
    assert.equal(fs.existsSync(env.SNAKE_SQLITE_FILE), false);
  } finally { fs.rmSync(dir, { recursive: true, force: true }); }
});
