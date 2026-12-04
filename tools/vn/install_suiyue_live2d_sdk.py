"""Stage the pinned Cubism SDK for the game, excluding Live2D sample content."""

from pathlib import Path, PurePosixPath
import hashlib
import tarfile

ROOT = Path(__file__).resolve().parents[2]
PACKAGE = Path(__file__).parent / "live2d_integration_20261105/CubismSdkForUnity-5-r.6.1.unitypackage"
PACKAGE_SHA256 = "7e16fda1140b3199b5d231422243b3396d7c5b07b4ce1bb510bacc72246bd2ad"
SDK_ROOT = ("Assets", "Live2D", "Cubism")


def install():
    with PACKAGE.open("rb") as package:
        if hashlib.file_digest(package, "sha256").hexdigest() != PACKAGE_SHA256:
            raise ValueError("Unexpected Cubism SDK package checksum")
    with tarfile.open(PACKAGE, "r:gz") as archive:
        members = {item.name: item for item in archive.getmembers()}
        files = []
        for name, item in members.items():
            if not name.endswith("/pathname"):
                continue
            path = PurePosixPath(archive.extractfile(item).read().decode("utf-8").strip())
            if path.parts[:3] != SDK_ROOT or "Samples" in path.parts or ".." in path.parts:
                continue
            target = ROOT.joinpath(*path.parts)
            prefix = name.rsplit("/", 1)[0]
            for entry_name, destination in (("asset", target), ("asset.meta", target.with_name(target.name + ".meta"))):
                member = members.get(f"{prefix}/{entry_name}")
                if member is None:
                    continue
                data = archive.extractfile(member).read()
                if destination.exists() and destination.read_bytes() != data:
                    raise ValueError(f"Refusing to replace edited SDK file: {destination}")
                files.append((destination, data))
        for destination, data in files:
            if not destination.exists():
                destination.parent.mkdir(parents=True, exist_ok=True)
                destination.write_bytes(data)
    print(f"Cubism R6.1 SDK ready: {len(files)} package files")


if __name__ == "__main__":
    install()
