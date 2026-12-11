# Kitbash（杀戮拼装）Demo

2D 像素动作 Roguelike Demo，依据《Kitbash 游戏 Demo 策划案 v1.0》实现。

## 环境

| 项 | 值 |
|---|---|
| 引擎 | Unity 6.3 LTS（6000.3.23f1），Windows x64 |
| 渲染 | URP 17.3.0 + 2D Renderer + Pixel Perfect Camera |
| UI | uGUI 2.0.0 + TextMeshPro |
| 输入 | 旧版 Input Manager（本 Demo 不需要按键重绑定） |
| 存档 | Newtonsoft.Json 3.2.2（M7 接入） |
| 像素规格 | PPU 32，参考分辨率 640×360，2×（1280×720 窗口）/ 3×（1920×1080 全屏） |

## 目录

```
Assets/
├─ Settings/            URP 2D 管线资产（模板自带）
└─ _Project/
   ├─ Scenes/Main.unity 仅含 Bootstrap 的空场景，内容运行时代码生成
   ├─ Scripts/Core/     GameBootstrap、PixelArt、FollowCamera、DisplayToggle、HudDebug
   ├─ Scripts/Player/   PlayerController（移动/朝向/闪避）
   ├─ Scripts/Editor/   ProjectSetup、BuildScript、PixelArtImporter
   ├─ Art/              像素素材（10x/16x/34x 武器部件等，M3 导入）
   └─ Data/             ScriptableObject 数据（M3 起）
```

## 构建

命令行（项目根目录执行）：

```powershell
& 'F:\Unity\TAB\6000.3.23f1\Editor\Unity.exe' -batchmode -quit `
  -projectPath 'F:\U Project\Kitbash' `
  -executeMethod Kitbash.EditorTools.BuildScript.BuildWindows `
  -logFile 'F:\U Project\Kitbash\Logs\build.log'
```

产物：`Build/Windows/Kitbash.exe`。

编辑器内也可用菜单 **Kitbash → Build Windows**。

## 操作（M1）

| 按键 | 功能 |
|---|---|
| WASD / 方向键 | 移动 |
| 鼠标 | 朝向（四象限） |
| Shift | 闪避（0.8s 全程无敌，可二连，用尽后 1s 冷却） |
| F11 | 全屏 1920×1080 ↔ 窗口 1280×720 |

## 约定

- 只支持 1280×720 窗口与 1920×1080 全屏两种档位，保证像素完美（整数缩放）。
- UI 语言为简体中文；M1 阶段调试 HUD 用英文占位，M7 接入像素中文字体。
- 缺失美术用 CC0 素材 + 自绘占位补齐（记录在 CREDITS）。
- 数值以策划案为准，Agent 自补的数值统一列在 PROGRESS.md 的“自补数值”表。
