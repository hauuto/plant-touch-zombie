"""Check the Android importer settings committed with the baked PNGs."""

import re
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1] / "unity/Assets/PvZBakedSymbols"
ANDROID = (
    "  - serializedVersion: 4\n"
    "    buildTarget: Android\n"
    "    maxTextureSize: 512\n"
    "    resizeAlgorithm: 0\n"
    "    textureFormat: 47\n"
    "    textureCompression: 2\n"
    "    compressionQuality: 50\n"
    "    crunchedCompression: 0\n"
    "    allowsAlphaSplitting: 0\n"
    "    overridden: 1\n"
    "    ignorePlatformSupport: 0\n"
    "    androidETC2FallbackOverride: 0\n"
    "    forceMaximumCompressionQuality_BC6H_BC7: 0\n"
)


def main():
    paths = sorted(ROOT.rglob("*.png.meta"))
    valid = []
    for path in paths:
        content = path.read_text(encoding="utf-8")
        if (
            content.count("    buildTarget: Android\n") == 1
            and ANDROID in content
            and re.findall(r"^    enableMipMap: (\d+)$", content, re.M) == ["0"]
            and re.findall(r"^  isReadable: (\d+)$", content, re.M) == ["0"]
        ):
            valid.append(path)
        else:
            print(f"Invalid: {path.relative_to(ROOT)}")

    # Archival folders may be moved outside Assets together.
    archived = Path(__file__).resolve().parents[1] / "art-source/PvZBakedSymbols"
    archived_count = sum(
        1 for folder in ("01_Old_7", "Docs") for _ in (archived / folder).rglob("*.png")
    )
    print(f"Valid Android overrides: {len(valid)}/{len(paths)}; archived: {archived_count}")
    for path in valid[:3]:
        print(f"  {path.relative_to(ROOT)}: 512, ETC2_RGBA8")
    return int(len(valid) != len(paths) or len(paths) + archived_count != 392)


if __name__ == "__main__":
    raise SystemExit(main())
