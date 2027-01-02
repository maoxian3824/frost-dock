# FrostDock — Mac 风格磨砂 Dock 与桌面小组件套件

![.NET Framework](https://img.shields.io/badge/.NET%20Framework-4.x-512BD4?logo=dotnet&logoColor=white)
![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%7C%2011-0078D4?logo=windows&logoColor=white)
![License](https://img.shields.io/badge/License-MIT-green)

[中文](#中文) · [English](#english)

---

![FrostDock 演示](assets/FrostDock_Stage_HD.gif)

[▶ 观看完整 1080P 宣传片（含配乐）](https://github.com/maoxian3824/frost-dock/releases/latest) · [▶ Watch 1080p demo video](https://github.com/maoxian3824/frost-dock/releases/latest)

## 中文

纯原生 C# WinForms（零第三方 NuGet 依赖）实现的 Windows 11 Mac 风格桌面增强套件，包含：

1. **FrostDock**：底部圆角磨砂悬浮 Dock（自带工具箱）。
2. **ClockWidget**：桌面磨砂时钟小组件（6 套皮肤：经典表盘、经典数字、活字汉字矩阵、机械翻牌、滚轮数字、日晷进度光环 + 25 分钟专注倒计时）。
3. **MonitorWidget**：性能监控小组件（CPU 百分比与 60 秒实时曲线、内存占用、上下行实时网速）。
4. **WeatherWidget**：天气小组件（矢量天气图标、当前温度与最高最低温、未来 4 天预报、IP 自动定位与中文城市搜索）。
5. **TodoWidget**：桌面待办清单小组件（直接勾选、回车添加、点击文字编辑、滚轮翻页，支持中文输入法）。

### 直接下载运行

不想自己编译的话，直接前往 [Releases](https://github.com/maoxian3824/frost-dock/releases/latest) 下载最新压缩包（内含 `FrostDock.exe` 以及 `ClockWidget.exe`、`MonitorWidget.exe`、`WeatherWidget.exe`、`TodoWidget.exe` 四个小组件），解压后双击 `FrostDock.exe` 和你想要的小组件即可运行（Windows 自带 .NET Framework 4.x，无需额外安装依赖；小组件之间可右键互相启动，也可在任意小组件右键选「一键开启全部小组件」）。程序未做代码签名，若遇 SmartScreen 提示请点击 **“更多信息” → “仍要运行”**。

### 特性

#### FrostDock
- **真磨砂 + 完美圆角**：逐像素 Alpha 分层窗口（`UpdateLayeredWindow`）+ 背景软件模糊 + 半透明叠色，四角透明不方框。
- **平滑放大动画**：鼠标悬停图标底部固定、向上平滑放大；点击图标立即弹跳，动画不等待程序启动。
- **原生高清图标**：优先提取系统 EXE/DLL 原生图标与商店应用的无底板高清 PNG（`AppList.targetsize-256_altform-unplated.png`），自动裁剪透明边距并居中。
- **运行状态指示**：显示运行状态小圆点，区分已打开应用。
- **工具箱**：固定区右侧橙色工具箱图标，弹出磨砂工具面板，内置 8 个常用系统工具（屏幕截图、任务管理器、控制面板、设备管理器、系统信息、下载目录、临时目录、画图工具），全部使用真实系统图标；点击面板外部或再次点击图标即可关闭。
- **主题跟随系统**：支持跟随系统深浅主题（1 秒内自动切换），也可手动指定浅色/深色。
- **屏幕自适应**：适配屏幕 DPI 缩放、分辨率和工作区变化，窄屏自动等比收缩。
- **游戏与全屏保护**：检测到全屏/无边框全屏游戏或应用时自动隐藏，退出全屏自动恢复（可右键开启“最大化窗口时自动隐藏”）。

#### ClockWidget
- **6 套可切换皮肤**：右键「皮肤样式」选择，或直接**双击小组件**循环换肤；经典表盘支持平滑橙色秒针，数字时钟支持 12/24 小时制。
- **磨砂圆角卡片**：与 Dock 一致的逐像素透明圆角与后台线程磨砂模糊。
- **自由拖动与记忆**：左键按住拖动位置，松手自动保存；支持锁定位置、置顶、开机自动启动。
- **DPI 自适应与全屏隐藏**：高 DPI 缩放下清晰不发虚，同样支持全屏游戏时自动隐藏。

#### 小组件家族联动
- 任意小组件右键菜单都有 **「小组件」** 子菜单，可开关/启动其他小组件；点击 **「一键开启全部小组件」** 即可把整套桌面小组件全部打开。
- **`Ctrl + Alt + D`**：一键同时隐藏 / 显示 Dock 与当前正在运行的所有小组件。
- 每个小组件右键菜单均可单独开关 **开机自动启动**（默认不写入注册表）。

### 快捷键与操作

| 操作 | 功能 |
| --- | --- |
| `Ctrl + Alt + D` | **一键同时隐藏 / 显示 Dock 和全部正在运行的桌面小组件** |
| 左键点击 Dock 图标 | 启动应用或切换已打开窗口，图标立即弹跳 |
| 右键点击 Dock 空白处 | 主题切换（跟随系统 / 浅色 / 深色）、打开工具箱、最大化自动隐藏开关、退出 Dock |
| 左键拖动时钟卡片 | 移动时钟位置（自动保存） |
| 右键点击时钟卡片 | 切换模拟/数字、主题、置顶、最大化自动隐藏、热键提示、移回右上角、退出时钟 |

### 自定义固定图标（v1.2.0）

- **添加固定**：把 `.exe` 或 `.lnk` 快捷方式直接拖到 Dock 上松手；或右键 Dock → “添加固定图标…” 选择程序（可多选）；或右键竖线后的运行窗口图标 → “固定到 Dock”。
- **取消固定**：右键任意非工具箱的固定图标 → “取消固定此图标”（内置图标删掉后重启也不会恢复，工具箱不可删）。
- **一键还原**：右键菜单里的“恢复默认固定图标”可随时恢复初始布局。
- **持久化与命令行**：自定义固定项和移除记录分别保存在 exe 同目录的 `pinned_apps.ini`、`removed_pins.ini`；也支持 `FrostDock.exe --pin "程序路径"` 命令行参数将应用固定到正在运行的 Dock（不重复启动新实例）。

### 编译与运行

无需安装 Visual Studio 或任何 NuGet 包，系统自带的 .NET Framework 4.x 编译器即可编译：

1. 双击运行根目录下的 `build.bat`。
2. 编译产物输出到 `dist/`：
   - `dist/FrostDock.exe`
   - `dist/ClockWidget.exe`
   - `dist/MonitorWidget.exe`
   - `dist/WeatherWidget.exe`
   - `dist/TodoWidget.exe`
3. 双击 `FrostDock.exe` 和需要的桌面小组件即可运行（所有 exe 均为单文件独立运行，无需额外 DLL）。

### 开机自启

程序不写死自启。如需开机自动启动，可将两个 exe 的完整路径加入当前用户启动项：

```bat
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v FrostDock /t REG_SZ /d "\"C:\你的路径\FrostDock.exe\"" /f
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v FrostClockWidget /t REG_SZ /d "\"C:\你的路径\ClockWidget.exe\"" /f
```

如需取消自启，删除上述两个注册表值即可。

### 配置文件

配置文件保存在各自 exe 所在目录（UTF-8 编码）：

- `settings.ini`（Dock）：`themeMode`、`baseSize`、`spacing`、`sepSlot`、`cornerRadius`、`bottomGap`、`hidemax`。
- `clock_settings.ini`（时钟）：`x`、`y`、`style`、`themeMode`、`topmost`、`hidemax`。

> 注意：Dock 默认置顶显示，且未开启截图排除，因此截图、录屏与远程桌面画面都能正常拍到；磨砂模糊通过软件模糊缓存实现。

### 项目结构与运行环境

```text
frost-dock/
├─ src/
│  ├─ FrostDock.cs       # Dock + 工具箱源码
│  └─ ClockWidget.cs     # 时钟小组件源码
├─ build.bat             # 一键编译脚本
└─ README.md
```

- Windows 10 / Windows 11（推荐 Windows 11，视觉与商店图标路径针对 Win11 优化）
- .NET Framework 4.x（Windows 自带）

---

## English

A lightweight, pure C# WinForms (zero NuGet dependencies) desktop enhancement suite for Windows 10/11 with a Mac-style frosted glass Dock and a family of matching frosted desktop widgets:

1. **FrostDock**: bottom rounded frosted-glass floating Dock with a built-in utility toolbox.
2. **ClockWidget**: draggable frosted-glass clock with 6 skins (classic analog, classic digital, Chinese character matrix, split-flap, odometer rollers, day-progress halo ring with a 25-minute focus timer).
3. **MonitorWidget**: live CPU usage with a 60-second sparkline, RAM usage, and real-time upload/download speeds.
4. **WeatherWidget**: vector weather icons, current temperature and daily high/low, 4-day forecast, IP auto-location, and city search.
5. **TodoWidget**: interactive desktop to-do list (checkbox toggles, type & press Enter to add, click text to edit, mouse-wheel scrolling, native IME support).

Right-click any widget for the **小组件 (Widgets)** submenu to launch/toggle sibling widgets or **一键开启全部小组件 (Open all widgets)**. `Ctrl + Alt + D` (handled by FrostDock) hides/shows the Dock and all running widgets together. Each widget can enable its own auto-start at logon from its right-click menu.

### Download & Run (Prebuilt)

Grab the latest archive from [Releases](https://github.com/maoxian3824/frost-dock/releases/latest) (contains `FrostDock.exe` plus four standalone widgets: `ClockWidget.exe`, `MonitorWidget.exe`, `WeatherWidget.exe`, `TodoWidget.exe`) and run `FrostDock.exe` and whichever widgets you like after extracting. No extra runtime installation is required (uses the built-in Windows .NET Framework 4.x). The binaries are not code-signed, so if Windows SmartScreen appears, click **More info → Run anyway**.

### Features

#### FrostDock
- **True frosted glass & real rounded corners**: per-pixel alpha layered window (`UpdateLayeredWindow`) with software background blur and a translucent tint; corners stay transparent, never square.
- **Smooth magnification**: icons scale upward from a fixed bottom baseline on hover; clicking triggers an immediate bounce animation that does not wait for the app to launch.
- **Original native icons**: extracts high-resolution icons from EXE/DLL resources and unplated store-app PNGs (`AppList.targetsize-256_altform-unplated.png`), trims transparent margins, and centers them evenly.
- **Running indicators**: small dot under running apps to distinguish active windows.
- **Toolbox**: orange toolbox icon on the pinned side opens a frosted popup with 8 handy system tools (Screen Capture, Task Manager, Control Panel, Device Manager, System Information, Downloads, Temp, Paint), each using real Windows icons. Click outside the panel or click the toolbox icon again to close it.
- **System theme sync**: follows Windows light/dark theme automatically (switches within 1 second) or can be set manually.
- **Screen & DPI adaptive**: adapts to DPI scaling, resolution, and working-area changes; scales down proportionally on narrow screens.
- **Fullscreen game friendly**: auto-hides when a fullscreen or borderless-fullscreen app/game is in the foreground and restores when leaving fullscreen (optional "hide on maximized window" toggle in right-click menu).

#### ClockWidget
- **Two styles**: analog dial with smooth orange sweep second hand, or digital clock with large HH:mm, seconds, and date/weekday.
- **Matching frosted card**: same per-pixel transparent rounded card and software blur as the Dock.
- **Drag & remember**: drag with left mouse button to move; position saves automatically on release. Right-click menu switches style, theme, topmost, or moves back to top-right corner.
- **DPI aware & fullscreen auto-hide**: sharp at high DPI scaling and auto-hides in fullscreen apps just like the Dock.

### Shortcuts & Controls

| Action | Function |
| --- | --- |
| `Ctrl + Alt + D` | **Toggle visibility of BOTH the Dock and Clock widget** |
| Left-click Dock icon | Launch app or focus/minimize open window; icon bounces instantly |
| Right-click Dock background | Theme (Auto / Light / Dark), open Toolbox, hide-on-maximized toggle, quit Dock |
| Left-drag clock card | Move clock position (saved automatically) |
| Right-click clock card | Switch analog/digital, theme, topmost, hide-on-maximized, move to top-right, quit |

### Custom Pinned Icons (v1.2.0)

- **Pin**: Drag & drop any `.exe` or `.lnk` shortcut onto the Dock; or right-click the Dock and choose “添加固定图标…” to pick executables/shortcuts; or right-click a running unpinned icon after the separator and choose “固定到 Dock”.
- **Unpin**: Right-click any pinned icon (except the Toolbox) and choose “取消固定此图标”. Removed built-in icons stay removed across restarts.
- **Restore defaults**: Choose “恢复默认固定图标” from the Dock right-click menu anytime.
- **Persistence & CLI**: Custom pins and removed entries are saved in `pinned_apps.ini` and `removed_pins.ini` next to the executable. You can also run `FrostDock.exe --pin "<path>"` to pin an app into an already running Dock without spawning a second instance.

### Build from Source

No Visual Studio or NuGet packages required — uses the .NET Framework 4.x C# compiler bundled with Windows:

1. Run `build.bat` in the repository root.
2. Output is written to `dist/` (`FrostDock.exe`, `ClockWidget.exe`, `MonitorWidget.exe`, `WeatherWidget.exe`, `TodoWidget.exe`).
3. Double-click `FrostDock.exe` and whichever widget executables you want — every widget is a standalone single-file executable.

### Startup at Login

The apps do not write to the registry automatically. To enable auto-start at logon for your user account:

```bat
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v FrostDock /t REG_SZ /d "\"C:\YourPath\FrostDock.exe\"" /f
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v FrostClockWidget /t REG_SZ /d "\"C:\YourPath\ClockWidget.exe\"" /f
```

Delete those two registry values to disable auto-start.

### Configuration Files

Settings are stored next to each executable in UTF-8 INI files:

- `settings.ini` (Dock): `themeMode`, `baseSize`, `spacing`, `sepSlot`, `cornerRadius`, `bottomGap`, `hidemax`.
- `clock_settings.ini` (Clock): `x`, `y`, `style` (`0`–`5` 对应六套皮肤), `themeMode`, `topmost`, `hidemax`, `hour12`, `showSeconds`, `lockPos`.
- `monitor_settings.ini` / `weather_settings.ini` / `todo_settings.ini`: 各自小组件的位置、主题、置顶、锁定位置与开机自启偏好（Weather 另存 `city`/`lat`/`lon`）。
- `todo_items.ini`: 待办事项列表（自动保存）。

> Note: The Dock is topmost by default and does **not** exclude itself from screen capture, so screenshots, recordings, and remote desktop sessions can see it normally.

### Project Structure & Requirements

```text
frost-dock/
├─ src/
│  ├─ FrostDock.cs       # Dock + Toolbox source
│  └─ ClockWidget.cs     # Clock widget source
├─ build.bat             # One-click build script
└─ README.md
```

- Windows 10 / Windows 11 (Windows 11 recommended; visuals and store icon paths are tuned for Win11)
- .NET Framework 4.x (included with Windows)
