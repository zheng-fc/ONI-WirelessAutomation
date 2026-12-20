# Wireless Automation / 无线自动化

![Cover](preview.png)

> **Powered by AI / 由 AI 开发制作**  
> GitHub Repository: [https://github.com/zheng-fc/ONI-WirelessAutomation](https://github.com/zheng-fc/ONI-WirelessAutomation)

An **Oxygen Not Included** mod that eliminates sprawling automation wire runs across your base by adding compact **1×1 Wireless Signal Senders** and **Wireless Signal Receivers** for clean, zero-latency remote wireless automation within the same planet.

一款《缺氧》（Oxygen Not Included）Mod，告别冗长繁杂的星球内部自动化布线！新增 **1×1 无线信号发送端**与**无线信号接收端**，通过配对连接实现本星球内部远程零延迟无线传输自动化信号。

---

## Features / 核心特性

### 1. Wire-Free Planet Automation / 星球内免布线无线自动化
- **Wireless Signal Sender / 无线信号发送端** (`PairedWirelessSender`)
  - **Amber Gold & Obsidian (亮琥珀金 / 曜石黑金)** custom runtime-repainted KAnim texture — instantly distinguishable in both normal view and Automation overlay.
  - 1×1 footprint, **0 W** power, 25 kg Refined Metal, buildable **anywhere on a planet** (`ObjectLayer.LogicGate`, never blocks buildings or pipes), flood/overheat/entomb immune.
  - 1× Automation Input Port (standard 1-bit Green/Red signal).
- **Wireless Signal Receiver / 无线信号接收端** (`PairedWirelessReceiver`)
  - **Azure Cyan & Obsidian (天青蓝 / 曜石黑金)** custom runtime-repainted KAnim texture.
  - Same compact 1×1 zero-power, buildable-anywhere specs.
  - 1× Automation Output Port (standard 1-bit Green/Red signal).
- Unlocked in **Computing / Logic Circuits (`LogicCircuits`)** under the **Automation** build menu. Works in **Base Game and all DLCs** (no DLC required).

### 2. Balance Rule: Same-Planet Only / 平衡性约束：仅限本星球内部
- Wireless signals transmit **strictly within the same asteroid/planet** — **no cross-asteroid transmission** and **not buildable or usable inside rocket interiors** (`GameTags.NotRocketInteriorBuilding` + placement & runtime guards).
- Preserves vanilla gameplay balance with Interplanetary Automation Broadcasters and Rocket Interior Logic Ports.

### 3. Dedicated Pairing & Circuit Safety / 专属配对与电路防误改保护
- Each Sender pairs exclusively with a single Receiver on the same planet, ensuring clean, interference-free wireless links.
- Already-paired nodes are **locked** (`Occupied: <Partner>`) and **cannot be overwritten** by a third node unless explicitly unpaired first — protecting existing automation circuits from accidental clicks.
- Whenever either end is unpaired, deconstructed, or destroyed, the link is immediately cleared and the Receiver safely outputs a **Red Signal (0)**.
- Fully serialized via persistent GUIDs (`nodeGuid` / `pairedGuid`), supporting arbitrary save-load order and automatic cleanup of invalid or legacy links.

### 4. Native-Style Pairing Side Screen & Camera Locate / 原生侧边栏与镜头定位
- Both Senders and Receivers come with auto-incrementing default names (e.g., `Wireless Sender #1` / `无线发送端 #1`) and full `UserNameable` custom renaming support.
- Selecting either node opens the native-styled **Wireless Automation Pairing** side screen:
  - Top status summary showing the current partner and live **Green / Red** signal state;
  - **[Locate Partner / 定位对方]**: smooth same-planet camera jump with auto-select and camera return button;
  - **[Unpair / 解除配对]**: one-click safe unbinding;
  - Sorted same-planet target list: **Current Partner → Available (Free) → Occupied (Locked & Dimmed)**, filtering out other planets and rockets.

### 5. Official Multi-Language Support / 官方标准多语言
- Built-in English (`STRINGS`) + Simplified Chinese (`translations/zh.po`) loaded automatically based on ONI's active locale.

---

## Installation / 安装方式

1. Download or build the Release package (`PairedWirelessSignal.dll`, `mod.yaml`, `mod_info.yaml`, `translations/zh.po`).
2. Copy the `PairedWirelessSignal` folder to:
   - Windows: `%USERPROFILE%\Documents\Klei\OxygenNotIncluded\mods\local\PairedWirelessSignal\` (or `mods\dev\PairedWirelessSignal\`)
3. Enable **Wireless Automation / 无线自动化** in the in-game Mods menu and restart.

---

## Building from Source / 从源码编译

```powershell
dotnet build d:\Gemini\PairedWirelessSignal\PairedWirelessSignal.csproj -c Release
```

By default, the `.csproj` references ONI managed DLLs at `E:\SteamLibrary\steamapps\common\OxygenNotIncluded\OxygenNotIncluded_Data\Managed` and auto-deploys to `%USERPROFILE%\Documents\Klei\OxygenNotIncluded\mods\dev\PairedWirelessSignal\`. Override with `/p:GameManagedDir="..."` if your game is installed elsewhere.

---

## License / 开源协议

[MIT License](LICENSE)
