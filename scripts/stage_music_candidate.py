"""Stage an explicitly selected offline music candidate in a disposable Unity copy."""
from pathlib import Path
import shutil

CANDIDATE_ID = 'flowerbed-fields-loop-26s'


def stage_battle_candidate(root: Path, project: Path) -> None:
    source = root / 'docs/audio-candidates/flowerbed-fields-loop-26s.ogg'
    music = project / 'Assets/Resources/Music'
    old = music / 'Battle.wav'
    old_meta = music / 'Battle.wav.meta'
    replacement = music / 'Battle.ogg'
    replacement_meta = music / 'Battle.ogg.meta'
    # Never merge two Unity Resources with the same logical name or overwrite
    # an unexpected asset. This helper is called only on the temporary copy.
    if not source.is_file() or not old.is_file() or not old_meta.is_file() or replacement.exists() or replacement_meta.exists():
        raise ValueError('Cannot stage battle music candidate: missing or conflicting assets')
    shutil.copyfile(source, replacement)
    old_meta.rename(replacement_meta)
    old.unlink()
