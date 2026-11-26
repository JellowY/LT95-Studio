<p align="center">
  <img src="Assets/AppIcon.png" width="96" height="96" alt="LT95 Studio Icon" />
</p>

<h1 align="center">LT95 Studio</h1>

<p align="center">
  专为狼途 <strong>LANGTU LT95 / T95 Pro</strong> 打造的现代 Windows 11 原生桌面控制中心<br />
  基于 <strong>WinUI 3 + Fluent Design（Mica 材质）</strong> · 零第三方原生依赖双模 HID 驱动
</p>

---

## 界面预览

### 按键改键与 Fn 层（1:1 物理键盘布局 + 实时连接状态）
![按键改键与 Fn 层](docs/preview-keymap.jpg)

### RGB 灯光与逐键灯效（20 种内置灯效实时动画预览）
![RGB 灯光与逐键灯效](docs/preview-lighting.jpg)

---

## 核心特性

- **Windows 11 原生 Fluent Design**
  - 原生 `MicaBackdrop (BaseAlt)` 材质背景、无边框自定义标题栏、`NavigationView` 自适应折叠侧栏、Windows 11 26H2 极简几何应用图标，自动跟随系统浅色/深色主题与强调色。
- **零第三方依赖的原生双模 HID 协议层**
  - 直接通过 Windows 原生 `setupapi.dll` / `hid.dll` / `kernel32.dll` P/Invoke 通信。
  - 完整支持 **USB 有线（`0C45:8009 MI_03`，65 字节 Feature Report）** 与 **2.4G 无线（`05AC:024F MI_03`，33 字节校验和报文）** 自动识别与热插拔检测，支持 2.4G 电量读取。
- **1:1 交互式物理键盘视图**
  - 精确还原 LT95 全部 95/98 键物理布局、右上角 TFT 彩屏与旋钮模块。
- **全功能覆盖**
  - **按键改键与 Fn 层**：支持标准主层与 Fn 组合层，可绑定单键、修饰组合键、15 种多媒体/快捷操作、鼠标按键、宏定义或禁用按键。
  - **RGB 灯光与逐键灯效**：完整内置 20 种官方灯效，支持**独立实时 20 种动画预览**、点击即生效的防抖实时下发、原生 `ColorPicker` 自定义取色，以及 USB 模式下的逐键自由涂色与一键主题模板。
  - **宏录制与管理**：支持实时按键录制（真实间隔或固定延时）与宏库硬件同步。
  - **TFT 彩屏控制（240×135）**：自动读取本地键盘 3 个槽位序列帧并流畅动态播放（支持播放/暂停、帧进度条拖拽、帧率切换），支持 USB/2.4G 一键同步系统时间及本地图片拖拽转 RGB565 上传。
  - **系统设置与托盘常驻**：5 档按键防抖延迟、4 档无线休眠时间、禁用 Win / Alt+F4 / Alt+Tab、Fn 层开关、开机自启（支持 `--autorun` 静默最小化到托盘）、退出驱动策略切换、**Fluent Design 系统托盘实时电量图标**（随电量自动变色与填充，自适应深/浅色任务栏）、恢复出厂设置及实时 HID 通信日志。

---

## 安装与使用

### 直接安装（推荐）

前往右侧 **[Releases](../../releases)** 页面下载最新版本的 `LT95Studio-Setup-1.1.0.exe` 双击安装即可（内置 `.NET 8` 与 `Windows App SDK` 自包含运行时，无需额外安装运行环境）。

> **使用提示**：运行本软件前请先完全退出官方 `LANGTU Driver`，避免抢占同一 HID 接口；键盘需处于 **USB 有线** 或 **2.4G 无线** 模式（蓝牙模式固件不支持写入配置）。

---

## 从源码构建

### 环境要求
- Windows 10 (19041+) 或 Windows 11 (x64)
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- 可选：[Inno Setup 6](https://jrsoftware.org/isinfo.php)（用于打包 `.exe` 安装程序）

### 编译发布自包含程序

```powershell
dotnet publish LT95Studio.WinUI.csproj -c Release -r win-x64 -p:Platform=x64 -o publish
```

### 编译生成安装包

```powershell
ISCC.exe installer\LT95Studio.iss
```

---

## 免责声明

本项目为面向个人学习与体验优化的第三方开源控制界面，与狼途（LANGTU）官方无隶属关系。
