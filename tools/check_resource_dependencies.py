"""Compare sprite dependencies of Unity Resources before and after a change."""

import argparse
from collections import deque
from pathlib import Path
import re
import subprocess


ROOT = Path(__file__).resolve().parents[1]
ASSETS = Path("unity/Assets")
META_GUID = re.compile(rb"^guid: ([a-f0-9]{32})$", re.MULTILINE)
REFERENCE = re.compile(rb"\{fileID: (-?\d+), guid: ([a-f0-9]{32}), type: \d+\}")
SERIALIZED = {".asset", ".anim", ".controller", ".mat", ".prefab", ".unity"}
IMAGES = {".png", ".jpg", ".jpeg"}


def git(*args):
    return subprocess.check_output(["git", *args], cwd=ROOT)


def trace(resources, assets, read):
    pending = deque(resources)
    tree = {}
    sprites = set()
    while pending:
        source = pending.popleft()
        if source in tree or source.suffix not in SERIALIZED:
            continue
        tree[source] = set()
        for file_id, guid in REFERENCE.findall(read(source)):
            target = assets.get(guid)
            if not file_id or file_id == b"0" or target is None:
                continue
            tree[source].add(target)
            if target.suffix.lower() in IMAGES and file_id != b"2800000":
                sprites.add((guid, file_id))
            pending.append(target)
    return sprites, tree


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("baseline", help="Git revision before the Resources migration")
    args = parser.parse_args()
    prior = {Path(p) for p in git("ls-tree", "-r", "--name-only", "-z", args.baseline, "--", str(ASSETS.as_posix())).decode().split("\0") if p}
    changed = {Path(p) for p in git("diff", "--name-only", "-z", args.baseline, "--", str(ASSETS.as_posix())).decode().split("\0") if p}

    def current(path):
        return (ROOT / path).read_bytes()

    def before(path):
        if path not in changed and (ROOT / path).is_file():
            return current(path)
        return git("show", f"{args.baseline}:{path.as_posix()}")

    def measure(paths, read, label):
        assets = {}
        for path in paths:
            if path.suffix != ".meta":
                continue
            match = META_GUID.search(read(path).replace(b"\r\n", b"\n"))
            if match:
                assets[match[1]] = path.with_suffix("")
        resources = ASSETS / "Resources"
        roots = [p for p in paths if p.is_relative_to(resources) and p.suffix in SERIALIZED]
        sprites, tree = trace(roots, assets, read)
        direct = [p for p in roots if p.parent == resources]
        startup, _ = trace(direct, assets, read)
        print(f"{label}: {len(sprites)} sprite references from all Resources, "
              f"{len(startup)} from top-level Resources, {len(tree)} serialized dependencies")
        for root in sorted(p for p in roots if p.stem == "LevelCatalog" or p.parent.name == "Maps"):
            count, _ = trace([root], assets, read)
            print(f"  {root.name}: {len(tree[root])} direct dependencies, {len(count)} sprites")
        return len(sprites), len(startup)

    previous = measure(prior, before, "Before")
    after = measure([p.relative_to(ROOT) for p in (ROOT / ASSETS).rglob("*") if p.is_file()], current, "After")
    return int(after[0] >= previous[0] or after[1] >= previous[1])


if __name__ == "__main__":
    raise SystemExit(main())
