#!/usr/bin/env python3
"""Exercise the real client queue against an isolated fake API, without a visible window.

A synthetic saved run gets a transient 503 and then an accepted mock receipt.
Pass --reload to reload the page after the first failure and test WebGL storage.
This does not validate server replay, real rewards, platform storage or devices.
"""
from functools import partial
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
import json
import os
import shutil
import subprocess
import sys
import tempfile
import threading

root = Path(__file__).resolve().parent.parent
editor = Path(os.environ.get('UNITY_EDITOR', '/Applications/Unity/Hub/Editor/6000.0.85f2/Unity.app/Contents/MacOS/Unity'))
chrome = Path(os.environ.get('SNAKE_CHROME', '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome'))
if len(sys.argv) > 2 or (len(sys.argv) == 2 and sys.argv[1] != '--reload'):
    sys.exit('Usage: python3 scripts/test-pending-settlement-webgl.py [--reload]')
reload_test = len(sys.argv) == 2
if not editor.is_file() or not chrome.is_file():
    sys.exit('Unity Editor or Chrome not found; set UNITY_EDITOR and SNAKE_CHROME.')

class Handler(SimpleHTTPRequestHandler):
    attempts = []
    def log_message(self, fmt, *args): pass
    def end_headers(self):
        self.send_header('Access-Control-Allow-Origin', '*')
        self.send_header('Access-Control-Allow-Headers', 'Authorization, Content-Type')
        self.send_header('Access-Control-Allow-Methods', 'GET, POST, OPTIONS')
        self.send_header('Cache-Control', 'no-store')
        if self.path.split('?', 1)[0].endswith('.gz'):
            self.send_header('Content-Encoding', 'gzip')
        super().end_headers()
    def guess_type(self, path):
        path = str(path)
        return super().guess_type(path[:-3] if path.endswith('.gz') else path)
    def respond(self, status, data):
        body = json.dumps(data, ensure_ascii=False).encode()
        self.send_response(status); self.send_header('Content-Type', 'application/json; charset=utf-8')
        self.send_header('Content-Length', str(len(body))); self.end_headers(); self.wfile.write(body)
    def do_OPTIONS(self):
        self.send_response(204); self.end_headers()
    def do_POST(self):
        body = json.loads(self.rfile.read(int(self.headers.get('Content-Length', '0'))) or b'{}')
        if self.path == '/api/v3/auth/dev':
            self.respond(200, {'ok': True, 'session': 'fixture-session', 'profile': {'playerId': 'fixture-player'}})
        elif self.path == '/api/v3/challenge/submit':
            self.attempts.append(body)
            if len(self.attempts) == 1: self.respond(503, {'ok': False, 'error': '回放服务暂不可用'})
            else: self.respond(200, {'ok': True, 'verified': True, 'coins': 0, 'experience': 0})
        else: self.respond(404, {'ok': False, 'error': 'unexpected request'})
    def do_GET(self):
        if self.path == '/api/v3/bootstrap':
            self.respond(200, {'ok': True, 'profile': {'playerId': 'fixture-player', 'tutorialComplete': True}})
        elif self.path.startswith('/api/'):
            self.respond(404, {'ok': False, 'error': 'unexpected request'})
        else: super().do_GET()

with tempfile.TemporaryDirectory(prefix='snake-pending-webgl-') as directory:
    temp = Path(directory); output = temp / 'webgl'
    server = ThreadingHTTPServer(('127.0.0.1', 0), partial(Handler, directory=str(output)))
    thread = threading.Thread(target=server.serve_forever, daemon=True); thread.start()
    try:
        project = temp / 'project'; project.mkdir()
        for name in ('Assets', 'Packages', 'ProjectSettings'):
            shutil.copytree(root / 'unity' / name, project / name,
                            ignore=shutil.ignore_patterns('ByteGame', 'ByteGame.meta', 'ReferenceSkins', 'ReferenceSkins.meta', '.DS_Store'))
        config_path = project / 'Assets/Resources/GameConfig.json'
        config = json.loads(config_path.read_text())
        config.update(serverUrl='', apiUrl=f'http://127.0.0.1:{server.server_port}', allowDevLogin=True,
                      allowReferenceSkinPreview=False, experimentalFixedPve=False, experimentalFixedPveServer=False)
        config_path.write_text(json.dumps(config, ensure_ascii=False, indent=2) + '\n')
        front = project / 'Assets/Snake/SnakeGameFront.cs'; code = front.read_text()
        def replace_once(old, new):
            global code
            if code.count(old) != 1: sys.exit('Client fixture anchor changed: ' + old)
            code = code.replace(old, new, 1)
        replace_once('        private bool busy, resultRecorded, flushing, adShowing, connecting, verifiedDaily;',
                     '        private bool fixturePreserved, fixtureRestored;\n        private bool busy, resultRecorded, flushing, adShowing, connecting, verifiedDaily;')
        replace_once('                    pendingRetry.Reset();\n                    FlushPending();', '''                    pendingRetry.Reset();
                    if (PlayerPrefs.GetInt("snake.test.fixture-seeded", 0) == 0)
                    {
                        var fixture = new PendingChallenges { entries = new List<PendingChallenge>() };
                        fixture.entries.Add(new PendingChallenge { playerId = "fixture-player", runId = "fixture-run", token = "fixture-token", mode = "daily", inputs = "AQ==", actions = 1 });
                        PlayerPrefs.SetInt("snake.test.fixture-seeded", 1);
                        SavePending(fixture);
                    }
                    else fixtureRestored = ReadPending().entries.Exists(item => item != null && item.runId == "fixture-run");
                    FlushPending();''')
        replace_once('                else\n                {\n                    settlementRetry.Fail(entry.playerId, entry.runId, Time.unscaledTime);', '''                else
                {
                    fixturePreserved = reply.httpStatus == 503 && ReadPending().entries.Exists(item => item != null && item.runId == "fixture-run");
                    ''' + ('Debug.Log(fixturePreserved ? "SNAKE_PENDING_RELOAD" : "SNAKE_FIXED_VECTOR FAIL");\n                    ' if reload_test else '') + '''
                    settlementRetry.Fail(entry.playerId, entry.runId, Time.unscaledTime);''')
        anchor = '                    if (!reply.ok && (activeRun == null || activeRun.runId != entry.runId)) frontNotice = "待结算对局未通过：" + reply.error;'
        replace_once(anchor, anchor + '''
                    Debug.Log("SNAKE_FIXED_VECTOR " + (''' + ('fixtureRestored' if reload_test else 'fixturePreserved') + ''' && reply.ok && !ReadPending().entries.Exists(item => item != null && item.runId == "fixture-run") ? "PASS" : "FAIL"));''')
        front.write_text(code)
        stamp = temp / 'built'; log = temp / 'build.log'
        env = dict(os.environ, SNAKE_BUILD_OUTPUT=str(output), SNAKE_BUILD_STAMP=str(stamp), SNAKE_INCLUDE_REFERENCE_ASSETS='0')
        command = [str(editor), '-batchmode', '-nographics', '-quit', '-projectPath', str(project), '-buildTarget', 'WebGL',
                   '-executeMethod', 'SnakeClub.Editor.SnakeBuilder.BuildWebGL', '-logFile', str(log)]
        print('Building isolated WebGL client...', flush=True)
        result = subprocess.run(command, env=env, timeout=420, check=False)
        if result.returncode or not stamp.exists():
            lines = log.read_text(errors='replace').splitlines() if log.exists() else []
            errors = [line for line in lines if 'error CS' in line or 'Exception:' in line or 'error :' in line]
            sys.exit('\n'.join(errors[-25:] or lines[-80:]))
        print('Running transient failure and recovery in muted headless Chrome...', flush=True)
        probe_args = ['node', str(root / 'scripts/fixed-pve-webgl-probe.cjs'), str(chrome), f'http://127.0.0.1:{server.server_port}/']
        if reload_test: probe_args.append('--reload-on-marker')
        probe = subprocess.run(probe_args, text=True, capture_output=True, timeout=240, check=False)
        if probe.returncode or probe.stdout.strip() != 'PASS':
            sys.exit('Client recovery failed: ' + probe.stdout[-1000:] + probe.stderr[-1000:])
        if len(Handler.attempts) != 2 or Handler.attempts[0] != Handler.attempts[1] or Handler.attempts[0].get('runId') != 'fixture-run':
            sys.exit('Retry did not submit the same synthetic run exactly twice.')
        print('PASS: 503 preserved the saved run; ' + ('page reload restored it; ' if reload_test else '') + 'the same request succeeded on retry and removed it.')
        print('Scope: synthetic run and mock receipt; no real reward, device, app restart or Douyin storage verification.')
    finally:
        server.shutdown(); server.server_close(); thread.join(timeout=5)
