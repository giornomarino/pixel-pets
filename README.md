# Pixel Pets

跨平台原生像素桌面宠物（macOS & Windows 统一更新仓库），内置六种像素角色，无需联网或安装第三方运行库。

> 原先最早上传的两个独立纪念仓库保持不变并继续保留：
> - Windows 原版：[giornomarino/pixel-pet-windows](https://github.com/giornomarino/pixel-pet-windows)
> - macOS 原版：[giornomarino/pixel-pet-macos](https://github.com/giornomarino/pixel-pet-macos)
>
> 今后的双端功能更新、Bug 修复与安装包发布将统一在本仓库维护。

## 下载安装

前往 [Releases](https://github.com/giornomarino/pixel-pets/releases) 下载对应平台安装包：

- **macOS（Apple Silicon & Intel 通用版）**：下载 `Pixel-Pets-macOS-<版本>-universal.dmg`，打开后将 `Pixel Pet.app` 拖入「应用程序」文件夹即可。
  > 首次打开若提示来自未识别开发者，可在「系统设置 → 隐私与安全性」中点击允许打开。
- **Windows（Win10 / Win11）**：下载 `Pixel-Pets-Windows-<版本>.exe`，双击即可直接运行，无需解压或安装额外运行库。

## 角色与互动

内置六种像素角色，每次启动自动轮换，也可随时在菜单中切换：

- **灰猫**（天空蓝睡垫）
- **柯基**（薄荷绿睡垫）
- **饼干仓鼠**（奶油黄睡垫）
- **礼服柯基**（玫瑰粉睡垫）
- **黑猫**（薰衣草紫睡垫）
- **花开**（蜜桃橙睡垫）

### 桌面互动

- **拖动**：按住宠物自由拖动。
- **双击**：触发爱心与超级跳跃旋转动画。
- **下边缘休息 / 偷瞄**：拖到屏幕可用区域下边缘松手，宠物会趴在专属睡垫上休息并暂停散步；向上拖离边缘超过 40 像素再拖回，可在闭眼休息和左右偷瞄之间切换；沿边缘横向拖动不会切换，拖回桌面中央恢复正常状态。
- **边缘换宠 / 滚回中央**：将宠物拖向屏幕左、右、上边缘，眼睛完全移出屏幕后松手会触发魔法特效切换下一只宠物；仅部分移出边缘则会自动滚回屏幕中央。
- **菜单控制**：右键点击宠物，或点击 macOS 菜单栏爪印图标 / Windows 系统托盘图标，可开关散步、保持置顶、切换宠物、调整透明度、回到右下角、开启「每小时出现 30 秒」模式或退出。

## 仓库结构

```text
pixel-pets/
├── shared/
│   ├── sprites.json        # 双端共享的像素角色、调色板与睡垫配色数据
│   └── version.txt         # 统一版本号
├── macos/                  # 原生 Swift / AppKit 应用与 DMG 打包脚本
├── windows/                # 原生 C# / WinForms 应用与单元测试（单文件独立 .exe）
└── .github/workflows/      # GitHub Actions 双端自动测试、编译与 Release 发布
```

## 本地构建

### macOS（要求 macOS 12+ 与 Xcode 命令行工具）

```bash
./macos/Scripts/build-app.sh --universal
./macos/Scripts/build-dmg.sh universal
```

产物位于 `macos/dist/Pixel Pet.app` 与 `macos/dist/Pixel-Pets-macOS-<版本>-universal.dmg`。

### Windows（要求 .NET SDK 8+ 与 .NET Framework 4.8 Targeting Pack）

```powershell
dotnet test windows/PixelPets.Tests/PixelPets.Tests.csproj -c Release
dotnet build windows/PixelPets.csproj -c Release
```

产物位于 `windows/bin/Release/net48/PixelPets.exe`。

## 发布新版本

1. 更新 `shared/version.txt` 中的版本号（沿用原有编号体系，例如 `6723`）。
2. 提交并推送对应 tag（例如 `git tag v6723 && git push origin v6723`）。
3. GitHub Actions 会自动运行双端测试、构建 macOS 通用 `.dmg` 与 Windows 独立 `.exe`，并自动创建 GitHub Release 上传安装包。
