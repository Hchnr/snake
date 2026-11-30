"""Non-sensitive provenance helpers for locally exported preview projects."""
import hashlib
from pathlib import Path
import subprocess


def tree_sha256(root):
    """Hash file paths, lengths and contents; empty directories are not included."""
    root = Path(root)
    digest = hashlib.sha256()
    for path in sorted((p for p in root.rglob('*') if p.is_file()), key=lambda p: p.relative_to(root).as_posix()):
        name = path.relative_to(root).as_posix().encode('utf-8')
        digest.update(len(name).to_bytes(4, 'big'))
        digest.update(name)
        digest.update(path.stat().st_size.to_bytes(8, 'big'))
        with path.open('rb') as source:
            for chunk in iter(lambda: source.read(1024 * 1024), b''):
                digest.update(chunk)
    return digest.hexdigest()


def git_start_state(root):
    """Best effort only: ignored files are captured by the snapshot hash."""
    try:
        head = subprocess.run(['git', '-C', str(root), 'rev-parse', '--verify', 'HEAD'],
                              check=True, capture_output=True, text=True, timeout=10).stdout.strip()
        status = subprocess.run(['git', '-C', str(root), 'status', '--porcelain', '--untracked-files=normal'],
                                check=True, capture_output=True, text=True, timeout=10).stdout
        return head, bool(status)
    except (OSError, subprocess.SubprocessError):
        return None, None
