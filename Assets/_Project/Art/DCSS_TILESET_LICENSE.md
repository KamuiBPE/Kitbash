# 第三方像素素材说明（Dungeon Crawl Stone Soup Tiles）

## 来源

- 素材集：Dungeon Crawl Stone Soup (DCSS) graphical tiles
- 仓库：https://github.com/crawl/tiles （本工程取用 `releases/Nov-2015/` 快照）
- 上游项目：https://github.com/crawl/crawl ｜ http://crawl.develz.org/

## 许可

**CC0 1.0 Universal（公共领域贡献）** —— https://creativecommons.org/publicdomain/zero/1.0/

该仓库 README 说明：参与绘制这些图块的作者已签署放弃版权，将图块回馈至 CC Zero 类似"公有领域"，
仓库目的即把这些图块打包供其他项目直接复用。作者名单见上游 `ARTISTS.md`。
上游另有一份 `TILES_UNDER_UNKNOWN_LICENSE.md` 列出许可不明、不可复用的图块；**本工程选用的图块均不在该名单内**。

CC0 不要求署名，此文件仅作出处记录与合规追溯用。

## 本工程取用的图块

| 工程内文件 | 上游路径 | 用途 |
|---|---|---|
| `Resources/Art/Tiles/floor_0..3.png` | `dgnn/floor/rect_gray0..3.png` | 房间/通道地面（4 变体） |
| `Resources/Art/Tiles/wall_0..3.png` | `dgnn/wall/brick_gray0..3.png` | 房间/通道墙体（4 变体） |
| `Resources/Art/Tiles/corner.png` | **派生自** `dgnn/wall/brick_gray2.png` | 房间四角墙角块 |
| `Resources/Art/Enemies/enemy_0.png` | `mon/hobgoblin.png` | 小怪 0 · 近战 |
| `Resources/Art/Enemies/enemy_1.png` | `mon/orc_knight.png` | 小怪 1 · 持盾 |
| `Resources/Art/Enemies/enemy_2.png` | `mon/gnoll_sergeant.png` | 小怪 2 · 投弹 |
| `Resources/Art/Enemies/enemy_3.png` | `mon/deep_elf_master_archer.png` | 小怪 3 · 弓箭 |
| `Resources/Art/Player/player_0..3.png` | **派生自** `mon/human.png` | 主角 4 帧踏步 |
| `Resources/Art/Boss/boss.png` | **派生自** `mon/unique/cerebov.png` | Boss（2× 整数放大） |

## 对原素材的改动

所有图块保持 32×32 原始像素尺寸，未做缩放、重绘或改形状。改动只有两类，均由 `Tools/build_tiles_from_dcss.py` 生成（可重复执行）：

1. **色阶映射（地面/墙体）**
   DCSS 地砖本身偏暗（`rect_gray` 平均亮度仅 ~20/255），直接接入会让整张场景比 v1.2 明显变暗，
   而 v1.2 已按用户反馈做过"场景整体提亮"。单纯线性放大会把砖缝高光拉到近白、对比过强，
   因此用仿射映射 `out = a*in + b` 抬黑位、压高光，把典型亮度对齐 v1.2 的原位图：
   - 地面 → 平均亮度 ≈53–60（v1.2 地板 `#323846` ≈56）
   - 墙体 → 平均亮度 ≈80–92（v1.2 墙体 `#4E5564` ≈85）
   带一点蓝偏以延续工程原有的蓝灰基调。

2. **墙角派生图 `corner.png`**
   DCSS 采用整块墙贴图、没有墙角自动拼接图块，故以 `wall_2` 为底做 1px 外描边压暗 +
   朝向房间内侧的倒角 + 内侧高光，用于房间四角。

3. **主角 4 帧踏步 `player_0..3.png`（派生自 `mon/human.png`）**
   DCSS 只提供单帧角色，游戏需要 4 帧行走。原图墨迹顶到 y=0、底到 y=31，整体上下浮动会裁掉头发或脚，
   因此改用"上半身下沉 1px + 腿部左右错开 1px"合成 4 帧（0/2 站立，1/3 踏步，两者交替），
   不做重绘。左右留白分别为 5px / 3px，±1px 不会出界。

4. **Boss `boss.png`（派生自 `mon/unique/cerebov.png`）**
   原图 32×48，在 PPU 32 下只有 1×1.5 单位，比原来 2×2 的 Boss 还小。
   用最近邻 2 倍整数放大到 64×96（渲染为 2×3 单位），像素整块放大不会糊，也没有重绘。

原始未处理的 DCSS 图块保留在 `Tools/dcss_source/`（仓库内，不在 Unity 资源目录），便于追溯与重新生成。
导入设置（PPU 32、Point 过滤、无压缩、无 mipmap、FullRect）由 `Scripts/Editor/PixelArtImporter.cs` 统一施加。

## 额外素材：地面裂痕（OpenGameArt，CC0）

| 工程内文件 | 上游 | 用途 |
|---|---|---|
| `Resources/Art/FX/crack_0.png` | OpenGameArt《64x Textures an Overlays》的 `crackover.png`，作者 **FacadeGaikan** | 巨斧重击 / E 技能的落地裂痕（原图方向） |
| `Resources/Art/FX/crack_1.png` | 同上（水平镜像） | 裂痕变体，避免同一处叠图重复感太强 |

- 来源页：https://lpc.opengameart.org/node/31077 （Liberated Pixel Cup / OpenGameArt）
- 许可：**CC0 1.0**（页面标注 CC0，作者同意后续版本沿用）
- 改动：原图 64×64 是「黑线 + 256 级 alpha」的软边叠加图，直接用在硬边像素风里会发糊。
  处理为：alpha ≥ 96 的像素压成实色 `#0A0B0F`（alpha 240），并在裂缝右下侧补 1px 高光边 `#4A505F`，
  得到硬边像素裂痕。尺寸仍是 64×64（PPU 32 → 2 世界单位），运行时由 `CombatVisuals.Crack` 沿攻击方向叠 5 块、随机旋转缩放。
- `crack_1.png` 为 `crack_0.png` 的水平镜像，不涉及额外上游文件。

## 仍未使用外部素材的部分

以下仍是 `Scripts/Core/PixelArt.cs` 程序化生成的占位美术，不在本次替换范围：

传送门、宝箱、篝火、商人/基座、宝石、锁、武器图标、挥砍/弹幕等特效。
