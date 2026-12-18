#!/usr/bin/env python3
"""Exercise real WebGL touch controls without a visible window or audio.

Temporary instrumentation reports actual simulation inputs and pause changes;
protection is extended only in the disposable build to keep the test running.
This does not replace device, Douyin or multitouch hardware validation.
Set SNAKE_TOUCH_VIEWPORT_WIDTH and SNAKE_TOUCH_VIEWPORT_HEIGHT to test another
viewport; coordinates are mapped to the centered UI and physical corners are
also tested when the viewport differs from the 540 x 960 reference.
Set SNAKE_TOUCH_SKIN_CHECK=1 to exercise selecting a skin and returning home.
Set SNAKE_TOUCH_REFERENCE=1 to stage local reference art for this disposable
diagnostic build and exercise the first reference character, if available.
Set SNAKE_TOUCH_REFERENCE_3D=1 alongside it to enable the 3D preview
Set SNAKE_TOUCH_REFERENCE_RADDY=1, SNAKE_TOUCH_REFERENCE_OREN=1 or
SNAKE_TOUCH_REFERENCE_PINKI=1, SNAKE_TOUCH_REFERENCE_GRAY=1 or
SNAKE_TOUCH_REFERENCE_SIMON=1 or SNAKE_TOUCH_REFERENCE_CLUKR=1 alongside them
to inspect that character
in this disposable build.
Add SNAKE_TOUCH_SKIN_ID=25 and SNAKE_TOUCH_SKIN_PERSIST_CHECK=1 to check
that the jade offline cosmetic remains selected after a page reload.
Set SNAKE_TOUCH_CONNECTED_TRIAL=1 to exercise a synthetic connected account's
temporary strength-practice skin trial; no account or network service is used.
Set SNAKE_TOUCH_BOOST_RESERVE_SCREENSHOT to inspect a controlled real bite and reserve HUD.
Set SNAKE_TOUCH_FRUIT_SCREENSHOT to capture a real pickup in a controlled scene.
Set SNAKE_TOUCH_FRUIT_MULTIPLE=1 with that option to exercise a same-step burst.
Set SNAKE_TOUCH_LEVEL_SPARKS=1 with both options to trigger a real level-up.
Set SNAKE_TOUCH_FIRST_BITE_DISTANT=1 with SNAKE_TOUCH_FIRST_BITE_SCREENSHOT to
check an eligible weak-body guide more than ten world units away.
Set SNAKE_TOUCH_FIRST_BITE_SCREENSHOT to capture an eligible weak-body guide
in a controlled scene with protection removed and other opponents disabled.
Set SNAKE_TOUCH_TOPBAR_PRIORITY=1 alongside it to place the target's head
under the top bar and check that the bar background fades.
Set SNAKE_TOUCH_NAMEPLATE_CHECK=1 and SNAKE_TOUCH_NAMEPLATE_SCREENSHOT to
check a disposable scene with opponent artwork moved over the natural label.
Set SNAKE_TOUCH_POWER_SCREENSHOT to capture a forced display-only combination
of an active loop buff and a visible energy pickup.
Set SNAKE_TOUCH_TIMER_SCREENSHOT to inspect a display-only five-second timer.
Set SNAKE_TOUCH_COACHING_SCREENSHOT to capture an artificially ended no-bite
practice result; this fixture does not represent a natural defeat.
Set SNAKE_TOUCH_LOCAL_BEST_SCREENSHOT to inspect a simulated local best result.
Set SNAKE_TOUCH_GROWTH_INVALID=1 with local growth/coaching screenshot to test invalid stored XP.
Set SNAKE_TOUCH_MULTI_OPENING=1 with SNAKE_GROWTH_CAPTURE_DIR or
SNAKE_TOUCH_LOCAL_BEST_SCREENSHOT to check the corresponding isolated scene.
Set SNAKE_TOUCH_LONG_CURVE=1 with SNAKE_GROWTH_CAPTURE_DIR and jade skin
selection to inspect an artificial curved body and artificial marker positions.
Set SNAKE_TOUCH_BOUNDARY_SCREENSHOT to capture a fixed position near the rail.
Set SNAKE_TOUCH_STRENGTH_GLOW_DIR for a frozen, artificial defense comparison.
Set SNAKE_TOUCH_HEAD_LOSS_SCREENSHOT to inspect an actual controlled head loss.
Set SNAKE_TOUCH_RETRY_WAIT=1 alongside it to test waiting after the retry button.
Set SNAKE_TOUCH_SHARE_LAYOUT=1 alongside it to inspect synthetic share feedback.
Set SNAKE_TOUCH_RESULT_WON=1 alongside it to inspect the won result layout
(sparkles plus the win title) even though the fixture itself loses the match.
Set SNAKE_TOUCH_HEAD_THREAT_SCREENSHOT to inspect a real head-threat warning
in a stationary, artificially arranged scene.
Set SNAKE_TOUCH_STREAK_SCREENSHOT to run fixed scripted controls and capture
the actual two-bite cue; this is not a human touch or phone test. Set
SNAKE_TOUCH_BITE_GUARD=1 alongside it to exercise the offline v17 guard.
Set SNAKE_TOUCH_GUARD_CONSUME_SCREENSHOT for a controlled two-attacker hit.
Set SNAKE_TOUCH_MUSIC_DUCK=1 alongside it to inspect real damage ducking.
Set SNAKE_TOUCH_OFFLINE_HOME_SCREENSHOT to inspect offline account messaging.
Set SNAKE_TOUCH_OFFLINE_MORE_SCREENSHOT to inspect offline practice and ranking.
Set SNAKE_TOUCH_GUARD_COMPARISON_SCREENSHOT or SNAKE_TOUCH_BOOST_COMPARISON_SCREENSHOT
to exercise both corresponding comparison choices.
Set SNAKE_TOUCH_STYLE_AUDIT=1 to check label style reuse during IMGUI drawing.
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

comparison_capture = os.environ.get('SNAKE_TOUCH_GUARD_COMPARISON_SCREENSHOT') or os.environ.get('SNAKE_TOUCH_BOOST_COMPARISON_SCREENSHOT')
root = Path(__file__).resolve().parent.parent
editor = Path(os.environ.get('UNITY_EDITOR', '/Applications/Unity/Hub/Editor/6000.0.85f2/Unity.app/Contents/MacOS/Unity'))
chrome = Path(os.environ.get('SNAKE_CHROME', '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome'))
if not editor.is_file() or not chrome.is_file():
    sys.exit('Unity Editor or Chrome not found; set UNITY_EDITOR and SNAKE_CHROME.')
if os.environ.get('SNAKE_TOUCH_CONNECTED_TRIAL') == '1' and os.environ.get('SNAKE_TOUCH_SKIN_CHECK') == '1':
    sys.exit('Connected trial and offline skin fixtures must be run separately.')
if os.environ.get('SNAKE_TOUCH_RETRY_WAIT') == '1' and not os.environ.get('SNAKE_TOUCH_HEAD_LOSS_SCREENSHOT'):
    sys.exit('SNAKE_TOUCH_RETRY_WAIT requires the controlled head-loss fixture.')
if os.environ.get('SNAKE_TOUCH_SHARE_LAYOUT') == '1' and not os.environ.get('SNAKE_TOUCH_HEAD_LOSS_SCREENSHOT'):
    sys.exit('SNAKE_TOUCH_SHARE_LAYOUT requires the controlled head-loss fixture.')
if os.environ.get('SNAKE_TOUCH_RESULT_WON') == '1' and not os.environ.get('SNAKE_TOUCH_HEAD_LOSS_SCREENSHOT'):
    sys.exit('SNAKE_TOUCH_RESULT_WON requires the controlled head-loss fixture.')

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

def inject_once(code, before, after):
    if code.count(before) != 1:
        sys.exit('Input diagnostic hook changed; inspect and update the fixture: ' + repr(before[:120]))
    return code.replace(before, after, 1)

with tempfile.TemporaryDirectory(prefix='snake-touch-webgl-') as directory:
    temp = Path(directory)
    project = temp / 'project'; project.mkdir()
    for name in ('Assets', 'Packages', 'ProjectSettings'):
        shutil.copytree(root / 'unity' / name, project / name,
                        ignore=shutil.ignore_patterns('ByteGame', 'ByteGame.meta', 'ReferenceSkins', 'ReferenceSkins.meta', '.DS_Store'))
    if os.environ.get('SNAKE_TOUCH_REFERENCE') == '1':
        source = root / 'unity/Assets/Editor/ReferenceSkins'
        if not (source / 'wenda.png').is_file():
            sys.exit('Local reference art is unavailable for the disposable diagnostic.')
        shutil.copytree(source, project / 'Assets/Editor/ReferenceSkins')
    # Optional disposable camera study; never changes the checked-in player.
    if os.environ.get('SNAKE_TOUCH_CAMERA_PITCH'):
        try: pitch = float(os.environ['SNAKE_TOUCH_CAMERA_PITCH'])
        except ValueError: sys.exit('Camera study pitch must be numeric.')
        if not 35 <= pitch <= 70: sys.exit('Camera study pitch must be between 35 and 70 degrees.')
        renderer_file = project / 'Assets/Snake/ArenaRenderer.cs'
        renderer_file.write_text(inject_once(renderer_file.read_text(), 'CameraPitch = 35f', f'CameraPitch = {pitch:.2f}f'))
        face_file = project / 'Assets/Snake/ReferenceWenda3D.cs'
        face_file.write_text(inject_once(face_file.read_text(), 'float tilt = 35f * Mathf.Deg2Rad', f'float tilt = {pitch:.2f}f * Mathf.Deg2Rad'))
    config_path = project / 'Assets/Resources/GameConfig.json'
    config = json.loads(config_path.read_text())
    config.update(serverUrl='', apiUrl='', allowDevLogin=False, allowReferenceSkinPreview=False,
                  experimentalFixedPve=True, experimentalStrengthPve=True, experimentalFixedPveServer=False, experimentalStrengthPveServer=False, experimentalComparison=False)
    if os.environ.get('SNAKE_TOUCH_REFERENCE') == '1':
        config['allowReferenceSkinPreview'] = True
    if os.environ.get('SNAKE_TOUCH_LEVEL_SPARKS') == '1' and (not os.environ.get('SNAKE_TOUCH_FRUIT_SCREENSHOT') or os.environ.get('SNAKE_TOUCH_FRUIT_MULTIPLE') != '1'):
        sys.exit('Level sparkle fixture requires multi-fruit screenshot.')
    if os.environ.get('SNAKE_TOUCH_BOUNDARY_SCREENSHOT') and os.environ.get('SNAKE_GROWTH_CAPTURE_DIR'):
        sys.exit('Choose either boundary or growth fixture.')
    if os.environ.get('SNAKE_TOUCH_LONG_CURVE') == '1' and not os.environ.get('SNAKE_GROWTH_CAPTURE_DIR'):
        sys.exit('Long curve fixture requires SNAKE_GROWTH_CAPTURE_DIR.')
    if os.environ.get('SNAKE_TOUCH_LONG_CURVE') == '1' and (os.environ.get('SNAKE_TOUCH_SKIN_CHECK') != '1' or os.environ.get('SNAKE_TOUCH_SKIN_ID') != '25' or os.environ.get('SNAKE_TOUCH_NAMEPLATE_CHECK') == '1'):
        sys.exit('Long curve fixture requires jade wardrobe selection and cannot combine with the nameplate fixture.')
    if os.environ.get('SNAKE_TOUCH_REFERENCE') == '1' and (os.environ.get('SNAKE_TOUCH_SKIN_CHECK') == '1' or os.environ.get('SNAKE_TOUCH_LONG_CURVE') == '1'):
        sys.exit('Reference diagnostic uses its default local reference selection.')
    if os.environ.get('SNAKE_TOUCH_REFERENCE_3D') == '1' and os.environ.get('SNAKE_TOUCH_REFERENCE') != '1':
        sys.exit('3D reference prototype requires the reference diagnostic.')
    if os.environ.get('SNAKE_TOUCH_REFERENCE_3D') == '1':
        config['experimentalReference3D'] = True
        shutil.copy2(root / 'scripts/ReferenceMeshLifecycleProbe.cs', project / 'Assets/Snake/ReferenceMeshLifecycleProbe.cs')
    if os.environ.get('SNAKE_TOUCH_GROWTH_BEST_EXISTING') == '1' and os.environ.get('SNAKE_TOUCH_GROWTH_BEST') != '1':
        sys.exit('Existing growth best fixture requires SNAKE_TOUCH_GROWTH_BEST=1.')
    if os.environ.get('SNAKE_TOUCH_GROWTH_HOME_SCREENSHOT'):
        config.update(experimentalMultiOpening=True, experimentalLocalGrowth=True, experimentalProtectedBite=True)
    if os.environ.get('SNAKE_TOUCH_GROWTH_BEST') == '1':
        if not os.environ.get('SNAKE_TOUCH_LOCAL_BEST_SCREENSHOT') or os.environ.get('SNAKE_TOUCH_MULTI_OPENING') == '1' or os.environ.get('SNAKE_TOUCH_LOCAL_GROWTH') == '1':
            sys.exit('Growth best fixture requires local-best capture and its own combined settings.')
        config.update(experimentalMultiOpening=True, experimentalLocalGrowth=True, experimentalProtectedBite=True)
    if os.environ.get('SNAKE_TOUCH_MULTI_OPENING') == '1':
        if not (os.environ.get('SNAKE_GROWTH_CAPTURE_DIR') or os.environ.get('SNAKE_TOUCH_LOCAL_BEST_SCREENSHOT')) or os.environ.get('SNAKE_TOUCH_LOCAL_GROWTH') == '1':
            sys.exit('Multi-opening fixture requires growth or local-best capture and cannot combine with local growth.')
        config['experimentalMultiOpening'] = True
    if os.environ.get('SNAKE_TOUCH_LOCAL_GROWTH') == '1':
        if not os.environ.get('SNAKE_TOUCH_COACHING_SCREENSHOT'):
            sys.exit('Local growth layout fixture requires SNAKE_TOUCH_COACHING_SCREENSHOT.')
        config['experimentalLocalGrowth'] = True
    if os.environ.get('SNAKE_TOUCH_GROWTH_INVALID') == '1':
        if os.environ.get('SNAKE_TOUCH_LOCAL_GROWTH') != '1' or os.environ.get('SNAKE_TOUCH_GROWTH_READ_FAILURE') == '1':
            sys.exit('Invalid growth fixture requires local growth and cannot combine with read failure.')
    if os.environ.get('SNAKE_TOUCH_GROWTH_READ_FAILURE') == '1':
        if os.environ.get('SNAKE_TOUCH_LOCAL_GROWTH') != '1':
            sys.exit('Growth read failure fixture requires SNAKE_TOUCH_LOCAL_GROWTH=1.')
        front = project / 'Assets/Snake/SnakeGameFront.cs'
        source = front.read_text()
        source = inject_once(source, 'private Func<string, int, int> localGrowthRead = PlayerPrefs.GetInt;',
                             'private Func<string, int, int> localGrowthRead = (key, fallback) => throw new Exception("injected growth read failure");')
        front.write_text(source)
    if os.environ.get('SNAKE_TOUCH_BITE_GUARD') == '1' or os.environ.get('SNAKE_TOUCH_GUARD_CONSUME_SCREENSHOT'):
        config['experimentalBiteGuard'] = True
    if os.environ.get('SNAKE_TOUCH_FIRST_BITE_SCREENSHOT'):
        config.update(experimentalFixedPve=False, experimentalStrengthPve=False)
    if os.environ.get('SNAKE_TOUCH_GUARD_COMPARISON_SCREENSHOT'):
        config.update(experimentalFixedPve=False, experimentalStrengthPve=False, experimentalGuardComparison=True)
    if os.environ.get('SNAKE_TOUCH_BOOST_COMPARISON_SCREENSHOT'):
        config.update(experimentalFixedPve=False, experimentalStrengthPve=False, experimentalBoostReserve=True, experimentalBoostComparison=True)
    if os.environ.get('SNAKE_TOUCH_BOOST_RESERVE_SCREENSHOT'):
        config.update(experimentalFixedPve=False, experimentalStrengthPve=False, experimentalBoostReserve=True)
    if os.environ.get('SNAKE_TOUCH_CONNECTED_TRIAL') == '1' or os.environ.get('SNAKE_TOUCH_ACCOUNT_SCREENSHOTS'):
        config.update(experimentalFixedPve=False, experimentalStrengthPve=False, apiUrl='https://example.invalid')
        api_path = project / 'Assets/Snake/GameApiClient.cs'
        api = api_path.read_text()
        before = '        public bool Connected => Profile != null && !string.IsNullOrEmpty(session) && reachable;'
        after = before + '''
        // Isolated fixture only: no platform login or network calls.
        internal void DiagnosticConnectedTrial()
        { Profile = new PlayerProgress { playerId = "diagnostic-account" }; session = "diagnostic"; reachable = true; }
'''
        api_path.write_text(inject_once(api, before, after))
    config_path.write_text(json.dumps(config, ensure_ascii=False, indent=2) + '\n')
    if os.environ.get('SNAKE_TOUCH_NAMEPLATE_CHECK') == '1':
        core_path = project / 'Assets/Snake/Core/Arena.cs'
        core = core_path.read_text()
        before = '        public bool TryPlacePlayer(string id, Point anchor, out Point topLeft) => Place(id, anchor, true, out topLeft);'
        after = '''        // Fixture control: same current hard geometry without the new soft avoidance.
        public bool DiagnosticPlaceWithoutSoft(Point anchor, out Point topLeft)
        {
            var copy = new NameplateLayout();
            copy.tick = tick;
            copy.anchors.AddRange(anchors); copy.reserved.AddRange(reserved); copy.placed.AddRange(placed);
            return copy.TryPlace(null, anchor, out topLeft);
        }
''' + before
        core_path.write_text(inject_once(core, before, after))
    if os.environ.get('SNAKE_TOUCH_MUSIC_DUCK') == '1':
        if not os.environ.get('SNAKE_TOUCH_GUARD_CONSUME_SCREENSHOT'):
            sys.exit('SNAKE_TOUCH_MUSIC_DUCK requires SNAKE_TOUCH_GUARD_CONSUME_SCREENSHOT')
        feedback_path = project / 'Assets/Snake/ArenaFeedback.cs'
        feedback = feedback_path.read_text()
        before = '        private readonly MusicDucking musicDucking = new MusicDucking();'
        feedback = inject_once(feedback, before, before + '\n        internal float DiagnosticDucking => musicDucking.Gain;')
        feedback_path.write_text(feedback)
    if os.environ.get('SNAKE_TOUCH_OFFLINE_HOME_SCREENSHOT') or os.environ.get('SNAKE_TOUCH_OFFLINE_MORE_SCREENSHOT'):
        home_path = project / 'Assets/Snake/HomeScreen.cs'
        home = home_path.read_text()
        before = '            if (reconnect.gameObject.activeSelf != showReconnect) reconnect.gameObject.SetActive(showReconnect);'
        after = before + '\n            if (!accountServiceAvailable) Debug.Log("SNAKE_TOUCH_OFFLINE_HOME " + level.text + " | " + coins.text + " | " + caveTileSubtitle.text + " | " + caveText.text + " | reconnect=" + reconnect.gameObject.activeSelf);'
        home_path.write_text(inject_once(home, before, after))
        front_path = project / 'Assets/Snake/SnakeGameFront.cs'
        front = front_path.read_text()
        before = '                Label(new Rect(150, 650, 780, 170), offline, 35, Color.white, TextAnchor.MiddleCenter, true);'
        after = '                if (!AccountServiceAvailable && Event.current.type == EventType.Repaint) Debug.Log("SNAKE_TOUCH_OFFLINE_CAVES " + offline.Replace("\\n", " | "));\n' + before
        front_path.write_text(inject_once(front, before, after))
    if os.environ.get('SNAKE_TOUCH_OFFLINE_MORE_SCREENSHOT') or os.environ.get('SNAKE_TOUCH_BOARD_SCREENSHOT'):
        front_path = project / 'Assets/Snake/SnakeGameFront.cs'
        front = front_path.read_text()
        before = '            if (Button(new Rect(130, 570, 820, 140), dailyLabel, new Color(.20f, .38f, .69f))) RequestDaily();'
        after = '            if (!api.Connected && Event.current.type == EventType.Repaint) Debug.Log("SNAKE_TOUCH_OFFLINE_MORE " + dailyLabel);\n' + before
        front = inject_once(front, before, after)
        before = '            Panel(new Rect(80, 315, 920, board == null ? 620 : 250 + shownRows * 102), new Color(.025f, .08f, .14f, .94f));'
        after = '            if (!AccountServiceAvailable && Event.current.type == EventType.Repaint) Debug.Log("SNAKE_TOUCH_OFFLINE_BOARD " + frontNotice);\n' + before
        front = inject_once(front, before, after)
        before = '            if (!api.Connected || ReadPending() == null) { BeginDaily(null); resultNote = PendingStorageNotice(); return; }'
        after = '            if (!api.Connected || ReadPending() == null) { BeginDaily(null); resultNote = PendingStorageNotice(); Debug.Log("SNAKE_TOUCH_OFFLINE_DAILY practice=" + (daily != null && activeRun == null) + " | " + resultNote); return; }'
        front_path.write_text(inject_once(front, before, after))
    if os.environ.get('SNAKE_TOUCH_CAVES_STATE_SCREENSHOTS'):
        # The connected cave page has two layouts that have never been rendered: a dispatched
        # expedition and the cave list. Visit 1 keeps the offline card, visit 2 pretends a
        # 240 minute expedition started an hour ago and visit 3 clears it, so one build can
        # capture all three states through the real drawing code.
        front_path = project / 'Assets/Snake/SnakeGameFront.cs'
        front = front_path.read_text()
        before = '        private readonly PlayerProgress practiceProfile = new PlayerProgress();\n'
        front = inject_once(front, before, before + '        [NonSerialized] private int diagnosticCaveVisits;\n')
        before = '            OpenPage("caves");\n'
        front = inject_once(front, before, '            OpenPage("caves"); ++diagnosticCaveVisits;\n')
        before = '            PlayerProgress p = api.Profile ?? practiceProfile;\n'
        after = before + '''            int caveFixture = diagnosticCaveVisits >= 2 ? (diagnosticCaveVisits == 2 ? 1 : 2) : 0;
            if (caveFixture == 1) practiceProfile.expedition = new ExpeditionState { cave = 1, durationMinutes = 240, bonusPercent = 10, startedAt = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - 3600000L };
            else if (caveFixture == 2) practiceProfile.expedition = null;
            if (caveFixture != 0) p = practiceProfile;
            // The album is only reachable from the connected cave page, so it also needs
            // fragments to show the unlocked and locked chapters side by side.
            if (caveFixture != 0) practiceProfile.caveFragments = new[] { 3, 1, 0 };
'''
        front = inject_once(front, before, after)
        front = inject_once(front, '            ExpeditionState expedition = p.expedition;\n            if (!api.Connected)\n            {', '            ExpeditionState expedition = p.expedition;\n            if (!api.Connected && caveFixture == 0)\n            {')
        front = inject_once(front, '            if (!caveSync.Ready)\n            {', '            if (!caveSync.Ready && caveFixture == 0)\n            {')
        front_path.write_text(front)
    if os.environ.get('SNAKE_TOUCH_BOARD_ROWS') or os.environ.get('SNAKE_TOUCH_BOARD_ROWS_SCREENSHOT'):
        # Synthetic ranking rows: the real table only exists for a connected account, so the
        # layout has never been rendered. Names are worst case on purpose (long Chinese name,
        # ASCII handle) to show whether the row still keeps three readable columns.
        front_path = project / 'Assets/Snake/SnakeGameFront.cs'
        front = front_path.read_text()
        before = '            int generation = ++boardGeneration;\n'
        rows = [('蛇皮走位', 4210), ('青山不改', 4188), ('铃兰', 4102), ('打不过就绕后', 3990),
                ('阿岚', 3955), ('SNAKE_PRO_99', 3801), ('老张的蛇', 3764), ('背刺之王不服就干一整天绝不后退', 3702)]
        adds = ''.join('\n                new LeaderboardRow { rank = %d, name = "%s", score = %d },' % (i + 1, name, score)
                       for i, (name, score) in enumerate(rows))
        # The gate visits the ranking twice: once for the offline explanation and once for the
        # populated table, so the synthetic board only replaces the second visit.
        after = before + '''            if (++diagnosticBoardOpens >= 2)
            {
                board = new ApiReply { ok = true, date = "2026-12-11", rules = DailyMatch.RulesVersion, rank = 3, total = 128, gap = 108 };
                board.rows = new System.Collections.Generic.List<LeaderboardRow> {''' + adds + '''
                };
                return;
            }
'''
        front = inject_once(front, before, after)
        before = '        private void OpenBoard()\n        {'
        front = inject_once(front, before, '        [NonSerialized] private int diagnosticBoardOpens;\n' + before)
        front_path.write_text(front)
    if os.environ.get('SNAKE_TOUCH_ACCOUNT_SCREENSHOTS'):
        # Connected-account front states: the gate otherwise only photographs the offline
        # fallback, while connected players get the account homepage (growth strip and
        # unlock progress line) and the real cave expedition page. The profile is seeded by
        # the fixture (no login or network), but every label still comes from the production
        # drawing code. Visit 1 of home is a fresh account; after opening caves it has a
        # finished expedition waiting to be claimed.
        front_path = project / 'Assets/Snake/SnakeGameFront.cs'
        front = front_path.read_text()
        before = '        private readonly PlayerProgress practiceProfile = new PlayerProgress();\n'
        front = inject_once(front, before, before + '        [NonSerialized] private int diagnosticAccountVisits;\n')
        before = '        private void OpenCaves()\n        {\n            caveSync.Invalidate();\n'
        front = inject_once(front, before, '        private void OpenCaves()\n        {\n            ++diagnosticAccountVisits;\n            caveSync.Invalidate();\n')
        before = '        private void PumpCaveSync()\n        {\n'
        front = inject_once(front, before, before + '            if (diagnosticAccountVisits >= 0) return; // fixture: no bootstrap network round trip\n')
        before = '            PlayerProgress p = api.Profile ?? practiceProfile;\n'
        front = inject_once(front, before, before + '''            if (p != practiceProfile)
            {
                p.expedition = new ExpeditionState { id = "fixture-expedition", cave = 1, durationMinutes = 240, bonusPercent = 10, startedAt = api.EstimatedServerTime - 14700000L, claimed = false };
                p.dailyExpeditionXp = 0;
                p.caveFragments = new[] { 3, 1, 0 };
            }
''')
        before = '            if (!caveSync.Ready)\n            {'
        front = inject_once(front, before, '            if (!caveSync.Ready && diagnosticAccountVisits < 0)\n            {')
        before = '        private void ConnectProfile()\n        {\n            if (connecting) return;\n'
        front = inject_once(front, before, before + '''            // Fixture: skip login, but keep the background/avatar setup a real start does.
            caveBackground = Resources.Load<Texture2D>("HomeGarden");
            if (caveBackground == null) caveBackground = Resources.Load<Texture2D>("MysticCave");
            if (homeAvatar == null) homeAvatar = gameObject.AddComponent<HomeAvatar>();
            previewSkin = EffectiveSkin;
            arenaRenderer.SelectedSkin = previewSkin;
            return;
''')
        front_path.write_text(front)
    if os.environ.get('SNAKE_TOUCH_ACCOUNT_SCREENSHOTS'):
        app_path = project / 'Assets/Snake/SnakeGameApp.cs'
        code = app_path.read_text()
        before = '            api = gameObject.AddComponent<GameApiClient>();\n            api.PlatformVisibilityChanged += OnPlatformVisibilityChanged;\n            LoadConfiguration();'
        code = inject_once(code, before, before + '\n            api.DiagnosticConnectedTrial(); // fixture: connected account without a platform login')
        before = '                    homeScreen.SetPage(frontPage == "skins", resultVisible);\n'
        code = inject_once(code, before, before + '''                    if (frontPage == "home" && diagnosticAccountVisits >= 0)
                    {
                        PlayerProgress fixtureHome = CurrentProfile;
                        bool diagnosticAfterCaves = diagnosticAccountVisits > 0;
                        fixtureHome.experience = diagnosticAfterCaves ? 3420 : 2180;
                        fixtureHome.coins = 1280;
                        fixtureHome.ownedSkins = new List<int> { 0 };
                        fixtureHome.completedMatches = diagnosticAfterCaves ? 2 : 1;
                        fixtureHome.tutorialComplete = diagnosticAfterCaves;
                        fixtureHome.caveFragments = new[] { 3, 1, 0 };
                        fixtureHome.dailyExpeditionXp = 0;
                        fixtureHome.expedition = diagnosticAfterCaves ? new ExpeditionState { id = "fixture-expedition", cave = 1, durationMinutes = 240, bonusPercent = 10, startedAt = api.EstimatedServerTime - 14700000L, claimed = false } : null;
                    }
''')
        app_path.write_text(code)
    if comparison_capture:
        front_path = project / 'Assets/Snake/SnakeGameFront.cs'
        front = front_path.read_text()
        before = '            guardComparisonVariant = variant;\n            BeginDefaultStrengthPractice();'
        after = before + '\n            Debug.Log("SNAKE_TOUCH_GUARD_CHOICE " + variant + " " + guardComparisonSeed + " " + firstRun + " " + fixedPve.RulesVersion + " " + fixedPve.Fighters[0].motion.X + " " + fixedPve.Fruit[0].position.x);'
        front = inject_once(front, before, after)
        before = '        private void DrawGuardComparison()\n        {'
        after = before + '\n            if (Event.current.type == EventType.Repaint && !string.IsNullOrEmpty(guardComparisonResults[0])) Debug.Log("SNAKE_TOUCH_GUARD_SUMMARY " + guardComparisonResults[0] + " | " + guardComparisonResults[1]);'
        front_path.write_text(inject_once(front, before, after))
    app_path = project / 'Assets/Snake/SnakeGameApp.cs'
    code = app_path.read_text()
    if os.environ.get('SNAKE_TOUCH_BOOST_RESERVE_SCREENSHOT'):
        before = '        [NonSerialized] private bool initializedInDomain;'
        code = inject_once(code, before, '        private float diagnosticReserveFreezeUntil; private bool diagnosticReserveLogged;\n' + before)
        before = '            if (fixedPve == null || !inGame || SimulationSuspended || WaitingForInitialControl) return;'
        code = inject_once(code, before, before + '\n            if (Time.realtimeSinceStartup < diagnosticReserveFreezeUntil) return;')
        before = '                    Label(new Rect(88, 173, 580, 40), freeBoost, 31, new Color(.64f, .94f, .86f), TextAnchor.MiddleLeft, true);'
        code = inject_once(code, before, before + '\n                    if (Event.current.type == EventType.Repaint && fixedPve.LocalBoostReserve && fixedPve.BoostReserveBanked == 20) Debug.Log("SNAKE_TOUCH_BOOST_RESERVE_HUD " + freeBoost);')
    if os.environ.get('SNAKE_TOUCH_GROWTH_INVALID') == '1':
        before = '            if (run == null && api.Config.LocalGrowthPreview) { LoadLocalGrowthOnce(); firstRun = !localGrowthTutorialComplete || (api.Config.ProtectedBitePreview && protectedFirstReplayArmed); }'
        code = inject_once(code, before, '            PlayerPrefs.SetInt("snake.v034.localGrowthXp", 2500); // diagnostic invalid stored value\n' + before)
    if os.environ.get('SNAKE_TOUCH_HEAD_THREAT_SCREENSHOT'):
        before = '            var profile = run != null && !strengthRun && !localStrengthRun ? run.startConfig.MatchProfile() : practiceProfile;'
        code = inject_once(code, before, '            firstRun = false; // disposable head-threat fixture\n' + before)
        before = '            if (fixedPve == null || !inGame || SimulationSuspended || WaitingForInitialControl) return;'
        code = inject_once(code, before, before + '\n            if (state != null && state.phase == "running") return; // controlled stationary scene')
        before = '            if (strengthHeadWarning)\n'
        after = '''            if (strengthHeadWarning && Event.current.type == EventType.Repaint)
            {
                var arrow = (LineRenderer)typeof(ArenaRenderer).GetField("dangerArrow", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(arenaRenderer);
                Debug.Log("SNAKE_TOUCH_REAL_HEAD_THREAT " + state.strengthHeadThreat + " arrow=" + arrow.enabled);
            }
''' + before
        code = inject_once(code, before, after)
    if os.environ.get('SNAKE_TOUCH_LONG_CURVE') == '1':
        before = '        [NonSerialized] private bool initializedInDomain;'
        code = inject_once(code, before, '        private bool diagnosticLongCurveLogged;\n' + before)
        before = '            if (arenaRenderer.Visible) arenaRenderer.Draw(state, wardrobePreview ? "demo-0" : playerId);'
        after = '''            if (arenaRenderer.Visible)
            {
                bool diagnosticCurve = false;
                if (fixedPve != null && fixedPve.Tick >= 40 && fixedPve.Tick < 200 && state != null && !wardrobePreview)
                {
                    var player = state.snakes.Find(s => s.id == playerId && s.alive);
                    if (player != null && player.segments.Count >= 51)
                    {
                        Point head = player.segments[0]; player.angle = Mathf.PI;
                        for (int i = 0; i < player.segments.Count; i++)
                        {
                            float angle = i * .08f;
                            player.segments[i] = new Point(head.x + 6f * Mathf.Sin(angle), head.y + 6f * (1f - Mathf.Cos(angle)));
                            if (i < player.strengthWeakSegments.Count) player.strengthWeakSegments[i] = i == 12;
                            if (i < player.strengthThreatSegments.Count) player.strengthThreatSegments[i] = i == 30;
                        }
                        foreach (var other in state.snakes) if (other.id != playerId) other.alive = false;
                        diagnosticCurve = true;
                    }
                }
                arenaRenderer.Draw(state, wardrobePreview ? "demo-0" : playerId);
                if (diagnosticCurve && !diagnosticLongCurveLogged)
                { diagnosticLongCurveLogged = true; Debug.Log("SNAKE_TOUCH_LONG_CURVE_DRAWN"); }
            }'''
        code = inject_once(code, before, after)
    if os.environ.get('SNAKE_TOUCH_FIRST_BITE_DISTANT') == '1' and not os.environ.get('SNAKE_TOUCH_FIRST_BITE_SCREENSHOT'):
        sys.exit('Distant first-bite check requires SNAKE_TOUCH_FIRST_BITE_SCREENSHOT.')
    if os.environ.get('SNAKE_TOUCH_FIRST_BITE_DISTANT') == '1' and os.environ.get('SNAKE_TOUCH_TOPBAR_PRIORITY') == '1':
        sys.exit('Choose either the distant or top-bar first-bite fixture.')
    if os.environ.get('SNAKE_TOUCH_TOPBAR_NEAR') == '1' and (not os.environ.get('SNAKE_TOUCH_FIRST_BITE_SCREENSHOT') or os.environ.get('SNAKE_TOUCH_TOPBAR_PRIORITY') != '1'):
        sys.exit('Nearby top-bar fixture requires the top-bar first-bite fixture.')
    if os.environ.get('SNAKE_TOUCH_TOPBAR_NEAR') == '1':
        before = 'arenaRenderer.FirstBiteTarget(world), world.strengthHeadThreat, playerId);'
        code = inject_once(code, before, '"", "", playerId); // isolate nearby-character detection')
    if os.environ.get('SNAKE_TOUCH_FIRST_BITE_SCREENSHOT'):
        before = '            nameplateEntries.Add(new NameplateEntry { box = new Rect(placed.x, placed.y, NameplateLayout.Width, NameplateLayout.Height),'
        after = '            if (label.Contains("弱点") && Event.current.type == EventType.Repaint) Debug.Log("SNAKE_TOUCH_FIRST_BITE_LABEL " + label);\n' + before
        code = inject_once(code, before, after)
        before = '            if (showFirstBiteCoach) showStrengthIntro = false;'
        after = '            if (showFirstBiteCoach && Event.current.type == EventType.Repaint) Debug.Log("SNAKE_TOUCH_FIRST_BITE_COACH");\n' + before
        code = inject_once(code, before, after)
        before = '            if (fixedPve == null || !inGame || SimulationSuspended || WaitingForInitialControl) return;'
        code = inject_once(code, before, before + '\n            if (hasSteered) return; // keep the staged weak segment in place after real input')
        if os.environ.get('SNAKE_TOUCH_TOPBAR_PRIORITY') == '1':
            before = '            Panel(GameTopBar, new Color(.035f, .065f, .12f, .90f * TopBarVisibility(state)));'
            after = '''            if (Event.current.type == EventType.Repaint && TopBarVisibility(state) <= .21f)
                Debug.Log("SNAKE_TOUCH_TOPBAR_PRIORITY " + TopBarVisibility(state));
''' + before
            code = inject_once(code, before, after)
    if os.environ.get('SNAKE_TOUCH_CONNECTED_TRIAL') == '1':
        code = inject_once(code, '            api = gameObject.AddComponent<GameApiClient>();\n            api.PlatformVisibilityChanged += OnPlatformVisibilityChanged;\n            LoadConfiguration();',
                           '            api = gameObject.AddComponent<GameApiClient>();\n            api.PlatformVisibilityChanged += OnPlatformVisibilityChanged;\n            LoadConfiguration();\n            api.DiagnosticConnectedTrial();')
        code = inject_once(code, '        private void Start() => ConnectProfile();',
                           '        private void Start() { homeAvatar = gameObject.AddComponent<HomeAvatar>(); }')
        before = '            arenaRenderer.SelectedSkin = defaultStrength ? StrengthPracticeVisualSkin : run != null && !strengthRun && !localStrengthRun ? run.startConfig.skin : EffectiveSkin;'
        code = inject_once(code, before, before + '\n            if (!fixedPve.LocalProtectedBite || !fixedPve.LocalMultiOpening || fixedPve.LocalGrowthLevel <= 0 || activeRun != null) throw new InvalidOperationException("Configured account service changed local practice rules");\n            Debug.Log("SNAKE_TOUCH_CONNECTED_MATCH skin=" + arenaRenderer.SelectedSkin + " owned=" + CurrentProfile.ownedSkins.Contains(arenaRenderer.SelectedSkin));')
    if os.environ.get('SNAKE_TOUCH_STYLE_AUDIT') == '1':
        before = '        [NonSerialized] private bool initializedInDomain;'
        code = inject_once(code, before, '        private int diagnosticLabelCalls, diagnosticLabelStyleCreates;\n' + before)
        before = '            { labelSkin = GUI.skin; labelStyle = new GUIStyle(GUI.skin.label); }'
        code = inject_once(code, before, '            { labelSkin = GUI.skin; labelStyle = new GUIStyle(GUI.skin.label); diagnosticLabelStyleCreates++; }')
        before = '            GUI.Label(rect, text, ConfigureStyle(labelStyle, size, color, alignment, bold));'
        code = inject_once(code, before, '            if (++diagnosticLabelCalls == 200) Debug.Log("SNAKE_TOUCH_STYLE labels=200 creates=" + diagnosticLabelStyleCreates);\n' + before)
    if os.environ.get('SNAKE_TOUCH_BITE_GUARD') == '1':
        before = '                    Label(new Rect(88, 173, 580, 40), freeBoost, 31, new Color(.64f, .94f, .86f), TextAnchor.MiddleLeft, true);'
        code = inject_once(code, before, '                    if (Event.current.type == EventType.Repaint && fixedPve.Tick >= 234) Debug.Log("SNAKE_TOUCH_BOOST_LINES " + primary + " | " + freeBoost);\n' + before)
        before = '                Panel(BiteGuardPanel, new Color(.08f, .25f, .38f, .92f));'
        code = inject_once(code, before, '                if (Event.current.type == EventType.Repaint) Debug.Log("SNAKE_TOUCH_GUARD " + fixedPve.BiteGuardRemaining + " " + guardStatus);\n' + before)
    if os.environ.get('SNAKE_TOUCH_MUSIC_DUCK') == '1':
        before = '        [NonSerialized] private bool initializedInDomain;'
        code = inject_once(code, before, '        private bool diagnosticDuckLogged;\n' + before)
        before = '            if (inGame && !SimulationSuspended) feedback.Observe(state, playerId, fixedPve, audibleStreak);'
        after = before + '\n            if (!diagnosticDuckLogged && fixedPve != null && fixedPve.LastBiteGuardConsumedTick == fixedPve.Tick && feedback.DiagnosticDucking < .99f) { diagnosticDuckLogged = true; Debug.Log("SNAKE_TOUCH_MUSIC_DUCK " + feedback.DiagnosticDucking.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)); }'
        code = inject_once(code, before, after)
    if os.environ.get('SNAKE_TOUCH_GUARD_CONSUME_SCREENSHOT'):
        before = '        [NonSerialized] private bool initializedInDomain;'
        code = inject_once(code, before, '        private float diagnosticGuardFreezeUntil;\n' + before)
        before = '            var profile = run != null && !strengthRun && !localStrengthRun ? run.startConfig.MatchProfile() : practiceProfile;'
        code = inject_once(code, before, '            firstRun = false; // Controlled fixture only.\n' + before)
        before = '            fixedPve = new PveFixedWorld(run != null ? run.seed : guardComparison ? guardComparisonSeed : unchecked((int)DateTime.UtcNow.Ticks), firstRun, profile,'
        code = inject_once(code, before, '            fixedPve = new PveFixedWorld(run != null ? run.seed : 1, firstRun, profile,')
        before = '            while (stepTimer >= .05f && !fixedPve.Finished)\n            {\n'
        code = inject_once(code, before, before + '                if (diagnosticGuardFreezeUntil > Time.realtimeSinceStartup) { stepTimer = 0; return; }\n')
        before = '            bool showContactNotice = !string.IsNullOrEmpty(strengthNotice);'
        code = inject_once(code, before, '            if (Event.current.type == EventType.Repaint && fixedPve != null && fixedPve.LastBiteGuardConsumedTick == state.tick) Debug.Log("SNAKE_TOUCH_GUARD_CONSUME " + strengthNotice);\n' + before)
    if os.environ.get('SNAKE_TOUCH_STREAK_SCREENSHOT'):
        before = '        [NonSerialized] private bool initializedInDomain;'
        code = inject_once(code, before, '        private bool diagnosticStreakLogged;\n        private float diagnosticStreakFreezeUntil;\n' + before)
        before = '            var profile = run != null && !strengthRun && !localStrengthRun ? run.startConfig.MatchProfile() : practiceProfile;'
        code = inject_once(code, before, '            firstRun = false; // Fixed diagnostic fixture.\n' + before)
        before = '            fixedPve = new PveFixedWorld(run != null ? run.seed : guardComparison ? guardComparisonSeed : unchecked((int)DateTime.UtcNow.Ticks), firstRun, profile,'
        code = inject_once(code, before, '            fixedPve = new PveFixedWorld(run != null ? run.seed : 5, firstRun, profile,')
        before = '            while (stepTimer >= .05f && !fixedPve.Finished)\n            {\n'
        code = inject_once(code, before, before + '                if (diagnosticStreakFreezeUntil > Time.realtimeSinceStartup) { stepTimer = 0; return; }\n')
        before = '                if (diagnosticStreakFreezeUntil > Time.realtimeSinceStartup) { stepTimer = 0; return; }\n                byte heading = EncodeDirection(direction);'
        after = '                if (diagnosticStreakFreezeUntil > Time.realtimeSinceStartup) { stepTimer = 0; return; }\n                direction = fixedPve.Tick % 200 < 100 ? new Point(-1, 0) : new Point(0, 1);\n                pointerBoost = fixedPve.Tick % 120 >= 90; hasSteered = true;\n                byte heading = EncodeDirection(direction);'
        code = inject_once(code, before, after)
        before = '            if (!strengthWarning && streak > 0 && !string.IsNullOrEmpty(strengthNotice)) strengthNotice += " · " + streak + " 连吃";'
        after = before + '''
            if (!diagnosticStreakLogged && Event.current.type == EventType.Repaint && streak == 2 && !strengthWarning)
            {
                diagnosticStreakLogged = true; diagnosticStreakFreezeUntil = Time.realtimeSinceStartup + 3f;
                Debug.Log("SNAKE_TOUCH_STREAK " + state.tick + " attack=" + fixedPve.LastPlayerAttackTick + " " + strengthNotice);
            }'''
        code = inject_once(code, before, after)
    if os.environ.get('SNAKE_TOUCH_POWER_SCREENSHOT'):
        before = '            bool showPowerPanel = fixedPve != null && fixedPve.StrengthPreview && state != null &&'
        after = '''            // Diagnostic projection only; this is not a simulated pickup or buff.
            if (fixedPve != null && fixedPve.StrengthPreview && state != null)
            { loopBuff = 60; state.strengthPickupPending = false; state.strengthPickupVisible = true; }
''' + before
        code = inject_once(code, before, after)
        before = '                Panel(StrengthPowerPanel, new Color(.15f, .12f, .19f, .87f));'
        after = '                if (Event.current.type == EventType.Repaint) Debug.Log("SNAKE_TOUCH_POWER " + powerHint.Replace("\\n", " | "));\n' + before
        # This panel is also used for depth events; instrument only its first occurrence.
        if before not in code:
            sys.exit('Power panel hook changed')
        code = code.replace(before, after, 1)
    if os.environ.get('SNAKE_TOUCH_TIMER_SCREENSHOT'):
        before = '        [NonSerialized] private bool initializedInDomain;'
        code = inject_once(code, before, '        private bool diagnosticTimerLogged;\n' + before)
        before = '            bool urgent = RoundTimerPresentation.IsUrgent(state);'
        after = '''            // Visual fixture only: do not change the simulated match clock.
            if (state != null && fixedPve != null && fixedPve.StrengthPreview)
            {
                state.remaining = 5f;
                if (!diagnosticTimerLogged && Event.current.type == EventType.Repaint)
                { diagnosticTimerLogged = true; Debug.Log("SNAKE_TOUCH_TIMER five seconds"); }
            }
''' + before
        code = inject_once(code, before, after)
    if os.environ.get('SNAKE_TOUCH_LOCAL_BEST_SCREENSHOT'):
        before = '            var profile = run != null && !strengthRun && !localStrengthRun ? run.startConfig.MatchProfile() : practiceProfile;'
        setup = '            firstRun = false; // disposable result fixture\n'
        if os.environ.get('SNAKE_TOUCH_GROWTH_BEST_EXISTING') == '1':
            setup += '            PlayerPrefs.SetInt("snake.v3.bestBites.protectedGrowth1.level1", 7);\n'
        code = inject_once(code, before, setup + before)
        before = '            if (fixedPve == null || !inGame || SimulationSuspended || WaitingForInitialControl) return;'
        code = inject_once(code, before, before + '\n            if (controlActions == 0) return; // wait for an actual drag')
    if os.environ.get('SNAKE_TOUCH_HEAD_LOSS_SCREENSHOT'):
        before = '            var profile = run != null && !strengthRun && !localStrengthRun ? run.startConfig.MatchProfile() : practiceProfile;'
        code = inject_once(code, before, '            firstRun = false; PlayerPrefs.SetInt("snake.v3.bestBites.v16", 9); // disposable result fixture\n' + before)
        before = '            if (fixedPve == null || !inGame || SimulationSuspended || WaitingForInitialControl) return;'
        code = inject_once(code, before, before + '\n            if (controlActions == 0) return; // wait for an actual drag')
    before = '        [NonSerialized] private bool initializedInDomain;'
    after = '        private bool touchDiagnosticHome;\n' + before
    code = inject_once(code, before, after)
    if os.environ.get('SNAKE_TOUCH_RESULT_SCREENSHOT'):
        before = '        [NonSerialized] private bool initializedInDomain;'
        code = inject_once(code, before, '        private int diagnosticMatchCount;\n        private bool diagnosticFinishMatch;\n        private bool diagnosticWinMatch;\n        private bool diagnosticRecordMatch;\n        private PveFixedWorld diagnosticLastWorld;\n' + before)
        before = '                        homeScreen.SetResult(title, stats, outcome, details, busy, share, adCoins, highlight, resultWon);'
        after = '''                        {
                            // Report the retry button's screen centre: the probe needs it to
                            // replay a second result layout, and guessing canvas scale per
                            // viewport is exactly the kind of fragility a gate cannot carry.
                            var diagnosticRetryField = typeof(HomeScreen).GetField("resultRetryRect", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                            var diagnosticRetry = diagnosticRetryField == null ? null : (RectTransform)diagnosticRetryField.GetValue(homeScreen);
                            Vector2 diagnosticRetryCenter = diagnosticRetry == null ? Vector2.zero : diagnosticRetry.TransformPoint(diagnosticRetry.rect.center);
                            // The hall button matters whenever the probe has to leave the page (the
                            // depth section continues from here), so it is reported the same way.
                            var diagnosticHallField = typeof(HomeScreen).GetField("resultMenuRect", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                            var diagnosticHall = diagnosticHallField == null ? null : (RectTransform)diagnosticHallField.GetValue(homeScreen);
                            Vector2 diagnosticHallCenter = diagnosticHall == null ? Vector2.zero : diagnosticHall.TransformPoint(diagnosticHall.rect.center);
                            Debug.Log("SNAKE_TOUCH_RESULT " + outcome + " | " + details.Replace("\\n", " | ") + " | " + (int)diagnosticRetryCenter.x + " " + (int)diagnosticRetryCenter.y + " | " + (int)diagnosticHallCenter.x + " " + (int)diagnosticHallCenter.y);
                        }
''' + before
        code = inject_once(code, before, after)
        # The third action row only exists when the account may share the run and an ad
        # reward is pending; grant both for match 4 so the real drawing code lays it out.
        before = '                        homeScreen.SetResult(title, stats, outcome, details, busy, share, adCoins, highlight, resultWon);'
        after = '''                        if (diagnosticMatchCount == 4) { busy = false; share = true; adCoins = 120; }
''' + before
        code = inject_once(code, before, after)
    if os.environ.get('SNAKE_TOUCH_DEPTH_SCREENSHOT'):
        # 秘境深潜 runs on a real arena round instead of the fixed PvE fixture, and its
        # result page is drawn by the IMGUI overlay rather than the uGUI home screen, so
        # nothing above renders it. Four rooms cover every layout the page has: room 1 ends
        # with the player eliminated (本次深潜结束), room 1 again with the room goal met
        # (房间完成), then room 2 (star core) and room 3 (boss) so the run reaches
        # 深潜完成. Only state is injected; the titles, the failure reason, the bonus
        # summary and every button still come from the production rules.
        steal = bool(os.environ.get('SNAKE_TOUCH_DEPTH_STEAL_SCREENSHOT'))
        rebound = bool(os.environ.get('SNAKE_TOUCH_REBOUND_SCREENSHOT'))
        code = inject_once(code, '        [NonSerialized] private bool initializedInDomain;', '        private int diagnosticDepthRounds;\n        [NonSerialized] private string diagnosticDepthReport = "";\n' + ('        private int diagnosticStealStage;\n        private int diagnosticStealMark = -1;\n        [NonSerialized] private string diagnosticStealHint = "";\n' if steal else '') + ('        [NonSerialized] private string diagnosticReboundHintPrev = "";\n        private int diagnosticReboundStage;\n        private int diagnosticReboundMark = -1;\n' if rebound else '') + '        [NonSerialized] private bool initializedInDomain;')
        # Star-steal stages: 0 = waiting for the star to appear; 1 = a bot carries it; 2 = the
        # carrier was eliminated and the star dropped back on the field; 3 = the player carries.
        # Stage 1 and 2 cover the two HUD states the idle player can never reach: 对手携带星核 ·
        # 围猎后争夺 and 星核出现 · 靠近自动拾取 after a steal.
        before = '                    if (inGame && !online) LocalPveRound.EndIfPlayerEliminated(arena, playerId);'
        hold = bool(os.environ.get('SNAKE_TOUCH_DEPTH_STAR_SCREENSHOT'))
        # Hold mode keeps rooms 2 and 3 in progress so the star-holding and boss-windup HUD can be
        # photographed. The only things injected are the fixture's own pranks on an idle player: it
        # keeps that player alive and hands them the star so a bot does not walk off with it. The
        # 10 second hold, the progress countdown, the boss windup cycle and every hint string stay
        # rules code; only the proximity pickup is bypassed, and the log says who holds the star so
        # the claim never rests on the frame alone.
        after = '''                    if (inGame && depthMode && arena.State.phase == "running" && arena.State.tick == 2)
                    {
                        var diagnosticDepthPlayer = arena.State.snakes.Find(s => s.id == playerId);
                        if (diagnosticDepthRounds == 0) diagnosticDepthPlayer.alive = false;
                        else if (diagnosticDepthRounds == 1) diagnosticDepthPlayer.kills = 1;
''' + ('''                        diagnosticDepthRounds++;
                    }
''' if hold else '''                        else if (diagnosticDepthRounds == 2) diagnosticDepthPlayer.starPoints = 1;
                        else
                        {
                            var diagnosticDepthBoss = arena.State.snakes.Find(s => s.boss);
                            diagnosticDepthBoss.alive = false;
                            diagnosticDepthBoss.eliminatedBy = playerId;
                        }
                        diagnosticDepthRounds++;
                    }
''') + before
        code = inject_once(code, before, after)
        if hold:
            before = '                    arena.Tick(.05f);'
            after = before + '''
                    if (inGame && depthMode && arena.State.phase == "running")
                    {
                        var diagnosticDepthPlayer = arena.State.snakes.Find(s => s.id == playerId);
                        var diagnosticDepthBoss = arena.State.snakes.Find(s => s.boss);
                        bool diagnosticBossWindup = diagnosticDepthBoss != null && diagnosticDepthBoss.alive && diagnosticDepthBoss.bossWindup > 0;
                        if (diagnosticDepthPlayer != null)
                        {
                            diagnosticDepthPlayer.alive = true;
                            if (depthRoom == 2)
                            {
                                // Synthetic: the star hunt kills bots fast, and an arena with one
                                // survivor finishes the round as a loss before the hold countdown
                                // ever runs out, so the fixture keeps four other snakes alive.
                                int diagnosticAliveOthers = 0;
                                foreach (var diagnosticOther in arena.State.snakes)
                                    if (diagnosticOther.id != playerId && diagnosticOther.alive) diagnosticAliveOthers++;
                                if (diagnosticAliveOthers < 4)
                                    foreach (var diagnosticOther in arena.State.snakes)
                                        if (diagnosticAliveOthers < 4 && diagnosticOther.id != playerId && !diagnosticOther.alive && diagnosticOther.id != arena.State.starHolder)
                                        {
                                            diagnosticOther.alive = true;
                                            diagnosticAliveOthers++;
                                        }
                            }
''' + ('''                            if (depthRoom == 2 && arena.State.starVisible)
                            {
                                if (diagnosticStealStage == 0 && string.IsNullOrEmpty(arena.State.starHolder))
                                {
                                    var diagnosticBot = arena.State.snakes.Find(s => s.id != playerId && s.alive);
                                    if (diagnosticBot != null) { arena.State.starHolder = diagnosticBot.id; diagnosticStealStage = 1; diagnosticStealMark = arena.State.tick; }
                                }
                                else if (diagnosticStealStage == 0 && arena.State.starHolder == playerId)
                                {
                                    diagnosticStealStage = 3; // the star spawns next to the player and the rules auto-picked it up
                                }
                                else if (diagnosticStealStage == 0 && !string.IsNullOrEmpty(arena.State.starHolder))
                                {
                                    diagnosticStealStage = 1; diagnosticStealMark = arena.State.tick; // a bot already walked over and picked it up
                                }
                                else if (diagnosticStealStage == 1 && string.IsNullOrEmpty(arena.State.starHolder))
                                {
                                    diagnosticStealStage = 2; diagnosticStealMark = arena.State.tick; // the carrier died before the scheduled elimination
                                }
                                else if (diagnosticStealStage == 1 && arena.State.tick >= diagnosticStealMark + 40)
                                {
                                    var diagnosticCarrier = arena.State.snakes.Find(s => s.id == arena.State.starHolder);
                                    if (diagnosticCarrier != null) { diagnosticCarrier.alive = false; diagnosticStealStage = 2; diagnosticStealMark = arena.State.tick; }
                                }
                                else if (diagnosticStealStage == 2 && arena.State.starHolder == playerId)
                                {
                                    diagnosticStealStage = 3; // the player grabbed the dropped star
                                }
                                else if (diagnosticStealStage == 2 && !string.IsNullOrEmpty(arena.State.starHolder) && arena.State.starHolder != playerId)
                                    arena.State.starHolder = ""; // keep the dropped window still: re-drop any bot that grabs it
                                else if (diagnosticStealStage == 2 && string.IsNullOrEmpty(arena.State.starHolder) && arena.State.tick >= diagnosticStealMark + 30)
                                {
                                    arena.State.starHolder = playerId; diagnosticStealStage = 3;
                                }
                                else if (diagnosticStealStage >= 3 && string.IsNullOrEmpty(arena.State.starHolder))
                                    arena.State.starHolder = playerId;
                            }
''' if steal else '''                            if (depthRoom == 2 && arena.State.starVisible && arena.State.starHolder != playerId)
                                arena.State.starHolder = playerId;
''') + '''                        }
''' + ('''                        string diagnosticStealCurrent = DepthChallenge.ObjectiveHint(depthRoom, arena.State, playerId);
                        if (diagnosticStealCurrent != diagnosticStealHint)
                        {
                            diagnosticStealHint = diagnosticStealCurrent;
                            Debug.Log("SNAKE_TOUCH_DEPTH_STEAL stage=" + diagnosticStealStage + " hint=" + diagnosticStealCurrent + " tick=" + arena.State.tick);
                        }
''' if steal else '') + ('''                        // Synthetic: an idle hold-mode player never wins the natural wall-bounce
                        // path, so the fixture re-asserts the banked/free flags after every Tick.
                        // Arena copies them from Control each tick, so the write has to happen
                        // here; the hint text itself still comes from ReboundBoostHint.
                        if (depthRoom == 3)
                        {
                            if (diagnosticReboundStage == 0 && arena.State.tick >= 2) { diagnosticReboundStage = 1; diagnosticReboundMark = arena.State.tick; }
                            else if (diagnosticReboundStage == 1 && arena.State.tick >= diagnosticReboundMark + 16) { diagnosticReboundStage = 2; diagnosticReboundMark = arena.State.tick; }
                            else if (diagnosticReboundStage == 2 && arena.State.tick >= diagnosticReboundMark + 30) diagnosticReboundStage = 3;
                            if (diagnosticDepthPlayer != null && diagnosticReboundStage == 1)
                                diagnosticDepthPlayer.reboundBoostReady = true;
                            else if (diagnosticDepthPlayer != null && diagnosticReboundStage == 2)
                                diagnosticDepthPlayer.reboundBoostTime = 3f;
                        }
                        string diagnosticReboundHint = diagnosticDepthPlayer == null ? "" : DepthChallenge.ReboundBoostHint(diagnosticDepthPlayer);
                        if (diagnosticReboundHint != diagnosticReboundHintPrev)
                        {
                            diagnosticReboundHintPrev = diagnosticReboundHint;
                            Debug.Log("SNAKE_TOUCH_REBOUND hint=" + diagnosticReboundHint + " tick=" + arena.State.tick);
                        }
''' if rebound else '') + '''                        string diagnosticDepthHolder = string.IsNullOrEmpty(arena.State.starHolder) ? "-" : arena.State.starHolder == playerId ? "me" : "other";
                        string diagnosticDepthKey = depthRoom + "|" + (arena.State.starVisible ? 1 : 0) + "|" + diagnosticDepthHolder + "|" + (diagnosticBossWindup ? 1 : 0);
                        if (diagnosticDepthKey != diagnosticDepthReport)
                        {
                            diagnosticDepthReport = diagnosticDepthKey;
                            Debug.Log("SNAKE_TOUCH_DEPTH_HOLD room=" + depthRoom + " star=" + (arena.State.starVisible ? 1 : 0) +
                                " holder=" + diagnosticDepthHolder + " left=" + Mathf.CeilToInt((1f - arena.State.starProgress) * 10f) +
                                " windup=" + (diagnosticBossWindup ? 1 : 0) + " shield=" + (diagnosticDepthBoss == null ? 0 : diagnosticDepthBoss.bossShield) +
                                " tick=" + arena.State.tick);
                        }
                        if (depthRoom == 3 && arena.State.tick >= 140 && diagnosticDepthBoss != null && diagnosticDepthBoss.alive)
                        {
                            diagnosticDepthBoss.alive = false;
                            diagnosticDepthBoss.eliminatedBy = playerId;
                        }
                    }'''
            code = inject_once(code, before, after)
        front_path = project / 'Assets/Snake/SnakeGameFront.cs'
        front = front_path.read_text()
        # Three verified matches are what unlocks the mode, and the practice flow in this
        # build settles through the fixed PvE preview, which never raises that counter.
        before = '        private void StartDepth()\n        {\n            if (busy) return;'
        after = before + '\n            CurrentProfile.completedMatches = 3; // fixture: unlock the mode without three verified matches'
        front = inject_once(front, before, after)
        before = '            // Depth uses different rules and cannot be settled as an ordinary PvE match.\n            BeginPve(null);'
        after = '            Debug.Log("SNAKE_TOUCH_DEPTH_START room=" + depthRoom);\n' + before
        front = inject_once(front, before, after)
        # The bonus counters ride along so the probe can prove a picked bonus carries into
        # the next room instead of only trusting the screenshot.
        before = '        private void DrawDepthResult(SnakeState me)\n        {\n'
        after = before + '            if (Event.current.type == EventType.Repaint) Debug.Log("SNAKE_TOUCH_DEPTH_RESULT won=" + depthWon + " room=" + depthRoom + " shield=" + depthShield + " rebound=" + depthRebound + " growth=" + depthGrowth);\n'
        front = inject_once(front, before, after)
        front_path.write_text(front)
    if os.environ.get('SNAKE_TOUCH_RESIZE_HOME_SCREENSHOT'):
        # Address bars collapse mid-session, and the IMGUI front pages derive their scale
        # from the safe area on every frame. Report that scale whenever the canvas size
        # changes so the probe can prove the 1080x1920 box still fits the shrunken screen.
        front_path = project / 'Assets/Snake/SnakeGameFront.cs'
        front = front_path.read_text()
        before = '        private void DrawFront()\n        {\n'
        after = '        private Vector2Int diagnosticFrontSize = new Vector2Int(-1, -1);\n\n' + before + '''            if (diagnosticFrontSize.x != Screen.width || diagnosticFrontSize.y != Screen.height)
            {
                diagnosticFrontSize = new Vector2Int(Screen.width, Screen.height);
                SafeUiMetrics(out float diagnosticFrontScale, out float diagnosticFrontLeft, out float diagnosticFrontTop);
                Debug.Log("SNAKE_TOUCH_FRONT_LAYOUT " + Screen.width + " " + Screen.height + " " +
                    diagnosticFrontScale.ToString(System.Globalization.CultureInfo.InvariantCulture) + " " +
                    diagnosticFrontLeft.ToString(System.Globalization.CultureInfo.InvariantCulture) + " " +
                    diagnosticFrontTop.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
'''
        front_path.write_text(inject_once(front, before, after))
    if os.environ.get('SNAKE_TOUCH_RESIZE_SCREENSHOT'):
        # Mobile browsers resize the canvas whenever the URL bar collapses or the
        # window is split, so the safe area has to re-fit the portrait layout at
        # runtime. Report the screen, the safe area and the visible page in screen
        # pixels so the probe can prove the layout still fits after a resize.
        home_path = project / 'Assets/Snake/HomeScreen.cs'
        home = home_path.read_text()
        before = '            lastSafe = bounds; lastSize = new Vector2Int(Screen.width, Screen.height);'
        after = before + '''
            if (resultPage != null && resultPage.gameObject.activeSelf)
            {
                var diagnosticSafeCorners = new Vector3[4];
                safe.GetWorldCorners(diagnosticSafeCorners);
                var diagnosticPageCorners = new Vector3[4];
                resultPage.GetWorldCorners(diagnosticPageCorners);
                Debug.Log("SNAKE_TOUCH_RESIZE " + Screen.width + " " + Screen.height + " | safe " +
                    (int)diagnosticSafeCorners[0].x + " " + (int)diagnosticSafeCorners[0].y + " " +
                    (int)diagnosticSafeCorners[2].x + " " + (int)diagnosticSafeCorners[2].y + " | page " +
                    (int)diagnosticPageCorners[0].x + " " + (int)diagnosticPageCorners[0].y + " " +
                    (int)diagnosticPageCorners[2].x + " " + (int)diagnosticPageCorners[2].y);
            }'''
        home_path.write_text(inject_once(home, before, after))
    if os.environ.get('SNAKE_TOUCH_GROWTH_HOME_SCREENSHOT'):
        before = '        [NonSerialized] private bool initializedInDomain;'
        code = inject_once(code, before, '        private bool diagnosticGrowthHome;\n' + before)
        before = '                        LoadLocalGrowthOnce();\n                        homeScreen.SetLocalGrowthSummary(localGrowthXp, localGrowthReadFailed, localGrowthSaveFailed, localGrowthInvalidData);'
        after = '''                        if (!diagnosticGrowthHome) PlayerPrefs.SetInt("snake.v034.localGrowthXp", 64);
                        LoadLocalGrowthOnce();
                        homeScreen.SetLocalGrowthSummary(localGrowthXp, localGrowthReadFailed, localGrowthSaveFailed, localGrowthInvalidData);
                        if (!diagnosticGrowthHome)
                        {
                            diagnosticGrowthHome = true;
                            var f = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                            var level = (UnityEngine.UI.Text)typeof(HomeScreen).GetField("level", f).GetValue(homeScreen);
                            var coins = (UnityEngine.UI.Text)typeof(HomeScreen).GetField("coins", f).GetValue(homeScreen);
                            Debug.Log("SNAKE_TOUCH_GROWTH_HOME " + level.text + " | " + coins.text);
                        }'''
        code = inject_once(code, before, after)
    if os.environ.get('SNAKE_TOUCH_NAMEPLATE_CHECK') == '1':
        before = '        [NonSerialized] private bool initializedInDomain;'
        code = inject_once(code, before, '        private bool diagnosticNameplateLogged;\n        private int diagnosticNameplateProbeTick = -1;\n        private float diagnosticNameplateFreezeUntil;\n' + before)
        before = '            while (stepTimer >= .05f && !fixedPve.Finished)\n            {\n'
        after = before + '                if (diagnosticNameplateFreezeUntil > Time.realtimeSinceStartup) { stepTimer = 0; return; }\n'
        code = inject_once(code, before, after)
        before = '            if (arenaRenderer.Visible) arenaRenderer.Draw(state, wardrobePreview ? "demo-0" : playerId);'
        after = '''            if (arenaRenderer.Visible)
            {
                arenaRenderer.Draw(state, wardrobePreview ? "demo-0" : playerId);
                if (state != null && !wardrobePreview)
                {
                    var opponent = state.snakes.Find(s => s.id != playerId && s.alive && s.segments.Count > 0);
                    if (opponent != null) arenaRenderer.DiagnosticMoveArtwork(playerId, opponent.id);
                }
            }'''
        code = inject_once(code, before, after)
        before = '            if (!(snake.id == playerId ? nameplates.TryPlacePlayer(snake.id, anchor, out var placed) :'
        after = '''            Point diagnosticBaseline = default;
            bool diagnosticBaselineValid = snake.id == playerId && nameplates.DiagnosticPlaceWithoutSoft(anchor, out diagnosticBaseline);
''' + before
        code = inject_once(code, before, after)
        before = '            string label = snake.id == playerId ? "你" : snake.bot ? snake.name : "玩家 " + snake.name;'
        after = '''            if (!diagnosticNameplateLogged && Event.current.type == EventType.Repaint && snake.id == playerId)
            {
                var opponent = world.snakes.Find(s => s.id != playerId && s.alive && s.segments.Count > 0);
                if (opponent != null && arenaRenderer.TryCharacterScreenBounds(opponent.id, out Rect pixels))
                {
                    Rect area = NameplateVirtualBounds(pixels, Screen.safeArea, Screen.width, Screen.height);
                    Rect natural = new Rect(diagnosticBaseline.x, diagnosticBaseline.y, NameplateLayout.Width, NameplateLayout.Height);
                    Rect actual = new Rect(placed.x, placed.y, NameplateLayout.Width, NameplateLayout.Height);
                    bool overlapsOpponent = false;
                    foreach (var candidate in world.snakes)
                    {
                        if (candidate.id == playerId || !candidate.alive || candidate.segments.Count == 0) continue;
                        if ((arenaRenderer.TryCharacterScreenBounds(candidate.id, out Rect candidatePixels) ||
                            arenaRenderer.TryFallbackHeadScreenBounds(candidate.segments[0], out candidatePixels)) &&
                            actual.Overlaps(NameplateVirtualBounds(candidatePixels, Screen.safeArea, Screen.width, Screen.height)))
                            overlapsOpponent = true;
                    }
                    Vector2 start = new Vector2(Mathf.Clamp(position.x, actual.x + 12, actual.xMax - 12),
                        position.y >= actual.yMax ? actual.yMax : actual.y);
                    bool routeAvailable = nameplates.TryRoutePlayerLeader(new Point(start.x, start.y), new Point(position.x, position.y),
                        out var routeFirst, out var routeSecond);
                    bool routed = routeAvailable &&
                        (Mathf.Abs(routeFirst.x - start.x) > .1f || Mathf.Abs(routeFirst.y - start.y) > .1f ||
                         Mathf.Abs(routeSecond.x - position.x) > .1f || Mathf.Abs(routeSecond.y - position.y) > .1f);
                    if (world.tick % 20 == 0 && diagnosticNameplateProbeTick != world.tick)
                    {
                        diagnosticNameplateProbeTick = world.tick;
                        Debug.Log("SNAKE_TOUCH_NAMEPLATE_PROBE " + world.tick + " baseline=" + diagnosticBaselineValid +
                            " baselineOverlap=" + natural.Overlaps(area) + " actualOverlap=" + overlapsOpponent +
                            " routeAvailable=" + routeAvailable + " detour=" + routed + " area=" + area + " start=" + start + " end=" + position);
                    }
                    if (diagnosticBaselineValid && natural.Overlaps(area) && !overlapsOpponent && routed)
                    {
                        diagnosticNameplateLogged = true;
                        diagnosticNameplateFreezeUntil = Time.realtimeSinceStartup + 3f;
                        Debug.Log("SNAKE_TOUCH_NAMEPLATE_AVOID " + world.tick);
                    }
                }
            }
''' + before
        code = inject_once(code, before, after)
    if os.environ.get('SNAKE_TOUCH_SKIN_CHECK') == '1' or os.environ.get('SNAKE_TOUCH_WARDROBE_SCREENSHOT') or os.environ.get('SNAKE_TOUCH_CAVES_SCREENSHOT') or os.environ.get('SNAKE_TOUCH_MORE_SCREENSHOT') or os.environ.get('SNAKE_TOUCH_BOARD_SCREENSHOT') or os.environ.get('SNAKE_TOUCH_TALENTS_SCREENSHOT') or os.environ.get('SNAKE_TOUCH_BOARD_ROWS_SCREENSHOT') or os.environ.get('SNAKE_TOUCH_CAVES_STATE_SCREENSHOTS') or os.environ.get('SNAKE_TOUCH_DEPTH_SCREENSHOT') or os.environ.get('SNAKE_TOUCH_ACCOUNT_SCREENSHOTS'):
        before = '        [NonSerialized] private bool initializedInDomain;'
        code = inject_once(code, before, '        private string touchDiagnosticFront;\n' + before)
        before = '            bool homeVisible = !inGame && (frontPage == "home" || frontPage == "skins") && !developerRooms;'
        after = '''            if (!inGame && frontPage != touchDiagnosticFront)
            { touchDiagnosticFront = frontPage; Debug.Log("SNAKE_TOUCH_FRONT " + frontPage + " skin=" + EffectiveSkin); }
''' + before
        code = inject_once(code, before, after)
    before = '                    if (resultVisible)\n                    {\n                        SnakeState own = state.snakes.Find(s => s.id == playerId);'
    after = '                    if (homeVisible && frontPage == "home" && !touchDiagnosticHome) { touchDiagnosticHome = true; Debug.Log("SNAKE_TOUCH_HOME"); }\n' + before
    code = inject_once(code, before, after)
    before = '            state = fixedPve.RenderState();\n            strengthProtectionNotice.Reset(); strengthProtectionNotice.Observe(fixedPve, state, playerId);'
    shield_override = '' if os.environ.get('SNAKE_TOUCH_STREAK_SCREENSHOT') or os.environ.get('SNAKE_TOUCH_FIRST_BITE_SCREENSHOT') or os.environ.get('SNAKE_TOUCH_GUARD_CONSUME_SCREENSHOT') or os.environ.get('SNAKE_TOUCH_HEAD_LOSS_SCREENSHOT') or os.environ.get('SNAKE_TOUCH_HEAD_THREAT_SCREENSHOT') or comparison_capture else '            foreach (var fighter in fixedPve.Fighters) fighter.shieldTicks = 100000;\n'
    if os.environ.get('SNAKE_TOUCH_BOOST_RESERVE_SCREENSHOT'):
        shield_override += '''            var reserveFighters = (PveFixedFighter[])fixedPve.Fighters;
            reserveFighters[0] = new PveFixedFighter("you", new PveFixedMotion(-11700, 0, 0, 16)) { shieldTicks = 10 };
            reserveFighters[1] = new PveFixedFighter("bot-1", new PveFixedMotion(0, 0, 0, 16));
            for (int i = 2; i < reserveFighters.Length; i++) reserveFighters[i].alive = false;
            if (!fixedPve.LocalBoostReserve) throw new InvalidOperationException("Reserve fixture did not select candidate");
'''
    if os.environ.get('SNAKE_TOUCH_BOUNDARY_SCREENSHOT'):
        shield_override += '''            var boundaryFighters = (PveFixedFighter[])fixedPve.Fighters;
            boundaryFighters[0] = new PveFixedFighter("you", new PveFixedMotion(0, PveFixedMotion.Edge - 5000, 0, 16)) { shieldTicks = 100000 };
            for (int i = 1; i < boundaryFighters.Length; i++) boundaryFighters[i].alive = false;
            Debug.Log("SNAKE_TOUCH_BOUNDARY_FIXTURE");
'''
    if os.environ.get('SNAKE_TOUCH_RESULT_SCREENSHOT'):
        # The result page is the screen every run ends on, but the only deterministic
        # way to reach it without touching rules is a synthetic finish. Count matches
        # instead of killing the first one, so the probe can run its whole flow and
        # only the deliberate second match ends (on its second simulated tick). The
        # counter keys off the world instance because this hook runs every frame.
        shield_override += '''            if (!ReferenceEquals(diagnosticLastWorld, fixedPve)) { diagnosticLastWorld = fixedPve; diagnosticMatchCount++; }
            diagnosticFinishMatch = diagnosticMatchCount >= 2;
            diagnosticWinMatch = diagnosticMatchCount == 3;
            diagnosticRecordMatch = diagnosticMatchCount == 5;
'''
    if os.environ.get('SNAKE_TOUCH_HEAD_THREAT_SCREENSHOT'):
        shield_override += '''            var diagnosticThreatFighters = (PveFixedFighter[])fixedPve.Fighters;
            diagnosticThreatFighters[0] = new PveFixedFighter("you", new PveFixedMotion(0, 0, 0, 16));
            diagnosticThreatFighters[1] = new PveFixedFighter("bot-1", new PveFixedMotion(-4000, 0, 0, 80));
            for (int i = 2; i < diagnosticThreatFighters.Length; i++) diagnosticThreatFighters[i].alive = false;
'''
    if os.environ.get('SNAKE_TOUCH_HEAD_LOSS_SCREENSHOT'):
        shield_override += '''            var diagnosticHeadFighters = (PveFixedFighter[])fixedPve.Fighters;
            diagnosticHeadFighters[0] = new PveFixedFighter("you", new PveFixedMotion(0, 0, 0, 16));
            diagnosticHeadFighters[1] = new PveFixedFighter("bot-1", new PveFixedMotion(0, 0, 0, 80));
            for (int i = 2; i < diagnosticHeadFighters.Length; i++) diagnosticHeadFighters[i].alive = false;
'''
    if os.environ.get('SNAKE_TOUCH_GUARD_CONSUME_SCREENSHOT'):
        shield_override += '''            var diagnosticGuardFighters = (PveFixedFighter[])fixedPve.Fighters;
            diagnosticGuardFighters[0] = new PveFixedFighter("you", new PveFixedMotion(0, 0, 0, 16));
            diagnosticGuardFighters[1] = new PveFixedFighter("bot-1", new PveFixedMotion(12000, 0, 0, 16));
            for (int i = 2; i < diagnosticGuardFighters.Length; i++) diagnosticGuardFighters[i].alive = false;
'''
    if os.environ.get('SNAKE_TOUCH_FIRST_BITE_SCREENSHOT'):
        shield_override += '''            var diagnosticFighters = (PveFixedFighter[])fixedPve.Fighters;
            diagnosticFighters[0] = new PveFixedFighter("you", new PveFixedMotion(0, 0, 0, 16));
            diagnosticFighters[1] = new PveFixedFighter("bot-1", new PveFixedMotion(5000, 0, 0, 16));
            for (int i = 2; i < diagnosticFighters.Length; i++) diagnosticFighters[i].alive = false;
'''
        if os.environ.get('SNAKE_TOUCH_TOPBAR_PRIORITY') == '1':
            shield_override = shield_override.replace('new PveFixedMotion(5000, 0, 0, 16)', 'new PveFixedMotion(0, 15000, 16384, 16)')
        if os.environ.get('SNAKE_TOUCH_FIRST_BITE_DISTANT') == '1':
            shield_override = shield_override.replace('new PveFixedMotion(5000, 0, 0, 16)', 'new PveFixedMotion(0, 24500, 16384, 16)')
    if os.environ.get('SNAKE_TOUCH_FRUIT_SCREENSHOT'):
        shield_override += '''            var diagnosticFruit = (System.Collections.Generic.List<PveFixedFruit>)fixedPve.Fruit;
            diagnosticFruit.Clear();
            diagnosticFruit.Add(new PveFixedFruit(new CapturePoint(fixedPve.Fighters[0].motion.X, fixedPve.Fighters[0].motion.Y), 0));
'''
        if os.environ.get('SNAKE_TOUCH_FRUIT_MULTIPLE') == '1':
            shield_override += '''            diagnosticFruit.Add(new PveFixedFruit(new CapturePoint(fixedPve.Fighters[0].motion.X + 700, fixedPve.Fighters[0].motion.Y + 500), 0));
            diagnosticFruit.Add(new PveFixedFruit(new CapturePoint(fixedPve.Fighters[0].motion.X + 700, fixedPve.Fighters[0].motion.Y - 500), 0));
'''
        if os.environ.get('SNAKE_TOUCH_LEVEL_SPARKS') == '1':
            shield_override += '''            diagnosticFruit.Add(new PveFixedFruit(new CapturePoint(fixedPve.Fighters[0].motion.X + 300, fixedPve.Fighters[0].motion.Y + 650), 0));
            diagnosticFruit.Add(new PveFixedFruit(new CapturePoint(fixedPve.Fighters[0].motion.X + 300, fixedPve.Fighters[0].motion.Y - 650), 0));
'''
    if os.environ.get('SNAKE_TOUCH_MULTI_OPENING') == '1':
        shield_override += '''            if (!fixedPve.LocalMultiOpening) throw new InvalidOperationException("Expected multi-opening candidate");
            Debug.Log("SNAKE_TOUCH_MULTI_OPENING_OK");
'''
    if os.environ.get('SNAKE_TOUCH_CROWDED_GROWTH') == '1':
        # Disposable crowded fixture: pack several opponents around the player
        # so the growth frames also exercise a busy scene. This is a controlled
        # layout, not a natural melee.
        shield_override += '''            var crowdFighters = (PveFixedFighter[])fixedPve.Fighters;
            crowdFighters[0] = new PveFixedFighter("you", new PveFixedMotion(-3000, 0, 0, 16)) { shieldTicks = 100000 };
            crowdFighters[1] = new PveFixedFighter("bot-1", new PveFixedMotion(1200, 1800, 32768, 24)) { shieldTicks = 100000 };
            crowdFighters[2] = new PveFixedFighter("bot-2", new PveFixedMotion(1800, -1200, 16384, 24)) { shieldTicks = 100000 };
            crowdFighters[3] = new PveFixedFighter("bot-3", new PveFixedMotion(-2600, 2400, 49152, 20)) { shieldTicks = 100000 };
            crowdFighters[4] = new PveFixedFighter("bot-4", new PveFixedMotion(-2400, -2600, 0, 20)) { shieldTicks = 100000 };
            for (int i = 5; i < crowdFighters.Length; i++) crowdFighters[i].alive = false;
            Debug.Log("SNAKE_TOUCH_CROWD_FIXTURE");
'''
    after = shield_override + before + '\n            Debug.Log("SNAKE_TOUCH_READY");'
    code = inject_once(code, before, after)
    if os.environ.get('SNAKE_TOUCH_REFERENCE') == '1':
        before = '            arenaRenderer.SelectedSkin = defaultStrength ? StrengthPracticeVisualSkin : run != null && !strengthRun && !localStrengthRun ? run.startConfig.skin : EffectiveSkin;'
        index = 'ReferenceWenda3D.ClukrIndex' if os.environ.get('SNAKE_TOUCH_REFERENCE_CLUKR') == '1' else 'ReferenceWenda3D.SimonIndex' if os.environ.get('SNAKE_TOUCH_REFERENCE_SIMON') == '1' else 'ReferenceWenda3D.GrayIndex' if os.environ.get('SNAKE_TOUCH_REFERENCE_GRAY') == '1' else 'ReferenceWenda3D.PinkiIndex' if os.environ.get('SNAKE_TOUCH_REFERENCE_PINKI') == '1' else 'SkinCatalog.FirstReferenceIndex + 2' if os.environ.get('SNAKE_TOUCH_REFERENCE_OREN') == '1' else 'SkinCatalog.FirstReferenceIndex + 1' if os.environ.get('SNAKE_TOUCH_REFERENCE_RADDY') == '1' else 'SkinCatalog.FirstReferenceIndex'
        after = before + ('\n            arenaRenderer.SelectedSkin = ' + index + ';' if index != 'SkinCatalog.FirstReferenceIndex' else '') + '''
            if (arenaRenderer.SelectedSkin != REFERENCE_INDEX || SkinVisual.Sprite(REFERENCE_INDEX) == null)
                throw new InvalidOperationException("Reference character was not retained for the match");
            Debug.Log("SNAKE_TOUCH_REFERENCE_READY");'''
        after = after.replace("REFERENCE_INDEX", index)
        code = inject_once(code, before, after)
    before = '                fixedPve.Step(heading, pointerBoost, recordedSteering);\n                runInputs.Add(heading);'
    after = '                fixedPve.Step(heading, pointerBoost, recordedSteering);\n                Debug.Log("SNAKE_TOUCH_TICK " + fixedPve.Tick + " " + heading + " " + (pointerBoost ? 1 : 0));\n                runInputs.Add(heading);'
    if os.environ.get('SNAKE_TOUCH_BOOST_RESERVE_SCREENSHOT'):
        after = after.replace('                runInputs.Add(heading);', '''                if (!diagnosticReserveLogged && fixedPve.BoostReserveBanked == 20 && fixedPve.LastPlayerAttackTick == fixedPve.Tick)
                { diagnosticReserveLogged = true; diagnosticReserveFreezeUntil = Time.realtimeSinceStartup + 3f; Debug.Log("SNAKE_TOUCH_BOOST_RESERVE_BITE"); }
                runInputs.Add(heading);''')
    if os.environ.get('SNAKE_TOUCH_GUARD_CONSUME_SCREENSHOT'):
        after = after.replace('                runInputs.Add(heading);', '''                if (fixedPve.Tick == 1)
                {
                    var actors = (PveFixedFighter[])fixedPve.Fighters;
                    actors[0] = new PveFixedFighter("you", new PveFixedMotion(0, 0, 0, 16));
                    actors[1] = new PveFixedFighter("bot-1", new PveFixedMotion(-4500, 400, 16384, 80));
                    actors[2] = new PveFixedFighter("bot-2", new PveFixedMotion(-11700, -400, 49152, 80));
                }
                if (fixedPve.Tick == 2) diagnosticGuardFreezeUntil = Time.realtimeSinceStartup + 3f;
                runInputs.Add(heading);''')
    if os.environ.get('SNAKE_TOUCH_RESULT_SCREENSHOT'):
        after = after.replace('                runInputs.Add(heading);', '''                if (diagnosticFinishMatch && fixedPve.Tick == 2)
                {
                    // Match 2 loses (the loss layout), match 3 wins (the victory layout
                    // with its record line and confetti), match 5 eats (the "new record"
                    // line, which the local best note only prints above the stored best).
                    // Only state is injected: the elimination, the winner, the title and
                    // the advice still come from the production rules.
                    if (diagnosticRecordMatch)
                        typeof(PveFixedWorld).GetProperty("PlayerSegmentsEaten").SetValue(fixedPve, 7);
                    if (diagnosticWinMatch)
                        for (int i = 1; i < fixedPve.Fighters.Count; i++) fixedPve.Fighters[i].alive = false;
                    else
                        fixedPve.Fighters[0].alive = false;
                }
                runInputs.Add(heading);''')
    if os.environ.get('SNAKE_TOUCH_COACHING_SCREENSHOT'):
        after = after.replace('                runInputs.Add(heading);', '''                if (fixedPve.Tick == 2)
                {
                    fixedPve.Fighters[0].alive = false;
                    typeof(PveFixedWorld).GetProperty("Finished").SetValue(fixedPve, true);
                }
                runInputs.Add(heading);''')
    if os.environ.get('SNAKE_TOUCH_LOCAL_BEST_SCREENSHOT'):
        eaten = 0 if os.environ.get('SNAKE_TOUCH_GROWTH_BEST_EXISTING') == '1' else 7
        after = after.replace('                runInputs.Add(heading);', '''                if (fixedPve.Tick == 2)
                {
                    typeof(PveFixedWorld).GetProperty("PlayerSegmentsEaten").SetValue(fixedPve, EATEN);
                    typeof(PveFixedWorld).GetProperty("Finished").SetValue(fixedPve, true);
                }
                runInputs.Add(heading);'''.replace('EATEN', str(eaten)))
    if os.environ.get('SNAKE_GROWTH_CAPTURE_DIR'):
        after = after.replace('                runInputs.Add(heading);', '''                if (fixedPve.Tick == 40) { fixedPve.Fighters[0].motion.Grow(32); Debug.Log("SNAKE_TOUCH_GROWN"); }
                if (fixedPve.Tick == 200) {
                    var body = fixedPve.Fighters[0].motion; int beforeShrink = body.Length;
                    int removed = body.RemoveBodySegments(1, 32);
                    if (removed != 32 || body.Length != beforeShrink - 32) throw new InvalidOperationException("Shrink fixture did not remove 32 segments");
                    Debug.Log("SNAKE_TOUCH_SHRUNK");
                }
                if (fixedPve.Tick == 1 || fixedPve.Tick == 100 || fixedPve.Tick == 280) Debug.Log("SNAKE_TOUCH_GROWTH_ZOOM " + fixedPve.Tick + " " + Camera.main.orthographicSize.ToString("F3", System.Globalization.CultureInfo.InvariantCulture));
                runInputs.Add(heading);''')
        heading_fixture = os.environ.get('SNAKE_TOUCH_GROWTH_HEADING')
        if heading_fixture:
            # Deterministic head-direction fixture: a scripted heading byte from
            # tick 39 onward makes the player travel that way for the rest of the
            # run, so head/body framing can be compared without seed noise.
            heading = int(heading_fixture)
            if heading < 0 or heading > 255:
                sys.exit('SNAKE_TOUCH_GROWTH_HEADING must be a heading byte 0-255.')
            after = inject_once(after, '                fixedPve.Step(heading, pointerBoost, recordedSteering);',
                '                if (fixedPve.Tick >= 39 && fixedPve.Tick <= 110) heading = ' + str(heading) + ';\n'
                '                fixedPve.Step(heading, pointerBoost, recordedSteering);')
            after = after.replace('                Debug.Log("SNAKE_TOUCH_TICK " + fixedPve.Tick + " " + heading + " " + (pointerBoost ? 1 : 0));',
                '                if (fixedPve.Tick == 100) Debug.Log("SNAKE_TOUCH_HEADING " + fixedPve.Fighters[0].motion.X + " " + fixedPve.Fighters[0].motion.Y + " " + heading);\n'
                '                Debug.Log("SNAKE_TOUCH_TICK " + fixedPve.Tick + " " + heading + " " + (pointerBoost ? 1 : 0));')
    if comparison_capture:
        after = after.replace('                runInputs.Add(heading);', '''                if (fixedPve.Tick == 1)
                {
                    fixedPve.Fighters[0].alive = false;
                    typeof(PveFixedWorld).GetProperty("Finished").SetValue(fixedPve, true);
                }
                runInputs.Add(heading);''')
    code = inject_once(code, before, after)
    if os.environ.get('SNAKE_TOUCH_COACHING_SCREENSHOT'):
        before = '                        homeScreen.SetResult(title, stats, outcome, details, busy, share, adCoins, highlight, resultWon);'
        after = '                        Debug.Log("SNAKE_TOUCH_COACHING " + details.Replace("\\n", " | "));\n' + before
        code = inject_once(code, before, after)
    if os.environ.get('SNAKE_TOUCH_HEAD_LOSS_SCREENSHOT'):
        if os.environ.get('SNAKE_TOUCH_RESULT_WON') == '1':
            before = '                        homeScreen.SetResult(title, stats, outcome, details, busy, share, adCoins, highlight, resultWon);'
            after = '                        resultWon = true; title = "吞食胜利"; // synthetic win: this fixture inspects the result layout only\n' + before
            code = inject_once(code, before, after)
        if os.environ.get('SNAKE_TOUCH_SHARE_LAYOUT') == '1':
            before = '                        string details = string.IsNullOrEmpty(advice) ? resultNote : resultNote + "\\n" + advice;'
            after = '                        resultNote = "成绩已验证 · 金币 +35"; shareNotice = "分享暂不可用"; // synthetic layout only\n' + before
            code = inject_once(code, before, after)
        before = '                        homeScreen.SetResult(title, stats, outcome, details, busy, share, adCoins, highlight, resultWon);'
        after = '                        Debug.Log("SNAKE_TOUCH_HEAD_LOSS " + outcome + " | " + details.Replace("\\n", " | "));\n' + before
        code = inject_once(code, before, after)
    if comparison_capture:
        before = '                        homeScreen.SetResult(title, stats, outcome, details, busy, share, adCoins, highlight, resultWon);'
        after = '                        Debug.Log("SNAKE_TOUCH_GUARD_RESULT " + title + " | " + details.Replace("\\n", " | "));\n' + before
        code = inject_once(code, before, after)
    if os.environ.get('SNAKE_TOUCH_LOCAL_BEST_SCREENSHOT'):
        before = '                        homeScreen.SetResult(title, stats, outcome, details, busy, share, adCoins, highlight, resultWon);'
        best_key = 'snake.v3.bestBites.protectedGrowth1.level1' if os.environ.get('SNAKE_TOUCH_GROWTH_BEST') == '1' else 'snake.v3.bestBites.multiOpening1' if os.environ.get('SNAKE_TOUCH_MULTI_OPENING') == '1' else 'snake.v3.bestBites.v16'
        after = '                        Debug.Log("SNAKE_TOUCH_LOCAL_BEST " + details.Replace("\\n", " | ") + " stored=" + PlayerPrefs.GetInt("' + best_key + '", 0));\n' + before
        code = inject_once(code, before, after)
    before = 'paused = !paused;'
    after = 'paused = !paused; Debug.Log("SNAKE_TOUCH_PAUSED " + (paused ? 1 : 0));'
    code = inject_once(code, before, after)
    # The pause guide has a compact variant on narrow screens, so the probe reads
    # the live button centres instead of assuming one fixed layout. Unity GUI
    # rects use top-left origin in the 1080 x 1920 design space.
    before = '                if (Button(strengthGuide ? pauseResume : new Rect(265, 825, 550, 90), "继续对战", new Color(.10f, .60f, .49f), strengthGuide ? pauseButtonFont : 36)) paused = false;'
    after = '''                if (strengthGuide)
                    Debug.Log("SNAKE_TOUCH_PAUSE_BUTTONS " + (int)pauseResume.center.x + " " + (int)pauseResume.center.y + " " + (int)pauseView.center.x + " " + (int)pauseView.center.y + " " + (int)pauseMenu.center.x + " " + (int)pauseMenu.center.y);
''' + before
    code = inject_once(code, before, after)
    if os.environ.get('SNAKE_TOUCH_VARY_LABELS') == '1':
        before = '            if (Button(GamePauseButton, online ? "退出" : (paused ? "继续" : "暂停"), new Color(.10f, .17f, .25f, .92f)))'
        after = '            bool diagnosticPauseRelease = Event.current.type == EventType.MouseUp && GamePauseButton.Contains(Event.current.mousePosition);\n' + before
        code = inject_once(code, before, after)
        before = '            string strengthNotice = StrengthContactNotice.Text(fixedPve, state != null ? state.tick : -1, out bool strengthWarning);'
        after = '''            // Temporary diagnostic: emulate a dynamic HUD control appearing
            // between pointer down and up without drawing on screen.
            if (diagnosticPauseRelease)
            {
                GUI.Label(new Rect(0, 0, 1, 1), "");
                Debug.Log("SNAKE_TOUCH_LAYOUT_VARIATION " + Time.frameCount);
            }
''' + before
        code = inject_once(code, before, after)
    if os.environ.get('SNAKE_TOUCH_TRACE') == '1':
        before = '            activeTouchIds.Clear();'
        after = '''            for (int ti = 0; ti < Input.touchCount; ti++)
                Debug.Log("SNAKE_TOUCH_TRACE_PHASE " + Time.frameCount + " " + Input.GetTouch(ti).fingerId + " " + Input.GetTouch(ti).phase + " active=" + dragSteering.Active + " moved=" + dragSteering.Moved);
''' + before
        code = inject_once(code, before, after)
        before = '                bool mouseUp = Event.current.type == EventType.MouseUp;'
        after = '''                Debug.Log("SNAKE_TOUCH_TRACE_GUI " + Time.frameCount + " " + Event.current.type + " pos=" + Event.current.mousePosition + " hot=" + GUIUtility.hotControl + " touches=" + activeTouches + " active=" + dragSteering.Active + " moved=" + dragSteering.Moved + " pending=" + suppressPendingDragUp + " release=" + suppressPointerUpFrame);
''' + before
        code = inject_once(code, before, after)
        before = '            bool pressed = GUI.Button(rect, text, style);'
        after = '''            bool traceButton = text == "暂停" && (Event.current.type == EventType.MouseDown || Event.current.type == EventType.MouseUp);
            if (traceButton) Debug.Log("SNAKE_TOUCH_TRACE_BUTTON_BEFORE " + Time.frameCount + " " + Event.current.type + " pos=" + Event.current.mousePosition + " hot=" + GUIUtility.hotControl);
''' + before + '''
            if (traceButton) Debug.Log("SNAKE_TOUCH_TRACE_BUTTON_AFTER " + Time.frameCount + " " + Event.current.type + " hot=" + GUIUtility.hotControl + " pressed=" + pressed);'''
        code = inject_once(code, before, after)
    if os.environ.get('SNAKE_TOUCH_COACH_SCREENSHOT'):
        # The first practice match carries a coaching card with its own 关闭提示 button, but
        # nothing proved the card is really gone afterwards instead of merely repainted somewhere
        # else. Track which card the frame actually drew so the probe can report it.
        before = '        private bool firstRun, tutorialHints = true, hasSteered, tutorialClosedLoop, tutorialRebounded, tutorialBoosted;'
        code = inject_once(code, before, '        [NonSerialized] private string diagnosticCoachCard = "none", diagnosticCoachReported = "";\n\n' + before)
        before = '''            if (showGuidance)
            {
                Panel(StrengthGuidancePanel, new Color(.025f, .08f, .14f, .90f));'''
        after = '''            diagnosticCoachCard = "none";
            if (showGuidance)
            {
                diagnosticCoachCard = "guidance";
                Panel(StrengthGuidancePanel, new Color(.025f, .08f, .14f, .90f));'''
        code = inject_once(code, before, after)
        before = '                    Panel(new Rect(100, 550, 880, 100), new Color(.025f, .08f, .14f, .90f));'
        code = inject_once(code, before, '                    diagnosticCoachCard = "first";\n' + before)
        before = '''            }
            if (!string.IsNullOrEmpty(status))
            {
                Panel(new Rect(110, 680, 860, 260)'''
        after = '''            }
            if (diagnosticCoachCard != diagnosticCoachReported)
            {
                diagnosticCoachReported = diagnosticCoachCard;
                Debug.Log("SNAKE_TOUCH_COACH visible=" + (diagnosticCoachCard == "none" ? 0 : 1) + " card=" + diagnosticCoachCard +
                    " tick=" + (state == null ? -1 : state.tick) + " hints=" + (tutorialHints ? 1 : 0) + " first=" + (firstRun ? 1 : 0));
            }
            if (!string.IsNullOrEmpty(status))
            {
                Panel(new Rect(110, 680, 860, 260)'''
        code = inject_once(code, before, after)
    if os.environ.get('SNAKE_TOUCH_REDUCED_MATCH_SCREENSHOT'):
        # 「画面特效：简洁」was only ever proven inside the settings modal. Report the flag the
        # in-match frame actually used, read back off the live renderer instead of the preference,
        # so a match screenshot can be backed by the render state that produced it.
        before = '        private bool reducedEffects;'
        code = inject_once(code, before, '        [NonSerialized] private int diagnosticReducedReported = -1;\n' + before)
        before = '            arenaRenderer.ReducedEffects = reducedEffects;'
        after = before + '''
            if (inGame && diagnosticReducedReported != (reducedEffects ? 1 : 0))
            {
                diagnosticReducedReported = reducedEffects ? 1 : 0;
                Debug.Log("SNAKE_TOUCH_REDUCED inMatch=1 renderer=" + (arenaRenderer.ReducedEffects ? 1 : 0) +
                    " hud=" + (reducedEffects ? 1 : 0) + " tick=" + (state == null ? -1 : state.tick));
            }'''
        code = inject_once(code, before, after)
    if os.environ.get('SNAKE_TOUCH_FOCUS_SCREENSHOT'):
        # 切后台/失焦时对局必须停住，否则玩家切回来会发现蛇已经撞死。Report the tick on every
        # focus and pause transition, so the probe can compare the tick before and after a blur
        # instead of trusting that Suspension was wired up.
        before = '''            appFocused = hasFocus;
            if (!hasFocus) { caveSync.Invalidate(); feedback?.SuspendAudio(); SuspendInput(); }
        }'''
        after = '''            appFocused = hasFocus;
            if (!hasFocus) { caveSync.Invalidate(); feedback?.SuspendAudio(); SuspendInput(); }
            Debug.Log("SNAKE_TOUCH_FOCUS focused=" + (hasFocus ? 1 : 0) + " suspended=" + (SimulationSuspended ? 1 : 0) +
                " flags=f" + (appFocused ? 1 : 0) + "p" + (appPaused ? 1 : 0) + "u" + (paused ? 1 : 0) + "v" + (platformVisible ? 1 : 0) + "a" + (adShowing ? 1 : 0) +
                " inGame=" + (inGame ? 1 : 0) + " tick=" + (state == null ? -1 : state.tick));
        }'''
        code = inject_once(code, before, after)
        before = '''            appPaused = isPaused;
            if (isPaused) { caveSync.Invalidate(); feedback?.SuspendAudio(); SuspendInput(); }
        }'''
        after = '''            appPaused = isPaused;
            if (isPaused) { caveSync.Invalidate(); feedback?.SuspendAudio(); SuspendInput(); }
            Debug.Log("SNAKE_TOUCH_FOCUS paused=" + (isPaused ? 1 : 0) + " suspended=" + (SimulationSuspended ? 1 : 0) +
                " flags=f" + (appFocused ? 1 : 0) + "p" + (appPaused ? 1 : 0) + "u" + (paused ? 1 : 0) + "v" + (platformVisible ? 1 : 0) + "a" + (adShowing ? 1 : 0) +
                " inGame=" + (inGame ? 1 : 0) + " tick=" + (state == null ? -1 : state.tick));
        }'''
        code = inject_once(code, before, after)
    app_path.write_text(code)
    front_path = project / 'Assets/Snake/SnakeGameFront.cs'
    front = front_path.read_text()
    if os.environ.get('SNAKE_TOUCH_GROWTH_INVALID') == '1':
        before = '                    string growth = RecordLocalGrowth(world, controlActions);'
        front = inject_once(front, before, before + '\n                    Debug.Log("SNAKE_TOUCH_GROWTH_INVALID_STORED " + PlayerPrefs.GetInt("snake.v034.localGrowthXp", -1));')
    if os.environ.get('SNAKE_TOUCH_CONNECTED_TRIAL') == '1':
        before = '                index => previewSkin = index, EquipPreviewSkin, TrialPreviewSkin);'
        after = '''                index => { previewSkin = index; Debug.Log("SNAKE_TOUCH_CONNECTED_SELECTED " + index); }, EquipPreviewSkin,
                () => { TrialPreviewSkin(); Debug.Log("SNAKE_TOUCH_CONNECTED_TRIAL skin=" + ActiveStrengthTrial + " owned=" + CurrentProfile.ownedSkins.Contains(previewSkin)); });'''
        front = inject_once(front, before, after)
    if os.environ.get('SNAKE_TOUCH_SKIN_CHECK') == '1':
        before = '                index => previewSkin = index, EquipPreviewSkin, TrialPreviewSkin);'
        after = '                index => { previewSkin = index; Debug.Log("SNAKE_TOUCH_SKIN_SELECTED " + index); }, index => { EquipPreviewSkin(index); Debug.Log("SNAKE_TOUCH_SKIN_EQUIPPED " + EffectiveSkin); }, TrialPreviewSkin);'
        front = inject_once(front, before, after)
    before = '            viewPreference = GrowthView.NextPreference(viewPreference);'
    after = before + '\n            Debug.Log("SNAKE_TOUCH_VIEW " + viewPreference);'
    front = inject_once(front, before, after)
    if os.environ.get('SNAKE_TOUCH_SETTINGS_MUTED_SCREENSHOT'):
        # The settings modal is captured, but nothing proves its rows actually flip the stored
        # preferences. Report the live state of every row together with their own screen centres,
        # so the probe taps real buttons and then reads the stored values back.
        home_path = project / 'Assets/Snake/HomeScreen.cs'
        home = home_path.read_text()
        before = '        private void BuildSettings()'
        home = inject_once(home, before, '''        [NonSerialized] private string diagnosticSettingsKey;

        private static string DiagnosticRowCentre(Text label)
        {
            var row = (RectTransform)label.transform.parent;
            var centre = row.TransformPoint(row.rect.center);
            return (int)centre.x + " " + (int)centre.y;
        }

''' + before)
        before = '            Set(settingsView, "强弱试玩视野：" + GrowthView.PreferenceLabel(viewPreference));'
        after = before + '''
            if (settingsModal != null && settingsSound != null)
            {
                var diagnosticSettingsNow = sound + "|" + music + "|" + viewPreference + "|" + reducedEffects + "|" + tutorialHints + "|" + effectsVolume;
                // Closing the modal forgets the last report, so re-opening it logs the stored
                // state again instead of staying silent on unchanged labels.
                if (!settingsModal.gameObject.activeSelf) diagnosticSettingsKey = null;
                else if (diagnosticSettingsNow != diagnosticSettingsKey)
                {
                    bool diagnosticFirstReport = diagnosticSettingsKey == null;
                    diagnosticSettingsKey = diagnosticSettingsNow;
                    if (diagnosticFirstReport)
                        Debug.Log("SNAKE_TOUCH_SETTINGS_ROWS " + DiagnosticRowCentre(settingsSound) + " " + DiagnosticRowCentre(settingsMusic) +
                            " " + DiagnosticRowCentre(settingsEffects) + " " + DiagnosticRowCentre(settingsTutorial) + " " + DiagnosticRowCentre(settingsEffectsVolume));
                    Debug.Log("SNAKE_TOUCH_SETTINGS sound=" + (sound ? 1 : 0) + " music=" + (music ? 1 : 0) + " view=" + viewPreference +
                        " effects=" + (reducedEffects ? 1 : 0) + " hints=" + (tutorialHints ? 1 : 0) + " fxVol=" + effectsVolume +
                        " | storedSound=" + PlayerPrefs.GetInt("snake.v3.sound", 1) +
                        " storedMusic=" + PlayerPrefs.GetInt("snake.v3.music", 1) +
                        " storedEffects=" + PlayerPrefs.GetInt("snake.v031.reducedEffects", 0) +
                        " storedHints=" + PlayerPrefs.GetInt("snake.v031.tutorialHints", 1) +
                        " storedFxVol=" + PlayerPrefs.GetInt("snake.v3.effectsVolume", 100));
                }
            }'''
        home_path.write_text(inject_once(home, before, after))
    if os.environ.get('SNAKE_TOUCH_REDUCED_EFFECTS') == '1':
        before = '            reducedEffects = PlayerPrefs.GetInt("snake.v031.reducedEffects", 0) != 0;'
        front = inject_once(front, before, before + '\n            reducedEffects = true; // disposable low-quality fixture')
    front_path.write_text(front)
    renderer_path = project / 'Assets/Snake/ArenaRenderer.cs'
    renderer = renderer_path.read_text()
    if os.environ.get('SNAKE_TOUCH_REFERENCE_3D') == '1':
        before = '        private readonly ArenaVisualClock visualClock = new ArenaVisualClock();'
        renderer = inject_once(renderer, before, '        private bool diagnostic3DBoundsLogged, diagnostic3DReady;\n' + before)
        before = '                        model.Show(center, characterScale, snake.angle, visualClock.Time, ReducedEffects, reaction.ScaleX, reaction.ScaleY, reaction.DamageTint,\n                            positions.Count > 1 ? positions[1] - positions[0] : Vector3.zero);'
        after = before + '''
                        if (!diagnostic3DReady && snake.id == playerId)
                        { diagnostic3DReady = true; Debug.Log("SNAKE_TOUCH_REFERENCE_3D_READY " + snake.id); }
                        if (snake.id == playerId && Time.frameCount % 6 == 0 && model.TryPose(out float tilt, out float height))
                            Debug.Log("SNAKE_TOUCH_3D_POSE " + (MotionPaused ? 1 : 0) + " " + tilt.ToString("F4", System.Globalization.CultureInfo.InvariantCulture) + " " + height.ToString("F4", System.Globalization.CultureInfo.InvariantCulture));
                        if (snake.id == playerId && ReferenceWenda3D.HeadTilt(1f, true) != 0f)
                            throw new System.InvalidOperationException("Reduced effects did not stop 3D head motion");
                        if (!diagnostic3DBoundsLogged && snake.id == playerId && TryCharacterScreenBounds(snake.id, out Rect diagnosticBounds) && diagnosticBounds.width > 0f && diagnosticBounds.height > 0f)
                        { diagnostic3DBoundsLogged = true; Debug.Log("SNAKE_TOUCH_REFERENCE_3D_BOUNDS"); }
'''
        renderer = inject_once(renderer, before, after)
    if os.environ.get('SNAKE_TOUCH_REFERENCE_EXIT_SEGMENTED') == '1' and not os.environ.get('SNAKE_TOUCH_REFERENCE_EXIT'):
        sys.exit('Segmented exit fixture requires the 3D exit diagnostic.')
    if os.environ.get('SNAKE_TOUCH_REFERENCE_EXIT'):
        if os.environ.get('SNAKE_TOUCH_REFERENCE_3D') != '1':
            sys.exit('3D exit fixture requires the reference 3D preview.')
        if os.environ.get('SNAKE_TOUCH_REFERENCE_EXIT_SEGMENTED') == '1':
            before = '                bool referenceBodyEligible = StrengthBodyVisual && characterSprite != null && Reference3DPreview &&'
            after = '                if (snake.id == playerId && positions.Count > 1) positions[1] = positions[0]; // force visual fallback\n' + before
            renderer = inject_once(renderer, before, after)
            before = '                                    Matrix4x4 shrink = Matrix4x4.Scale(new Vector3(remaining, remaining, 1f));'
            after = '                                    if (snapshot.segments.Count == 0) throw new System.InvalidOperationException("Empty segmented exit");\n                                    Debug.Log("SNAKE_TOUCH_REFERENCE_EXIT_SEGMENTS " + snapshot.segments.Count);\n' + before
            renderer = inject_once(renderer, before, after)
        before = '        private readonly ArenaVisualClock visualClock = new ArenaVisualClock();'
        renderer = inject_once(renderer, before, '        private float diagnosticExitAt = -1f, diagnosticExitHoldUntil;\n        private bool diagnosticExitMid, diagnosticExitEnd;\n' + before)
        before = '                visualClock.Advance(Time.deltaTime, MotionPaused);'
        renderer = inject_once(renderer, before, '                visualClock.Advance(Time.deltaTime, MotionPaused || Time.realtimeSinceStartup < diagnosticExitHoldUntil);')
        before = '            foreach (var snake in state.snakes)\n            {\n                if (!snake.alive)'
        after = '''            if (diagnostic3DReady && diagnosticExitAt < 0f) diagnosticExitAt = Time.realtimeSinceStartup + 1.5f;
            if (diagnosticExitAt > 0f && Time.realtimeSinceStartup >= diagnosticExitAt)
                foreach (var item in state.snakes) if (item.id == playerId) item.alive = false; // presentation-only fixture
''' + before
        renderer = inject_once(renderer, before, after)
        before = '                            visibleReferenceModels.Add(snake.id);'
        after = before + '''
                            if (!diagnosticExitMid && snake.id == playerId && progress >= .35f)
                            { diagnosticExitMid = true; diagnosticExitHoldUntil = Time.realtimeSinceStartup + 1f; Debug.Log("SNAKE_TOUCH_REFERENCE_EXIT_MID"); }
'''
        renderer = inject_once(renderer, before, after)
        before = '                        else { referenceExitPoses.Remove(snake.id); referenceBodySnapshots.Remove(snake.id); }'
        after = before + '''
                        if (diagnosticExitMid && !exiting && !diagnosticExitEnd && snake.id == playerId)
                        { diagnosticExitEnd = true; Debug.Log("SNAKE_TOUCH_REFERENCE_EXIT_END"); }
'''
        renderer = inject_once(renderer, before, after)
    if os.environ.get('SNAKE_TOUCH_STRENGTH_GLOW_DIR'):
        before = '        private readonly ArenaVisualClock visualClock = new ArenaVisualClock();'
        renderer = inject_once(renderer, before, '        private float diagnosticGlowStart = -1f;\n        private int diagnosticGlowStage = -1;\n' + before)
        before = '                var appearance = StrengthBodyVisual ? StrengthAppearance.FromDefense(snake.strengthHeadDefense, snake.strengthTailDefense, snake.strengthEffectFactor)'
        after = '''                if (StrengthBodyVisual && snake.id == playerId && state.phase == "running")
                {
                    ReducedEffects = true;
                    if (diagnosticGlowStart < 0f) diagnosticGlowStart = Time.realtimeSinceStartup;
                    int stage = Time.realtimeSinceStartup - diagnosticGlowStart < 4f ? 0 : 1;
                    snake.strengthHeadDefense = stage == 0 ? 100 : 200;
                    snake.strengthTailDefense = stage == 0 ? 55 : 110;
                    snake.strengthEffectFactor = 1000;
                    if (stage != diagnosticGlowStage)
                    { diagnosticGlowStage = stage; Debug.Log("SNAKE_TOUCH_GLOW_STAGE " + stage); }
                }
''' + before
        renderer = inject_once(renderer, before, after)
    if os.environ.get('SNAKE_TOUCH_FIRST_BITE_SCREENSHOT'):
        before = '        private readonly ArenaVisualClock visualClock = new ArenaVisualClock();'
        renderer = inject_once(renderer, before, '        private bool diagnosticFirstBiteLogged;\n' + before)
        before = '            firstBiteRing.enabled = guideFound;'
        after = before + '''
            if (guideFound && !diagnosticFirstBiteLogged)
            { diagnosticFirstBiteLogged = true; Debug.Log("SNAKE_TOUCH_FIRST_BITE " + guidePoint.x + " " + guidePoint.z); }
'''
        if os.environ.get('SNAKE_TOUCH_FIRST_BITE_DISTANT') == '1':
            after = after.replace('diagnosticFirstBiteLogged = true;', '''if (guideDistance <= 100f || guideDistance >= 225f)
                throw new System.InvalidOperationException("Distant guide did not select the expected range");
                Vector3 screenPoint = view.WorldToScreenPoint(guidePoint + Vector3.up * .04f);
                if (!FirstBiteClearOfHud(screenPoint, FirstBiteHudBounds, guideScreenHeight * .45f / Mathf.Max(.01f, view.orthographicSize)))
                    throw new System.InvalidOperationException("Distant guide overlaps fixed HUD");
                diagnosticFirstBiteLogged = true;''')
        renderer = inject_once(renderer, before, after)
    if os.environ.get('SNAKE_TOUCH_FRUIT_SCREENSHOT'):
        before = '        private readonly ArenaVisualClock visualClock = new ArenaVisualClock();'
        renderer = inject_once(renderer, before, '        private bool diagnosticFruitFrozen;\n' + before)
        before = '                visualClock.Advance(Time.deltaTime, MotionPaused);'
        renderer = inject_once(renderer, before, '                visualClock.Advance(Time.deltaTime, MotionPaused || diagnosticFruitFrozen);')
        before = '            float fruitAge = visualClock.Time - strengthFruitStarted;'
        after = before + '''
            if (!diagnosticFruitFrozen && strengthFruitStarted >= 0f && fruitAge >= .2f && fruitAge < .45f)
            { diagnosticFruitFrozen = true; Debug.Log("SNAKE_TOUCH_FRUIT_REAL tick=" + seenStrengthFruitTick + " additional=" + additionalFruitCount); }
'''
        renderer = inject_once(renderer, before, after)
    if os.environ.get('SNAKE_TOUCH_LEVEL_SPARKS') == '1':
        before = '        private readonly ArenaVisualClock visualClock = new ArenaVisualClock();'
        renderer = inject_once(renderer, before, '        private bool diagnosticLevelSparkLogged;\n' + before)
        before = '            DrawStrengthImpact(strengthAttackRing, strengthAttackPoint, strengthAttackStarted, streak: strengthAttackStreak);'
        after = '''            if (!diagnosticLevelSparkLogged && strengthLevelRing.enabled && seenStrengthLevelTick == state.tick)
            { diagnosticLevelSparkLogged = true; Debug.Log("SNAKE_TOUCH_LEVEL_SPARKS " + state.tick + " " + sparks.Count); }
''' + before
        renderer = inject_once(renderer, before, after)
    if os.environ.get('SNAKE_TOUCH_NAMEPLATE_CHECK') == '1':
        before = '        public bool TryCharacterScreenBounds(string id, out Rect screenBounds)'
        after = '''        // Disposable fixture: place real opponent artwork over the natural player label.
        public void DiagnosticMoveArtwork(string own, string opponent)
        {
            if (view == null || !view.orthographic || !characters.TryGetValue(own, out var player) ||
                !characters.TryGetValue(opponent, out var other) || player == null || other == null ||
                !TryCharacterScreenBounds(own, out Rect ownBounds)) return;
            other.transform.localScale *= .35f;
            if (!TryCharacterScreenBounds(opponent, out Rect otherBounds)) return;
            float scale = Mathf.Min(Screen.width / 1080f, Screen.height / 1920f);
            float pixelsPerUnit = view.pixelHeight / (2f * view.orthographicSize);
            if (pixelsPerUnit <= 0) return;
            Vector2 wanted = new Vector2(ownBounds.center.x + 20 * scale, ownBounds.yMax + 62 * scale);
            Vector2 delta = wanted - otherBounds.center;
            other.transform.position += view.transform.right * (delta.x / pixelsPerUnit) + view.transform.up * (delta.y / pixelsPerUnit);
        }
''' + before
        renderer = inject_once(renderer, before, after)
    before = '            else view.orthographicSize = Mathf.Lerp(view.orthographicSize, targetSize, 1f - Mathf.Exp(-2.5f * zoomDelta));'
    after = before + '\n                if (MotionPaused && adjustingPausedView) Debug.Log("SNAKE_TOUCH_ZOOM " + view.orthographicSize.ToString("F3", System.Globalization.CultureInfo.InvariantCulture));'
    renderer_path.write_text(inject_once(renderer, before, after))
    output = temp / 'webgl'; stamp = temp / 'built'; log = temp / 'build.log'
    env = dict(os.environ, SNAKE_BUILD_OUTPUT=str(output), SNAKE_BUILD_STAMP=str(stamp),
               SNAKE_INCLUDE_REFERENCE_ASSETS='1' if os.environ.get('SNAKE_TOUCH_REFERENCE') == '1' else '0')
    command = [str(editor), '-batchmode', '-nographics', '-quit', '-projectPath', str(project), '-buildTarget', 'WebGL',
               '-executeMethod', 'SnakeClub.Editor.SnakeBuilder.BuildWebGL', '-logFile', str(log)]
    print('Building an isolated, non-graphical touch diagnostic...', flush=True)
    result = subprocess.run(command, env=env, timeout=420, check=False)
    if result.returncode or not stamp.exists():
        lines = log.read_text(errors='replace').splitlines() if log.exists() else []
        errors = [line for line in lines if 'error CS' in line or 'Exception:' in line or 'error :' in line]
        print('\n'.join(errors[-25:] or lines[-80:]), file=sys.stderr)
        sys.exit(result.returncode or 1)
    server = ThreadingHTTPServer(('127.0.0.1', 0), partial(Handler, directory=str(output)))
    thread = threading.Thread(target=server.serve_forever, daemon=True); thread.start()
    try:
        print('Testing actual touch inputs in muted headless Chrome...', flush=True)
        # A full probe replays every touch and growth assertion twice, which gets
        # close to the old 120 s ceiling on a loaded machine; the ceiling is a
        # guard against a wedged browser, not a speed assertion, so it is generous
        # and overridable for slow CI or concurrent runs.
        slow = os.environ.get('SNAKE_TOUCH_EXHAUSTED_SCREENSHOT') or os.environ.get('SNAKE_TOUCH_CANCEL_LOOPS')
        budget = int(os.environ.get('SNAKE_TOUCH_PROBE_TIMEOUT', '240' if slow else '200'))
        for attempt in range(2):
            try:
                result = subprocess.run(['node', str(root / 'scripts/fullscreen-touch-webgl-probe.cjs'), str(chrome),
                                         'http://127.0.0.1:' + str(server.server_port) + '/'],
                                        capture_output=True, text=True, timeout=budget, check=False)
            except subprocess.TimeoutExpired:
                sys.exit('Touch diagnostic run %d exceeded %d s; raise SNAKE_TOUCH_PROBE_TIMEOUT if the machine is slow.'
                         % (attempt + 1, budget))
            if result.returncode:
                error = result.stderr if len(result.stderr) <= 5000 else result.stderr[:1000] + '\n...\n' + result.stderr[-4000:]
                sys.exit('Touch diagnostic run ' + str(attempt + 1) + ' failed:\n' + result.stdout[-2000:] + error)
            print('Run ' + str(attempt + 1) + ':\n' + result.stdout.strip(), flush=True)
    finally:
        server.shutdown(); server.server_close(); thread.join(timeout=5)
