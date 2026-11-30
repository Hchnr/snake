#!/usr/bin/env python3
"""Measure an exported Douyin project's files; ZIP sizes are only estimates."""
import argparse
import io
import json
from pathlib import Path
import sys
import zipfile


def inspect(project):
    project = project.resolve(strict=True)
    game = json.loads((project / 'game.json').read_text(encoding='utf-8'))
    roots = []
    for package in game.get('subpackages', []):
        root = (project / package['root']).resolve(strict=True)
        if root == project or not root.is_dir() or not root.is_relative_to(project):
            raise ValueError('invalid subpackage root')
        if any(root.is_relative_to(other) or other.is_relative_to(root) for other in roots):
            raise ValueError('overlapping subpackage roots')
        roots.append(root)
    groups = {'main': []}
    groups.update({str(root.relative_to(project)): [] for root in roots})
    for path in sorted(project.rglob('*')):
        if path.is_symlink():
            raise ValueError('symbolic links are not supported')
        if not path.is_file():
            continue
        group = next((str(root.relative_to(project)) for root in roots if path.is_relative_to(root)), 'main')
        groups[group].append(path)
    result = {}
    for name, files in groups.items():
        buffer = io.BytesIO()
        with zipfile.ZipFile(buffer, 'w', compression=zipfile.ZIP_DEFLATED, compresslevel=9) as archive:
            for file in files:
                archive.write(file, file.relative_to(project))
        result[name] = {'files': len(files), 'raw_bytes': sum(file.stat().st_size for file in files), 'zip_estimate_bytes': len(buffer.getbuffer())}
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('project', type=Path)
    args = parser.parse_args()
    try:
        result = inspect(args.project)
    except (OSError, ValueError, KeyError, TypeError) as error:
        sys.exit(f'Cannot inspect project: {error}')
    print(json.dumps({'groups': result, 'total_raw_bytes': sum(x['raw_bytes'] for x in result.values()),
                      'total_zip_estimate_bytes': sum(x['zip_estimate_bytes'] for x in result.values()),
                      'note': 'ZIP estimates include all files and are not IDE upload-size measurements.'}, indent=2))


if __name__ == '__main__':
    main()
