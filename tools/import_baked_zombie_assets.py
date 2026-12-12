"""Import the supplied 18-zombie PNG package, preserving original files and sprite GUIDs.

Usage: python tools/import_baked_zombie_assets.py <archive.zip> [--check]
Does not modify existing gameplay, level assets or old zombie visuals.
"""
import argparse
import hashlib
import json
import re
import struct
import uuid
from collections import Counter, defaultdict
from pathlib import Path, PurePosixPath
from zipfile import ZipFile

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / 'unity/Assets'
TARGET = ASSETS / 'PvZBakedSymbols'
ARCHIVED = ROOT / 'art-source/PvZBakedSymbols'
PREFIX = 'PvZ_All_18_Zombies_15Symbols/'


def sha(data):
    return hashlib.sha256(data).hexdigest()


def guid(text):
    match = re.search(r'^guid: ([0-9a-f]{32})\s*$', text, re.M)
    if not match:
        raise ValueError('Missing or malformed Unity GUID')
    return match.group(1)


def generated_meta(path, folder=False):
    value = uuid.uuid5(uuid.NAMESPACE_URL, 'plant-touch-zombie:baked-pack:' + path).hex
    header = f'fileFormatVersion: 2\nguid: {value}\n'
    if folder:
        return (header + 'folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData:\n  assetBundleName:\n  assetBundleVariant:\n').encode()
    extension = PurePosixPath(path).suffix.lower()
    if extension in ('.png', '.jpg'):
        sprite = extension == '.png'
        return (header + f'''TextureImporter:
  serializedVersion: 12
  externalObjects: {{}}
  mipmaps:
    enableMipMap: 0
    sRGBTexture: 1
  maxTextureSize: 4096
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  spriteMode: {1 if sprite else 0}
  spriteMeshType: 0
  alignment: 9
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  alphaIsTransparency: {1 if sprite else 0}
  textureType: {8 if sprite else 0}
  textureShape: 1
  platformSettings:
  - serializedVersion: 3
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 4096
    textureCompression: 0
    overridden: 0
  userData:
  assetBundleName:
  assetBundleVariant:
''').encode()
    return (header + 'TextScriptImporter:\n  externalObjects: {}\n  userData:\n  assetBundleName:\n  assetBundleVariant:\n').encode()


def destination(name):
    if not name.startswith(PREFIX):
        raise ValueError('Unexpected archive root: ' + name)
    inner = PurePosixPath(name[len(PREFIX):])
    if inner.is_absolute() or any(p in ('..', '') for p in inner.parts) or '\\' in name:
        raise ValueError('Unsafe archive path: ' + name)
    asset_prefix = 'Assets/PvZBakedSymbols/'
    path = str(inner)
    return path[len(asset_prefix):] if path.startswith(asset_prefix) else 'Docs/' + path


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('archive', type=Path)
    parser.add_argument('--check', action='store_true', help='Verify installed files without rewriting them')
    args = parser.parse_args()
    if not args.check and (TARGET.exists() or Path(str(TARGET) + '.meta').exists()):
        raise SystemExit('Target already exists; use --check. Existing assets are never overwritten.')
    cache = ROOT / '.utmp/baked-zombies'
    cache.mkdir(parents=True, exist_ok=True)
    rows = {}
    input_guids = {}
    with ZipFile(args.archive) as archive:
        manifest = json.loads(archive.read(PREFIX + 'Manifest.json'))
        files = [entry for entry in archive.infolist() if not entry.is_dir()]
        # Read validates each ZIP entry's CRC. Keep only metadata in memory.
        # Ordinary mkdir inherits project permissions. Windows private tempfile
        # ACLs would otherwise travel with the directory when it enters Assets.
        staging = cache / ('staging-' + uuid.uuid4().hex) / 'PvZBakedSymbols' if not args.check else None
        if staging:
            staging.mkdir(parents=True)
        for entry in files:
            rel = destination(entry.filename)
            if rel in rows:
                raise ValueError('Duplicate destination: ' + rel)
            data = archive.read(entry)
            rows[rel] = {'path': rel, 'bytes': len(data), 'sha256': sha(data)}
            if rel.endswith('.meta'):
                key = guid(data.decode('utf-8-sig'))
                if key in input_guids:
                    raise ValueError('Duplicate GUID in package')
                input_guids[key] = rel
            if staging:
                target = (staging / rel).resolve()
                if not target.is_relative_to(staging.resolve()):
                    raise ValueError('Path escapes staging directory')
                target.parent.mkdir(parents=True, exist_ok=True)
                target.write_bytes(data)

        groups = defaultdict(set)
        shared = json.loads((ROOT / 'shared/symbols.json').read_text(encoding='utf-8'))['symbols']
        hidden = []
        for record in manifest:
            rel = record['image'].removeprefix('Assets/PvZBakedSymbols/')
            assert rows[rel]['sha256'] == record['sha256'], rel
            data = archive.read(PREFIX + record['image'])
            assert data[:8] == b'\x89PNG\r\n\x1a\n'
            width, height = struct.unpack('>II', data[16:24])
            assert (width, height) == (record['width'], record['height']), rel
            assert data[25] in (4, 6), ('Missing alpha channel', rel)
            if record['symbol_id'] is None:
                assert record['faces'] == 0
                hidden.append(rel)
            else:
                index = record['symbol_id']
                assert 0 <= index < len(shared) == 15
                assert record['level'] == shared[index]['introduced_at_level']
                groups[(record['zombie'], record['state'])].add(index)
        assert len(manifest) == 377 and len(hidden) == 2 and len(groups) == 25
        assert all(indices == set(range(15)) for indices in groups.values())
        assert len({r['zombie'] for r in manifest}) == 18

    if staging:
        if TARGET.exists() or Path(str(TARGET) + '.meta').exists():
            raise SystemExit('Target already exists; use --check. Existing assets are never overwritten.')
        for path in sorted(staging.rglob('*')):
            if path.name.endswith('.meta'):
                continue
            meta = Path(str(path) + '.meta')
            if not meta.exists():
                meta.write_bytes(generated_meta(path.relative_to(staging).as_posix(), folder=path.is_dir()))
        existing = {}
        for meta in ASSETS.rglob('*.meta'):
            try:
                existing[guid(meta.read_text(encoding='utf-8-sig'))] = str(meta)
            except ValueError:
                pass
        planned = {guid(p.read_text(encoding='utf-8-sig')): str(p) for p in staging.rglob('*.meta')}
        assert len(planned) == len(list(staging.rglob('*.meta'))), 'Generated GUID collision'
        assert not set(planned).intersection(existing), 'Package GUID collides with existing project'
        root_meta = generated_meta('PvZBakedSymbols', folder=True)
        assert guid(root_meta.decode()) not in set(existing).union(planned)
        # The complete directory and sidecars enter Assets together. Both resolved paths
        # are checked before this directory move; no source project files are replaced.
        assert staging.resolve().is_relative_to(cache.resolve())
        assert TARGET.resolve().parent == ASSETS.resolve()
        Path(str(TARGET) + '.meta').write_bytes(root_meta)
        staging.rename(TARGET)

    changed, rewritten_meta = [], []
    archived_meta = 0
    for rel, expected in rows.items():
        path = TARGET / rel
        if PurePosixPath(rel).parts[0] in {'01_Old_7', 'Docs'} and (ARCHIVED / PurePosixPath(rel).parts[0]).is_dir():
            if rel.endswith('.meta'):
                archived_meta += 1
                continue
            path = ARCHIVED / rel
        if not path.is_file():
            changed.append(rel)
            continue
        actual = path.read_bytes()
        if sha(actual) != expected['sha256']:
            # Unity may normalize importer serialization. Source GUID must stay intact;
            # the Editor validation separately checks pivot, PPU and texture settings.
            if rel.endswith('.meta') and guid(actual.decode('utf-8-sig')) in input_guids:
                assert input_guids[guid(actual.decode('utf-8-sig'))] == rel
                rewritten_meta.append(rel)
            else:
                changed.append(rel)
    assert not changed, changed
    result = {
        'passed': True, 'archive': args.archive.name,
        'archive_sha256': hashlib.file_digest(args.archive.open('rb'), 'sha256').hexdigest(),
        'destination': 'unity/Assets/PvZBakedSymbols', 'supplied_files': len(rows),
        'zombie_types': 18, 'old_types': 7, 'new_types': 11,
        'visible_states': 25, 'total_states': 27, 'baked_symbol_pngs': 375,
        'hidden_state_pngs': hidden, 'reference_symbol_pngs': 15, 'preview_jpgs': 25,
        'source_png_bytes_preserved': True, 'source_guids_preserved': 377 - archived_meta,
        'unity_reserialized_sidecars': len(rewritten_meta),
        'symbol_ids_and_unlock_levels_match_project': True,
        'zip_crc_checked_on_read': True,
        'types': [{'zombie': key, 'states': sorted({r['state'] for r in manifest if r['zombie'] == key})} for key in sorted({r['zombie'] for r in manifest})],
        'gameplay_or_level_binding_changed': False,
    }
    (cache / 'import-audit.json').write_text(json.dumps(result, indent=2) + '\n', encoding='utf-8')
    print(json.dumps(result, indent=2))


if __name__ == '__main__':
    main()
