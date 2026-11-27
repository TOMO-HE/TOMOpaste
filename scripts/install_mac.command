#!/bin/bash
set -euo pipefail

cd -- "$(dirname -- "$0")"
if [[ "$(uname -s)" != Darwin || "$(uname -m)" != arm64 ]]; then
  echo "此安装包适用于 Apple Silicon Mac，请使用原生 ARM64 终端运行。" >&2
  exit 1
fi
major="$(/usr/bin/sw_vers -productVersion | /usr/bin/cut -d. -f1)"
if ((major < 13)); then
  echo "需要 macOS 13 或更新版本。" >&2
  exit 1
fi

destination="$HOME/Applications/TOMOpaste.app"
if [[ -e "$destination" || -L "$destination" ]]; then
  echo "此位置已有 TOMOpaste：$destination" >&2
  echo "请先退出旧版并移走旧版应用，再重新运行。历史和设置位于应用目录之外。" >&2
  exit 1
fi
mkdir -p "$HOME/Applications"
stage="$(/usr/bin/mktemp -d "$HOME/Applications/.tomopaste-XXXXXXXX")"
cleanup() { /bin/rm -rf -- "$stage"; }
trap cleanup EXIT
/usr/bin/ditto -x -k TOMOpaste-app.zip "$stage"
/usr/bin/codesign --force --deep --sign - "$stage/TOMOpaste.app"
/usr/bin/codesign --verify --deep --strict "$stage/TOMOpaste.app"
/bin/mv -n -- "$stage/TOMOpaste.app" "$destination"
if [[ -e "$stage/TOMOpaste.app" ]]; then
  echo "目标位置已有应用，安装未覆盖旧版。" >&2
  exit 1
fi
echo "安装完成：$destination"
