<div align="center">

<img src="assets/VitroHUD.png" width="128" height="128" alt="VitroHUD 灵动玻璃标志">

<h1>VitroHUD · 灵动玻璃 AI 桌面投射终端</h1>

<p><strong>把已有的官方 AI 客户端会话，优雅投射到 Windows 桌面的原生流体玻璃侧栏</strong></p>

[![Version](https://img.shields.io/badge/version-1.1.0--beta.1-blue.svg?style=flat-square)](CHANGELOG.md)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%20%2F%2011%20x64-0078D6.svg?style=flat-square&logo=windows)](https://www.microsoft.com/windows)
[![Release](https://img.shields.io/badge/release-v1.0.0-2e7d32.svg?style=flat-square)](https://github.com/vvjee799-tech/VitroHUD/releases/latest)
[![License](https://img.shields.io/badge/license-MIT-4d7754.svg?style=flat-square)](LICENSE)

[![Framework](https://img.shields.io/badge/UI-WinUI%203%20%C2%B7%20Windows%20App%20SDK%202.6.4-512BD4.svg?style=flat-square)](https://learn.microsoft.com/en-us/windows/apps/winui/winui3/)
[![Runtime](https://img.shields.io/badge/.NET-10.0-512BD4.svg?style=flat-square&logo=dotnet)](https://dotnet.microsoft.com/)

[![Graphics](https://img.shields.io/badge/graphics-DirectComposition%20%C2%B7%20Win2D-FF8C00.svg?style=flat-square)](https://github.com/microsoft/Win2D)
[![Architecture](https://img.shields.io/badge/architecture-Isolated%20Multi--Process%20IPC-green.svg?style=flat-square)](#architecture)

<p align="center">
  <b>无需配置 API Key</b> · <b>零额外 Token 费用</b> · <b>原生后台双向透传</b> · <b>双 HWND 液态亚克力</b> · <b>可分离流体入口与余量监测</b>
</p>

</div>

VitroHUD 是独立的社区开源项目，与 Anthropic、OpenAI、DeepSeek、Google 及 Microsoft 没有官方关联。各官方客户端与订阅服务仍受各自条款约束。

---

## 💡 为什么是 VitroHUD？

日常使用 Claude Code、ChatGPT / Codex、DeepSeek 或 Antigravity 时，你是否经常遇到这些困扰：

- 官方桌面客户端窗口庞大，极度遮挡代码编辑器与工作区；
- 市面上的第三方 HUD / 悬浮窗工具几乎都要自备商业 API Key，无法使用已付费订阅的高级权限（如 Claude 思考模式、Codex 专属工具环境、官方最新推理模型），还要为重复 Token 产生额外账单；
- 切回全屏客户端或浏览器标签页既打断心流，又无法一眼比较不同客户端当前的模型和剩余额度。

**VitroHUD 为解决这些痛点而生。**

它采用纯本机进程桥接技术，直接连接宿主机上已经登录、正在运行的官方桌面客户端。**不走任何第三方中间代理服务器，不伪造任何身份，不调用模型收费 API**。它将现有会话以轻量、通透的玻璃侧栏悬浮于屏幕边缘；即便原客户端最小化或退入后台，依然可以在 VitroHUD 中实时查看消息流、换行输入、无损保留缩进、切换模型并调整深度思考（Effort）等级，并在侧边入口直观查看模型剩余额度。

> ℹ️ **版本与兼容性边界说明**
>
> VitroHUD 当前正式版为 `1.0.0`（Antigravity 提供模型和额度只读观测），当前预发布版为 `1.1.0-beta.1`（新增 Google Antigravity 本地会话记录读取与可选 MCP 会话插件发送）。启动后自动发现本机客户端安装路径，连接后按实际探测到的能力启用读写功能；各客户端的验证范围见 [capability-tests.md](capability-tests.md)。

---

## 目录

- [💡 为什么是 VitroHUD？](#-为什么是-vitrohud)
- [✨ 核心特性与设计美学](#-核心特性与设计美学)
- [📊 客户端兼容性矩阵](#compatibility)
- [🚀 快速开始与环境要求](#-快速开始与环境要求)
  - [方式一：直接下载绿色发布包（推荐）](#方式一直接下载绿色发布包推荐)
  - [方式二：从源码构建（PowerShell）](#方式二从源码构建powershell)
  - [部署到固定目录](#部署到固定目录)
- [📖 客户端连接教程（保姆级步骤）](#-客户端连接教程保姆级步骤)
  - [第一步：基础准备与界面认识](#第一步基础准备与界面认识)
  - [第二步 A：连接 ChatGPT / Codex 模式](#第二步-a连接-chatgpt--codex-模式)
  - [第二步 B：连接 Claude Code 模式](#第二步-b连接-claude-code-模式)
  - [第二步 C：连接 DeepSeek Harness](#第二步-c连接-deepseek-harness)
  - [第二步 D：Google Antigravity 原会话](#第二步-dgoogle-antigravity-原会话)
  - [第三步：日常操作、快捷手势与窗口控制](#第三步日常操作快捷手势与窗口控制)
- [🛠️ 深度技术架构剖析](#architecture)
  - [多进程隔离与数据拓扑](#多进程隔离与数据拓扑)
  - [代码结构与模块索引](#代码结构与模块索引)
  - [通信通道与余量观测的底层实现](#通信通道与余量观测的底层实现)
  - [独立双 HWND 玻璃渲染引擎](#独立双-hwnd-玻璃渲染引擎)
  - [事务级草稿保护与防重发设计](#事务级草稿保护与防重发设计)
- [🔒 本地数据、隐私与连接生命周期](#-本地数据隐私与连接生命周期)
- [🧪 自动化测试与质量守卫](#-自动化测试与质量守卫)
- [❓ 常见问题排查（FAQ）](#-常见问题排查faq)
- [📚 技术参考与平台规范](#-技术参考与平台规范)
- [开源与贡献](#open-source)

---

## ✨ 核心特性与设计美学

<table>
  <tr>
    <td width="50%" valign="top">
      <h3>🔮 双 HWND 独立液态玻璃</h3>
      <p>采用独立无交互的背景 HWND 进行桌面合成与模糊处理，文字正文与磨砂底板<b>完全分层渲染</b>。调节玻璃通透度绝不连带淡化文字对比度，彻底告别 Windows 传统透明窗口的字迹发虚问题。</p>
      <ul>
        <li><b>通透度（0–100%，默认 70%）</b>：纯白底板平滑过渡，0% 实心、100% 全透明；低于 50% 自动切换深色文字画刷。</li>
        <li><b>磨砂度（0–100%，默认 45%）</b>：低档位（0–12%）平滑淡入独立背景，常规档位由 Win2D 连续高斯模糊实时驱动。</li>
        <li><b>边缘高光（0–100%，默认 60%）</b>：内外双沿微晶折射高光，赋予窗口真实的晶莹质感。</li>
        <li><b>四角圆角（0–80px，默认 22px）与字号（12–28px，默认 17px）</b>：窗口、高光与 DWM 裁剪边缘实时统一，正文与代码卡片即时缩放。</li>
      </ul>
    </td>
    <td width="50%" valign="top">
      <h3>💧 可分离流体入口与余量监测</h3>
      <p>告别笨重的顶部标签栏，客户端切换与模型选择均升级为可自由编排的流体玻璃入口：</p>
      <ul>
        <li><b>有机水滴融合与分离</b>：客户端入口和模型入口贴靠侧栏左右边缘时呈连续光滑水滴颈部过渡；向外拖过分离阈值后可独立悬浮为原生玻璃小窗。</li>
        <li><b>模型余量实时显示</b>：客户端入口直接展示当前模型剩余额度（百分比与进度条），低余量自动高亮预警；单击展开<b>多客户端对比菜单</b>，一览各端当前模型、连接状态与剩余额度。</li>
        <li><b>一键归位与键盘操作</b>：拖出的模型入口可随时通过“入口归位”回到输入底栏，并支持方向键与 <code>Ctrl + 左/右</code> 贴边。</li>
      </ul>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <h3>💊 微缩玻璃胶囊与纯净模式</h3>
      <p>根据专注场景在完整侧栏、纯净阅读态与 <code>76 × 44</code> 微缩浮动胶囊之间无损切换：</p>
      <ul>
        <li><b>分阶段无切损动效</b>：收起时先淡出文字内容，再收缩几何外壳（280ms）；展开时先拉伸外壳，再渐入文字（320ms），绝不产生拉伸裁字。</li>
        <li><b>物理防抖拖拽与坐标记忆</b>：胶囊按屏幕绝对坐标任意拖拽，内置 5px 抖动过滤，松手绝不误展；胶囊与主窗口各自记忆位置。</li>
        <li><b>无干扰纯净模式</b>：通过设置或<b>双击窗口右上角空白处</b>切换，只保留消息流、输入框与轻量化顶部拖动条，未发送草稿与关键警告提示完整保留。</li>
      </ul>
    </td>
    <td width="50%" valign="top">
      <h3>🛡️ 事务级防御与沙盒安全</h3>
      <p>不只是美观，更是极度严谨的系统级工程实现：</p>
      <ul>
        <li><b>进程沙盒隔离</b>：UI 交互跑在 WinUI 3 前台，所有通信与 Windows UI Automation 隔离在 <code>VitroHUD.Probe.exe</code> 子进程中，耗时与异常永不阻塞桌面渲染。</li>
        <li><b>原草稿防覆盖与回执绑定</b>：检测到官方输入框已有未发送草稿时严格拒绝覆盖；提交后在输入框上方按会话显示“已提交客户端”等状态回执。</li>
        <li><b>不可靠发送零重试与脱敏日志</b>：结果不明时强制保留草稿并提示“待确认”，绝不盲目重发；运行日志自动脱敏并支持一键导出 ZIP。</li>
      </ul>
    </td>
  </tr>
</table>

---

<a id="compatibility"></a>

## 📊 客户端兼容性矩阵

以下矩阵汇总了实际真机实测基线与当前 `1.1.0-beta.1` 预发布能力边界（完整验证记录见 [capability-tests.md](capability-tests.md)）：

| 客户端及已测基线 | 核心通信 / 观测技术 | 已验证 / 已实现能力 | 当前版本已知限制 |
| :--- | :--- | :--- | :--- |
| **Claude Code**<br><code>4.4212.0.0</code><br>*(Code 模式)* | **私有带 ACL 本地工作区桥接**<br>+ Renderer JS 事件调度 | • 最小化后会话持续静默同步<br>• 单次多行提交并接收流式回复<br>• 实时切换模型与推理深度并回读<br>• 支持 `claude.ai/chat/` 会话 URL 识别 | • 首次建立需在原客户端控制台执行连接脚本<br>• 客户端重载或退出后需重连<br>• 官方通道未开放后台强行终止生成<br>• Cowork 与普通聊天写入暂未完成全量验收 |
| **ChatGPT / Codex**<br><code>26.1027.3384.0</code> / <code>26.1201.5006.0</code><br>*(Codex 模式)* | **官方命名管道 IPC** (`codex-ipc`) 或 **回环页面桥接**（启动后台模式）<br>+ 本地会话事件用量读取 | • 窗口最小化或后台模式下消息稳定双向收发（含多行换行保留）<br>• 模型与推理等级识别及菜单读取（`26.1027.3384.0` 另通过管道切换）<br>• `26.1027.3384.0` 管道模式支持切页后保持固定订阅<br>• 读取当前 Codex 会话的本地模型用量窗口 | • `26.1201.5006.0` 已移除 `codex-ipc` 后台管道，请改用**“启动后台模式”**进行后台读写与收发；“连接后台会话…”仅兼容仍提供 `codex-ipc` 的旧版（如 `26.1027.3384.0`）<br>• 普通 ChatGPT 聊天模式未接入管道协议<br>• 后台通道暂未开放中断生成接口；`26.1201.5006.0` 本轮未实测模型切换提交 |
| **DeepSeek Harness**<br><code>0.2.1-rc.5</code> / <code>0.2.0-rc.2</code><br>历史补充：<code>rc.3</code> | **回环专用页面桥接**<br>+ 剪贴板受控注入 | • 原窗口最小化时从侧栏单次发送，原会话确认无重复，助手回复同步回侧栏<br>• 提交状态回执、字号保存与脱敏日志导出实测通过<br>• `rc.3` 历史实测：模型/推理切换、多行格式保留及原草稿保护 | • 必须通过“启动后台模式”建立本机页面桥接，客户端退出后需重连<br>• 停止生成未完成全量验收<br>• 客户端内部页面结构随版本升级可能需要跟进适配 |
| **Google Antigravity** | 本地会话记录、可选 MCP 会话插件和 UI Automation | • 选择已有会话并读取正文<br>• 在同一会话中打开 VitroHUD 插件后发送普通用户消息<br>• 观察单窗口的当前模型、推理等级及可见额度 | • 收发实测覆盖 Antigravity 2.36.0<br>• 停止生成和切换模型在原客户端操作 |

> 📌 **深度测试报告**：详细的验证记录请查阅 [capability-tests.md](capability-tests.md)，界面设计约束与手动验收清单请查阅 [design-qa.md](design-qa.md)。

---

## 🚀 快速开始与环境要求

### 方式一：直接下载绿色发布包（推荐）

普通用户无需安装 .NET SDK 或配置编译环境：

1. 打开本仓库右侧的 **[GitHub Releases](https://github.com/vvjee799-tech/VitroHUD/releases/latest)**；
2. 下载最新正式版 `VitroHUD-v1.0.0-win-x64.zip`（如需体验 Google Antigravity 原会话读取与插件发送，请前往 [Releases 页面](https://github.com/vvjee799-tech/VitroHUD/releases) 下载预发布包 `VitroHUD-v1.1.0-beta.1-win-x64.zip`，包内已附带构建好的 `vitrohud-antigravity` 插件；可选同时下载 `.sha256` 文件校验完整性）；
3. 将整个压缩包**完整解压**到一个固定目录（不要只复制单个 `.exe`）；
4. 双击运行目录内的 `VitroHUD.exe` 即可。

> [!CAUTION]
> 覆盖升级正在运行的 VitroHUD 前，请先右键系统托盘图标点击 **“退出 VitroHUD”**，避免 Windows 文件占用导致覆盖失败。

---

### 方式二：从源码构建（PowerShell）

#### 系统与环境要求

| 依赖组件 | 规格要求 | 说明 |
| :--- | :--- | :--- |
| **操作系统** | Windows 10 (Build 19041+) 或 Windows 11 x64 | 推荐 Windows 11 获取最佳 DirectComposition 玻璃合成体验 |
| **.NET SDK** | **.NET 10.0.403 SDK** | 项目配置 [global.json](global.json) 允许 `latestFeature` 自动前滚 |
| **桌面技术栈** | WinUI 3 (Windows App SDK 2.6.4)<br>Microsoft.Graphics.Win2D 1.4.0 | 编译期由 NuGet 自动拉取 |
| **原客户端** | Claude Code / ChatGPT Codex / DeepSeek / Antigravity | 需已在本机正常安装并登录 |
| **测试辅助** | Node.js (v18+，CI 使用 v24) | 仅在运行 JS 桥接与无界面页面回归测试时需要；运行程序**不需要 Node.js** |

#### 编译与自检

项目提供了自动化发布脚本 [build.ps1](build.ps1)，会自动清空旧构建目录、发布双进程自包含产物、校对 XAML/图标资源，并运行 `VitroHUD.Probe.exe --self-test`：

```powershell
# 1. 克隆代码仓库
git clone https://github.com/vvjee799-tech/VitroHUD.git
cd VitroHUD

# 2. 一键编译发布自包含 (Self-Contained) Windows x64 产物并运行自检
.\build.ps1

# 3. 启动生成的原生程序
.\artifacts\VitroHUD\VitroHUD.exe
```

> [!TIP]
> `build.ps1` 默认优先读取 `DOTNET_ROOT` 或系统 `PATH` 中的 `dotnet.exe`。如果你的 `.NET 10` SDK 安装在自定义目录，请使用 `-Dotnet` 指定路径：
>
> ```powershell
> .\build.ps1 -Dotnet "C:\Program Files\dotnet\dotnet.exe"
> ```

构建完成后的 `artifacts/VitroHUD/` 是一个**自包含绿色目录**，目标机器无需额外安装 .NET 运行时：

```text
artifacts/VitroHUD/
├── VitroHUD.exe               # 主程序入口 (WinUI 3 桌面层)
├── VitroHUD.dll               # 桌面交互核心程序集
├── resources.pri              # 编译后的 XAML 资源索引
├── App.xbf / MainWindow.xbf   # 预编译 XAML 二进制界面
├── Assets/                    # 高分辨率玻璃 ICO、PNG 图标与胶囊素材
│   ├── VitroHUD.ico
│   ├── VitroHUD.png
│   └── WidgetMark.png
├── probe/                     # 独立的后台隔离探测引擎
│   ├── VitroHUD.Probe.exe     # IPC / 页面 / UIA / 额度隔离工作进程
│   └── ...                    # 运行时依赖组件
└── ...                        # Windows App SDK 原生运行时依赖
```

需要生成与 GitHub CI 相同结构的下载包时，请在安装 Node.js 后运行 `.\build.ps1 -Package`。脚本会生成 `artifacts/VitroHUD-win-x64.zip` 并核验包内文件。解压后，`VitroHUD/` 放置桌面程序和 Probe，`vitrohud-antigravity/` 放置已构建的插件。

---

### 部署到固定目录

如果你希望构建完成后直接复制到固定程序目录，可使用 `-Install` 开关（默认安装到 `%LOCALAPPDATA%\Programs\VitroHUD`）：

```powershell
# 编译、自检并安装到默认用户程序目录
.\build.ps1 -Install

# 安装到自定义目录
.\build.ps1 -Install -InstallDirectory "C:\Tools\VitroHUD"
```

---

## 📖 客户端连接教程（保姆级步骤）

### 第一步：基础准备与界面认识

1. 打开目标官方客户端（Claude、ChatGPT / Codex、DeepSeek 或 Antigravity），确认已登录并能正常对话；
2. 启动 `VitroHUD.exe`；
3. 点击侧栏边缘的**流体客户端入口**（带余量进度条的玻璃拉手），在弹出的多客户端对比菜单中选择目标客户端；
4. 点击输入底栏右侧的 **⚙️ 设置图标**，在 **“连接与玻璃外观”** 顶部卡片中点击 **“连接后台会话…”**；
5. 根据你所使用的客户端，参照下方对应的子步骤完成握手。

---

### 第二步 A：连接 ChatGPT / Codex 模式

本模式专为 OpenAI 官方 Codex 客户端打造，基于本机命名管道协议实现极速低延迟双向通信，并支持自动读取当前绑定会话的本地模型用量窗口。

> [!NOTE]
> `\\.\pipe\codex-ipc` 专属会话绑定仅兼容仍提供该管道的 Codex 版本（如 `26.1027.3384.0`）。在较新的 `OpenAI.Codex 26.1201.5006.0` 上该管道已移除，可先彻底退出 Codex 后在连接弹窗选择**“启动后台模式”**（回环调试桥接），实机已验证后台读取、本地用量观测、模型菜单读取与多行消息收发；详情见 [capability-tests.md](capability-tests.md)。

```mermaid
---
config:
  theme: base
  fontFamily: Microsoft YaHei UI, Segoe UI, sans-serif
  themeVariables:
    primaryColor: '#edf5fa'
    primaryTextColor: '#243d4d'
    primaryBorderColor: '#a7c5d6'
    lineColor: '#7895a6'
    actorBkg: '#edf5fa'
    actorBorder: '#a7c5d6'
    actorTextColor: '#243d4d'
    actorLineColor: '#a7c5d6'
    signalColor: '#7895a6'
    signalTextColor: '#243d4d'
    sequenceNumberColor: '#ffffff'
    noteBkgColor: '#f0f6ec'
    noteBorderColor: '#bacfb0'
    noteTextColor: '#324b36'
  sequence:
    useMaxWidth: true
    wrap: true
    actorMargin: 32
    messageMargin: 36
    mirrorActors: false
---
sequenceDiagram
    autonumber
    box rgb(247, 250, 252)
        actor User as 用户
        participant Codex as ChatGPT / Codex<br/>客户端
        participant Vitro as VitroHUD 界面
        participant Probe as VitroHUD.Probe
    end

    User->>Codex: 打开目标 Codex 会话
    User->>User: 复制会话 ID (UUID)<br/>或 codex:// 链接
    User->>Vitro: 粘贴至“连接后台会话”对话框
    Vitro->>Probe: 启动会话连接请求
    Probe->>Codex: 握手命名管道 \\.\pipe\codex-ipc
    Probe->>Codex: 核对客户端身份、进程 PID<br/>与会话所有者
    Codex-->>Probe: 订阅会话事件流与状态就绪
    Probe-->>Vitro: 建立稳定连接，回传首帧快照与模型余量
    Note over User,Vitro: 此时官方 Codex 窗口可直接最小化！
```

1. **获取会话凭证**：在官方客户端打开目标 Codex 会话，复制该会话的完整 UUID 或会话链接。支持以下标准格式：
   - 纯 UUID 字符串：`xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx`
   - 标准协议链接：`codex://thread/xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx`
   - 备用协议链接：`codex://threads/xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx`
   *(注意：请勿粘贴带有 `?` 查询参数或网页版的 `https://chatgpt.com/...` 链接)*
2. **填入并绑定**：在 VitroHUD 选择 **ChatGPT / Codex**，打开连接窗口，粘贴上述 ID 或链接，点击 **“连接”**；
3. **完成握手**：侧栏瞬间同步出现该会话历史、当前模型及余量信息。此时即可将官方 Codex 客户端**最小化至任务栏**，或在原客户端中随意切换其他页面，VitroHUD 保持专属固定订阅。

---

### 第二步 B：连接 Claude Code 模式

Claude Code 拥有强大的 Agent 能力。VitroHUD 通过带 Windows 原生 ACL 保护的私有工作区文件桥接与 Renderer 事件总线相连，无需破坏客户端签名。

1. **进入目标会话**：在 Claude 桌面端恢复并进入目标 **Code 会话**；
2. **启用开发者调试支持**：若原客户端未开启开发者菜单，需在 Claude 的 Developer Config 中设置 `allowDevTools: true`（保存后彻底重启一次 Claude 客户端）；
3. **生成连接脚本**：
   - 在 VitroHUD 选择 **Claude Code**，打开 **“连接后台会话…”**；
   - 填入该 Claude 会话当前绑定的**本地工作目录绝对路径**（例如 `E:\my-project`，必须真实存在，不支持 UNC 网络路径或符号链接 / Reparse Point）；
   - 点击 **“生成连接脚本”**，系统会生成一段包含动态 Nonce、Session ID 与安全握手协议的 JavaScript 代码，点击 **“复制脚本”**；
4. **注入并激活**：
   - 切回 Claude 窗口，按下快捷键 `Ctrl + Alt + I`（或菜单 *Developer → Show Dev Tools*）调出开发者控制台（Console）；
   - 将复制的脚本粘贴至控制台并回车执行；*(若控制台提示防粘贴警告，按控制台提示手动输入允许即可)*；
   - 控制台打印就绪日志后，**直接关闭开发者工具窗口**（关闭 DevTools 不会中断已注册的后台桥接）；
5. **验证成功**：返回 VitroHUD，点击 **“已执行，验证连接”**。连接指示灯变绿，会话标题同步更新，Claude 主窗口即可最小化。

---

### 第二步 C：连接 DeepSeek Harness

针对 DeepSeek 官方 Electron 客户端，VitroHUD 提供了纯本机回环调试挂载机制，无需改动安装包文件。

VitroHUD 启动后会自动查找运行中的客户端、安装登记、常见安装目录、开始菜单及桌面快捷方式，并记住识别到的程序路径；无需手动选择 exe，也不按客户端发布版本号拦截。未登记、没有快捷方式且从未运行过的便携版，请先正常打开一次，侧栏会自动识别并记住它。客户端移动或升级后，旧路径失效时会重新发现。

1. **彻底退出客户端**：从系统托盘或 DeepSeek Harness 主菜单选择**彻底退出程序**（确保后台无残留进程）；
2. **启动后台托管**：在 VitroHUD 选择 **DeepSeek Harness**，打开 **“连接后台会话…”**，点击 **“启动后台模式”**；
3. **自动拉起与回环绑定**：VitroHUD 会调用本机已安装的 DeepSeek 可执行文件，附带仅监听 `127.0.0.1` 的回环通信参数安全启动；
4. **加载会话**：在拉起的 DeepSeek 界面中点击进入你的目标会话；
5. **开始使用**：VitroHUD 自动完成 DOM 结构与受控编辑器挂钩，同步消息流。确认状态就绪后，可直接将 DeepSeek 窗口最小化。

后台模式依赖上述启动过程启用的本机页面桥接，客户端退出后需重新连接。若看到“客户端已最小化 · 尚未连接可用的后台操作方式”，请按第 1–4 步重新启动；若侧栏仍显示旧状态，确认没有待发送草稿后重启 VitroHUD，再选择 DeepSeek。以侧栏显示“已连接官方会话 · 后台模式”以及实际收发结果确认连接。

---

### 第二步 D：Google Antigravity 原会话

1. 在 VitroHUD 的客户端对比菜单选择 **Google Antigravity**，打开设置里的 **连接后台会话…**。
2. 按更新时间和首条消息选择已有会话。VitroHUD 会显示该会话本机记录中的用户消息和助手回复。
3. 要发送消息，先安装下方的可选插件。在 Antigravity 打开同一段会话，从 **Overview → Plugins → VitroHUD** 打开插件面板。面板显示已连接后，可从 VitroHUD 发送。原会话面板保持打开时，可以最小化 Antigravity。

#### 安装可选的 Antigravity 插件

预发布包（`VitroHUD-v1.1.0-beta.1-win-x64.zip`）中的 `vitrohud-antigravity` 文件夹是已构建的插件。将整个文件夹放入 Antigravity 的个人插件目录 `%USERPROFILE%\.gemini\config\plugins`，然后在 Antigravity 的 **Customizations → Installed → VitroHUD → MCP** 核对服务已启用。如果服务一直显示正在启动，在其菜单中选择 **Restart**。如果目标位置已有同名插件，请先核对现有版本。

从源码构建插件时，进入 `tools/antigravity-mcp`，运行 `npm ci --ignore-scripts` 和 `npm run build`。将 `plugin.json`、`mcp_config.json`、`server.mjs`、`app.html` 和 `THIRD_PARTY_LICENSES.txt` 放入个人插件目录下的 `vitrohud-antigravity` 文件夹。

未连接原会话时，VitroHUD 仍可从单个可见窗口读取当前模型与推理等级。在 Antigravity 展开 **Model Quota / 模型额度** 后，可以看到对应的可见额度。

---

### 第三步：日常操作、快捷手势与窗口控制

发送后，客户端确认接收时，输入框上方会保留“已提交客户端”。“提交结果待确认”表示尚未确认结果，请核对原客户端，VitroHUD 不会自动重发。该提示只代表提交回执，助手是否回复仍以原会话为准。

在设置面板的 **“连接与玻璃外观”** 中可实时调节字号（`12–28 px`，默认 `17 px`）、通透度、磨砂度、边缘高光和四角圆角（`0–80 px`，默认 `22 px`）；展开下方 **“窗口与诊断”** 可切换置顶、发送时激活原客户端、鼠标穿透、纯净模式，或打开“运行日志…”查看最近脱敏记录与导出 ZIP。

| 操作分类 | 快捷操作 / 手势 | 行为说明 |
| :--- | :--- | :--- |
| **发送消息** | `Enter` 或 点击向上箭头 `↑` | 将内容提交到当前绑定的原会话，确认后自动清空侧栏输入框 |
| **消息换行** | `Shift + Enter` | 在输入框内换行，保留多行文本与代码缩进 |
| **模型 / 推理切换与拖拽** | 点击底栏左侧 **[模型 · 推理] 入口** / 按住拖拽 | 单击弹出原生选项菜单；按住可拖出底栏贴靠左右边缘或悬浮为独立小窗，随时可点击“入口归位” |
| **客户端切换与余量对比** | 单击侧边 **余量流体入口** / 按住拖拽 | 单击弹出多客户端当前模型、状态与余量对比菜单；按住可上下移动、贴边吸附或拖为独立浮动窗口 |
| **纯净模式** | **双击右上角空白区域** 或 设置 → 窗口与诊断 → 进入纯净模式 | 仅保留消息内容、输入框、轻量化顶部拖动条与必要警告提示；再次双击右上角空白区域退出 |
| **停止生成** | 点击停止方块 `■` | 仅在当前通道实际支持停止能力时亮起；优先推荐在原客户端停止 |
| **固定当前会话** | 点击顶部标题右侧 **图钉 📌** | 锁定当前会话源。检测到原客户端会话切换时暂停写入保护 |
| **移动主窗口** | 按住顶部**居中短横线**拖动 | 标题栏文字区和空白区为安全保护区，拖动中心短横线移动窗口 |
| **收起至微型胶囊** | 点击底栏 **Esc 收起** 或按 `Esc` | 平滑淡出正文并收缩为 `76 × 44` 悬浮微缩胶囊 |
| **展开与胶囊拖拽** | 单击胶囊展开 / 按住胶囊任意拖动 | 单击立即展开为完整侧栏；拖动胶囊跟随屏幕物理坐标，松手不展开 |
| **全局呼出 / 唤醒** | 默认快捷键 `Ctrl + Alt + G` | 全局任意界面一键唤醒侧栏；若冲突自动尝试 `Ctrl + Alt + Shift + G` |
| **鼠标穿透与置顶** | 设置 → 窗口与诊断 → 窗口置顶 / 鼠标穿透 | 开启穿透后鼠标事件穿透至底层窗口，由托盘或全局热键恢复 |

---

<a id="architecture"></a>

## 🛠️ 深度技术架构剖析

### 多进程隔离与数据拓扑

VitroHUD 采用严格的前后台双进程分工拓扑，避免外部 IPC、DevTools 或 UI Automation 阻塞 WinUI 3 前台渲染：

```mermaid
---
config:
  theme: base
  fontFamily: Microsoft YaHei UI, Segoe UI, sans-serif
  themeVariables:
    fontSize: 15px
    primaryColor: '#edf5fa'
    primaryTextColor: '#243d4d'
    primaryBorderColor: '#a7c5d6'
    lineColor: '#7895a6'
    clusterBkg: '#f7fafc'
    clusterBorder: '#c6d9e2'
    edgeLabelBackground: '#f7fafc'
  flowchart:
    useMaxWidth: true
    nodeSpacing: 24
    rankSpacing: 48
    subGraphTitleMargin:
      top: 10
      bottom: 24
    padding: 16
    curve: basis
---
flowchart TD
    subgraph Frontend ["VitroHUD.Desktop<br/>(WinUI 3 前台主进程)"]
        UI["主交互与纯净模式<br/>(MainWindow.xaml / .PureMode.cs)"]
        Entries["流体入口与独立浮动窗<br/>(EntryGeometry.cs / ClientDragPreview.cs)"]
        DraftMgr["内存草稿与回执管理<br/>(DraftStore.cs / SubmissionReceipt.cs)"]
        Broker["进程管道客户端<br/>(BrokerClient.cs)"]
        Backdrop["独立玻璃宿主<br/>(BackdropHost.cs / HWND)"]
    end

    subgraph IPC_Link ["跨进程标准输入/输出<br/>(Line-Delimited UTF-8 JSON)"]
        PipeIn["Stdin: BridgeRequest<br/>(camelCase)"]
        PipeOut["Stdout: BridgeReply<br/>& SourceSnapshot"]
    end

    subgraph Backend ["VitroHUD.Probe<br/>(独立 MTA 隔离子进程)"]
        Dispatcher["命令分发与总览调度 (Program.cs)"]
        CodexHandler["CodexPipe.cs<br/>· 命名管道与用量事件"]
        ClaudeHandler["ClaudeConnection.cs<br/>· ACL 工作区桥接"]
        DeepSeekHandler["BackgroundPage.cs<br/>· 回环 DevTools 协议"]
        AntigravityHandler["AntigravityConnection.cs<br/>· 本地记录与会话插件"]
        QuotaHandler["ModelQuotaReader.cs & UiaContent.cs<br/>· UIA 探测与模型余量读取"]
    end

    subgraph Native_Apps ["用户本机正在运行的官方客户端"]
        CodexApp["OpenAI Codex 客户端"]
        ClaudeApp["Claude Code 桌面端"]
        DeepSeekApp["DeepSeek Harness"]
        AntigravityApp["Google Antigravity"]
    end

    UI --> Broker
    Entries -.-> Backdrop
    Broker <-->|"逐行 JSON 串行管道"| Dispatcher
    Dispatcher --> CodexHandler
    Dispatcher --> ClaudeHandler
    Dispatcher --> DeepSeekHandler
    Dispatcher --> AntigravityHandler
    Dispatcher --> QuotaHandler

    CodexHandler <-->|"\\.\pipe\codex-ipc<br/>(PID & 身份校验)"| CodexApp
    ClaudeHandler <-->|".vitrohud-bridge-*<br/>(带 ACL 文件总线)"| ClaudeApp
    DeepSeekHandler <-->|"127.0.0.1:port<br/>WebSocket"| DeepSeekApp
    AntigravityHandler <-->|"本地记录与当前用户命名管道"| AntigravityApp
    QuotaHandler -.->|"只读 UIA 模型/额度"| AntigravityApp

    classDef desktop fill:#edf5fa,stroke:#a7c5d6,color:#243d4d,rx:12,ry:12
    classDef bridge fill:#f0f6ec,stroke:#bacfb0,color:#324b36,rx:12,ry:12
    classDef client fill:#f3f0f9,stroke:#c9bddc,color:#493e5d,rx:12,ry:12
    class UI,Entries,DraftMgr,Broker,Backdrop desktop
    class PipeIn,PipeOut,Dispatcher,CodexHandler,ClaudeHandler,DeepSeekHandler,AntigravityHandler,QuotaHandler bridge
    class CodexApp,ClaudeApp,DeepSeekApp,AntigravityApp client
    style Frontend fill:#f7fafc,stroke:#c6d9e2,color:#243d4d
    style IPC_Link fill:#f8fbf5,stroke:#cbdcc3,color:#324b36
    style Backend fill:#f8fbf5,stroke:#cbdcc3,color:#324b36
    style Native_Apps fill:#faf8fd,stroke:#d8d0e5,color:#493e5d
```

---

### 代码结构与模块索引

```text
src/
├── Shared/                               # 前后台通用契约与安全基础模块
│   ├── Contracts.cs                      # 核心协议实体 (BridgeRequest, SourceSnapshot, ModelQuota, AppearanceSettings)
│   ├── DraftStore.cs                     # 基于会话 SourceKey 的隔离内存草稿池
│   ├── SubmissionReceipt.cs              # 按会话绑定的发送提交状态回执管理
│   ├── Diagnostics.cs                    # 脱敏运行日志记录、轮转清理与 ZIP 导出
│   ├── ClientDiscovery.cs                # 客户端自动发现与程序元数据身份校验
│   ├── ClientActivation.cs               # 安全的前台激活与商店版 AppId 解析
│   ├── ClientPageIdentity.cs             # 调试端点与页面归属校验
│   └── AppPaths.cs                       # 规范化的 LocalAppData、日志与旧配置迁移路径
│
├── VitroHUD.Desktop/                     # WinUI 3 原生桌面渲染工程
│   ├── MainWindow.xaml / .cs             # 侧栏主视图、轮询调度器、外观与会话固定逻辑
│   ├── MainWindow.Antigravity.cs         # Antigravity 本地会话选择与连接弹窗
│   ├── MainWindow.ClientHandle.cs        # 客户端与模型双流体入口的拖拽、贴边与独立浮动调度
│   ├── MainWindow.EntryMenus.cs          # 多客户端余量对比菜单与模型/推理选择菜单
│   ├── MainWindow.PureMode.cs            # 无干扰纯净模式切换与双态布局控制
│   ├── MainWindow.Diagnostics.cs         # 连接诊断弹窗与脱敏运行日志查看/导出界面
│   ├── MainWindow.Motion.cs              # 展开/收起分阶段时间线动效状态机
│   ├── EntryGeometry.cs                  # 水滴颈部平滑并集轮廓与物理分离几何引擎
│   ├── GlassInteraction.cs               # 胶囊物理拖拽、动效缓动与窗口边界解算
│   ├── ClientDragPreview.cs              # 分离后仍可点击的独立浮动玻璃入口窗口 (HWND)
│   ├── BackdropHost.cs                   # 独立非交互 HWND 背景宿主与 Win2D 高斯模糊合成
│   ├── GlassBackdrop.cs                  # SystemBackdrop 原生接入与 DesktopAcrylic 回退
│   ├── TranscriptRenderer.cs             # 富文本渲染（代码块卡片、表头表格、思考折叠与安全链接）
│   ├── BackgroundLauncher.cs             # 本机客户端自动定位与后台模式启动器
│   ├── BrokerClient.cs                   # Probe 子进程生命周期托管、信号量串行化与超时容错
│   └── NativeWindow.cs                   # Win32 原生窗口扩展（DWM、区域裁剪、置顶、全局热键）
│
└── VitroHUD.Probe/                       # 隔离的后台探测、适配与额度引擎
    ├── Program.cs                        # 控制台入口、Stdin/Stdout 调度、--diagnose-client / --client-summary / --self-test
    ├── Program.ClientModels.cs           # Antigravity 只读模型识别与可见模型额度面板读取
    ├── AntigravityConnection.cs          # Antigravity 本地会话连接管理与发送回执核对
    ├── AntigravitySendChannel.cs         # 当前 Windows 用户命名管道服务端（对接会话内 MCP 插件）
    ├── AntigravityTranscript.cs          # Antigravity 本地 transcript.jsonl 解析与元数据过滤
    ├── ModelQuotaReader.cs               # 模型/推理后缀解析、额度行提取与 Codex 会话用量事件读取
    ├── CodexPipe.cs                      # OpenAI Codex 命名管道双向协议驱动
    ├── ClaudeConnection.cs               # Claude 安全私有文件桥接与 Windows ACL 权限硬化
    ├── ClaudeBridge.js                   # 注入 Claude Renderer 执行的事件总线脚本
    ├── BackgroundPage.cs                 # 本机回环 DevTools Protocol WebSocket 客户端
    ├── PageScript.js                     # 页面受控编辑器、模型菜单与消息转录解析脚本
    ├── LocalEndpoint.cs                  # 本机回环端口与进程 PID 反查校验防劫持模块
    ├── UiaContent.cs / ForegroundInput.cs# 独立 STA UI Automation 探测与受控前台输入回退
    └── MarkdownBlocks.cs / TranscriptParts.cs # Markdown 块解析与结构化消息分段器

tools/
└── antigravity-mcp/                      # 可选的 Antigravity MCP 会话插件源码与构建脚本
```

---

### 通信通道与余量观测的底层实现

#### 1. OpenAI Codex 模式：原生命名管道与本地用量读取（`CodexPipe.cs` + `ModelQuotaReader.cs`）

- **进程与可执行文件身份校验**：Probe 连接 `\\.\pipe\codex-ipc` 后，通过 Win32 API `GetNamedPipeServerProcessId` 提取服务端 PID，并使用 `ClientDiscovery.IsExecutable("ChatGPT", path)` 核验程序身份，**不再限定单一安装根目录**；
- **会话所有者鉴权与防重发回执**：发送 `thread-owner-discovery` 核对 `handledByClientId` 与 `supportsUntrustedAppInput: true`，每笔提交携带唯一 `clientUserMessageId` 严格核对回执；
- **模型余量读取**：只读读取当前已绑定线程对应的本地 Codex 会话事件尾部记录（跳过重解析点并校验线程 ID 与当前模型一致），提取 5 小时 / 7 天限速窗口中剩余最紧的额度百分比及重置时间。

#### 2. Claude Code 模式：工作区安全隔离文件桥（`ClaudeConnection.cs` + `ClaudeBridge.js`）

- **Windows ACL 权限硬化**：在绑定工作目录下动态创建 `.vitrohud-bridge-[GUID]` 临时目录，移除继承权限，通过 `DirectorySecurity` 限制仅当前登录 Windows 用户与 `NT AUTHORITY\SYSTEM` 可访问；
- **双向 Nonce 与过期熔断**：请求包含随机 Nonce、会话 UUID 与时间戳；Renderer 端消费请求后立即清空文件内容；
- **原装能力复用**：直接挂钩 Claude Renderer 内部发送与模型选择机制，保留原生工具执行与上下文状态。

#### 3. DeepSeek Harness 模式：回环端口防劫持与受控注入（`BackgroundPage.cs` + `PageScript.js`）

- **本地端口反查防劫持**：通过 `LocalEndpoint.OwnedBy(port, pid)` 反查 TCP 监听表（支持缓冲区动态重试），严格确认端口归属目标客户端进程，杜绝本地端口伪造；
- **无损缩进写入与发送前核对**：通过原编辑器纯文本粘贴管道注入多行与代码缩进，点击发送前逐字核对会话身份与草稿，不匹配立即取消。

#### 4. Google Antigravity 模式（`AntigravityConnection.cs`）

- 用会话 ID 读取 Antigravity 的本地记录。发送时将选中的会话与插件所在会话核对，使用当前 Windows 用户专属的命名管道交接消息。只有在同一会话记录中看到对应的普通用户消息后，才确认提交。
- 当前模型与可见额度继续通过 `Program.ClientModels.cs` 探测单个未最小化窗口。

---

### 独立双 HWND 玻璃渲染引擎

传统 WinUI 3 亚克力窗口在调高透明度时容易导致文字发虚。VitroHUD 采用**双 HWND 物理分层渲染方案**：

```mermaid
---
config:
  theme: base
  fontFamily: Microsoft YaHei UI, Segoe UI, sans-serif
  themeVariables:
    fontSize: 15px
    primaryColor: '#edf5fa'
    primaryTextColor: '#243d4d'
    primaryBorderColor: '#a7c5d6'
    lineColor: '#7895a6'
    clusterBkg: '#f7fafc'
    clusterBorder: '#c6d9e2'
  flowchart:
    useMaxWidth: true
    nodeSpacing: 24
    rankSpacing: 48
    subGraphTitleMargin:
      top: 10
      bottom: 24
    padding: 16
    curve: basis
---
flowchart TB
    subgraph Screen ["Windows 桌面合成器<br/>(DWM)"]
        direction TB
        DesktopSurface["真实桌面壁纸 / 其它软件窗口"]
    end

    subgraph Layer1 ["底层：BackdropHost HWND<br/>(WS_EX_NOREDIRECTIONBITMAP)"]
        direction LR
        HostProc["SetWindowCompositionAttribute<br/>(Accent State 5)"]
        Win2D["Microsoft.Graphics.Canvas.Effects.<br/>GaussianBlurEffect"]
        LayeredAlpha["SetLayeredWindowAttributes<br/>(0–12% 平滑淡入)"]
        Mask["多轮廓区域裁剪<br/>(主侧栏 + 融合水滴入口)"]
    end

    subgraph Layer2 ["顶层：MainWindow HWND<br/>(WinUI 3 XAML 宿主)"]
        direction LR
        ClearBrush["完全透明背景画刷<br/>(Color.FromArgb 0,0,0,0)"]
        TintBrush["纯白底板着色层<br/>(TintLayer 独立可调)"]
        ContentText["不透明高对比度文字与卡片"]
        HighLight["边缘晶体微反光描边<br/>(Path 外沿高光)"]
    end

    DesktopSurface --> Layer1
    Layer1 --> Layer2

    classDef glass fill:#edf5fa,stroke:#a7c5d6,color:#243d4d,rx:12,ry:12
    classDef content fill:#f0f6ec,stroke:#bacfb0,color:#324b36,rx:12,ry:12
    class DesktopSurface,HostProc,Win2D,LayeredAlpha,Mask glass
    class ClearBrush,TintBrush,ContentText,HighLight content
    style Screen fill:#f7fafc,stroke:#c6d9e2,color:#243d4d
    style Layer1 fill:#f7fafc,stroke:#c6d9e2,color:#243d4d
    style Layer2 fill:#f8fbf5,stroke:#cbdcc3,color:#324b36
```

1. **底层背景宿主（`BackdropHost`）**：在主窗口下方创建无交互伴生 HWND，通过 DirectComposition + Win2D `GaussianBlurEffect` 实时模糊桌面背景；
2. **顶层 XAML 渲染（`MainWindow`）**：背景完全透明，所有文本、代码卡片和控件使用独立实心画刷；
3. **分离入口独立宿主（`ClientDragPreview`）**：当客户端或模型入口被拖离侧栏边界，自动接管到独立无框玻璃小窗，保持同样的磨砂与点击交互能力。

---

### 事务级草稿保护与防重发设计

```mermaid
---
config:
  theme: base
  fontFamily: Microsoft YaHei UI, Segoe UI, sans-serif
  themeVariables:
    fontSize: 15px
    primaryColor: '#edf5fa'
    primaryTextColor: '#243d4d'
    primaryBorderColor: '#a7c5d6'
    lineColor: '#7895a6'
    edgeLabelBackground: '#f7fafc'
  flowchart:
    useMaxWidth: true
    nodeSpacing: 36
    rankSpacing: 40
    padding: 16
    curve: basis
---
flowchart TD
    Input(["用户键入草稿"]) --> Pool["内存隔离草稿池<br/>按 SourceKey 独立隔离"]
    Pool --> Send["按下发送 Enter"]
    Send --> Draft{"原输入框已有草稿?"}
    Draft -->|"是"| Reject["【拒绝写入并报警】<br/>保留当前侧栏草稿"]
    Draft -->|"否"| Submit["提交并核对唯一回执"]
    Submit -->|"超时/不明"| Pending["【标记待确认】<br/>绝不自动重发！"]
    Submit -->|"成功"| Clear(["【显示已提交回执并清空草稿】"])

    classDef process fill:#edf5fa,stroke:#a7c5d6,color:#243d4d,rx:12,ry:12
    classDef guard fill:#fff7e9,stroke:#d8bd87,color:#6a4e22
    classDef success fill:#f0f6ec,stroke:#bacfb0,color:#324b36
    class Input,Pool,Send,Submit process
    class Draft,Reject,Pending guard
    class Clear success
```

---

## 🔒 本地数据、隐私与连接生命周期

VitroHUD 奉行**本地优先（Local-First）与最小暴露原则**，不上传会话内容，也不在本地持久化聊天记录。

| 存储路径 | 文件用途与说明 | 敏感度与清理建议 |
| :--- | :--- | :--- |
| `%LOCALAPPDATA%\VitroHUD\settings.json` | 界面外观参数、窗口宽高、纯净模式及流体入口位置偏好 | 低。无账号凭据，可安全备份 |
| `%LOCALAPPDATA%\VitroHUD\client-paths.json` | 自动发现并记住的本机客户端路径缓存 | 低。不含账号凭据 |
| `%LOCALAPPDATA%\VitroHUD\chatgpt-connection.json` | 当前绑定的 Codex 专属会话 UUID | 中。仅含会话 ID，不含聊天正文 |
| `%LOCALAPPDATA%\VitroHUD\claude-connection.json` | 当前绑定的 Claude 会话 ID、本地工作区路径及临时 Nonce | 中。包含本地工作区绝对路径 |
| 用户工作区 `\.vitrohud-bridge-*` | Claude 临时请求与响应中间文件 | **即用即焚**。通信消费后立即置空 |
| `%LOCALAPPDATA%\VitroHUD\Logs` | 脱敏连接状态、提交阶段及错误代码 | 从“窗口与诊断 → 运行日志…”查看或导出；不记录正文、草稿、凭据或完整路径；保留最近 7 天，最多 20 文件 / 20 MB |

> [!IMPORTANT]
> **安全声明**：VitroHUD 绝不会向外部网络发送您的会话内容、模型输出或系统隐私；向 GitHub 提交 Issue 或日志时，请注意检查并剔除个人目录或会话 ID。

---

## 🧪 自动化测试与质量守卫

项目内置完整的离线自动化测试矩阵，与 [Windows CI](.github/workflows/ci.yml) 保持一致：

```powershell
# 1. 流体入口轮廓、颈部分离、拖拽吸附与胶囊动画逻辑测试
dotnet run --project tests/GlassInteraction/GlassInteraction.csproj -c Release

# 2. 客户端自动发现、快捷方式与本机回环端口身份测试
dotnet run --project tests/ClientDiscovery/ClientDiscovery.csproj -c Release

# 3. 提交回执绑定、默认配置边界、脱敏日志轮转与导出测试
dotnet run --project tests/Diagnostics/Diagnostics.csproj -c Release

# 4. Claude 桥接与事件调度隔离模拟测试 (Node.js)
node --test tests/claude-bridge.test.mjs

# 5. DeepSeek / 页面兼容性无界面 Chrome 回归测试 (74 组页面样例)
node tests/run-page-fixtures.mjs

# 6. 编译自包含发布产物并自动执行 Probe --self-test（含模型额度解析检查）
.\build.ps1
```

---

## ❓ 常见问题排查（FAQ）

### Q1：为什么提示“找不到客户端”或“一直等待连接”？

1. 确认官方客户端已经打开并停留在可用会话页面；
2. 未登记、无快捷方式且从未运行过的便携版客户端，请先手动正常打开一次让 VitroHUD 自动识别并记住路径（Codex 与 DeepSeek 均已不限定固定安装根目录）；
3. 点击设置 → **窗口与诊断 → 连接状态与诊断**（或查看 **运行日志…**）核对具体的拒绝原因。

### Q2：为什么可以正常读取消息，但无法发送（输入框禁用）？

1. 对于 Antigravity，确认已在目标会话内打开 VitroHUD 插件，且插件面板显示已连接。
2. 检查原官方客户端是否正处于“正在生成”状态或正在等待工具授权；
3. 检查原客户端输入框是否已留有未发送草稿（VitroHUD 触发了防覆盖保护）。

### Q3：执行 Claude 连接脚本时控制台报防粘贴警告怎么办？

现代 Electron 客户端在开启 DevTools Console 时会默认拦截外部粘贴。按控制台提示输入允许粘贴指令（如 `allow pasting`）并回车后，再粘贴脚本执行即可。

### Q4：进入纯净模式后怎么退出来？

直接**双击窗口右上角空白区域**即可退出纯净模式，恢复完整工具栏与流体入口。

### Q5：模型入口被拖出底栏后怎么放回去？

单击该模型入口弹出菜单后点击 **“入口归位”**，或直接点击输入底栏左侧显示的 **“入口归位”** 按钮即可立即复原。

### Q6：为什么调节“磨砂度”滑块后模糊效果没有变化？

在不支持硬件级 DirectComposition 模糊的显卡或精简版 Windows 系统上，VitroHUD 会自动回退至系统的 `DesktopAcrylicController` 模式，以保证稳定性与可读性。

---

## 📚 技术参考与平台规范

- [WinUI 3 官方文档](https://learn.microsoft.com/en-us/windows/apps/winui/winui3/)：Windows 现代应用开发与 XAML 界面系统
- [Microsoft Win2D 官方仓库](https://github.com/microsoft/Win2D)：DirectX 硬件加速 2D 绘图与高斯模糊滤镜
- [Windows UI Automation 体系规范](https://learn.microsoft.com/en-us/dotnet/framework/ui-automation/ui-automation-overview)：跨进程界面探测标准
- [Windows 命名管道（Named Pipes）通信](https://learn.microsoft.com/en-us/dotnet/standard/io/how-to-use-named-pipes-for-network-interprocess-communication)：本机低延迟 IPC 架构指南
- [Windows 桌面亚克力与材质合成](https://learn.microsoft.com/en-us/windows/apps/develop/ui/system-backdrops)：`SystemBackdrop` 与 DWM 表面控制

---

<a id="open-source"></a>

## 开源与贡献

项目采用 [MIT 许可证](LICENSE)。构建、测试及 Pull Request 约定见 [CONTRIBUTING.md](CONTRIBUTING.md)，漏洞报告见 [SECURITY.md](SECURITY.md)，依赖及产品名称说明见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)。

公开仓库包含应用源码、图标、构建脚本与人工构造的测试样例。构建输出、设计原型（`preview/`）、客户端解包副本、本机连接数据、个人桌面截图、临时诊断和内部规划不进入源码提交。

[Windows CI](https://github.com/vvjee799-tech/VitroHUD/actions/workflows/ci.yml) 在每次推送和 Pull Request 时自动运行离线逻辑检查、桥接模拟测试、无界面 Chrome 页面回归及 Windows x64 自包含发布。

---

<div align="center">

**VitroHUD** · 为极致桌面生产力打造的开源原生玻璃终端

如果这个项目对你的日常开发工作流有所帮助，欢迎点亮右上角的 ⭐️ **Star** 支持作者！

</div>
