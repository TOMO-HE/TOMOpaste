#!/bin/bash
set -euo pipefail
cd -- "$(dirname -- "$0")/.."
[[ "$(uname -s)" == Darwin && "$(uname -m)" == arm64 ]] || { echo 'Apple Silicon macOS required'; exit 1; }

mkdir -p .build dist
stage="$(mktemp -d "$(pwd)/.build/tomopaste-XXXXXXXX")"
trap 'rm -rf -- "$stage"' EXIT
runtime='.build/electron-v45.5.0-darwin-arm64.zip'
if [[ ! -f "$runtime" ]]; then
  curl -fL --retry 3 https://github.com/electron/electron/releases/download/v45.5.0/electron-v45.5.0-darwin-arm64.zip -o "$stage/electron.zip"
  mv "$stage/electron.zip" "$runtime"
fi
python3 scripts/package_mac.py "$runtime" "$stage/app.zip"
mkdir "$stage/image"
ditto -x -k "$stage/app.zip" "$stage/image"
bundle="$stage/image/TOMOpaste.app"
codesign --force --deep --sign - "$bundle"
codesign --verify --deep --strict "$bundle"
lipo -verify_arch arm64 "$bundle/Contents/MacOS/Electron"
python3 - "$bundle/Contents/MacOS/Electron" "$stage/test" <<'PY'
import json
import subprocess
import sys
from pathlib import Path
subprocess.run([sys.argv[1], "--self-test", sys.argv[2]], check=True, timeout=60)
result = json.loads((Path(sys.argv[2]) / "result.json").read_text())
assert result == {"arch": "arm64", "pngAndHistory": True, "annotations": True}, result
print(result)
PY
ln -s /Applications "$stage/image/Applications"
hdiutil create -ov -format UDZO -volname TOMOpaste -srcfolder "$stage/image" 'dist/TOMOpaste-2.0.0-macOS-arm64.dmg'
hdiutil verify 'dist/TOMOpaste-2.0.0-macOS-arm64.dmg'
