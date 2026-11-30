#!/usr/bin/env python3
"""Check that Unity imports the offline candidate as the actual battle resource, without playing audio."""
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
from stage_music_candidate import stage_battle_candidate

root = Path(__file__).resolve().parent.parent
editor = Path(os.environ.get('UNITY_EDITOR', '/Applications/Unity/Hub/Editor/6000.0.85f2/Unity.app/Contents/MacOS/Unity'))
if not editor.is_file(): sys.exit('Unity Editor not found')
with tempfile.TemporaryDirectory(prefix='snake-music-candidate-test-') as directory:
    temp = Path(directory)
    project = temp / 'project'; project.mkdir()
    for name in ('Assets', 'Packages', 'ProjectSettings'):
        shutil.copytree(root / 'unity' / name, project / name, ignore=shutil.ignore_patterns('ByteGame', 'ByteGame.meta', 'ReferenceSkins', 'ReferenceSkins.meta', '.DS_Store'))
    stage_battle_candidate(root, project)
    (project / 'Assets/Snake/Editor/CandidateAudioProbe.cs').write_text('''using System;
using System.IO;
using UnityEditor;
using UnityEngine;
public static class CandidateAudioProbe {
    public static void Run() {
        var clip = Resources.Load<AudioClip>("Music/Battle");
        var home = Resources.Load<AudioClip>("Music/Home");
        if (clip == null || home == null || clip.channels != 1 || clip.length < 26f || clip.length > 27f || clip.frequency != 22050)
            throw new Exception("Candidate audio failed to import with expected properties");
        if (AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Resources/Music/Battle.wav") != null ||
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Resources/Music/Battle.ogg") == null)
            throw new Exception("Battle resource name is ambiguous");
        File.WriteAllText(Environment.GetEnvironmentVariable("SNAKE_AUDIO_TEST_STAMP"), clip.length.ToString());
        Debug.Log("PASS Unity candidate battle resource imported without playback");
    }
}
''')
    log = temp / 'unity.log'; stamp = temp / 'passed'
    env = {**os.environ, 'SNAKE_AUDIO_TEST_STAMP': str(stamp)}
    cmd = [str(editor), '-batchmode', '-nographics', '-quit', '-projectPath', str(project), '-executeMethod', 'CandidateAudioProbe.Run', '-logFile', str(log)]
    try: result = subprocess.run(cmd, env=env, timeout=300, check=False)
    except subprocess.TimeoutExpired: sys.exit('Unity audio import test timed out')
    output = log.read_text(errors='replace') if log.exists() else ''
    if result.returncode or not stamp.exists():
        print('\n'.join(output.splitlines()[-100:]), file=sys.stderr)
        sys.exit(result.returncode or 1)
    print('PASS Unity candidate battle resource imported without playback')
