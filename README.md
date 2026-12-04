# Codex 开场动画启动器

一个面向 Windows 的非官方 Codex 桌面版开场动画启动器：Codex 未运行时先播放一段开场动画，再从 Logo 中心过渡到真实窗口；Codex 已在后台时则只把窗口提到前台。

演示视频：[docs/preview.mp4](docs/preview.mp4)

**直接下载发布版：** [CodexOpening-v1.0.0.zip](https://github.com/Vo1d1216/codex-opening-launcher/releases/download/v1.0.0/CodexOpening-v1.0.0.zip)

> 这是一个个人项目，与 OpenAI 官方无关联。

## 功能

- 启动 Codex 前播放约 10.9 秒、60fps 的开场动画
- 动画尺寸自动跟随 Codex 窗口，不会全屏遮挡
- 从动画末尾的六边形 Logo 中心穿屏进入真实界面
- Codex 已在运行时只前置窗口，不重复播放动画
- 可固定到任务栏，作为 Codex 的启动入口

## 下载与使用

### 方式一：下载源码仓库

1. 在 GitHub 仓库页面点击 **Code → Download ZIP**
2. 下载后**完整解压**
3. 双击 `launcher\CodexOpening.exe`
4. 如果想固定到任务栏：右键该程序 → **固定到任务栏**

### 方式二：下载发布版

如果仓库的 **Releases** 页面提供了 `CodexOpening-v1.0.0.zip`：

1. [点击下载 CodexOpening-v1.0.0.zip](https://github.com/Vo1d1216/codex-opening-launcher/releases/download/v1.0.0/CodexOpening-v1.0.0.zip) 并完整解压
2. 双击 `CodexOpening.exe`

发布版压缩包已经包含程序、动画和图标，不需要安装 .NET SDK。

### 系统要求

- Windows 10 / 11
- 已安装 Codex 桌面版（其宿主进程名为 `ChatGPT.exe`）
- 通常无需单独安装 .NET 运行时；若系统缺少 .NET Framework 4.8，请先安装

### 关于 SmartScreen

当前程序没有代码签名，首次运行时 Windows 可能提示“Windows 已保护你的电脑”。点击 **更多信息 → 仍要运行** 即可。

程序日志位于：

```text
%LOCALAPPDATA%\CodexOpening\launcher.log
```

## 从源码构建

环境要求：Windows 10/11，以及 .NET Framework 4.8 编译器（大多数系统已自带）。

在仓库根目录运行：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

构建结果会输出到：

```text
launcher\CodexOpening.exe
```

## 打包发布版

```powershell
powershell -ExecutionPolicy Bypass -File .\package.ps1
```

生成文件：

```text
dist\CodexOpening-v1.0.0.zip
```

把这个 ZIP 上传到 GitHub Releases，其他人就能直接下载使用。

## 项目结构

```text
launcher/
  CodexOpening.exe      启动器
  codex-opening.mp4     开场动画
  codex.ico             图标
启动器源码/
  CodexOpening.cs       主程序与窗口控制
  Reveal.cs             动画末帧到真实窗口的转场
  RevealGeometry.cs     转场几何计算
  app.manifest          DPI 与权限声明
docs/
  preview.mp4           完整效果预览
build.ps1               源码构建脚本
package.ps1             发布包打包脚本
使用说明.txt             最终用户说明
```

## 说明与声明

- 本项目是个人制作的非官方项目，与 OpenAI 无关联。
- Codex、OpenAI 及相关 Logo 归其权利人所有；本仓库的 MIT 许可证仅覆盖代码，不构成对第三方商标或素材的授权。
- 动画中的 “Welcome Lee” 为原作者文案；如果你要公开分发，建议替换为自己的文案或通用文案。
- 启动器不包含 Codex 本体，使用者需要自行安装 Codex 桌面版。

## License

代码采用 [MIT License](LICENSE)。