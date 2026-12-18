#!/usr/bin/env python3
"""Play the default connected account path against a real local server, with no experiments.

An isolated temporary Unity project gets diagnostic log markers. The real front page logs in
through /api/v3/auth/dev, syncs bootstrap, dispatches a two hour expedition, and afterwards —
with the server's stored startedAt backdated by the fixture to simulate elapsed time — claims
the settled reward and loads the empty daily leaderboard. This checks one local loopback run,
not a Douyin device, production rewards, or a real login.
"""
from functools import partial
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
import json
import os
import re
import secrets
import shutil
import socket
import subprocess
import sys
import tempfile
import threading
import time
import urllib.request

root = Path(__file__).resolve().parent.parent
editor = Path(os.environ.get('UNITY_EDITOR', '/Applications/Unity/Hub/Editor/6000.0.85f2/Unity.app/Contents/MacOS/Unity'))
chrome = Path(os.environ.get('SNAKE_CHROME', '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome'))
if not editor.is_file() or not chrome.is_file():
    sys.exit('Unity Editor or Chrome not found; set UNITY_EDITOR and SNAKE_CHROME to their executable paths.')


class Handler(SimpleHTTPRequestHandler):
    def guess_type(self, path):
        path = str(path)
        return super().guess_type(path[:-3] if path.endswith('.gz') else path)

    def end_headers(self):
        if self.path.split('?', 1)[0].endswith('.gz'):
            self.send_header('Content-Encoding', 'gzip')
        self.send_header('Cache-Control', 'no-store')
        super().end_headers()

    def log_message(self, format, *args):
        pass


def free_port():
    with socket.socket() as sock:
        sock.bind(('127.0.0.1', 0))
        return sock.getsockname()[1]


def replace_once(text, old, new, label):
    if text.count(old) != 1:
        sys.exit(f'Client fixture anchor changed ({label}): expected one match, found {text.count(old)}.')
    return text.replace(old, new, 1)


with tempfile.TemporaryDirectory(prefix='snake-account-flow-e2e-') as directory:
    temp = Path(directory)
    project = temp / 'project'; project.mkdir()
    for name in ('Assets', 'Packages', 'ProjectSettings'):
        shutil.copytree(root / 'unity' / name, project / name,
                        ignore=shutil.ignore_patterns('ByteGame', 'ByteGame.meta', 'ReferenceSkins', 'ReferenceSkins.meta', '.DS_Store'))
    api_port = free_port()
    config_path = project / 'Assets/Resources/GameConfig.json'
    config = json.loads(config_path.read_text())
    config.update(serverUrl='', apiUrl=f'http://127.0.0.1:{api_port}', allowDevLogin=True,
                  allowReferenceSkinPreview=False, experimentalFixedPve=False, experimentalStrengthPve=False,
                  experimentalFixedPveServer=False, experimentalStrengthPveServer=False,
                  experimentalLocalStrengthPveServer=False, experimentalComparison=False)
    config_path.write_text(json.dumps(config, ensure_ascii=False, indent=2) + '\n')

    app_path = project / 'Assets/Snake/SnakeGameApp.cs'
    app_code = app_path.read_text()
    app_code = replace_once(app_code,
        '        private bool inGame;\n',
        '        private bool inGame;\n        private string diagnosticAccountFrontPage;\n', 'front page field')
    app_code = replace_once(app_code,
        '            bool homeVisible = !inGame && (frontPage == "home" || frontPage == "skins") && !developerRooms;\n',
        '            if (!inGame && frontPage != diagnosticAccountFrontPage)\n'
        '            {\n'
        '                diagnosticAccountFrontPage = frontPage;\n'
        '                Debug.Log("SNAKE_E2E_FRONT " + frontPage);\n'
        '            }\n'
        '            bool homeVisible = !inGame && (frontPage == "home" || frontPage == "skins") && !developerRooms;\n', 'front page marker')
    app_path.write_text(app_code)

    front_path = project / 'Assets/Snake/SnakeGameFront.cs'
    code = front_path.read_text()
    code = replace_once(code,
        '                connecting = false;\n                // Without an account service this "login" can never succeed, so a\n',
        '                connecting = false;\n'
        '                Debug.Log("SNAKE_E2E_LOGIN ok=" + reply.ok + " connected=" + api.Connected + " player=" + (api.Profile != null ? api.Profile.playerId : "") + " tutorial=" + (api.Profile != null && api.Profile.tutorialComplete) + " http=" + reply.httpStatus + " error=" + reply.error);\n'
        '                // Without an account service this "login" can never succeed, so a\n', 'login marker')
    code = replace_once(code,
        '                            if (reply.ok) { caveStory = "我出发啦，稍后见！"; caveStoryUntil = Time.unscaledTime + 4f; }\n                        });\n',
        '                            if (reply.ok) { caveStory = "我出发啦，稍后见！"; caveStoryUntil = Time.unscaledTime + 4f; }\n'
        '                            Debug.Log("SNAKE_E2E_START ok=" + reply.ok + " cave=" + (api.Profile != null && api.Profile.expedition != null ? api.Profile.expedition.cave : -1) + " duration=" + (api.Profile != null && api.Profile.expedition != null ? api.Profile.expedition.durationMinutes : -1) + " unclaimed=" + (api.Profile != null && api.Profile.expedition != null && !api.Profile.expedition.claimed) + " error=" + reply.error);\n'
        '                        });\n', 'expedition start marker')
    code = replace_once(code,
        '                    Mutate("expedition/claim", new ApiRequest { id = id }, reply =>\n                    {\n                        if (reply.ok)\n',
        '                    Mutate("expedition/claim", new ApiRequest { id = id }, reply =>\n                    {\n'
        '                        Debug.Log("SNAKE_E2E_CLAIM ok=" + reply.ok + " coins=" + reply.coins + " experience=" + reply.experience + " fragments=" + reply.fragments + " base=" + reply.baseCoins + " claimed=" + (api.Profile != null && api.Profile.expedition != null && api.Profile.expedition.claimed) + " totalCoins=" + (api.Profile != null ? api.Profile.coins : -1) + " totalXp=" + (api.Profile != null ? api.Profile.experience : -1) + " error=" + reply.error);\n'
        '                        if (reply.ok)\n', 'expedition claim marker')
    code = replace_once(code,
        '            api.Post("challenge/start?rules=" + requestedRules, new ApiRequest(), reply => { busy = false; BeginDaily(reply.ok ? reply : null); });\n',
        '            api.Post("challenge/start?rules=" + requestedRules, new ApiRequest(), reply => { busy = false; Debug.Log("SNAKE_E2E_DAILY_START ok=" + reply.ok + " runId=" + (string.IsNullOrEmpty(reply.runId) ? "" : "set") + " rules=" + reply.rules + " error=" + reply.error); BeginDaily(reply.ok ? reply : null); });\n', 'daily start marker')
    code = replace_once(code,
        '                        verifiedShareScore = reply.score;\n',
        '                        verifiedShareScore = reply.score;\n'
        '                        Debug.Log("SNAKE_E2E_SUBMIT ok=" + reply.ok + " verified=" + reply.verified + " score=" + reply.score + " coins=" + reply.coins + " experience=" + reply.experience + " questCoins=" + reply.questCoins + " questExperience=" + reply.questExperience + " unlockedSkin=" + reply.unlockedSkin + " error=" + reply.error);\n', 'daily submit marker')
    code = replace_once(code,
        '                                string position = ranking.rank > 0 ? "今日最佳第 " + ranking.rank + " 名 / " + ranking.total + " 人" : "成绩已记录";\n',
        '                                Debug.Log("SNAKE_E2E_RANK ok=" + ranking.ok + " rank=" + ranking.rank + " total=" + ranking.total + " gap=" + ranking.gap + " rows=" + (ranking.rows != null ? ranking.rows.Count : -1) + " rules=" + ranking.rules + " date=" + ranking.date + " error=" + ranking.error);\n'
        '                                string position = ranking.rank > 0 ? "今日最佳第 " + ranking.rank + " 名 / " + ranking.total + " 人" : "成绩已记录";\n', 'ranking marker')
    code = replace_once(code,
        '                board = reply.ok && matches ? reply : null;\n',
        '                Debug.Log("SNAKE_E2E_BOARD ok=" + reply.ok + " rows=" + (reply.rows != null ? reply.rows.Count : -1) + " rank=" + reply.rank + " total=" + reply.total + " connected=" + api.Connected + " error=" + reply.error);\n'
        '                board = reply.ok && matches ? reply : null;\n', 'leaderboard marker')
    front_path.write_text(code)

    output = temp / 'webgl'; stamp = temp / 'built'; buildlog = temp / 'build.log'
    env = dict(os.environ, SNAKE_BUILD_OUTPUT=str(output), SNAKE_BUILD_STAMP=str(stamp), SNAKE_INCLUDE_REFERENCE_ASSETS='0')
    command = [str(editor), '-batchmode', '-nographics', '-quit', '-projectPath', str(project), '-buildTarget', 'WebGL',
               '-executeMethod', 'SnakeClub.Editor.SnakeBuilder.BuildWebGL', '-logFile', str(buildlog)]
    print('Building the default client in an isolated, non-graphical Unity project...', flush=True)
    result = subprocess.run(command, env=env, timeout=420, check=False)
    if result.returncode or not stamp.exists():
        lines = buildlog.read_text(errors='replace').splitlines() if buildlog.exists() else []
        errors = [line for line in lines if 'error CS' in line or 'Exception:' in line or 'error :' in line]
        print('\n'.join(errors[-25:] or lines[-80:]), file=sys.stderr)
        sys.exit(result.returncode or 1)
    print('Building local API server...', flush=True)
    subprocess.run(['dotnet', 'build', str(root / 'server/Snake.Server.csproj'), '--nologo', '--verbosity', 'quiet'], check=True, timeout=180)

    web = ThreadingHTTPServer(('127.0.0.1', 0), partial(Handler, directory=str(output)))
    thread = threading.Thread(target=web.serve_forever, daemon=True); thread.start()
    data = temp / 'data.json'; backend_log = temp / 'server.log'
    server_env = dict(os.environ, SNAKE_ENV='development', SNAKE_HOST='127.0.0.1', SNAKE_PORT=str(api_port),
                      SNAKE_DEV_AUTH='1', SNAKE_DEV_ADS='0', SNAKE_FIXED_PVE_EVAL='0', SNAKE_STRENGTH_EVAL='0',
                      SNAKE_LOCAL_STRENGTH_EVAL='0', SNAKE_DATA_FILE=str(data),
                      SNAKE_SESSION_KEY=secrets.token_urlsafe(32), SNAKE_ALLOWED_ORIGINS=f'http://127.0.0.1:{web.server_port}')
    server_env.pop('SNAKE_SQLITE_FILE', None)
    server_env.pop('SNAKE_RATE_LIMIT_PER_MIN', None)
    backend = None

    def start_backend():
        global backend
        log = backend_log.open('a')
        backend = subprocess.Popen(['dotnet', str(root / 'server/bin/Debug/net10.0/Snake.Server.dll')], cwd=root, env=server_env,
                                   stdout=log, stderr=subprocess.STDOUT)
        deadline = time.monotonic() + 20
        while True:
            if backend.poll() is not None:
                sys.exit('Local server exited early: ' + backend_log.read_text(errors='replace')[-2500:])
            try:
                with urllib.request.urlopen(f'http://127.0.0.1:{api_port}/health', timeout=1) as response:
                    if response.status == 200: return
            except OSError:
                if time.monotonic() >= deadline: sys.exit('Local server did not become ready.')
                time.sleep(.1)

    def stop_backend():
        global backend
        if backend is None: return
        backend.terminate()
        try: backend.wait(timeout=10)
        except subprocess.TimeoutExpired: backend.kill(); backend.wait()
        backend = None

    def run_probe(phase, extra_env):
        probe_env = dict(os.environ, SNAKE_E2E_PROFILE=str(profile), SNAKE_E2E_SHOTS=str(shots), **extra_env)
        probe_env.pop('SNAKE_TOUCH_ACCOUNT_SCREENSHOTS', None)
        probe = subprocess.run(['node', str(root / 'scripts/account-flow-e2e-probe.cjs'), str(chrome),
                                f'http://127.0.0.1:{web.server_port}/', phase], env=probe_env, text=True,
                               capture_output=True, timeout=360 if phase == 'daily' else 150, check=False)
        if probe.returncode:
            sys.exit(f'Account flow probe ({phase}) failed: ' + (probe.stderr or probe.stdout)[-2500:])
        print(probe.stdout.strip(), flush=True)
        return probe.stdout

    profile = temp / 'chrome-profile'; shots = temp / 'shots'; shots.mkdir()
    try:
        start_backend()
        print('Phase 1: dev login, bootstrap, dispatch the first expedition...', flush=True)
        first = run_probe('start', {})
        match = re.search(r'player=([^\s]+)', first)
        if not match: sys.exit('The probe did not report the connected player id.')
        player = match.group(1)
        stop_backend()

        state = json.loads(data.read_text())
        players = state.get('players', {})
        if len(players) != 1 or player not in players:
            sys.exit(f'Expected exactly one real player record for {player}, found {list(players)}.')
        expedition = players[player].get('expedition')
        if not expedition or expedition.get('claimed') or expedition.get('cave') != 0 or expedition.get('durationMinutes') != 120:
            sys.exit('The dispatched expedition was not stored as an unclaimed two hour first cave: ' + str(expedition))
        # Fixture-only: make the stored expedition look three hours old so the real client
        # reads "探索完成" and the server settles the full two hour reward without waiting.
        expedition['startedAt'] = int(time.time() * 1000) - 3 * 3600 * 1000
        data.write_text(json.dumps(state, ensure_ascii=False))

        start_backend()
        print('Phase 2: reload, claim the settled expedition, read the empty leaderboard...', flush=True)
        run_probe('claim', {'SNAKE_E2E_EXPECT_PLAYER': player, 'SNAKE_E2E_EXPECT_COINS': '60',
                            'SNAKE_E2E_EXPECT_XP': '5', 'SNAKE_E2E_EXPECT_FRAGMENTS': '1'})
        print('Phase 3: play and submit a real 60 second daily challenge, then reopen the populated board...', flush=True)
        daily = run_probe('daily', {'SNAKE_E2E_EXPECT_PLAYER': player})
        stop_backend()

        state = json.loads(data.read_text())
        settled = state['players'][player]
        score = re.search(r'score=(\d+)', daily)
        runs = state.get('runs', {})
        daily_runs = [run for run in runs.values() if run.get('mode') == 'daily' and run.get('completed')]
        if (settled.get('coins') != 95 or settled.get('experience') != 25 or settled.get('completedMatches') != 1 or
                settled.get('dailyMatches') != 1 or settled.get('caveFragments', [0, 0, 0])[0] != 1 or
                not settled.get('expedition', {}).get('claimed') or settled['expedition'].get('coins') != 60 or
                score is None or len(daily_runs) != 1 or daily_runs[0].get('score') != int(score.group(1))):
            sys.exit('Server storage did not keep the settled claim and daily run: ' + json.dumps(settled, ensure_ascii=False) + ' runs=' + json.dumps(daily_runs, ensure_ascii=False))
        print('PASS: default connected client login, cave dispatch, settled claim (+60 coins, +5 experience, +1 fragment), real daily challenge replay submission (score %s, +35 coins, +20 experience) and populated leaderboard all round-tripped through the real local server.' % score.group(1))
        print('Scope: one loopback run with a backdated fixture clock; Douyin devices, real login, production rewards and anti-cheat remain unverified.')
    finally:
        if os.environ.get('SNAKE_E2E_OUT'):
            shutil.copytree(shots, os.environ['SNAKE_E2E_OUT'], dirs_exist_ok=True)
        stop_backend()
        web.shutdown(); web.server_close(); thread.join(timeout=5)
