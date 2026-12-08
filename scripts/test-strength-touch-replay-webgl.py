#!/usr/bin/env python3
"""Replay a real touch-controlled strength match across WebGL and desktop .NET.

Temporary instrumentation records actual simulation inputs in a disposable build.
By default an upward first drag and a fixed seed exercise recovery. Set
SNAKE_STRENGTH_OPENING_LEFT=1 to check the capped leftward opening.
Set SNAKE_STRENGTH_CAPTURE_TIMER=1 and SNAKE_STRENGTH_CAPTURE_DIR to
inspect an actual five-second timer and count any countdown sound events.
Set SNAKE_STRENGTH_NORMAL_BEST=1 to check the local record on a normal run.
Set SNAKE_STRENGTH_NORMAL_WAIT=1 to check first-input waiting on a normal run.
Set SNAKE_STRENGTH_REQUIRE_PROTECTED_BITE=1 to require a real protected first bite.
Set SNAKE_STRENGTH_CHECK_BODY_SMOOTHING=1 to measure actual body and head positions during play.
Set SNAKE_STRENGTH_CAPTURE_TURNS=1 with SNAKE_STRENGTH_CAPTURE_DIR to inspect simulated turns.
Add SNAKE_STRENGTH_FREEZE_TURNS=1 to hold the actual turn briefly for capture.
Set SNAKE_STRENGTH_CAPTURE_PROTECTION_TRANSITION=1 with capture dir to inspect the two birth-shield cues.
Set SNAKE_STRENGTH_CAPTURE_MULTI_FRUIT=1 and SNAKE_STRENGTH_CAPTURE_DIR to
capture an actual same-step multi-fruit effect without freezing the match.
Set SNAKE_STRENGTH_CAPTURE_FIRST_BITE=1 and SNAKE_STRENGTH_CAPTURE_DIR to
capture an actual first-bite guide without freezing or repositioning snakes.
Set SNAKE_STRENGTH_CAPTURE_HEAD_THREAT=1 and SNAKE_STRENGTH_CAPTURE_DIR to
observe an actual stronger-head warning during an unmodified match; the
asynchronous screenshot may be taken after the warning has disappeared.
Add SNAKE_STRENGTH_FREEZE_HEAD_THREAT=1 to freeze the simulation briefly only
after that real event, so a screenshot can inspect the triggered frame.
Add SNAKE_STRENGTH_CAPTURE_RECENT_HEAD=1 to capture the past-tense cue after
the actual threat ends, without freezing the match.
Alternatively set SNAKE_STRENGTH_CAPTURE_SUPPRESSED_HEAD=1 to inspect when
actual combat or recovery feedback takes priority over the recent cue.
Set SNAKE_STRENGTH_REQUIRE_DAMAGE_WITH_RECOVERY=1 to require that real damage
and recovery guidance are shown together at least once in the match.
Set SNAKE_STRENGTH_OPPORTUNITY=1 to test the isolated spawn candidate.
Set SNAKE_STRENGTH_LOCAL_GROWTH=1 to test the device-only growth candidate.
Set SNAKE_STRENGTH_MULTI_OPENING=1 to test the four-direction opening candidate.
Add SNAKE_STRENGTH_DEFAULT_GROWTH=1 to test the actual default offline entry.
Add SNAKE_STRENGTH_FRESH_GROWTH=1 to exercise a fresh level-one player.
This does not replace device, Douyin or multitouch hardware validation.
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
from headless_process import run_headless

opportunity = os.environ.get('SNAKE_STRENGTH_OPPORTUNITY', '0')
if opportunity not in ('0', '1'): sys.exit('SNAKE_STRENGTH_OPPORTUNITY must be 0 or 1.')
growth = os.environ.get('SNAKE_STRENGTH_LOCAL_GROWTH', '0')
if growth not in ('0', '1') or (growth == '1' and opportunity == '1'):
    sys.exit('SNAKE_STRENGTH_LOCAL_GROWTH must be 0 or 1 and cannot combine with opportunity.')
multi_opening = os.environ.get('SNAKE_STRENGTH_MULTI_OPENING', '0')
if multi_opening not in ('0', '1') or (multi_opening == '1' and opportunity == '1'):
    sys.exit('SNAKE_STRENGTH_MULTI_OPENING must be 0 or 1 and cannot combine with opportunity.')
protected_bite = os.environ.get('SNAKE_STRENGTH_PROTECTED_BITE', '0')
default_growth = os.environ.get('SNAKE_STRENGTH_DEFAULT_GROWTH', '0')
if default_growth not in ('0', '1') or (default_growth == '1' and (growth != '1' or multi_opening != '1' or protected_bite != '1')):
    sys.exit('Default growth test requires the protected multi-opening growth rules.')
replay_protected = os.environ.get('SNAKE_STRENGTH_REPLAY_PROTECTED', '0')
require_protected_bite = os.environ.get('SNAKE_STRENGTH_REQUIRE_PROTECTED_BITE', '0')
if require_protected_bite not in ('0', '1') or (require_protected_bite == '1' and protected_bite != '1'):
    sys.exit('Protected bite evidence requires the protected-bite candidate.')
if replay_protected not in ('0', '1') or (replay_protected == '1' and protected_bite != '1'):
    sys.exit('Protected replay requires the protected-bite candidate.')
if protected_bite not in ('0', '1') or (protected_bite == '1' and (growth != '1' or multi_opening != '1')):
    sys.exit('Protected bite requires the local-growth and multi-opening candidates.')
if os.environ.get('SNAKE_STRENGTH_CAPTURE_PROTECTION_TRANSITION') == '1':
    if protected_bite != '1' or not os.environ.get('SNAKE_STRENGTH_CAPTURE_DIR') or os.environ.get('SNAKE_STRENGTH_NORMAL_WAIT') == '1':
        sys.exit('Protection transition capture requires protected first-run candidate and capture directory.')
fresh_growth = os.environ.get('SNAKE_STRENGTH_FRESH_GROWTH', '0')
if fresh_growth not in ('0', '1') or (fresh_growth == '1' and (growth != '1' or replay_protected == '1')):
    sys.exit('Fresh growth requires a normal local-growth match.')
initial_growth = 0 if fresh_growth == '1' else 1049
initial_level = 1 + initial_growth // 50
root = Path(__file__).resolve().parent.parent
editor = Path(os.environ.get('UNITY_EDITOR', '/Applications/Unity/Hub/Editor/6000.0.85f2/Unity.app/Contents/MacOS/Unity'))
chrome = Path(os.environ.get('SNAKE_CHROME', '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome'))
if not editor.is_file() or not chrome.is_file():
    sys.exit('Unity Editor or Chrome not found; set UNITY_EDITOR and SNAKE_CHROME.')
try:
    match_timeout = int(os.environ.get('SNAKE_STRENGTH_MATCH_TIMEOUT_SECONDS', '600'))
except ValueError:
    sys.exit('SNAKE_STRENGTH_MATCH_TIMEOUT_SECONDS must be an integer from 60 to 900.')
if not 60 <= match_timeout <= 900:
    sys.exit('SNAKE_STRENGTH_MATCH_TIMEOUT_SECONDS must be an integer from 60 to 900.')
opening_left = os.environ.get('SNAKE_STRENGTH_OPENING_LEFT', '0')
if opening_left not in ('0', '1'):
    sys.exit('SNAKE_STRENGTH_OPENING_LEFT must be 0 or 1.')
if os.environ.get('SNAKE_STRENGTH_FREEZE_TURNS') == '1' and (opening_left == '1' or default_growth != '1' or fresh_growth != '1'):
    sys.exit('Frozen turn capture requires the fresh default entry and upward opening.')
require_recovery = os.environ.get('SNAKE_STRENGTH_REQUIRE_RECOVERY', '1')
if require_recovery not in ('0', '1'):
    sys.exit('SNAKE_STRENGTH_REQUIRE_RECOVERY must be 0 or 1.')
if os.environ.get('SNAKE_STRENGTH_REQUIRE_DAMAGE_WITH_RECOVERY') == '1' and require_recovery != '1':
    sys.exit('Damage-with-recovery validation requires recovery validation.')
require_protection_cue = os.environ.get('SNAKE_STRENGTH_REQUIRE_PROTECTION_CUE', '1')
if require_protection_cue not in ('0', '1'):
    sys.exit('SNAKE_STRENGTH_REQUIRE_PROTECTION_CUE must be 0 or 1.')
weak_edge_capture = os.environ.get('SNAKE_WEAK_EDGE_CAPTURE_DIR', '')
body_edge_capture = os.environ.get('SNAKE_BODY_THREAT_CAPTURE_DIR', '')
if os.environ.get('SNAKE_STRENGTH_CAPTURE_TURNS') == '1' and not os.environ.get('SNAKE_STRENGTH_CAPTURE_DIR'):
    sys.exit('Turn capture requires SNAKE_STRENGTH_CAPTURE_DIR.')
if os.environ.get('SNAKE_STRENGTH_FREEZE_TURNS') == '1' and os.environ.get('SNAKE_STRENGTH_CAPTURE_TURNS') != '1':
    sys.exit('Frozen turns require turn capture.')
if os.environ.get('SNAKE_STRENGTH_CAPTURE_MULTI_FRUIT') == '1' and not os.environ.get('SNAKE_STRENGTH_CAPTURE_DIR'):
    sys.exit('SNAKE_STRENGTH_CAPTURE_MULTI_FRUIT requires SNAKE_STRENGTH_CAPTURE_DIR.')
if os.environ.get('SNAKE_STRENGTH_CAPTURE_FIRST_BITE') == '1' and not os.environ.get('SNAKE_STRENGTH_CAPTURE_DIR'):
    sys.exit('SNAKE_STRENGTH_CAPTURE_FIRST_BITE requires SNAKE_STRENGTH_CAPTURE_DIR.')
if os.environ.get('SNAKE_STRENGTH_CAPTURE_HEAD_THREAT') == '1' and not os.environ.get('SNAKE_STRENGTH_CAPTURE_DIR'):
    sys.exit('SNAKE_STRENGTH_CAPTURE_HEAD_THREAT requires SNAKE_STRENGTH_CAPTURE_DIR.')
if os.environ.get('SNAKE_STRENGTH_FREEZE_HEAD_THREAT') == '1' and os.environ.get('SNAKE_STRENGTH_CAPTURE_HEAD_THREAT') != '1':
    sys.exit('SNAKE_STRENGTH_FREEZE_HEAD_THREAT requires head-threat capture.')
if os.environ.get('SNAKE_STRENGTH_CAPTURE_RECENT_HEAD') == '1' and os.environ.get('SNAKE_STRENGTH_CAPTURE_HEAD_THREAT') != '1':
    sys.exit('SNAKE_STRENGTH_CAPTURE_RECENT_HEAD requires head-threat capture.')
if os.environ.get('SNAKE_STRENGTH_CAPTURE_SUPPRESSED_HEAD') == '1' and os.environ.get('SNAKE_STRENGTH_CAPTURE_HEAD_THREAT') != '1':
    sys.exit('SNAKE_STRENGTH_CAPTURE_SUPPRESSED_HEAD requires head-threat capture.')
if os.environ.get('SNAKE_STRENGTH_CAPTURE_SUPPRESSED_HEAD') == '1' and os.environ.get('SNAKE_STRENGTH_CAPTURE_RECENT_HEAD') == '1':
    sys.exit('Choose either displayed or suppressed recent-head capture.')
# The default recovery scenario holds the simulation at tick 9 until the
# actual touch arrives. Custom seeds and visual capture scenarios stay natural.
pin_opening = (require_recovery == '1' and opening_left == '0' and
               'SNAKE_STRENGTH_SEED' not in os.environ and not weak_edge_capture and not body_edge_capture and
               os.environ.get('SNAKE_STRENGTH_CAPTURE_FRUIT') != '1' and
               os.environ.get('SNAKE_STRENGTH_CAPTURE_FADE') != '1')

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
        sys.exit('Input diagnostic hook changed; inspect and update the fixture: ' + repr(before[:140]))
    return code.replace(before, after, 1)

with tempfile.TemporaryDirectory(prefix='snake-strength-input-') as directory:
    temp = Path(directory)
    project = temp / 'project'; project.mkdir()
    for name in ('Assets', 'Packages', 'ProjectSettings'):
        shutil.copytree(root / 'unity' / name, project / name,
                        ignore=shutil.ignore_patterns('ByteGame', 'ByteGame.meta', 'ReferenceSkins', 'ReferenceSkins.meta', '.DS_Store'))
    config_path = project / 'Assets/Resources/GameConfig.json'
    config = json.loads(config_path.read_text())
    config.update(serverUrl='', apiUrl='', allowDevLogin=False, allowReferenceSkinPreview=False,
                  experimentalFixedPve=(default_growth != '1'), experimentalStrengthPve=(default_growth != '1'), experimentalOpportunitySpawn=(opportunity == '1'), experimentalLocalGrowth=(growth == '1' and default_growth != '1'), experimentalMultiOpening=(multi_opening == '1' and default_growth != '1'), experimentalProtectedBite=(protected_bite == '1' and default_growth != '1'), experimentalFixedPveServer=False, experimentalStrengthPveServer=False, experimentalComparison=False)
    config_path.write_text(json.dumps(config, ensure_ascii=False, indent=2) + '\n')
    app_path = project / 'Assets/Snake/SnakeGameApp.cs'
    code = app_path.read_text()
    if os.environ.get('SNAKE_STRENGTH_FREEZE_TURNS') == '1':
        before = '        [NonSerialized] private bool initializedInDomain;'
        code = inject_once(code, before, '        private int diagnosticTurnHeading = -1, diagnosticTurnSteps, diagnosticTurns;\n        private float diagnosticTurnFreezeUntil;\n' + before)
        before = '            while (stepTimer >= .05f && !fixedPve.Finished)\n            {\n'
        code = inject_once(code, before, before + '                if (diagnosticTurnFreezeUntil > Time.realtimeSinceStartup) { stepTimer = 0; return; }\n')
        before = '                state = fixedPve.RenderState();\n                strengthProtectionNotice.Observe(fixedPve, state, playerId);'
        after = '''                state = fixedPve.RenderState();
                if (diagnosticTurns < 2 && heading == (diagnosticTurns == 0 ? 128 : 192))
                {
                    if (diagnosticTurnHeading != heading) { diagnosticTurnHeading = heading; diagnosticTurnSteps = 0; }
                    if (++diagnosticTurnSteps == 12)
                    {
                        diagnosticTurns++;
                        diagnosticTurnFreezeUntil = Time.realtimeSinceStartup + 8f;
                        Debug.Log("SNAKE_TOUCH_FROZEN_TURN " + fixedPve.Tick + " " + heading);
                    }
                }
                strengthProtectionNotice.Observe(fixedPve, state, playerId);'''
        code = inject_once(code, before, after)
    if os.environ.get('SNAKE_STRENGTH_CAPTURE_HEAD_THREAT') == '1':
        freeze_head_threat = os.environ.get('SNAKE_STRENGTH_FREEZE_HEAD_THREAT') == '1'
        before = '        [NonSerialized] private bool initializedInDomain;'
        fields = '        private bool diagnosticHeadThreatLogged;\n'
        if os.environ.get('SNAKE_STRENGTH_CAPTURE_RECENT_HEAD') == '1':
            fields += '        private bool diagnosticRecentHeadLogged;\n'
        if os.environ.get('SNAKE_STRENGTH_CAPTURE_SUPPRESSED_HEAD') == '1':
            fields += '        private bool diagnosticSuppressedHeadLogged;\n'
        if freeze_head_threat:
            fields += '        private float diagnosticHeadThreatFreezeUntil;\n'
        code = inject_once(code, before, fields + before)
        if freeze_head_threat:
            before = '            if (fixedPve == null || !inGame || SimulationSuspended || WaitingForInitialControl) return;'
            code = inject_once(code, before, before + '\n            if (Time.realtimeSinceStartup < diagnosticHeadThreatFreezeUntil) { stepTimer = 0; return; }')
        before = '            if (strengthHeadWarning)\n'
        after = '''            if (strengthHeadWarning && !diagnosticHeadThreatLogged && Event.current.type == EventType.Repaint)
            {
                var arrow = (LineRenderer)typeof(ArenaRenderer).GetField("dangerArrow", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(arenaRenderer);
                if (arrow.enabled)
                {
                    diagnosticHeadThreatLogged = true; HEAD_THREAT_FREEZE
                    var camera = (Camera)typeof(ArenaRenderer).GetField("view", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(arenaRenderer);
                    Vector3 tip = camera.WorldToScreenPoint(arrow.GetPosition(1));
                    Debug.Log("SNAKE_TOUCH_REAL_HEAD_THREAT " + state.tick + " " + state.strengthHeadThreat + " tip=" +
                        tip.x.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + "," +
                        (Screen.height - tip.y).ToString("F1", System.Globalization.CultureInfo.InvariantCulture));
                }
            }
''' + before
        after = after.replace('HEAD_THREAT_FREEZE', 'diagnosticHeadThreatFreezeUntil = Time.realtimeSinceStartup + 2f;' if freeze_head_threat else '')
        if os.environ.get('SNAKE_STRENGTH_CAPTURE_RECENT_HEAD') == '1':
            after = after.replace(before, '''            if (recentHeadWarning && !diagnosticRecentHeadLogged && Event.current.type == EventType.Repaint)
            { diagnosticRecentHeadLogged = true; Debug.Log("SNAKE_TOUCH_RECENT_HEAD " + state.tick); }
''' + before)
        if os.environ.get('SNAKE_STRENGTH_CAPTURE_SUPPRESSED_HEAD') == '1':
            after = after.replace(before, '''            if (recentHeadEvent && !recentHeadWarning && !diagnosticSuppressedHeadLogged && Event.current.type == EventType.Repaint)
            {
                diagnosticSuppressedHeadLogged = true;
                Debug.Log("SNAKE_TOUCH_SUPPRESSED_HEAD " + state.tick + " recovery=" + showRecovery + " contact=" + showContactNotice + " body=" + strengthBodyWarning);
            }
''' + before)
        code = inject_once(code, before, after)
    if os.environ.get('SNAKE_STRENGTH_CAPTURE_FIRST_BITE') == '1':
        before = '        [NonSerialized] private bool initializedInDomain;'
        code = inject_once(code, before, '        private bool diagnosticFirstBiteCoachLogged;\n' + before)
        before = '            if (showFirstBiteCoach) showStrengthIntro = false;'
        after = '''            if (showFirstBiteCoach && !diagnosticFirstBiteCoachLogged && Event.current.type == EventType.Repaint)
            { diagnosticFirstBiteCoachLogged = true; Debug.Log("SNAKE_TOUCH_REAL_FIRST_BITE " + state.tick + " " + arenaRenderer.FirstBiteTarget(state)); }
''' + before
        code = inject_once(code, before, after)
    # Historical fixtures require a fixed amount of automatic movement before
    # their first drag. Bypass only in this disposable diagnostic build; a
    # regular unpinned run exercises the actual first-input waiting behavior.
    normal_best = os.environ.get('SNAKE_STRENGTH_NORMAL_BEST') == '1'
    legacy_opening_fixture = ((normal_best and multi_opening != '1') or pin_opening or opening_left == '1' or weak_edge_capture or body_edge_capture or
                              os.environ.get('SNAKE_STRENGTH_CAPTURE_FRUIT') == '1' or
                              os.environ.get('SNAKE_STRENGTH_CAPTURE_FADE') == '1')
    if legacy_opening_fixture:
        before = '''        private bool WaitingForInitialControl => inGame && (defaultStrengthPractice || (api != null && api.Config.StrengthPvePreview)) && activeRun == null &&
            fixedPve != null && fixedPve.Tick == 0 && !hasSteered && controlActions == 0;'''
        code = inject_once(code, before, '        private bool WaitingForInitialControl => false;')
        print('Diagnostic run without first-input waiting for the selected normal-round fixture.' if normal_best else 'Historical diagnostic fixture: first-input waiting bypassed in the temporary build.', flush=True)
    if normal_best or os.environ.get('SNAKE_STRENGTH_NORMAL_WAIT') == '1':
        before = '            var profile = run != null && !strengthRun && !localStrengthRun ? run.startConfig.MatchProfile() : practiceProfile;'
        code = inject_once(code, before, '            firstRun = false; // select ordinary rules; do not alter the simulation\n' + before)
    before = '        [NonSerialized] private bool initializedInDomain;'
    after = '        private bool touchDiagnosticHome;\n' + before
    code = inject_once(code, before, after)
    before = '                    if (resultVisible)\n                    {\n                        SnakeState own = state.snakes.Find(s => s.id == playerId);'
    best_key = 'snake.v3.bestBites.multiOpening1' if multi_opening == '1' else 'snake.v3.bestBites.v16'
    home_record_log = ' Debug.Log("SNAKE_TOUCH_STORED_BEST " + PlayerPrefs.GetInt("' + best_key + '", 0));' if normal_best else ''
    if growth == '1': home_record_log += ' Debug.Log("SNAKE_TOUCH_STORED_GROWTH " + PlayerPrefs.GetInt("snake.v034.localGrowthXp", 0));'
    after = '                    if (homeVisible && frontPage == "home" && !touchDiagnosticHome) { touchDiagnosticHome = true; Debug.Log("SNAKE_TOUCH_HOME");' + home_record_log + ' }\n' + before
    code = inject_once(code, before, after)
    before = '        [NonSerialized] private bool initializedInDomain;'
    after = '        private int strengthDiagnosticSeed;\n' + before
    code = inject_once(code, before, after)
    if os.environ.get('SNAKE_STRENGTH_CAPTURE_TIMER') == '1':
        before = '        [NonSerialized] private bool initializedInDomain;'
        code = inject_once(code, before, '        private bool strengthDiagnosticTimer;\n' + before)
        before = '            bool urgent = RoundTimerPresentation.IsUrgent(state);'
        after = '''            if (!strengthDiagnosticTimer && state != null && state.phase == "running" && state.remaining <= 5f && state.remaining > 4f && Event.current.type == EventType.Repaint)
            { strengthDiagnosticTimer = true; Debug.Log("SNAKE_TOUCH_REAL_TIMER " + state.tick + " " + state.remaining); }
''' + before
        code = inject_once(code, before, after)
        feedback_path = project / 'Assets/Snake/ArenaFeedback.cs'
        feedback = feedback_path.read_text()
        before = '            if (output == null || clip == null) return;'
        after = before + '\n            if (clip == countdown) Debug.Log("SNAKE_TOUCH_COUNTDOWN " + cursor.LastTick);'
        feedback_path.write_text(inject_once(feedback, before, after))
    if os.environ.get('SNAKE_STRENGTH_CHECK_BODY_SMOOTHING') == '1':
        renderer_path = project / 'Assets/Snake/ArenaRenderer.cs'
        renderer = renderer_path.read_text()
        before = '        private readonly ArenaVisualClock visualClock = new ArenaVisualClock();'
        fields = '        private int diagnosticBodySamples, diagnosticBodyShifted, diagnosticBodyMax, diagnosticHeadMax;\n        private bool diagnosticBodyReported;\n'
        renderer = inject_once(renderer, before, fields + before)
        before = '                // Segment rotation must use the current positions of both'
        after = '''                if (StrengthBodyVisual && snake.id == playerId && state.phase == "running" &&
                    state.tick > 0 && advancingVisualFrame && positions.Count > 1)
                {
                    Point actualBody = snake.segments[1]; Vector3 drawnBody = positions[1];
                    int offset = Mathf.RoundToInt(Vector2.Distance(new Vector2(drawnBody.x, drawnBody.z), new Vector2(actualBody.x, actualBody.y)) * 1000000f);
                    Point measuredHead = snake.segments[0]; Vector3 drawnHead = positions[0];
                    int headOffset = Mathf.RoundToInt(Vector2.Distance(new Vector2(drawnHead.x, drawnHead.z), new Vector2(measuredHead.x, measuredHead.y)) * 1000000f);
                    diagnosticBodySamples++; if (offset > 100) diagnosticBodyShifted++;
                    diagnosticBodyMax = Mathf.Max(diagnosticBodyMax, offset); diagnosticHeadMax = Mathf.Max(diagnosticHeadMax, headOffset);
                    if (!diagnosticBodyReported && state.tick >= 200)
                    {
                        diagnosticBodyReported = true;
                        Debug.Log("SNAKE_TOUCH_BODY_SMOOTH " + diagnosticBodySamples + " " + diagnosticBodyShifted + " " + diagnosticBodyMax + " " + diagnosticHeadMax);
                    }
                }
''' + before
        renderer_path.write_text(inject_once(renderer, before, after))
    if os.environ.get('SNAKE_STRENGTH_CAPTURE_MULTI_FRUIT') == '1':
        renderer_path = project / 'Assets/Snake/ArenaRenderer.cs'
        renderer = renderer_path.read_text()
        before = '        private LineRenderer strengthFruitRing;'
        renderer = inject_once(renderer, before, '        private bool diagnosticMultiFruit;\n' + before)
        before = '            SnakeState levelPlayer = null;'
        after = '''            if (!diagnosticMultiFruit && strengthFruitRing.enabled && additionalFruitCount > 0)
            { diagnosticMultiFruit = true; Debug.Log("SNAKE_TOUCH_REAL_MULTI_FRUIT " + state.strengthFruitTick + " " + (additionalFruitCount + 1)); }
''' + before
        renderer_path.write_text(inject_once(renderer, before, after))
    before = '        [NonSerialized] private bool initializedInDomain;'
    after = '        private bool strengthDiagnosticOpeningLogged;\n' + before
    code = inject_once(code, before, after)
    before = '        [NonSerialized] private bool initializedInDomain;'
    after = '        private string strengthDiagnosticCue, strengthDiagnosticRecovery, strengthDiagnosticBoost;\n' + before
    code = inject_once(code, before, after)
    if weak_edge_capture:
        before = '        [NonSerialized] private bool initializedInDomain;'
        code = inject_once(code, before, '        private bool strengthDiagnosticWeakDrawn;\n' + before)
        before = '                else if (!DrawWeakBodyEdge(state)) DrawOpponentEdge(state);'
        after = '''                else
                {
                    bool diagnosticWeakDrawn = DrawWeakBodyEdge(state);
                    if (Event.current.type == EventType.Repaint && !diagnosticWeakDrawn && strengthDiagnosticWeakDrawn)
                    { strengthDiagnosticWeakDrawn = false; Debug.Log("SNAKE_TOUCH_WEAK_EDGE_HIDDEN " + state.tick); }
                    if (!diagnosticWeakDrawn) DrawOpponentEdge(state);
                }'''
        code = inject_once(code, before, after)
        before = '            Panel(box, new Color(.15f, .11f, .045f, .92f));'
        after = '''            if (Event.current.type == EventType.Repaint && !strengthDiagnosticWeakDrawn)
            {
                var marked = world.snakes.Find(s => s.id == weakEdgeTarget.id);
                if (marked == null || !marked.alive || marked.shield > 0 || weakEdgeTarget.segment < 1 ||
                    weakEdgeTarget.segment >= marked.strengthWeakSegments.Count || !marked.strengthWeakSegments[weakEdgeTarget.segment])
                    throw new InvalidOperationException("Weak-edge pointer lacks an actual eligible segment");
                strengthDiagnosticWeakDrawn = true;
                Debug.Log("SNAKE_TOUCH_WEAK_EDGE " + state.tick + " " + weakEdgeTarget.id + " " + weakEdgeTarget.segment + " " +
                    box.x.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " " + box.y.ToString("F1", System.Globalization.CultureInfo.InvariantCulture));
            }
''' + before
        code = inject_once(code, before, after)
    before = '            fixedPve = new PveFixedWorld(run != null ? run.seed : guardComparison ? guardComparisonSeed : unchecked((int)DateTime.UtcNow.Ticks), firstRun, profile,'
    try:
        default_seed = '58' if opening_left == '1' else '1016' if pin_opening else '39'
        diagnostic_seed = int(os.environ.get('SNAKE_STRENGTH_SEED', default_seed))
    except ValueError:
        sys.exit('SNAKE_STRENGTH_SEED must be an integer.')
    if not -(2 ** 31) <= diagnostic_seed < 2 ** 31:
        sys.exit('SNAKE_STRENGTH_SEED must fit in a signed 32-bit integer.')
    after = '            strengthDiagnosticSeed = run != null ? run.seed : ' + str(diagnostic_seed) + ';\n            fixedPve = new PveFixedWorld(strengthDiagnosticSeed, firstRun, profile,'
    code = inject_once(code, before, after)
    if pin_opening:
        before = '        [NonSerialized] private bool initializedInDomain;'
        code = inject_once(code, before, '        private bool strengthDiagnosticGateLogged;\n' + before)
        before = '            while (stepTimer >= .05f && !fixedPve.Finished)\n            {\n'
        after = before + '''                if (fixedPve.Tick >= 9 && !hasSteered)
                {
                    if (!strengthDiagnosticGateLogged) { strengthDiagnosticGateLogged = true; Debug.Log("SNAKE_TOUCH_OPENING_GATE " + fixedPve.Tick); }
                    stepTimer = 0; return;
                }
'''
        code = inject_once(code, before, after)
    if os.environ.get('SNAKE_STRENGTH_CAPTURE_FADE') == '1':
        before = '        [NonSerialized] private bool initializedInDomain;'
        code = inject_once(code, before, '        private bool strengthDiagnosticFadeLogged;\n' + before)
        before = '                string opening = OpeningBoostNotice.Text(fixedPve);'
        after = before + """
                if (!strengthDiagnosticFadeLogged && Event.current.type == EventType.Repaint && fixedPve.Tick >= 250 && fixedPve.Tick <= 280)
                {
                    strengthDiagnosticFadeLogged = true;
                    Debug.Log("SNAKE_TOUCH_FADE " + fixedPve.Tick + " " + fixedPve.CurrentPlayerHardness + " " + opening);
                }"""
        code = inject_once(code, before, after)
    if os.environ.get('SNAKE_STRENGTH_CAPTURE_FRUIT') == '1':
        before = '        [NonSerialized] private bool initializedInDomain;'
        code = inject_once(code, before, '        private bool strengthDiagnosticFruitLogged;\n        private float strengthDiagnosticFruitFreezeUntil;\n' + before)
        before = '            while (stepTimer >= .05f && !fixedPve.Finished)\n            {\n                byte heading = EncodeDirection(direction);'
        after = before.replace('                byte heading', '                if (strengthDiagnosticFruitFreezeUntil > Time.realtimeSinceStartup) { stepTimer = 0; return; }\n                byte heading')
        code = inject_once(code, before, after)
        before = '                state = fixedPve.RenderState();\n                strengthProtectionNotice.Observe(fixedPve, state, playerId);'
        after = '''                state = fixedPve.RenderState();
                if (!strengthDiagnosticFruitLogged && fixedPve.LocalOpeningFruit)
                    for (int i = 0; i < fixedPve.Fruit.Count; i++)
                        if (fixedPve.IsOpeningFruitAttracted(i) && !fixedPve.IsRecoveryFruit(i))
                        {
                            strengthDiagnosticFruitLogged = true;
                            strengthDiagnosticFruitFreezeUntil = Time.realtimeSinceStartup + 2f;
                            Debug.Log("SNAKE_TOUCH_FRUIT " + fixedPve.Tick + " " + i);
                            break;
                        }
                strengthProtectionNotice.Observe(fixedPve, state, playerId);'''
        code = inject_once(code, before, after)
    if body_edge_capture:
        before = '        [NonSerialized] private bool initializedInDomain;'
        code = inject_once(code, before, '        private bool strengthDiagnosticBodyDrawn;\n        private float strengthDiagnosticBodyFreezeUntil;\n' + before)
        before = '            while (stepTimer >= .05f && !fixedPve.Finished)\n            {\n'
        after = before + '                if (strengthDiagnosticBodyFreezeUntil > Time.realtimeSinceStartup) { stepTimer = 0; return; }\n'
        code = inject_once(code, before, after)
        before = '            Panel(box, new Color(.18f, .055f, .045f, .94f));'
        after = '''            if (Event.current.type == EventType.Repaint && !strengthDiagnosticBodyDrawn)
            {
                var marked = world.snakes.Find(s => s != null && s.id == playerId);
                int part = bodyThreatEdgeTarget.segment;
                if (marked == null || !marked.alive || marked.shield > 0 || part < 1 ||
                    part >= marked.strengthThreatSegments.Count || !marked.strengthThreatSegments[part])
                    throw new InvalidOperationException("Body danger arrow lacks an actual marked player segment");
                strengthDiagnosticBodyDrawn = true;
                strengthDiagnosticBodyFreezeUntil = Time.realtimeSinceStartup + 2f;
                Debug.Log("SNAKE_TOUCH_BODY_EDGE " + world.tick + " " + part + " " +
                    box.x.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " " + box.y.ToString("F1", System.Globalization.CultureInfo.InvariantCulture));
            }
''' + before
        code = inject_once(code, before, after)
    before = '            strengthProtectionNotice.Reset(); strengthProtectionNotice.Observe(fixedPve, state, playerId);'
    expected_rules = 'LocalStrengthProtectedBiteRules' if protected_bite == '1' else 'LocalStrengthMultiGrowthRules' if growth == '1' and multi_opening == '1' else 'LocalStrengthGrowthRules' if growth == '1' else 'LocalStrengthOpportunityRules' if opportunity == '1' else 'LocalStrengthMultiOpeningRules' if multi_opening == '1' else 'LocalStrengthOpeningFruitRules'
    after = before + '\n            if (fixedPve.RulesVersion != PveFixedRecording.' + expected_rules + ') throw new InvalidOperationException("Unexpected strength practice rules");\n' + ('            if (!firstRun || !ReferenceEquals(protectedFirstReplayWorld, fixedPve)) throw new InvalidOperationException("Replay did not start first-run practice");\n            Debug.Log("SNAKE_TOUCH_REPLAY_READY");\n' if replay_protected == '1' else '') + '            Debug.Log("SNAKE_TOUCH_READY");'
    code = inject_once(code, before, after)
    before = '                fixedPve.Step(heading, pointerBoost, recordedSteering);\n                runInputs.Add(heading);'
    after = '''                fixedPve.Step(heading, pointerBoost, recordedSteering);
                if (recordedSteering && !strengthDiagnosticOpeningLogged) {
                    strengthDiagnosticOpeningLogged = true;
                    Debug.Log("SNAKE_TOUCH_OPENING " + fixedPve.Tick + " " + heading + " " + (fixedPve.OpeningTurnAssistUsed ? 1 : 0) + " " + fixedPve.Fighters[0].motion.Angle);
                }
                Debug.Log("SNAKE_TOUCH_TICK " + fixedPve.Tick + " " + heading + " " + (pointerBoost ? 1 : 0));
                runInputs.Add(heading);'''
    if require_protected_bite == '1':
        after = after.replace('                runInputs.Add(heading);', '''                if (fixedPve.LastPlayerAttackTick == fixedPve.Tick && fixedPve.BirthProtectedBiteActive)
                    Debug.Log("SNAKE_TOUCH_PROTECTED_BITE " + fixedPve.Tick + " " + fixedPve.Fighters[0].shieldTicks + " " + fixedPve.LastPlayerAttackCount + " " + fixedPve.LastPlayerDamageTick);
                runInputs.Add(heading);''')
    code = inject_once(code, before, after)
    before = '            if (showGuidance)\n'
    after = '''            string visibleProtectionCue = showProtection ? protectionText :
                showRecovery && recoveryText.Contains("出生保护结束") ? "出生保护结束 · 回追并行" : "";
            if (visibleProtectionCue != strengthDiagnosticCue)
            {
                strengthDiagnosticCue = visibleProtectionCue;
                Debug.Log("SNAKE_TOUCH_CUE " + state.tick + " " + visibleProtectionCue.Replace("\\n", " | "));
            }
            string visibleRecovery = showRecovery ? recoveryText : "";
            if (visibleRecovery != strengthDiagnosticRecovery)
            {
                strengthDiagnosticRecovery = visibleRecovery;
                int marked = 0;
                for (int i = 0; i < fixedPve.Fruit.Count; i++) if (fixedPve.IsRecoveryFruit(i)) marked++;
                Debug.Log("SNAKE_TOUCH_RECOVERY " + state.tick + " marked=" + marked + " " + visibleRecovery +
                    " contact=" + (showContactNotice ? strengthNotice : ""));
            }
''' + before
    code = inject_once(code, before, after)
    before = '            string strengthBoostHint = StrengthBoostNotice.Text(fixedPve, state, playerId, pointerBoost, SimulationSuspended);'
    after = before + '''
            if (strengthBoostHint != strengthDiagnosticBoost)
            {
                strengthDiagnosticBoost = strengthBoostHint;
                Debug.Log("SNAKE_TOUCH_BOOST_NOTICE " + (state == null ? -1 : state.tick) + " " + strengthBoostHint);
            }'''
    code = inject_once(code, before, after)
    app_path.write_text(code)
    shutil.copy2(root / 'test/v3/StrengthPveReplayVector.cs', project / 'Assets/Snake/StrengthPveReplayVector.cs')
    front_path = project / 'Assets/Snake/SnakeGameFront.cs'
    front = front_path.read_text()
    if growth == '1':
        # Home now loads growth before the first match; seed the disposable
        # fixture at the read boundary, not later in match construction.
        before = '            if (localGrowthLoaded) return;'
        after = '            if (!PlayerPrefs.HasKey("snake.v034.localGrowthXp")) { PlayerPrefs.SetInt("snake.v034.localGrowthXp", ' + str(initial_growth) + '); ' + ('PlayerPrefs.SetInt("snake.v034.localGrowthTutorial", 1); ' if fresh_growth != '1' else '') + ('PlayerPrefs.SetInt("snake.v034.protectedBiteTutorial", 1); ' if replay_protected == '1' else '') + '}\n' + before
        front = inject_once(front, before, after)
    if replay_protected == '1':
        before = '            protectedFirstReplayArmed = !protectedFirstReplayArmed;'
        front = inject_once(front, before, before + '\n            Debug.Log("SNAKE_TOUCH_REPLAY_ARM " + protectedFirstReplayArmed);')
    before = '            resultRecorded = true;\n            if (comparisonVariant >= 0'
    after = """            resultRecorded = true;
            if (fixedPve != null && fixedPve.StrengthPreview)
            {
                byte[] tape = runInputs.ToArray();
                string live = SnakeClub.Tests.StrengthPveReplayVector.Terminal(fixedPve);
                bool valid = PveFixedRecording.TryReplayStrength(strengthDiagnosticSeed, firstRun, tape, out var replay, fixedPve.LocalStrengthAdvantage, fixedPve.LocalOpeningFood, fixedPve.LocalOpeningEncounter, fixedPve.LocalRecoverySupply, fixedPve.LocalSafeRecovery, fixedPve.LocalAlignedStart, fixedPve.LocalCappedStart, fixedPve.LocalStableBlocked, fixedPve.LocalRecoveryPriority, fixedPve.LocalSqueezeEscape, fixedPve.LocalMultiBite, fixedPve.LocalHeadTieAfterBite, fixedPve.LocalOpeningBoost, fixedPve.LocalFreeBoost, fixedPve.LocalOpeningDefense, fixedPve.LocalOpeningFruit, fixedPve.LocalBiteGuard, fixedPve.LocalOpportunitySpawn, fixedPve.LocalGrowthLevel, fixedPve.LocalMultiOpening, fixedPve.LocalProtectedBite);
                bool match = valid && SnakeClub.Tests.StrengthPveReplayVector.Terminal(replay) == live;
                Debug.Log("SNAKE_STRENGTH_E2E " + (match ? "MATCH" : "FAIL") + " " + strengthDiagnosticSeed + " " +
                    (firstRun ? 1 : 0) + " " + fixedPve.Tick + " " + live + " " + Convert.ToBase64String(tape));
            }
            if (comparisonVariant >= 0"""
    front = inject_once(front, before, after)
    if growth == '1':
        before = '                    string growth = RecordLocalGrowth(world, controlActions);'
        after = before + '\n                    Debug.Log("SNAKE_TOUCH_GROWTH_RESULT " + world.LocalGrowthLevel + " " + PlayerPrefs.GetInt("snake.v034.localGrowthXp", 0) + " " + growth);'
        front = inject_once(front, before, after)
    if normal_best:
        before = '                string personalBest = SaveStrengthPracticeBest(world, firstRun, controlActions, run == null && !guardComparing);'
        after = before + '\n                Debug.Log("SNAKE_TOUCH_REAL_BEST " + world.PlayerSegmentsEaten + " " + PlayerPrefs.GetInt("' + best_key + '", 0) + " " + personalBest);'
        front = inject_once(front, before, after)
    front_path.write_text(front)
    output = temp / 'webgl'; stamp = temp / 'built'; log = temp / 'build.log'
    env = dict(os.environ, SNAKE_BUILD_OUTPUT=str(output), SNAKE_BUILD_STAMP=str(stamp), SNAKE_INCLUDE_REFERENCE_ASSETS='0')
    command = [str(editor), '-batchmode', '-nographics', '-quit', '-projectPath', str(project), '-buildTarget', 'WebGL',
               '-executeMethod', 'SnakeClub.Editor.SnakeBuilder.BuildWebGL', '-logFile', str(log)]
    print('Building an isolated, non-graphical strength replay diagnostic...', flush=True)
    result = subprocess.run(command, env=env, timeout=420, check=False)
    if result.returncode or not stamp.exists():
        lines = log.read_text(errors='replace').splitlines() if log.exists() else []
        errors = [line for line in lines if 'error CS' in line or 'Exception:' in line or 'error :' in line]
        print('\n'.join(errors[-25:] or lines[-80:]), file=sys.stderr)
        sys.exit(result.returncode or 1)
    saved_build = os.environ.get('SNAKE_STRENGTH_SAVE_BUILD')
    if saved_build:
        saved_path = Path(saved_build)
        if saved_path.exists():
            sys.exit('SNAKE_STRENGTH_SAVE_BUILD must be a new path.')
        shutil.copytree(output, saved_path)
        print('Saved diagnostic WebGL build: ' + str(saved_path), flush=True)
    server = ThreadingHTTPServer(('127.0.0.1', 0), partial(Handler, directory=str(output)))
    thread = threading.Thread(target=server.serve_forever, daemon=True); thread.start()
    try:
        print('Playing a complete strength preview using muted headless Chrome...', flush=True)
        result = run_headless(['node', str(root / 'scripts/strength-touch-replay-probe.cjs'), str(chrome),
                                 'http://127.0.0.1:' + str(server.server_port) + '/', str(match_timeout)],
                                env=dict(os.environ, SNAKE_STRENGTH_OPENING_LEFT=opening_left, SNAKE_STRENGTH_REQUIRE_RECOVERY=require_recovery,
                                         SNAKE_STRENGTH_REQUIRE_PROTECTION_CUE=require_protection_cue,
                                         SNAKE_STRENGTH_PIN_OPENING='1' if pin_opening else '0',
                                         SNAKE_STRENGTH_EXPECT_FIRST_INPUT='0' if legacy_opening_fixture else '1'),
                                timeout=match_timeout + 300)
        # Recovery is an independent assertion: preserve the complete input
        # tape and compare it on desktop even when no cue was observed.
        recovery_missing = result.returncode != 0 and 'RECOVERY_NOT_OBSERVED' in result.stdout.splitlines() and any(
            line.startswith('SNAKE_STRENGTH_E2E ') for line in result.stdout.splitlines())
        head_threat_missing = result.returncode != 0 and 'HEAD_THREAT_NOT_OBSERVED' in result.stdout.splitlines() and any(
            line.startswith('SNAKE_STRENGTH_E2E ') for line in result.stdout.splitlines())
        recent_head_missing = result.returncode != 0 and 'RECENT_HEAD_NOT_OBSERVED' in result.stdout.splitlines() and any(
            line.startswith('SNAKE_STRENGTH_E2E ') for line in result.stdout.splitlines())
        suppressed_head_missing = result.returncode != 0 and 'SUPPRESSED_HEAD_NOT_OBSERVED' in result.stdout.splitlines() and any(
            line.startswith('SNAKE_STRENGTH_E2E ') for line in result.stdout.splitlines())
        if result.returncode and not (recovery_missing or head_threat_missing or recent_head_missing or suppressed_head_missing):
            sys.exit('Touch replay diagnostic failed:\n' + result.stdout[-2000:] + result.stderr[-4000:])
        if not legacy_opening_fixture:
            gate_pass = 'PASS first-input gate preserved the opening until a real drag'
            if gate_pass not in result.stdout:
                sys.exit('Missing first-input waiting evidence.')
            print(gate_pass, flush=True)
        if require_protected_bite == '1':
            evidence = next((line for line in result.stdout.splitlines() if line.startswith('PASS actual protected bite: ')), '')
            if not evidence: sys.exit('Missing actual protected bite evidence.')
            print(evidence, flush=True)
        if growth == '1':
            first_prefix = 'PASS first-run practice preserved local experience: ' if replay_protected == '1' else 'PASS actual match settled local growth: '
            for prefix in (first_prefix, 'PASS local growth persisted across page reload: '):
                evidence = next((line for line in result.stdout.splitlines() if line.startswith(prefix)), '')
                if not evidence: sys.exit('Missing local growth evidence: ' + prefix)
                print(evidence, flush=True)
        if normal_best:
            for prefix in ('PASS real normal match local best: ', 'PASS local best persisted across page reload: '):
                evidence = next((line for line in result.stdout.splitlines() if line.startswith(prefix)), '')
                if not evidence: sys.exit('Missing local best evidence: ' + prefix)
                print(evidence, flush=True)
        if os.environ.get('SNAKE_STRENGTH_CAPTURE_TURNS') == '1':
            if 'PASS turn capture completed' not in result.stdout:
                sys.exit('Missing turn capture evidence.')
            print('PASS turn capture completed', flush=True)
            if os.environ.get('SNAKE_STRENGTH_FREEZE_TURNS') == '1':
                for name in ('turn-left', 'turn-down'):
                    evidence = next((line for line in result.stdout.splitlines() if line.startswith('PASS ' + name + ' frozen at tick ')), '')
                    if not evidence: sys.exit('Missing frozen turn evidence: ' + name)
                    print(evidence, flush=True)
        if os.environ.get('SNAKE_STRENGTH_CAPTURE_PROTECTION_TRANSITION') == '1':
            evidence = next((line for line in result.stdout.splitlines() if line.startswith('PASS actual opponent protection transition: ')), '')
            if not evidence: sys.exit('Missing opponent protection transition evidence.')
            print(evidence, flush=True)
        guidance_heading = 128 if opening_left == '1' else 64
        guidance_pass = 'PASS protection guidance drag -> heading ' + str(guidance_heading)
        if guidance_pass not in result.stdout:
            sys.exit('Missing evidence of steering from the protection guidance panel.')
        print(guidance_pass, flush=True)
        if pin_opening:
            gate_pass = 'PASS recovery fixture resumed on real steering at tick 10'
            if gate_pass not in result.stdout:
                sys.exit('Missing evidence of steering through the recovery fixture gate.')
            print(gate_pass, flush=True)
        if require_recovery == '1':
            recovery_pass = next((line for line in result.stdout.splitlines() if line.startswith('PASS actual recovery:')), '')
            if not recovery_pass and not recovery_missing:
                sys.exit('Missing evidence of actual recovery supply and guidance.')
            if recovery_pass:
                print(recovery_pass, flush=True)
            else:
                print('FAIL: recovery supply and guidance were not observed in this match.', flush=True)
        if os.environ.get('SNAKE_STRENGTH_REQUIRE_DAMAGE_WITH_RECOVERY') == '1':
            simultaneous = next((line for line in result.stdout.splitlines() if line.startswith('PASS concurrent damage and recovery:')), '')
            if not simultaneous:
                sys.exit('Missing evidence of concurrent damage and recovery guidance.')
            print(simultaneous, flush=True)
        if require_protection_cue == '1':
            if 'PASS actual protection expiry notice' not in result.stdout:
                sys.exit('Missing evidence of the protection expiry notice.')
            print('PASS actual protection expiry notice.', flush=True)
        if opening_left == '1':
            if 'PASS actual left drag triggered the capped opening turn' not in result.stdout:
                sys.exit('Missing evidence of an actual capped leftward turn.')
            print('PASS actual left drag triggered the capped opening turn.', flush=True)
        if weak_edge_capture:
            if 'PASS weak body indicator -> heading 192' not in result.stdout or 'PASS pointer referred to a marked live segment' not in result.stdout:
                sys.exit('Missing marked-segment or indicator-drag evidence.')
            for line in result.stdout.splitlines():
                if line.startswith('PASS weak body indicator') or line.startswith('PASS pointer referred'):
                    print(line, flush=True)
        if body_edge_capture:
            body_evidence = next((line for line in result.stdout.splitlines() if line.startswith('PASS body danger indicator')), '')
            if not body_evidence or 'PASS body pointer referred to a marked player segment' not in result.stdout:
                sys.exit('Missing actual player-segment or indicator-drag evidence.')
            print(body_evidence, flush=True)
            print('PASS body pointer referred to a marked player segment.', flush=True)
        if os.environ.get('SNAKE_STRENGTH_CAPTURE_FRUIT') == '1':
            fruit_evidence = next((line for line in result.stdout.splitlines() if line.startswith('PASS actual opening fruit attraction')), '')
            if not fruit_evidence:
                sys.exit('Missing evidence of the v16 actual fruit attraction.')
            print(fruit_evidence, flush=True)
        if os.environ.get('SNAKE_STRENGTH_CAPTURE_MULTI_FRUIT') == '1':
            multi_fruit_evidence = next((line for line in result.stdout.splitlines() if line.startswith('PASS actual simultaneous fruit effect:')), '')
            if not multi_fruit_evidence:
                sys.exit('Missing evidence of the actual same-step multi-fruit effect.')
            print(multi_fruit_evidence, flush=True)
        if os.environ.get('SNAKE_STRENGTH_CHECK_BODY_SMOOTHING') == '1':
            body_evidence = next((line for line in result.stdout.splitlines() if line.startswith('PASS actual body smoothing:')), '')
            if not body_evidence: sys.exit('Missing actual body-smoothing evidence.')
            print(body_evidence, flush=True)
        if os.environ.get('SNAKE_STRENGTH_CAPTURE_FIRST_BITE') == '1':
            first_bite_evidence = next((line for line in result.stdout.splitlines() if line.startswith('PASS actual first-bite guide:')), '')
            if not first_bite_evidence:
                sys.exit('Missing evidence of first-bite guidance.')
            print(first_bite_evidence, flush=True)
        if os.environ.get('SNAKE_STRENGTH_CAPTURE_HEAD_THREAT') == '1':
            head_threat_evidence = next((line for line in result.stdout.splitlines() if line.startswith('PASS actual head threat:')), '')
            if not head_threat_evidence and not head_threat_missing:
                sys.exit('Missing evidence of an enabled head-threat arrow.')
            if head_threat_evidence:
                print(head_threat_evidence, flush=True)
            else:
                print('FAIL: no actual head-threat warning was observed in this match.', flush=True)
        if os.environ.get('SNAKE_STRENGTH_CAPTURE_RECENT_HEAD') == '1':
            recent_evidence = next((line for line in result.stdout.splitlines() if line.startswith('PASS recent head threat:')), '')
            if not recent_evidence and not recent_head_missing:
                sys.exit('Missing evidence of the past-tense head-threat cue.')
            if recent_evidence:
                print(recent_evidence, flush=True)
            else:
                print('FAIL: no past-tense head-threat cue was observed in this match.', flush=True)
        if os.environ.get('SNAKE_STRENGTH_CAPTURE_SUPPRESSED_HEAD') == '1':
            suppressed_evidence = next((line for line in result.stdout.splitlines() if line.startswith('PASS suppressed recent head threat:')), '')
            if not suppressed_evidence and not suppressed_head_missing:
                sys.exit('Missing evidence of prioritized combat or recovery guidance.')
            if suppressed_evidence:
                print(suppressed_evidence, flush=True)
            else:
                print('FAIL: no suppressed recent-head cue was observed in this match.', flush=True)
        if os.environ.get('SNAKE_STRENGTH_CAPTURE_FADE') == '1':
            fade_evidence = next((line for line in result.stdout.splitlines() if line.startswith('PASS actual opening defense fade notice')), '')
            if not fade_evidence:
                sys.exit('Missing evidence of the v16 opening-defense fade notice.')
            print(fade_evidence, flush=True)
        if require_recovery == '0':
            if 'SKIP recovery assertion:' not in result.stdout:
                sys.exit('Recovery opt-out was not acknowledged by the probe.')
            print('SKIP recovery assertion: this run verifies steering and replay only.', flush=True)
        if require_protection_cue == '0':
            if 'SKIP protection-expiry text assertion (explicit opt-out)' not in result.stdout:
                sys.exit('Protection cue opt-out was not acknowledged by the probe.')
            print('SKIP protection-expiry text assertion (explicit opt-out).', flush=True)
        lines = [line for line in result.stdout.splitlines() if line.startswith('SNAKE_STRENGTH_E2E ')]
        if len(lines) != 1:
            sys.exit('Missing or duplicate real-input replay result.')
        fields = lines[0].split()
        if len(fields) != 7 or fields[1] != 'MATCH':
            sys.exit('Unity local replay mismatch or malformed diagnostic.')
        seed, first, ticks, expected, tape = fields[2:]
        import base64
        raw = base64.b64decode(tape, validate=True)
        flags = raw[1::2]
        if (len(raw) != int(ticks) * 2 or not any(raw[i] != 0 for i in range(0, len(raw), 2)) or
            not any(flag & 1 for flag in flags) or not any(flag & 2 for flag in flags) or
            any(flag > 3 for flag in flags) or any((flags[i - 1] & 2) and not (flags[i] & 2) for i in range(1, len(flags)))):
            sys.exit('Recording did not include valid persistent steering and boost input.')
        print('Replaying the actual recorded inputs in desktop .NET...', flush=True)
        replay_args = (['strength-protected-bite-replay-terminal' if protected_bite == '1' else 'strength-multi-growth-replay-terminal' if multi_opening == '1' else 'strength-local-growth-replay-terminal', seed, first, str(initial_level), tape] if growth == '1' else
                       ['strength-opportunity-replay-terminal' if opportunity == '1' else 'strength-multi-opening-replay-terminal' if multi_opening == '1' else 'strength-opening-fruit-replay-terminal', seed, first, tape])
        ref = subprocess.run(['dotnet', 'run', '--project', str(root / 'test/v3/Snake.V3.Core.Tests.csproj'), '--'] + replay_args,
                             capture_output=True, text=True, timeout=180, check=True)
        try:
            terminal = json.loads(ref.stdout.strip().splitlines()[-1])
        except (IndexError, json.JSONDecodeError):
            sys.exit('Desktop replay result missing.')
        if terminal.get('ticks') != int(ticks) or terminal.get('hash') != expected:
            sys.exit('MISMATCH: actual input recording differs between WebGL and .NET.')
        print('MATCH: one complete actual-touch match, ' + ticks + ' ticks, steering and boost; no rewards. Real devices remain unverified.')
        if recovery_missing or head_threat_missing or recent_head_missing or suppressed_head_missing:
            sys.exit('Touch replay diagnostic failed: required cue was not observed; replay comparison passed.')
    finally:
        server.shutdown(); server.server_close(); thread.join(timeout=5)
