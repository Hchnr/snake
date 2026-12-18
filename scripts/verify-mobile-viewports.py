#!/usr/bin/env python3
"""Repeat the muted headless WebGL acceptance run across phone viewports.

Each viewport rebuilds the isolated WebGL player and replays the full
fullscreen-touch probe, so every layout assertion (nameplate versus arena
artwork, HUD obstacles, growth camera, pause/resume) is exercised at that
size instead of only at the 540 x 960 default.

This is display-only dev evidence: injected fixtures, muted headless
Chromium, no Douyin device and no human review.
"""
import os
import re
import subprocess
import sys
import tempfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
FIXTURE = os.path.join(ROOT, 'scripts', 'test-fullscreen-touch-webgl.py')
DEFAULT_VIEWPORTS = ('320x568', '393x852', '540x960')
# Assertions the single default probe run must reach at every viewport.
REQUIRED = (
    ('nameplate', 'PASS player nameplate and routed leader avoid opponent artwork in a controlled scene'),
    ('growth', 'PASS actual renderer zooms out and back after injected growth and shrink'),
    ('pause', 'PASS home and pause view settings, paused zoom, and resume'),
    ('drag', 'PASS drag cancellation'),
    ('corner', 'PASS first-input physical top-left -> heading 192'),
    ('pauseTouch', 'PASS second finger on pause button boosts without pausing'),
    ('handoff', 'PASS remaining finger takes steering after handoff'),
    # Rendered by a second isolated build of the same viewport, since the connected
    # account is a compile-time fixture and cannot share the offline run's build.
    ('accountHome', 'PASS connected home shows the growth strip and the unlock progress'),
    ('accountCaves', 'PASS connected caves page shows a finished expedition ready to claim'),
    ('accountHomeReady', 'PASS connected home after caves shows the in-progress expedition line'),
)
FRAMES = ('home.png', 'caves.png', 'caves-dispatched.png', 'caves-idle.png', 'cave-album.png', 'more.png', 'board.png', 'board-rows.png', 'talents.png', 'before.png', 'after.png', 'shrunk.png', 'nameplate.png', 'pause.png', 'result.png', 'result-win.png', 'result-share.png', 'result-record.png', 'resized-home.png', 'resized.png', 'stalled.png', 'settings.png', 'settings-muted.png', 'settings-simple.png', 'wardrobe.png', 'coach.png', 'coach-first.png', 'match-simple.png', 'depth-star.png', 'depth-steal.png', 'depth-dropped.png', 'rebound-ready.png', 'rebound-free.png', 'depth-boss.png', 'depth.png', 'depth-bonus.png', 'depth-complete.png', 'account-home.png', 'account-caves.png', 'account-home-after.png')
MIN_FRAME_BYTES = 5000


def parse(viewport):
    match = re.fullmatch(r'(\d+)x(\d+)', viewport.strip())
    if not match:
        sys.exit('viewport must look like 393x852, got %r' % viewport)
    return match.group(1), match.group(2)


def camera_series(output):
    match = re.search(r'zooms out and back after injected growth and shrink: ([0-9.]+) -> ([0-9.]+) -> ([0-9.]+)', output)
    return match.groups() if match else (None, None, None)


def run(viewport, keep, reduced=False):
    width, height = parse(viewport)
    label = viewport + ('+reduced' if reduced else '')
    capture = keep or tempfile.mkdtemp(prefix='snake-viewport-%s-' % label)
    os.makedirs(capture, exist_ok=True)
    env = dict(os.environ)
    env.update({
        'SNAKE_TOUCH_VIEWPORT_WIDTH': width,
        'SNAKE_TOUCH_VIEWPORT_HEIGHT': height,
        'SNAKE_GROWTH_CAPTURE_DIR': capture,
        'SNAKE_TOUCH_MULTI_OPENING': '1',
        'SNAKE_TOUCH_NAMEPLATE_CHECK': '1',
        'SNAKE_TOUCH_NAMEPLATE_SCREENSHOT': os.path.join(capture, 'nameplate.png'),
        # The paused view-settings modal is captured in the same run, so the gate
        # also proves that panel fits and stays readable at every viewport.
        'SNAKE_TOUCH_PAUSE_SCREENSHOT': os.path.join(capture, 'pause.png'),
        # The home page carries the entry buttons, growth line and skin hint,
        # so it is the first frame every viewport must prove.
        'SNAKE_TOUCH_HOME_SCREENSHOT': os.path.join(capture, 'home.png'),
        # The home settings modal is the other page whose labels sit at the small
        # font sizes raised by the readability floor, so capture it too.
        'SNAKE_TOUCH_SETTINGS_SCREENSHOT': os.path.join(capture, 'settings.png'),
        # Every settings row writes its own PlayerPrefs key, so the muted modal is captured and
        # then a second frame shows all the visual rows switched off at once.
        'SNAKE_TOUCH_SETTINGS_MUTED_SCREENSHOT': os.path.join(capture, 'settings-muted.png'),
        'SNAKE_TOUCH_SETTINGS_SIMPLE_SCREENSHOT': os.path.join(capture, 'settings-simple.png'),
        # The wardrobe is the densest small-label page (skin cards, prices,
        # equip hints) and is never entered by the match probe otherwise.
        'SNAKE_TOUCH_WARDROBE_SCREENSHOT': os.path.join(capture, 'wardrobe.png'),
        # The cave album and the more page are drawn by IMGUI instead of uGUI and
        # hold the longest static sentences on any home page, so every viewport
        # must prove they still fit inside the safe area.
        'SNAKE_TOUCH_CAVES_SCREENSHOT': os.path.join(capture, 'caves.png'),
        # Visit 2 renders a dispatched expedition and visit 3 renders the cave list, both
        # through the real drawing code with a synthetic expedition state.
        'SNAKE_TOUCH_CAVES_STATE_SCREENSHOTS': '1',
        'SNAKE_TOUCH_CAVES_DISPATCHED_SCREENSHOT': os.path.join(capture, 'caves-dispatched.png'),
        'SNAKE_TOUCH_CAVES_IDLE_SCREENSHOT': os.path.join(capture, 'caves-idle.png'),
        'SNAKE_TOUCH_CAVE_ALBUM_SCREENSHOT': os.path.join(capture, 'cave-album.png'),
        'SNAKE_TOUCH_MORE_SCREENSHOT': os.path.join(capture, 'more.png'),
        # The offline ranking page shares that IMGUI family and repeats the
        # unavailable state under its title, so it needs the same pixels.
        'SNAKE_TOUCH_BOARD_SCREENSHOT': os.path.join(capture, 'board.png'),
        # The populated table only exists for a connected account, so the gate feeds a
        # synthetic board (worst-case names) and captures the three-column row layout.
        'SNAKE_TOUCH_BOARD_ROWS_SCREENSHOT': os.path.join(capture, 'board-rows.png'),
        # The talent page carries the longest conditional subtitles and one row
        # per talent, so it is the tightest IMGUI layout left untested.
        'SNAKE_TOUCH_TALENTS_SCREENSHOT': os.path.join(capture, 'talents.png'),
        # The result page is where every run ends, and it was only ever proven by
        # one-off shots. The probe leaves the first match through the pause menu and
        # lets a synthetic finish end the second match, so the layout is captured by
        # the real drawing code at every viewport in the same build.
        'SNAKE_TOUCH_RESULT_SCREENSHOT': os.path.join(capture, 'result.png'),
        # The victory layout of the same page (record line, confetti over the stats) is
        # replayed from the retry button in a third match, so one build draws both.
        'SNAKE_TOUCH_RESULT_WIN_SCREENSHOT': os.path.join(capture, 'result-win.png'),
        # The third action row (挑战好友 + 看广告再得金币) is only built when the account can
        # share and an ad reward is pending, so a fourth match grants both.
        'SNAKE_TOUCH_RESULT_SHARE_SCREENSHOT': os.path.join(capture, 'result-share.png'),
        # The "新纪录" line only prints above the stored local best, so a fifth match
        # eats before it is eliminated.
        'SNAKE_TOUCH_RESULT_RECORD_SCREENSHOT': os.path.join(capture, 'result-record.png'),
        # Mobile browsers resize the canvas when the URL bar collapses, so the last frame
        # shrinks the viewport and proves the portrait layout re-fits the safe area.
        'SNAKE_TOUCH_RESIZE_SCREENSHOT': os.path.join(capture, 'resized.png'),
        # The home page shrinks first, so the IMGUI front box is proven to re-fit mid-session.
        'SNAKE_TOUCH_RESIZE_HOME_SCREENSHOT': os.path.join(capture, 'resized-home.png'),
        # A three second main thread stall proves the match clamps the frame delta instead
        # of fast forwarding when the thread resumes.
        'SNAKE_TOUCH_STALL_SCREENSHOT': os.path.join(capture, 'stalled.png'),
        # 秘境深潜 is the only mode with an IMGUI result page; the run covers the loss
        # layout, the between-room bonus choices and the finished run.
        'SNAKE_TOUCH_DEPTH_SCREENSHOT': os.path.join(capture, 'depth.png'),
        'SNAKE_TOUCH_DEPTH_BONUS_SCREENSHOT': os.path.join(capture, 'depth-bonus.png'),
        'SNAKE_TOUCH_DEPTH_COMPLETE_SCREENSHOT': os.path.join(capture, 'depth-complete.png'),
        # The first practice match opens on the strength guidance card, an in-match HUD that no
        # other frame in the matrix shows.
        'SNAKE_TOUCH_COACH_SCREENSHOT': os.path.join(capture, 'coach.png'),
        # The only reachable in-match card that carries its own 关闭提示 button: 秘境深潜 runs a real
        # PvE round with firstRun still set and no strength preview.
        'SNAKE_TOUCH_COACH_FIRST_SCREENSHOT': os.path.join(capture, 'coach-first.png'),
        # 星核守持 and 首领蓄力 are the only two in-room HUD states the depth flow never held still
        # for; the fixture keeps those rooms running until the probe has its frames.
        'SNAKE_TOUCH_DEPTH_STAR_SCREENSHOT': os.path.join(capture, 'depth-star.png'),
        'SNAKE_TOUCH_DEPTH_BOSS_SCREENSHOT': os.path.join(capture, 'depth-boss.png'),
        # 星核被抢：bot 持星时 HUD 显示「对手携带星核 · 围猎后争夺」，持星者被淘汰后星核掉回场上。两条 HUD
        # 状态都是规则文案，夹具只指派持有者并淘汰它。
        'SNAKE_TOUCH_DEPTH_STEAL_SCREENSHOT': os.path.join(capture, 'depth-steal.png'),
        'SNAKE_TOUCH_DEPTH_DROPPED_SCREENSHOT': os.path.join(capture, 'depth-dropped.png'),
        # 反弹蓄能 HUD：蓄能态由规则产生（结算拿了反弹免费加速 + 撞墙反弹），免费加速窗口是夹具直开的合成态。
        'SNAKE_TOUCH_REBOUND_SCREENSHOT': '1',
        'SNAKE_TOUCH_REBOUND_READY_SCREENSHOT': os.path.join(capture, 'rebound-ready.png'),
        'SNAKE_TOUCH_REBOUND_FREE_SCREENSHOT': os.path.join(capture, 'rebound-free.png'),
        # 切后台/失焦 must stop the round. This one has no frame of its own: a backgrounded page
        # hides the arena anyway, so the evidence is the tick standing still and then resuming.
        'SNAKE_TOUCH_FOCUS_SCREENSHOT': '1',
        # 画面特效：简洁 only had a settings-modal frame; this one walks the preference into a
        # match and keeps the frame the renderer actually drew with it.
        'SNAKE_TOUCH_REDUCED_MATCH_SCREENSHOT': os.path.join(capture, 'match-simple.png'),
        # The matrix rebuilds and replays the whole probe three times in a row on
        # the same machine, so allow the browser run a wider ceiling than default.
        'SNAKE_TOUCH_PROBE_TIMEOUT': '420',
    })
    if reduced:
        env['SNAKE_TOUCH_REDUCED_EFFECTS'] = '1'
    print('--- %s (frames: %s)' % (label, capture), flush=True)
    done = subprocess.run([sys.executable, FIXTURE], cwd=ROOT, env=env,
                          capture_output=True, text=True)
    # The connected-account front pages need their own build (the profile is a
    # compile-time fixture), so each viewport runs the fixture a second time with a
    # clean environment: connected home, a finished expedition waiting for 领取收获,
    # and the tutorial-complete home line after returning from the caves page.
    account_env = dict(os.environ)
    account_env.update({
        'SNAKE_TOUCH_VIEWPORT_WIDTH': width,
        'SNAKE_TOUCH_VIEWPORT_HEIGHT': height,
        'SNAKE_TOUCH_ACCOUNT_SCREENSHOTS': '1',
        'SNAKE_TOUCH_ACCOUNT_HOME_SCREENSHOT': os.path.join(capture, 'account-home.png'),
        'SNAKE_TOUCH_ACCOUNT_CAVES_SCREENSHOT': os.path.join(capture, 'account-caves.png'),
        'SNAKE_TOUCH_ACCOUNT_HOME_READY_SCREENSHOT': os.path.join(capture, 'account-home-after.png'),
        'SNAKE_TOUCH_PROBE_TIMEOUT': '200',
    })
    connected = subprocess.run([sys.executable, FIXTURE], cwd=ROOT, env=account_env,
                               capture_output=True, text=True)
    output = done.stdout + done.stderr + '\n--- connected account run ---\n' + connected.stdout + connected.stderr
    passes = len(re.findall(r'^PASS ', output, re.M))
    missing = [name for name, text in REQUIRED if text not in output]
    failed = [line for line in output.splitlines() if line.startswith('FAIL') or 'AssertionError' in line]
    thin = [name for name in FRAMES
            if not os.path.isfile(os.path.join(capture, name))
            or os.path.getsize(os.path.join(capture, name)) < MIN_FRAME_BYTES]
    ok = done.returncode == 0 and connected.returncode == 0 and not missing and not failed and not thin
    zoom = camera_series(output)
    camera = 'camera %s -> %s -> %s' % zoom
    print('    exit=%d passes=%d %s (%s)' % (done.returncode, passes, 'OK' if ok else 'PROBLEM', camera))
    for name in missing:
        print('    missing assertion: %s' % name)
    for name in thin:
        print('    missing or blank frame: %s' % name)
    for line in failed[:5]:
        print('    %s' % line)
    with open(os.path.join(capture, 'run.log'), 'w') as handle:
        handle.write(output)
    if not ok:
        print('    log saved to %s' % os.path.join(capture, 'run.log'))
        for line in output.strip().splitlines()[-8:]:
            print('    | %s' % line)
    return ok, passes, zoom


def main(argv):
    keep = None
    viewports = DEFAULT_VIEWPORTS
    if '--keep' in argv:
        keep = argv[argv.index('--keep') + 1]
        os.makedirs(keep, exist_ok=True)
    if '--viewports' in argv:
        viewports = tuple(argv[argv.index('--viewports') + 1].split(','))
    results = []
    reduced = '--reduced' in argv
    for viewport in viewports:
        label = viewport + ('+reduced' if reduced else '')
        target = os.path.join(keep, label) if keep else None
        results.append((label,) + run(viewport, target, reduced))
    print('\nviewport            result  passes  camera (tick 1 / 100 / 280)')
    for label, ok, passes, zoom in results:
        print('%-19s %-7s %d       %s -> %s -> %s' % ((label, 'PASS' if ok else 'FAIL', passes) + zoom))
    return 0 if all(ok for _, ok, _, _ in results) else 1


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
