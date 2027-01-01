# FrostDock — Mac 风格磨砂 Dock 与时钟桌面小组件

纯原生 C# WinForms（零第三方 NuGet 依赖）实现的 Windows 11 Mac 风格桌面增强套件，包含：

1. **FrostDock**：底部圆角磨砂悬浮 Dock（自带工具箱）。
2. **ClockWidget**：桌面磨砂时钟小组件（模拟表盘 / 数字时钟双模式）。

## 特性

### FrostDock
- **真磨砂 + 完美圆角**：逐像素 Alpha 分层窗口（`UpdateLayeredWindow`）+ 背景软件模糊 + 半透明叠色，四角透明不方框。
- **平滑放大动画**：鼠标悬停图标底部固定、向上平滑放大；支持启动/点击弹跳动画，不遮挡不裁切。
- **原生高清图标**：优先提取系统 EXE/DLL 原生图标与商店应用的无底板高清 PNG（`AppList.targetsize-256_altform-unplated.png`），自动裁剪透明边距并居中。
- **实时运行指示**：显示运行状态小圆点，点击应用图标立即起跳并在后台线程启动程序（动画不等待进程启动）。
- **工具箱**：固定区右侧橙色工具箱图标，弹出磨砂工具面板，内置 8 个常用系统工具（屏幕截图、任务管理器、控制面板、设备管理器、系统信息、下载目录、临时目录、画图工具），点击面板外部或再次点击图标即可关闭。
- **主题跟随系统**：支持跟随系统深浅主题（1 秒内自动切换），也可手动指定浅色/深色。
- **屏幕自适应**：适配屏幕 DPI 缩放、分辨率和工作区变化，窄屏自动等比收缩。
- **游戏与全屏保护**：检测到全屏/无边框全屏游戏或应用时自动隐藏，退出全屏自动恢复（可右键开启“最大化窗口时自动隐藏”）。

### ClockWidget
- **双模式**：模拟表盘（橙色平滑扫秒秒针）与数字时钟（大号时间 + 秒数 + 日期星期）一键切换。
- **磨砂圆角卡片**：与 Dock 一致的逐像素透明圆角与背景模糊。
- **自由拖动与记忆**：左键按住拖动位置，松手自动保存；右键菜单可切换样式、主题、置顶、移回右上角。
- **DPI 自适应与全屏隐藏**：高 DPI 缩放下清晰不发虚，同样支持全屏游戏时自动隐藏。

## 快捷键与操作

| 操作 | 功能 |
| --- | --- |
| `Ctrl + Alt + D` | **一键同时隐藏 / 显示 Dock 和时钟小组件** |
| 左键点击 Dock 图标 | 启动应用或切换已打开窗口，图标立即弹跳 |
| 右键点击 Dock 空白处 | 主题切换（跟随系统 / 浅色 / 深色）、打开工具箱、最大化自动隐藏开关、退出 Dock |
| 左键拖动时钟卡片 | 移动时钟位置（自动保存） |
| 右键点击时钟卡片 | 切换模拟/数字、主题、置顶、最大化和热键提示、移回右上角、退出时钟 |

## 编译与运行

无需安装 Visual Studio 或任何 NuGet 包，系统自带的 .NET Framework 4.x 编译器即可编译：

1. 双击运行根目录下的 `build.bat`。
2. 编译产物输出到 `dist/`：
   - `dist/FrostDock.exe`
   - `dist/ClockWidget.exe`
3. 直接双击运行这两个 exe（建议同时运行，以获得完整桌面体验）。

## 开机自启

程序不写死自启。如需开机自动启动，可将两个 exe 的完整路径加入当前用户启动项：

```bat
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v FrostDock /t REG_SZ /d "\"C:\你的路径\FrostDock.exe\"" /f
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v FrostClockWidget /t REG_SZ /d "\"C:\你的路径\ClockWidget.exe\"" /f
```

如需取消自启，删除上述两个注册表值即可。

## 配置文件

配置文件保存在各自 exe 所在目录（UTF-8 编码）：

- `settings.ini`（Dock）：`themeMode`、`baseSize`、`spacing`、`sepSlot`、`cornerRadius`、`bottomGap`、`hidemax`。
- `clock_settings.ini`（时钟）：`x`、`y`、`style`、`themeMode`、`topmost`、`hidemax`。

> 注意：Dock 默认置顶显示，且未开启截图排除，因此截图、录屏与远程桌面画面都能正常拍到；磨砂模糊通过软件模糊缓存实现。

## 项目结构

```text
frost-dock/
├─ src/
│  ├─ FrostDock.cs       # Dock + 工具箱源码
│  └─ ClockWidget.cs     # 时钟小组件源码
├─ build.bat             # 一键编译脚本
└─ README.md
```

## 运行环境

- Windows 10 / Windows 11（推荐 Windows 11，视觉与商店图标路径针对 Win11 优化）
- .NET Framework 4.x（Windows 自带）
