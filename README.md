# Pixel Pets

跨平台原生像素桌面宠物（macOS & Windows 统一更新仓库），内置六种像素角色，无需联网或安装第三方运行库。

> 原先最早上传的两个独立纪念仓库保持不变并继续保留：
> - Windows 原版：[giornomarino/pixel-pet-windows](https://github.com/giornomarino/pixel-pet-windows)
> - macOS 原版：[giornomarino/pixel-pet-macos](https://github.com/giornomarino/pixel-pet-macos)
>
> 今后的双端功能更新、Bug 修复与安装包发布将统一在本仓库维护。

## 下载使用

在 [Releases](../../releases) 下载对应的安装包：

| 系统 | 文件 |
|---|---|
| Mac（Intel 和 Apple 芯片通用） | `Pixel-Pets-macOS-版本号-universal.dmg` |
| Windows | `Pixel-Pets-Windows-版本号.exe` |

Mac：打开 `.dmg`，把「Pixel Pet」拖进「应用程序」。应用没有苹果开发者签名，第一次打开会被系统拦截：

- 提示“无法验证开发者”：到「系统设置 → 隐私与安全性」点「仍要打开」
- 提示“已损坏”：在终端执行 `xattr -dr com.apple.quarantine "/Applications/Pixel Pet.app"`

Windows：双击运行即可（无需安装或额外运行库）；如出现 SmartScreen 提示，点「更多信息 → 仍要运行」。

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
