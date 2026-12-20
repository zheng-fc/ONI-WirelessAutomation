# 无线自动化 (Wireless Automation)

![Cover](preview.png)

[中文说明](#中文说明) | [English](#english)

---

## 中文说明

> **本模组由 AI 开发制作。**  
> 开源仓库：[https://github.com/zheng-fc/ONI-WirelessAutomation](https://github.com/zheng-fc/ONI-WirelessAutomation)

一款《缺氧》自动化模组，告别基地内部冗长繁杂的长距离自动化布线。模组新增紧凑的 **1×1 无线信号发送端**与**无线信号接收端**，通过专属配对连接，在同一星球内部实现零延迟无线传输自动化信号。

### 核心特性

#### 1. 星球内免布线无线自动化
- **无线信号发送端**（`PairedWirelessSender`）
  - 专属**亮琥珀金 / 曜石黑金**外观纹理，在普通视图与自动化视图中均可一眼辨识。
  - 尺寸 1×1，**0 W 耗电**，仅需 25 kg 精炼金属，可建造在星球任意格（位于逻辑门层，不阻挡建筑、管道与复制人通行），不受淹没、过热与掩埋影响。
  - 配备 1 个自动化信号输入端口（标准 1-bit 绿色/红色信号）。
- **无线信号接收端**（`PairedWirelessReceiver`）
  - 专属**天青蓝 / 曜石黑金**外观纹理，与发送端视觉区分清晰。
  - 同为 1×1、0 耗电、任意格可建、不怕淹不过热不掩埋。
  - 配备 1 个自动化信号输出端口（标准 1-bit 绿色/红色信号）。
- 位于**自动化**建造栏，在**自动化电路**（`LogicCircuits`）科技中解锁，兼容游戏本体与全部 DLC。

#### 2. 平衡性限制：仅限同一星球内部
- 无线信号**仅允许在同一星球内部传输**，无法跨星球传输信号。
- **不支持在火箭舱室内部建造或使用**（建造栏与放置校验双重限制），以保持与原版星际自动化广播器及火箭逻辑端口的玩法平衡。

#### 3. 专属配对与防误改保护
- 每个发送端与单个接收端建立专属双向配对，避免信号串扰。
- 已配对的节点在列表中自动标记为**已占用并锁定**，必须先主动解除配对后才能重新连接其他节点，防止误点破坏既有自动化电路。
- 任一端被解除配对、拆除或摧毁时，连接立即失效，接收端安全恢复输出**红色信号（0）**。
- 采用持久化编号与唯一标识存储配对关系，兼容任意读档顺序，并在读档时自动清理失效或历史不合规连接。

#### 4. 原生风格配对侧边栏与镜头定位
- 节点建成后自动按序号命名（如「无线发送端 #1」「无线接收端 #1」），并支持自由重命名。
- 选中发送端或接收端即可在右侧边栏查看当前配对状态与实时绿/红信号：
  - **定位对方**：平滑跳转镜头并自动选中配对的对端节点，支持一键返回原视角。
  - **解除配对**：一键安全解绑。
  - **智能排序列表**：按「当前已配对 → 空闲可配对 → 已占用（锁定灰显）」清晰分组，仅显示本星球节点。

#### 5. 官方标准多语言支持
- 内置简体中文与英文，随游戏语言设置自动切换。

### 使用方法

1. 解锁「自动化电路」科技后，在「自动化」建造栏分别建造「无线信号发送端」与「无线信号接收端」。
2. 为发送端接入输入自动化线，为接收端接入输出自动化线。
3. 选中任意一端，在右侧「无线自动化配对」面板中点击空闲的对端节点即可完成配对并实时同步信号。

### 安装与从源码编译

1. 将编译产物目录 `PairedWirelessSignal`（包含 `PairedWirelessSignal.dll`、`mod.yaml`、`mod_info.yaml`、`translations/zh.po`）复制到以下目录之一：
   - `%USERPROFILE%\Documents\Klei\OxygenNotIncluded\mods\local\PairedWirelessSignal\`
   - 或 `%USERPROFILE%\Documents\Klei\OxygenNotIncluded\mods\dev\PairedWirelessSignal\`
2. 启动游戏，在模组列表中启用本模组并重启即可。

从源码编译命令：

```powershell
dotnet build d:\Gemini\PairedWirelessSignal\PairedWirelessSignal.csproj -c Release
```

默认自动引用 `E:\SteamLibrary\steamapps\common\OxygenNotIncluded\OxygenNotIncluded_Data\Managed` 下的游戏程序集，并在编译后自动部署至 `mods\dev\PairedWirelessSignal\`。若游戏安装路径不同，可通过 `/p:GameManagedDir="你的路径"` 覆盖。

### 开源许可

本项目采用 [MIT 许可证](LICENSE) 开源。

---

## English

> **Powered by AI.**  
> Source Repository: [https://github.com/zheng-fc/ONI-WirelessAutomation](https://github.com/zheng-fc/ONI-WirelessAutomation)

An **Oxygen Not Included** mod that eliminates sprawling long-distance automation wires across your base. It adds compact **1×1 Wireless Signal Senders** and **Wireless Signal Receivers** that pair exclusively to transmit automation signals wirelessly with zero latency within the same planet.

### Features

#### 1. Wire-Free Planet Automation
- **Wireless Signal Sender** (`PairedWirelessSender`)
  - Custom **Amber Gold & Obsidian** runtime-repainted KAnim visuals — immediately recognizable in both normal view and the Automation overlay.
  - 1×1 footprint, **0 W** power draw, 25 kg Refined Metal, buildable anywhere on a planet (`ObjectLayer.LogicGate`, never blocks buildings, pipes, or Duplicants), immune to flooding, overheating, and entombment.
  - 1× Automation Input Port (standard 1-bit Green/Red signal).
- **Wireless Signal Receiver** (`PairedWirelessReceiver`)
  - Custom **Azure Cyan & Obsidian** runtime-repainted KAnim visuals for clear contrast against senders.
  - Same compact 1×1, zero-power, buildable-anywhere specifications.
  - 1× Automation Output Port (standard 1-bit Green/Red signal).
- Available under the **Automation** build tab after researching **Computing / Logic Circuits** (`LogicCircuits`). Compatible with the Base Game and all DLCs.

#### 2. Balance Rule: Same-Planet Only
- Wireless signals operate **strictly within the same asteroid/planet** — cross-asteroid transmission is not allowed.
- **Cannot be built or used inside rocket interiors** (enforced in both the build menu and placement/runtime validation), preserving vanilla balance with Interplanetary Automation Broadcasters and Rocket Interior Logic Ports.

#### 3. Dedicated Pairing & Circuit Protection
- Each Sender links exclusively with a single Receiver on the same planet for clean, interference-free control.
- Already-paired nodes appear **locked (`Occupied`)** and cannot be overwritten by a third node unless explicitly unpaired first, preventing accidental clicks from breaking active circuits.
- Whenever either node is unpaired, deconstructed, or destroyed, the link is immediately cleared and the Receiver safely outputs a **Red Signal (0)**.
- Links are persisted via stable GUIDs (`nodeGuid` / `pairedGuid`), supporting arbitrary save-load order and automatic cleanup of invalid or legacy links.

#### 4. Native-Style Pairing Side Screen & Camera Locate
- Nodes receive auto-incrementing default names (such as `Wireless Sender #1` and `Wireless Receiver #1`) and support custom renaming via `UserNameable`.
- Selecting either node opens the native-styled **Wireless Automation Pairing** side screen showing the active link and live Green/Red state:
  - **Locate Partner**: smoothly focuses the camera on the paired node on the same planet, selects it, and provides a camera return button.
  - **Unpair**: safely unbinds the link in one click.
  - **Sorted Same-Planet List**: ordered as Current Partner, Available (Free), then Occupied (Locked & Dimmed), automatically excluding other asteroids and rockets.

#### 5. Official Localization Support
- Built-in English and Simplified Chinese translations loaded automatically based on the game's active locale.

### Usage

1. Research **Computing / Logic Circuits** and build a **Wireless Signal Sender** and **Wireless Signal Receiver** from the **Automation** menu on the same planet.
2. Connect an input automation wire to the Sender and an output automation wire to the Receiver.
3. Select either node and click an available partner in the **Wireless Automation Pairing** side screen to link them immediately.

### Installation & Building from Source

1. Copy the compiled `PairedWirelessSignal` folder (`PairedWirelessSignal.dll`, `mod.yaml`, `mod_info.yaml`, `translations/zh.po`) into one of the following folders:
   - `%USERPROFILE%\Documents\Klei\OxygenNotIncluded\mods\local\PairedWirelessSignal\`
   - or `%USERPROFILE%\Documents\Klei\OxygenNotIncluded\mods\dev\PairedWirelessSignal\`
2. Launch the game, enable the mod in the Mods menu, and restart.

To build from source:

```powershell
dotnet build d:\Gemini\PairedWirelessSignal\PairedWirelessSignal.csproj -c Release
```

By default, the project references ONI managed assemblies under `E:\SteamLibrary\steamapps\common\OxygenNotIncluded\OxygenNotIncluded_Data\Managed` and deploys to `mods\dev\PairedWirelessSignal\`. Override the managed folder via `/p:GameManagedDir="..."` if your game is installed elsewhere.

### License

Licensed under the [MIT License](LICENSE).
