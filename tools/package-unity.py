"""Build an adapter source ZIP for installation into Assets."""

import argparse
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile, ZipInfo


ROOT = Path(__file__).resolve().parents[1]
SOURCE_EXTENSIONS = {".cs", ".shader", ".otf", ".txt"}
ADAPTERS = {
    "YamaPlayer": ("YamaBiliDanmakuV3", ROOT),
    "iwaSync3": ("IwaBiliDanmakuV3", ROOT / "IwaBiliDanmakuV3"),
    "VizVid": ("VizVidBiliDanmakuV3", ROOT / "VizVidBiliDanmakuV3"),
    "YamaPlayer-Tablet": ("YamaBiliDanmakuTabletV3", ROOT / "YamaBiliDanmakuTabletV3"),
}


def add_sources(archive, directory, target):
    for path in sorted(directory.rglob("*")):
        if path.is_file() and path.suffix in SOURCE_EXTENSIONS:
            entry = ZipInfo((target / path.relative_to(directory)).as_posix())
            archive.writestr(entry, path.read_bytes(), compress_type=ZIP_DEFLATED)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    parser.add_argument("--adapter", choices=ADAPTERS, action="append", help="Defaults to YamaPlayer.")
    args = parser.parse_args()
    output = args.output.resolve()
    output.mkdir(parents=True, exist_ok=True)

    for player in dict.fromkeys(args.adapter or ["YamaPlayer"]):
        folder, source = ADAPTERS[player]
        path = output / f"PaulKoiPlayer-{player}.zip"
        pending = path.with_suffix(".zip.tmp")
        with ZipFile(pending, "w") as archive:
            if source != ROOT:
                add_sources(archive, ROOT / "Adapters/Editor", Path("Assets/PaulKoiPlayer/Editor"))
            for part in ("Editor", "Runtime", "Shaders", "Fonts"):
                add_sources(archive, source / part, Path("Assets") / folder / part)
        pending.replace(path)
        print(path)


if __name__ == "__main__":
    main()
