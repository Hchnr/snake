#!/usr/bin/env python3
"""Exercise client API recovery against a disposable local HTTP fixture.

The fixture and browser are isolated, no account or rewards are used. This is
not a real Douyin device, unreliable network, or production gateway test.
"""
from functools import partial
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
import os
import json
import shutil
import subprocess
import sys
import tempfile
import threading

root = Path(__file__).resolve().parent.parent
editor = Path(os.environ.get('UNITY_EDITOR', '/Applications/Unity/Hub/Editor/6000.0.85f2/Unity.app/Contents/MacOS/Unity'))
chrome = Path(os.environ.get('SNAKE_CHROME', '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome'))
if not editor.is_file() or not chrome.is_file():
    sys.exit('Unity Editor or Chrome not found; set UNITY_EDITOR and SNAKE_CHROME.')

class Handler(SimpleHTTPRequestHandler):
    def do_GET(self):
        if self.path.startswith('/api/v3/probe/'):
            broken = self.path.endswith('/fault')
            payload = (b'{"ok":true,"profile":{"playerId":"probe","revision":99,"coins":999}}' if broken else
                       b'{"ok":true,"profile":{"playerId":"probe","revision":1,"coins":35}}')
            self.send_response(502 if broken else 200)
            self.send_header('Content-Type', 'application/json')
            self.send_header('Content-Length', str(len(payload)))
            self.end_headers(); self.wfile.write(payload); return
        super().do_GET()
    def do_POST(self):
        if self.path != '/api/v3/match/finish':
            self.send_error(404); return
        body = self.rfile.read(int(self.headers.get('Content-Length', '0')))
        try: run_id = json.loads(body).get('runId')
        except (ValueError, UnicodeError): run_id = None
        if run_id != 'fixture-run':
            self.send_error(400); return
        self.server.settlement_attempts += 1
        broken = self.server.settlement_attempts == 1
        payload = (b'{"ok":true,"profile":{"playerId":"probe","revision":99,"coins":999}}' if broken else
                   b'{"ok":true,"profile":{"playerId":"probe","revision":2,"coins":40}}')
        self.send_response(502 if broken else 200)
        self.send_header('Content-Type', 'application/json')
        self.send_header('Content-Length', str(len(payload)))
        self.end_headers(); self.wfile.write(payload)
    def guess_type(self, path):
        path = str(path)
        return super().guess_type(path[:-3] if path.endswith('.gz') else path)
    def end_headers(self):
        if self.path.split('?', 1)[0].endswith('.gz'): self.send_header('Content-Encoding', 'gzip')
        self.send_header('Cache-Control', 'no-store')
        super().end_headers()
    def log_message(self, format, *args): pass

with tempfile.TemporaryDirectory(prefix='snake-api-http-fault-') as directory:
    temp = Path(directory); project = temp / 'project'; project.mkdir(); output = temp / 'webgl'; output.mkdir()
    for name in ('Assets', 'Packages', 'ProjectSettings'):
        shutil.copytree(root / 'unity' / name, project / name, ignore=shutil.ignore_patterns('ByteGame', 'ByteGame.meta', 'ReferenceSkins', 'ReferenceSkins.meta', '.DS_Store'))
    server = ThreadingHTTPServer(('127.0.0.1', 0), partial(Handler, directory=str(output)))
    server.settlement_attempts = 0
    thread = threading.Thread(target=server.serve_forever, daemon=True); thread.start()
    try:
        url = f'http://127.0.0.1:{server.server_port}'
        fixture = '''using System.Collections;
using System.Reflection;
using UnityEngine;
using SnakeClub;
public sealed class ApiFaultProbe : MonoBehaviour {
    GameApiClient client;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void StartProbe() { new GameObject("API fault fixture").AddComponent<ApiFaultProbe>(); }
    void Start() {
        client = gameObject.AddComponent<GameApiClient>();
        client.Configure(new GameConfiguration { apiUrl = "URL" });
        typeof(GameApiClient).GetField("session", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(client, "fixture-session");
        client.Get("probe/good", first => {
            if (!first.ok || !client.Connected || client.Profile == null || client.Profile.coins != 35) { Fail("initial"); return; }
            client.Get("probe/fault", fault => {
                if (fault.ok || fault.httpStatus != 502 || client.Connected || client.Profile == null || client.Profile.coins != 35) { Fail("fault"); return; }
                client.Get("probe/good", recovered => {
                    if (!recovered.ok || !client.Connected || client.Profile == null || client.Profile.coins != 35) { Fail("recovery"); return; }
                    StartCoroutine(CheckSettlement());
                });
            });
        });
    }
    IEnumerator CheckSettlement() {
        var app = FindFirstObjectByType<SnakeGameApp>();
        if (app == null) { Fail("missing app"); yield break; }
        app.enabled = false;
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var type = typeof(SnakeGameApp);
        type.GetField("api", flags).SetValue(app, client);
        type.GetField("appFocused", flags).SetValue(app, true);
        type.GetField("appPaused", flags).SetValue(app, false);
        type.GetField("platformVisible", flags).SetValue(app, true);
        type.GetField("adShowing", flags).SetValue(app, false);
        PlayerPrefs.SetString("snake.v3.pending", "{\\"entries\\":[{\\"playerId\\":\\"probe\\",\\"runId\\":\\"fixture-run\\",\\"token\\":\\"fixture\\",\\"mode\\":\\"pve\\"}]}");
        PlayerPrefs.Save();
        var flush = type.GetMethod("FlushPending", flags);
        var flushing = type.GetField("flushing", flags);
        flush.Invoke(app, null);
        yield return new WaitUntil(() => !(bool)flushing.GetValue(app));
        if (!PlayerPrefs.GetString("snake.v3.pending").Contains("fixture-run") || client.Profile.coins != 35 || client.Connected) { Fail("queue after failure"); yield break; }
        bool completed = false;
        client.Get("probe/good", reply => completed = reply.ok);
        yield return new WaitUntil(() => completed);
        // Resume the app's real Update/PumpPending path and bounded backoff.
        app.enabled = true;
        float deadline = Time.realtimeSinceStartup + 12f;
        yield return new WaitUntil(() => !PlayerPrefs.GetString("snake.v3.pending").Contains("fixture-run") || Time.realtimeSinceStartup >= deadline);
        if (PlayerPrefs.GetString("snake.v3.pending").Contains("fixture-run") || client.Profile.coins != 40 || !client.Connected) { Fail("queue after retry"); yield break; }
        Debug.Log("SNAKE_API_FAULT_PASS");
    }
    static void Fail(string stage) { Debug.LogError("SNAKE_API_FAULT_FAIL " + stage); }
}'''.replace('URL', url)
        (project / 'Assets/Snake/ApiFaultProbe.cs').write_text(fixture)
        stamp = temp / 'built'; buildlog = temp / 'build.log'
        env = dict(os.environ, SNAKE_BUILD_OUTPUT=str(output), SNAKE_BUILD_STAMP=str(stamp), SNAKE_INCLUDE_REFERENCE_ASSETS='0')
        command = [str(editor), '-batchmode', '-nographics', '-quit', '-projectPath', str(project), '-buildTarget', 'WebGL', '-executeMethod', 'SnakeClub.Editor.SnakeBuilder.BuildWebGL', '-logFile', str(buildlog)]
        print('Building isolated WebGL HTTP fault fixture...', flush=True)
        result = subprocess.run(command, env=env, timeout=420, check=False)
        if result.returncode or not stamp.exists():
            lines = buildlog.read_text(errors='replace').splitlines() if buildlog.exists() else []
            errors = [line for line in lines if 'error CS' in line or 'Exception:' in line or 'error :' in line]
            sys.exit('\n'.join(errors[-25:] or lines[-80:]))
        print('Checking local HTTP responses in muted headless Chrome...', flush=True)
        result = subprocess.run(['node', str(root / 'scripts/api-http-fault-probe.cjs'), str(chrome), url + '/'], timeout=90, check=False)
        if result.returncode: sys.exit(result.returncode)
        if server.settlement_attempts != 2: sys.exit(f'Expected two actual settlement requests, got {server.settlement_attempts}')
    finally:
        server.shutdown(); server.server_close(); thread.join(timeout=5)
