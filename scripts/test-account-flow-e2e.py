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
import urllib.error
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
        '                Debug.Log("SNAKE_E2E_LOGIN ok=" + reply.ok + " connected=" + api.Connected + " player=" + (api.Profile != null ? api.Profile.playerId : "") + " tutorial=" + (api.Profile != null && api.Profile.tutorialComplete) + " coins=" + (api.Profile != null ? api.Profile.coins : -1) + " experience=" + (api.Profile != null ? api.Profile.experience : -1) + " completed=" + (api.Profile != null ? api.Profile.completedMatches : -1) + " daily=" + (api.Profile != null ? api.Profile.dailyMatches : -1) + " quest=" + (api.Profile != null && api.Profile.dailyQuestClaimed) + " skin1=" + (api.Profile != null && api.Profile.ownedSkins != null && api.Profile.ownedSkins.Contains(1)) + " http=" + reply.httpStatus + " error=" + reply.error);\n'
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
        '                frontNotice = "请在已验证的每日挑战结果页分享";\n',
        '                { frontNotice = "请在已验证的每日挑战结果页分享"; Debug.Log("SNAKE_E2E_BOARD_SHARE notice=" + frontNotice); }\n', 'board share marker')
    code = replace_once(code,
        '                    state != null && state.phase == "ended") shareNotice = message ?? "";\n',
        '                    state != null && state.phase == "ended") { shareNotice = message ?? ""; Debug.Log("SNAKE_E2E_SHARE notice=" + shareNotice); }\n', 'share marker')
    code = replace_once(code,
        '                                string position = ranking.rank > 0 ? BoardPositionText(ranking.rank, ranking.total, ranking.gap) : "成绩已记录";\n',
        '                                Debug.Log("SNAKE_E2E_RANK ok=" + ranking.ok + " rank=" + ranking.rank + " total=" + ranking.total + " gap=" + ranking.gap + " rows=" + (ranking.rows != null ? ranking.rows.Count : -1) + " rules=" + ranking.rules + " date=" + ranking.date + " error=" + ranking.error);\n'
        '                                string position = ranking.rank > 0 ? BoardPositionText(ranking.rank, ranking.total, ranking.gap) : "成绩已记录";\n', 'ranking marker')
    code = replace_once(code,
        '                board = reply.ok && matches ? reply : null;\n',
        '                Debug.Log("SNAKE_E2E_BOARD ok=" + reply.ok + " rows=" + (reply.rows != null ? reply.rows.Count : -1) + " rank=" + reply.rank + " total=" + reply.total + " connected=" + api.Connected + " error=" + reply.error);\n'
        '                board = reply.ok && matches ? reply : null;\n'
        '                if (board != null && board.rows != null)\n'
        '                {\n'
        '                    string diagnosticSelfId = CurrentProfile != null ? CurrentProfile.playerId : "";\n'
        '                    int diagnosticSelfRank = 0;\n'
        '                    for (int i = 0; i < board.rows.Count; i++) if (IsSelfBoardRow(board.rows[i].playerId, diagnosticSelfId)) diagnosticSelfRank = board.rows[i].rank;\n'
        '                    Debug.Log("SNAKE_E2E_BOARD_SELF rows=" + board.rows.Count + " rank=" + board.rank + " selfRank=" + diagnosticSelfRank + " total=" + board.total + " gap=" + board.gap);\n'
        '                }\n', 'leaderboard marker')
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

    def api_request(route, method='GET', body=None, token=None):
        raw = None if body is None else json.dumps(body).encode()
        request = urllib.request.Request(f'http://127.0.0.1:{api_port}/api/v3/{route}', data=raw, method=method)
        if raw is not None: request.add_header('Content-Type', 'application/json')
        if token: request.add_header('Authorization', 'Bearer ' + token)
        try:
            with urllib.request.urlopen(request, timeout=15) as response:
                payload = json.loads(response.read().decode())
        except urllib.error.HTTPError as error:
            sys.exit(f'API {route} failed ({error.code}): ' + error.read().decode(errors='replace'))
        if not payload.get('ok'): sys.exit(f'API {route} rejected: ' + json.dumps(payload, ensure_ascii=False))
        return payload

    def add_rival(self_score, self_id):
        login = api_request('auth/dev', 'POST', {'deviceId': 'e2e-second-player'})
        token = login['session']; rival_id = login['profile']['playerId']
        start = api_request('challenge/start?rules=daily-4', 'POST', {}, token)
        core = root / 'test/v3/bin/Debug/net10.0/Snake.V3.Core.Tests.dll'
        if not core.is_file():
            subprocess.run(['dotnet', 'build', str(root / 'test/v3/Snake.V3.Core.Tests.csproj'), '--nologo', '--verbosity', 'quiet'],
                           check=True, timeout=180)
        recording = json.loads(subprocess.check_output(
            ['dotnet', str(core), 'replay', str(start['seed']), '0', start['rules']], text=True))
        wait_ms = start['serverTime'] + recording['ticks'] * 50 - 2000 + 400 - int(time.time() * 1000)
        if wait_ms > 0:
            print(f'  waiting {wait_ms / 1000:.0f}s for the rival replay to mature...', flush=True)
            time.sleep(wait_ms / 1000)
        submit = api_request('challenge/submit', 'POST', {
            'runId': start['runId'], 'token': start['token'], 'inputs': recording['inputs'],
            'score': recording['score'], 'actions': 10}, token)
        if not submit.get('verified'):
            sys.exit('Rival replay was not verified: ' + json.dumps(submit, ensure_ascii=False))
        board = api_request('challenge/leaderboard?rules=daily-4', token=token)
        rows = board.get('rows', [])
        if len(rows) != 2 or board.get('total') != 2 or rows[0].get('score') < rows[1].get('score'):
            sys.exit('Two player leaderboard was not ordered: ' + json.dumps(board, ensure_ascii=False))
        expected_a = 1 if self_score >= recording['score'] else 2
        by_id = {row.get('playerId'): row for row in rows}
        a_row, b_row = by_id.get(self_id), by_id.get(rival_id)
        if (not a_row or not b_row or a_row.get('rank') != expected_a or b_row.get('rank') != 3 - expected_a or
                a_row.get('score') != self_score or b_row.get('score') != recording['score'] or
                rows[0].get('playerId') != (self_id if expected_a == 1 else rival_id)):
            sys.exit('Two player leaderboard rows do not match both verified scores: ' + json.dumps(board, ensure_ascii=False))
        a_gap = 0 if expected_a == 1 else recording['score'] - self_score
        rival_board_rank = 3 - expected_a
        rival_board_gap = 0 if expected_a == 2 else self_score - recording['score']
        if board.get('rank') != rival_board_rank or board.get('gap') != rival_board_gap:
            sys.exit('Rival board rank or gap was wrong: ' + json.dumps(board, ensure_ascii=False))
        return {'id': rival_id, 'name': login['profile'].get('displayName', ''), 'score': recording['score'],
                'rank': expected_a, 'gap': a_gap}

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
        print('Phase 3: play and submit a real 60 second daily challenge and reopen the single-player board...', flush=True)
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
        self_score = int(score.group(1))

        print('Phase 4: add a second verified player through the server API and reopen the two-row board...', flush=True)
        start_backend()
        rival = add_rival(self_score, player)
        print(f"  second verified player {rival['id']} scored {rival['score']} -> our rank {rival['rank']}/2 gap {rival['gap']}", flush=True)
        run_probe('board', {'SNAKE_E2E_EXPECT_PLAYER': player, 'SNAKE_E2E_EXPECT_RANK': str(rival['rank']),
                            'SNAKE_E2E_EXPECT_ROWS': '2', 'SNAKE_E2E_EXPECT_TOTAL': '2',
                            'SNAKE_E2E_EXPECT_GAP': str(rival['gap'])})

        print('Phase 5: play a second real daily challenge for the daily quest and skin unlock...', flush=True)
        second = run_probe('daily2', {'SNAKE_E2E_EXPECT_PLAYER': player, 'SNAKE_E2E_EXPECT_COINS': '35',
                                      'SNAKE_E2E_EXPECT_XP': '20', 'SNAKE_E2E_EXPECT_QUEST_COINS': '40',
                                      'SNAKE_E2E_EXPECT_QUEST_XP': '20', 'SNAKE_E2E_EXPECT_SKIN': '1'})
        stop_backend()

        second_score = re.search(r'score=(\d+)', second)
        state = json.loads(data.read_text())
        settled = state['players'][player]
        rival_profile = state['players'].get(rival['id'], {})
        daily_runs = [run for run in state.get('runs', {}).values() if run.get('mode') == 'daily' and run.get('completed')]
        if (len(state.get('players', {})) != 2 or rival_profile.get('coins') != 35 or rival_profile.get('experience') != 20 or
                rival_profile.get('completedMatches') != 1 or len(daily_runs) != 3 or
                sorted(run.get('score') for run in daily_runs) != sorted([self_score, rival['score'], int(second_score.group(1))]) or
                settled.get('coins') != 170 or settled.get('experience') != 65 or settled.get('completedMatches') != 2 or
                settled.get('dailyMatches') != 2 or not settled.get('dailyQuestClaimed') or 1 not in settled.get('ownedSkins', [])):
            sys.exit('Server storage did not keep the second daily match quest and skin: ' + json.dumps(
                {'players': state.get('players'), 'runs': daily_runs}, ensure_ascii=False))
        print('Phase 6: restart the server and reopen the saved account and board...', flush=True)
        start_backend()
        run_probe('board', {'SNAKE_E2E_EXPECT_PLAYER': player, 'SNAKE_E2E_EXPECT_RANK': str(rival['rank']),
                            'SNAKE_E2E_EXPECT_ROWS': '2', 'SNAKE_E2E_EXPECT_TOTAL': '2',
                            'SNAKE_E2E_EXPECT_GAP': str(rival['gap']),
                            'SNAKE_E2E_EXPECT_SAVED_COINS': '170', 'SNAKE_E2E_EXPECT_SAVED_XP': '65',
                            'SNAKE_E2E_EXPECT_SAVED_COMPLETED': '2', 'SNAKE_E2E_EXPECT_SAVED_DAILY': '2',
                            'SNAKE_E2E_HOME_SHOT': 'e2e-home-restarted.png'})
        stop_backend()
        print('PASS: default connected client login, cave dispatch, settled claim (+60 coins, +5 experience, +1 fragment), real daily challenge replay submission (score %s, +35 coins, +20 experience), two verified players ranked on one real board with the current player row highlighted (rank %s/2), a second real daily challenge granting the daily quest (+40 coins, +20 experience) plus skin unlock (totals %s coins, %s experience), tapping 挑战好友 showing 当前平台暂不支持分享 inside the result details and the board sharing guidance on the WebGL build, plus the restarted server restoring the saved account and two-row board.' % (self_score, rival['rank'], settled['coins'], settled['experience']))
        print('Scope: one loopback run with a backdated fixture clock; the second player is submitted through the real API with a generated replay rather than a second browser play; Douyin devices, real login, production rewards and anti-cheat remain unverified.')
    finally:
        if os.environ.get('SNAKE_E2E_OUT'):
            shutil.copytree(shots, os.environ['SNAKE_E2E_OUT'], dirs_exist_ok=True)
        stop_backend()
        web.shutdown(); web.server_close(); thread.join(timeout=5)
