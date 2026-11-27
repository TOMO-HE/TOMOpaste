"""Assemble an Apple Silicon .app ZIP, preserving the upstream symlinks and modes."""
import argparse
import hashlib
import plistlib
import stat
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile, ZipInfo

ROOT = Path(__file__).resolve().parents[1]
ELECTRON_VERSION = "45.5.0"
ELECTRON_SHA256 = "00d345b061064de7e6e2c02bec7ffa1adb7ef488fe4b673bd8ad3e059a182245"
APP = "TOMOpaste.app/Contents/"


def add_file(archive, name, content, executable=False):
    info = ZipInfo(name)
    info.create_system = 3
    info.external_attr = (stat.S_IFREG | (0o755 if executable else 0o644)) << 16
    info.compress_type = ZIP_DEFLATED
    archive.writestr(info, content)


def app_zip(runtime, destination):
    with ZipFile(runtime) as source, ZipFile(destination, "w", ZIP_DEFLATED) as out:
        info = plistlib.loads(source.read("Electron.app/Contents/Info.plist"))
        info.update(CFBundleDisplayName="TOMOpaste", CFBundleName="TOMOpaste",
                    CFBundleIdentifier="org.tomopaste.desktop", CFBundleIconFile="tomo.icns",
                    CFBundleShortVersionString="2.0.0", CFBundleVersion="2.0.0",
                    NSScreenCaptureUsageDescription="TOMOpaste uses screen recording for screenshots and color sampling.")
        info.pop("NSAudioCaptureUsageDescription", None)
        for record in source.infolist():
            name = record.filename
            if not name.startswith("Electron.app/"):
                continue
            relative = name.removeprefix("Electron.app/")
            if relative in ("Contents/_CodeSignature/", "Contents/_CodeSignature/CodeResources",
                            "Contents/Resources/default_app.asar", "Contents/Resources/electron.icns"):
                continue
            content = plistlib.dumps(info) if relative == "Contents/Info.plist" else source.read(record)
            record.filename = "TOMOpaste.app/" + relative
            out.writestr(record, content)
        for name in ("package.json", "main.js", "preload.js", "index.html", "renderer.js", "style.css"):
            add_file(out, APP + "Resources/app/" + name, (ROOT / "mac" / name).read_bytes())
        add_file(out, APP + "Resources/app/assets/tomo.png", (ROOT / "assets/tomo.png").read_bytes())
        add_file(out, APP + "Resources/tomo.icns", (ROOT / "assets/tomo.icns").read_bytes())
        add_file(out, APP + "Resources/app/LICENSE", (ROOT / "LICENSE").read_bytes())
        add_file(out, APP + "Resources/Electron-LICENSE.txt", source.read("LICENSE"))
        add_file(out, APP + "Resources/LICENSES.chromium.html", source.read("LICENSES.chromium.html"))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("runtime", type=Path)
    parser.add_argument("destination", type=Path)
    parser.add_argument("--offline-installer", action="store_true")
    args = parser.parse_args()
    with args.runtime.open("rb") as source:
        digest = hashlib.file_digest(source, "sha256").hexdigest()
    if digest != ELECTRON_SHA256:
        raise SystemExit("Incorrect Electron Apple Silicon runtime SHA-256")
    if not args.offline_installer:
        app_zip(args.runtime, args.destination)
        return
    inner = args.destination.with_name(args.destination.stem + "-payload.tmp")
    try:
        app_zip(args.runtime, inner)
        with ZipFile(args.destination, "w", ZIP_DEFLATED) as out:
            with inner.open("rb") as source, out.open("TOMOpaste-app.zip", "w", force_zip64=True) as dest:
                while data := source.read(1024 * 1024):
                    dest.write(data)
            add_file(out, "Install.command", (ROOT / "scripts/install_mac.command").read_bytes(), executable=True)
            add_file(out, "README.txt",
                     "Apple Silicon · macOS 13+\n解压整包，在终端运行 bash /路径/Install.command。"
                     "\n安装到 ~/Applications 并验证本地签名。该包没有 Apple 开发者签名或公证。\n".encode())
    finally:
        inner.unlink(missing_ok=True)


if __name__ == "__main__":
    main()
