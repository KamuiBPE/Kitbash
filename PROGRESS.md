# 进度记录（PROGRESS）

> 每个工作段结束时更新；下一段开工先读这个文件即可恢复上下文。

## 当前状态

- **日期**：2026-12-11
- **里程碑**：M0 环境自检 ✅ / M1 骨架 ✅（已构建并自动化验证）
- **构建**：`Build/Windows/Kitbash.exe`（Unity 6000.3.23f1，Windows x64）

## 已确定的技术决策

| 项 | 决定 |
|---|---|
| 引擎 | Unity 6.3 LTS（6000.3.23f1） |
| 渲染 | URP 17.3.0 + 2D Renderer + Pixel Perfect Camera（PPU 32，640×360 参考） |
| 输入 | 旧版 Input Manager（策划案不需要重绑定） |
| 分辨率 | 1280×720 窗口 / 1920×1080 全屏，F11 切换，禁止任意分辨率 |
| 语言 | 简体中文 UI（M7 接入像素字体） |
| 交付 | Windows x64 zip（WebGL 待定） |
| 范围 | 先 M1–M4 跑通核心循环，再扩 M5–M8 |
| 美术缺口 | CC0 素材 + 自绘占位；Boss 用开源模板并写 CREDITS |

## 已完成

- 工程创建于 `F:\U Project\Kitbash`（Unity CLI createProject）
- 复制模板 URP 2D 资产（`Assets/Settings`：UniversalRP、Renderer2D、GlobalSettings、VolumeProfile）
- `Packages/manifest.json` 锁定 6.3 兼容版本（URP 17.3.0 / ugui 2.0.0 / Newtonsoft 3.2.2 / Test Framework 1.6.0）
- 运行时代码：GameBootstrap、PixelArt、FollowCamera、DisplayToggle、HudDebug、ScreenshotHotkey、AutoTestRunner、PlayerController
- 编辑器工具：ProjectSetup（PlayerSettings/URP/场景）、BuildScript（batchmode 构建）、PixelArtImporter（像素导入设置）
- 武器部件图集已按 10/16/34 三档切成单图，暂存于 `C:\Users\石川啄木\AppData\Local\Temp\kb_sliced`（M3 导入 Assets/Art）
- 首次构建成功；`-autotest` 无人值守冒烟：4 张截图 + 位移断言

## M0 / M1 验证结果

| 项 | 结果 |
|---|---|
| 双击 exe | ✅ 1920×1080 全屏启动，D3D12 / RTX 3060 |
| 像素完美 | ✅ 1920×1080 下 3×3 像素块均匀率 99.84%，非均匀块全部落在 HUD 文字区域（IMGUI 未缩放，M7 换正式 UI） |
| 移动 | ✅ 自动化 2 秒位移 deltaX = 12.17 单位 |
| 四向朝向 | ✅ 瞄准右上显示背面、瞄向左下显示正面（截图 02/04 对比） |
| 闪避 | ✅ 次数 2→1，HUD INV=YES，持续 0.8s |
| 相机跟随 | ✅ LateUpdate 吸附 1/32 单位，滚动无半像素抖动 |

## 待办（按顺序）

1. **M2 地图**：RoomGraph 生成 + 3.5 全部约束校验 + Tilemap 房间/通道 + 小地图/大地图 + 接近揭示
2. **M3 武器与背包**：四段装配 + 三尺寸贴图 + 词条数值 + 宝石槽/宝石 + 拖拽交互
3. **M4 战斗**：三套武器 12 招式 + 受击/无敌/吸血/技力/回血 + 蓄力条
4. 之后 M5–M8

## 已知问题 / 技术债

- HUD 仍是 IMGUI 调试文字（1× 渲染，破坏 3× 像素栅格），M7 换 TMP + 像素中文字体。
- `PixelPerfectCamera.upscaleRT/pixelSnapping` 在 URP 17 已标记过时（改用 gridSnapping），当前仍可用，M7 前统一清理。
- F11 全屏/窗口切换尚未做自动化验证（实现简单，待你手动确认一次）。
- 玩家占位图是程序生成的 16×16 小人，M3 换正式角色素材。

## 自补数值（doc 未规定、Agent 补全）

| 项 | 值 | 说明 |
|---|---|---|
| 玩家移动速度 | 3.5 单位/秒 | 待手感测试后调整 |
| 闪避速度 | 9 单位/秒 | 与 0.8s 时长配合约 7.2 单位位移 |
| 玩家碰撞半径 | 0.18 单位 | 16px 贴图的一半略小，便于穿行 |
| 测试场地 | 48×27 砖块 | M2 会被房间系统替换 |
| 相机吸附栅格 | 1/32 单位 | 等于 1 个游戏像素 |
