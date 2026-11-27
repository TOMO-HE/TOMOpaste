# TOMOpaste

TOMOpaste 是一款本地截图、标注和桌面贴图工具，使用 TOMO AI Monitor 的深色配色、点阵标记和珊瑚红强调色。源码采用 [MIT 许可证](LICENSE)。

| 平台 | 安装方式 |
| --- | --- |
| Windows 10 / 11 x64 | 运行 Setup 安装器，再从开始菜单启动。便携版解压后直接运行。升级前从系统托盘退出旧版，设置和历史仍使用原有目录。 |
| Apple Silicon，macOS 13 或更新版本 | 打开 DMG，将 TOMOpaste 拖入 Applications。使用本地离线 ZIP 时，解压整个压缩包，在终端输入 `bash `（末尾留空格），将 `Install.command` 拖入终端后按回车。安装脚本验证本地签名并安装到 `~/Applications`。 |

Windows 安装器当前没有发布者签名。macOS 包使用临时签名，未做 Apple 公证，系统的默认安全策略可能阻止从网络下载的包启动。

Windows 和 Mac 版都采用大字号界面。Windows 控件跟随系统显示缩放，Mac 使用原生系统字体。标注画布继续按截图原始像素显示。

首次使用 Mac 截图时，按系统提示授予屏幕录制权限。若之前已拒绝，在“系统设置 → 隐私与安全性 → 屏幕与系统音频录制”允许 TOMOpaste 后重新打开。应用只读取屏幕图像。

| 操作 | Windows 默认热键 | macOS 默认热键 |
| --- | --- | --- |
| 区域截图 | F6 | F6 |
| 窗口截图 | F7 | F7 |
| 全屏截图 | Ctrl+Shift+F6 | Command+Shift+F6 |
| 屏幕取色 | Ctrl+Shift+C | Command+Shift+C |
| 贴出剪贴板图片 | Ctrl+Shift+V | Command+Shift+V |

可在“快捷键 / 设置”修改全局快捷键。若 Mac 的功能键用于控制硬件，可按住 Fn 再按对应功能键，或使用自定义快捷键。

- 截图后可用箭头、矩形、椭圆、文字、画笔、马赛克、高亮。支持撤销、重做、复制和保存 PNG。
- 点击“贴到屏幕”生成置顶窗口。拖动标题栏或图片可移动，窗口边缘、滚轮和按钮可缩放，旋转每次 90°。贴图可复制、保存和关闭。
- 取色支持 HEX 与 RGB。历史默认保留 50 张，可改上限或关闭，可重新打开标注、生成贴图或删除。
- Windows 设置与历史在 `%LOCALAPPDATA%\TOMOpaste`。Mac 在 `~/Library/Application Support/TOMOpaste`。应用没有联网功能。
- Mac 的窗口截图从缩略图列表选择窗口。区域和取色覆盖鼠标所在的显示器，全屏覆盖所有可读显示器。受保护的画面可能无法捕获。Windows 窗口截图保留原有行为，只截取窗口在桌面上可见的矩形。

## 从源码构建

- Windows 使用 .NET Framework 的 x64 C# 编译器。在仓库根目录运行 `./windows/build.ps1`，产物在 `dist/`。
- Mac 使用 Electron ARM64。需要 Apple Silicon、Python 3.11+ 和 macOS 自带工具。在仓库根目录运行 `bash scripts/build_mac.sh`，脚本校验 Electron 的 SHA-256、组装和签名应用、验证架构并执行启动自检，再生成 DMG。
- 图标生成脚本是 `python scripts/icon.py`。项目内已有生成的图标。
- GitHub Actions 可手动构建两个平台。推送 `v2.0.0` 标签会在两个作业成功后创建 Release，并附上安装包及 SHA-256。

本地 Windows 构建通过了桌面截图、七种标注渲染、撤销/重做、贴图旋转、历史留存和安装包载荷检查。Mac 离线包在 Windows 上组装并检查了 ARM64 可执行文件，macOS 签名、启动和交互需在 Apple Silicon 上验证。GitHub 的构建作业包含 ARM64 启动自检。
