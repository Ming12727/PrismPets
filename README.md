<p align="center">
  <img src="assets/hero-banner.svg" alt="Prism Pets — Zero-Injection Windows Desktop Pets" width="920" />
</p>

<p align="center">
  <strong>简体中文</strong> · <a href="README.en.md">English</a>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/license-GPL--3.0-d97757?style=flat-square" alt="GPL-3.0" />
  <img src="https://img.shields.io/badge/platform-Windows%2011%20x64%20%7C%20macOS%2013%2B%20Universal-1f6feb?style=flat-square" alt="Windows 11 x64 | macOS 13+ Universal" />
  <img src="https://img.shields.io/badge/injection-ZERO-2ea043?style=flat-square" alt="Zero Injection" />
  <img src="https://img.shields.io/badge/privacy-Raw%20Input%20Only-8957e5?style=flat-square" alt="Privacy-First" />
</p>

**Prism Pets** 是从 [`RMvdesi/obsidian-prism`](https://github.com/RMvdesi/obsidian-prism) 提取并独立重构的 **跨平台零注入像素桌宠**。Windows 端基于 .NET Framework 4.x、`DirectComposition` 与 Edge WebView2 (`CoreWebView2CompositionController`)；macOS 端基于原生 Swift 5、AppKit 与 `WKWebView`（Apple Silicon + Intel 通用包）。无需开启调试端口、不注入任何第三方软件进程。

---

## 效果预览

<table>
  <tr>
    <td align="center"><img src="assets/demos/demo1.gif" alt="拎起拖拽 · 物理弹跳" width="420" /></td>
    <td align="center"><img src="assets/demos/demo2.gif" alt="双宠叠叠乐 · 平滑落位" width="420" /></td>
  </tr>
  <tr>
    <td align="center"><strong>拎起拖拽 · 物理弹跳</strong></td>
    <td align="center"><strong>双宠叠叠乐 · 平滑落位</strong></td>
  </tr>
  <tr>
    <td align="center"><img src="assets/demos/demo3.gif" alt="撞车互动 · 惊讶表情" width="420" /></td>
    <td align="center"><img src="assets/demos/demo4.gif" alt="全员四宠 + 迷你蟹 · 四层高塔" width="420" /></td>
  </tr>
  <tr>
    <td align="center"><strong>撞车互动 · 惊讶表情</strong></td>
    <td align="center"><strong>全员四宠 + 迷你蟹 · 四层高塔</strong></td>
  </tr>
</table>

---

## 为什么做独立版？

| 方案 | 进程零侵入 | 逐像素透明 | 隐私与杀软友好 | 待机功耗 |
| --- | :---: | :---: | :---: | :---: |
| **Prism Pets（本项目）** | ✅ 独立进程 | ✅ `DirectComposition` 8-bit Alpha | ✅ 只读 `Raw Input`，不记按键 | 极低（静止 0Hz） |
| CDP / Electron UI 注入 | ❌ 需开调试端口 | 依赖宿主窗口 | 随宿主更新易失效 | 较高 |
| 传统全局钩子 (`WH_KEYBOARD_LL`) | 视实现而定 | 常见色键黑边/锯齿 | ⚠️ 可拦截按键，易被误报 | 低 |

## 架构速览

```mermaid
flowchart LR
    subgraph OS["Windows 只读系统信号"]
        RI["Raw Input (可选)"]
        WA["WASAPI 音量峰值 (可选)"]
        LI["GetLastInputInfo 空闲时长"]
        DW["DWMWA 窗口边框 / 全屏状态"]
    end

    subgraph HOST["PrismPets.exe (.NET 4.x + DirectComposition)"]
        CS["src/Program.cs<br/>SetWindowRgn · 老板键 · Fluent 菜单"]
    end

    subgraph WEB["Edge WebView2 (透明合成层)"]
        RIG["web/dual-mascot-rig.js<br/>物理弹跳 · 叠叠乐 · 剧场引擎"]
        UI["web/app.js · 小招牌 · 番茄钟胶囊"]
    end

    RI -->|"仅 type / ? / !"| CS
    WA -->|"仅 0..1 峰值"| CS
    LI -->|"仅毫秒数"| CS
    DW -->|"仅矩形/布尔"| CS
    CS <-->|"PostWebMessage"| RIG
    CS <-->|"Hitbox 同步"| UI
```

---

## 快速开始

### 运行环境
- **Windows 版**：在 **Windows 11 (x64)** 上开发、构建并完整实机验证（依赖系统内置 Edge WebView2 Runtime、DirectComposition 与 DWM 原生圆角菜单）。
- **macOS 版**：**macOS 13.0+ Universal（Apple Silicon + Intel）**，由 GitHub Actions `macos-latest` 自动构建并通过打包校验。

### 下载与运行
前往本仓库 **Releases** 下载对应平台压缩包（附带统一 `SHA256SUMS.txt` 可校验完整性）：

- **Windows 11 (x64)**：下载 **`PrismPets-vX.Y.Z-win-x64.zip`** → 解压到任意目录 → 双击 **`PrismPets.exe`** 即可运行。
  > **关于浏览器 / Windows Defender 提示的说明**  
  > 无付费商业代码签名的个人开源软件在新版发布初期可能触发 SmartScreen 提示。正式发布版 **`PrismPets.exe` 已彻底移除所有截屏/自检代码（零 `CopyFromScreen` 调用）**；若仍不放心，可用下方命令从 [`src/Program.cs`](src/Program.cs) 本地自行编译。

- **macOS 13+ (Apple Silicon & Intel)**：下载 **`PrismPets-vX.Y.Z-macos-universal.zip`** → 解压得到 **`PrismPets.app`**（可拖入 `/Applications`）后运行。
  > **首次打开说明（未公证开源应用）**  
  > macOS 版无 Apple 付费开发者证书公证，首次双击若提示「无法验证开发者」，在「系统设置 → 隐私与安全性」底部点一次 **「仍要打开」**，或在终端执行：
  > ```bash
  > xattr -cr /Applications/PrismPets.app
  > ```
  > 放行一次后即可正常双击启动。开启可选的「跟随打字」需在 **「系统设置 → 隐私与安全性 → 输入监控」** 中勾选 Prism Pets。

### 平台功能对照
| 功能 | Windows 11 (x64) | macOS 13+ (Universal) |
| --- | :---: | :---: |
| 逐像素透明悬浮 + 空白穿透 + 拖拽叠叠乐 | ✅ | ✅ |
| 自由拖动 / 8 向边缘缩放 / 多屏支持 | ✅ | ✅ |
| 15–20s 空闲轮换 & 5m/15m/休眠唤醒打盹 | ✅ | ✅ |
| 跟随打字（只读匿名 `type/?/!`） | ✅（Raw Input） | ✅（需「输入监控」权限） |
| 窗口栖息（坐在标题栏） | ✅ | ✅ |
| 老板键 / 全屏自动隐藏 / 电量彩蛋 | ✅（`Ctrl+Alt+P`） | ✅（`Cmd+Option+P`） |
| 专注小招牌 / 番茄钟提醒 / 羁绊图鉴 | ✅ | ✅ |
| 音乐节拍联动（WASAPI 输出峰值） | ✅ | 暂未支持 |

---

## 核心功能与交互

### 鼠标互动
- **左键单击**：戳一戳 / 唤醒 / 连击表情
- **左键按住拖拽**：拎起桌宠，松手带抛物线弹跳；拖到另一只头顶可**叠叠乐**
- **鼠标来回揉搓**：触发抚摸动作与爱心
- **右键单击宠物**：投喂甜甜圈
- **Shift + 右键宠物**（或**右键角落摆件**）：打开原生 Fluent 快捷菜单（独立顶层窗口，**任何窗口高度下都不会被截断**）

### 跟随打字（隐私安全 · 默认关闭）
在托盘菜单勾选 **`跟随打字`** 后：
- **普通打字**：切换敲键盘动画与轻微点头，停顿后左右扫视
- **输入 `?` / `？`（`Shift + /`）**：歪头并蹦出 `?` 表情
- **输入 `!` / `！`（`Shift + 1`）**：惊讶并蹦出 `!` 表情
- 严格遵循三层优先级：**打字联动 > 手动互动 > 默认空闲轮换**

### 空闲轮换与智能打盹
- **15s–20s 空闲轮换**（`斜杠剧场 → 空闲自动轮换`）：混合轮换 9 个斜杠剧场（`/plan` `/goal` `/boost` `/teamwork` `/browser` `/compact` `/schedule` `/grill-me` `/learn`）、互动动作、双宠小剧场与日常动作。
- **三重智能打盹**（`空闲打盹`）：
  1. 每 **5 分钟**小憩 **10 秒**，自动唤醒；
  2. 全局 **15 分钟**无任何键盘/鼠标操作必定打盹，有新操作立即唤醒；
  3. 电脑从休眠/睡眠唤醒后保持打盹（带 2.5 秒防误触基线窗口），直到你再次操作才唤醒。

### 窗口栖息、缩放与桌面避让
- **窗口栖息（坐在标题栏）**：让桌宠直接坐在当前活动窗口顶部边缘陪你干活（自动避开最大化/全屏/桌面），与「调整位置」互斥切换。
- **调整位置 & 自由缩放**：显示活动边界虚线和顶部工具条；按住 `⋮⋮ 拖动` 移到任意屏幕位置，**四条边和四个角可自由拖拽调整宽高**（最小 `300×160`，支持副屏），移动边界与实际窗口尺寸实时严格匹配。
- **全屏自动隐藏**：游戏、全屏视频、PPT 放映时自动隐身并暂停渲染，退出自动恢复。
- **全局老板键 `Ctrl+Alt+P`**：一键显隐桌宠。
- **电量与充电彩蛋**：笔记本插电开心冒火花，电量 ≤20% 未插电打哈欠提醒充电。

### 轻量陪伴功能（托盘 → `陪伴功能`）
- **音乐节拍联动**：通过 WASAPI 只读读取输出音量峰值，放歌时轻微点头并每 4 拍冒出音符，无声自动归零，不重置 15 分钟无操作打盹计时。
- **专注小招牌**：输入最多 24 字的短目标，可选常驻显示或每 2 分钟浮现 8 秒；双击小招牌可随时修改。
- **像素番茄钟 / 久坐提醒**：可选 `25 / 45 / 60` 分钟；到期后桌宠递上咖啡并弹出轻量胶囊，支持「休息 5 分钟」倒计时、「知道了」或点击宠物忽略；离开 ≥5 分钟自动重置。

### 其他菜单与数据
- **角色阵容**：蟹 + 猫、蟹 + 猫 + 迷你蟹、全员四宠、全员 + 迷你蟹
- **角落摆件**：随时间自动切换或手动锁定 11 款摆件（台灯/灯笼/蜡烛/篝火/水晶/星瓶/仙人掌/沙漏/咖啡/书堆/黑胶）
- **装扮与图鉴**：冬日围巾帽、彩虹猫、18 项本地羁绊图鉴（`data/bond.json`）
- **偏好与配置**：`data/config.json`（均仅本地保存，不联网）

---

## 隐私与可审计性

本项目单文件宿主逻辑清晰易审，详见 [`SECURITY.md`](SECURITY.md)：
- **零按键记录**：[`src/Program.cs`](src/Program.cs) 中的 `HandleRawInput` 仅在内存中映射 `type` / `?` / `!`，忽略 `Ctrl` / `Alt` / `Win` 组合键。
- **零录音**：`TryGetAudioPeak` 仅读取输出端点的单一浮点峰值。
- **零遥测 / 零联网**：运行时不发起任何外部网络请求。

---

## 从源码构建与发布

环境要求：**Windows 11 x64** + Node.js ≥ 18（仅用于脚本与图标生成；编译直接调用系统自带 `.NET Framework 4.x csc.exe`）。

```powershell
# 1. 下载官方 Microsoft WebView2 x64 DLL 到项目根目录
npm run fetch:webview2

# 2. 语法检查与编译 PrismPets.exe
npm run check
npm run build

# 3. 打包纯净 Release zip + SHA256SUMS.txt（输出到 dist/）
node scripts/package-release.mjs --version v1.0.0

# 可选：运行 8 合 1 自动化自检（验证透明度/穿透/点击/Raw Input/打字优先级/打盹/边界/陪伴组件）
.\PrismPets.exe --self-test
# macOS 13+ 本地构建（在 Mac 终端执行，需要 Node.js 与 Xcode Command Line Tools）
bash macos/build.sh --version v1.1.0
```

### GitHub Actions 自动发布
- [`.github/workflows/ci.yml`](.github/workflows/ci.yml)：推送到 `main` 或发起 PR 时自动并行构建 Windows 11 (`windows-latest`) 与 macOS Universal (`macos-latest`) 产物。
- [`.github/workflows/release.yml`](.github/workflows/release.yml)：推送形如 `v1.1.0` 的 tag 时自动双端构建并发布统一的 GitHub Release（附 `PrismPets-<tag>-win-x64.zip`、`PrismPets-<tag>-macos-universal.zip` 与合并后的 `SHA256SUMS.txt`）。

---

## 致谢

- 感谢原作者 [`RMvdesi`](https://github.com/RMvdesi) 及其开源项目 [`obsidian-prism`](https://github.com/RMvdesi/obsidian-prism)（以及 [`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md) 中列出的全部上游贡献者），提供了可爱的像素桌宠美术、动作引擎与羁绊图鉴。
- 感谢 **Antigravity**（Google DeepMind）在独立化架构重构、代码实现、排错与开源发布打磨过程中提供的协作支持。

---

## 开源许可与署名

- 本项目整体遵循 **GNU General Public License v3.0 (`GPL-3.0-only`)**，完整源码公开。
- 桌宠美术、动作引擎与羁绊图鉴源自开源项目 [`RMvdesi/obsidian-prism`](https://github.com/RMvdesi/obsidian-prism)（Copyright (C) 2026 RMvdesi），详见 [`LICENSE`](LICENSE)、[`NOTICE`](NOTICE) 与 [`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md)。
- **非官方声明**：Prism Pets 为独立开源衍生项目，与 RMvdesi 或 Google LLC 无任何关联或背书关系。
