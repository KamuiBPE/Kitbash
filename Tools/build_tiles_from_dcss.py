#!/usr/bin/env python
# -*- coding: utf-8 -*-
"""
build_tiles_from_dcss.py
作用：把 DCSS（Dungeon Crawl Stone Soup，CC0）的 32x32 图块处理成本工程可用的地面/墙体/墙角贴图。

为什么需要这个脚本：
  DCSS 的地牢地砖本身偏暗（rect_gray 平均亮度仅 ~20/255，且集中在 13~53 区间），直接接入会让整张场景
  比 v1.2 明显变暗，而 v1.2 已经按用户反馈做过"场景整体提亮"。
  单纯线性放大又不行：地砖里有一条很亮的勾缝，等比放大会把勾缝拉到近白、对比过强。
  所以这里用仿射映射 out = a*in + b（等价于图像工具里的"色阶"）：抬黑位、压高光，把地面/墙体的
  典型亮度对齐 v1.2 的原位图（地板 #323846 ≈ 56、墙体 #4E5564 ≈ 85），既保留 DCSS 纹理，
  又不让场景亮度回退。

输入：Tools/dcss_source/ 下的原始 DCSS PNG（从 https://github.com/crawl/tiles 取用，CC0）
输出：Assets/_Project/Resources/Art/Tiles/{floor_0..3,wall_0..3,corner}.png

用法：
  python build_tiles_from_dcss.py
"""

import os
import sys

try:
    from PIL import Image
except ImportError:
    sys.exit("需要 Pillow：pip install Pillow")

# 相对脚本自身定位，避免依赖当前工作目录
HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, "dcss_source")
PROJ = os.path.abspath(os.path.join(HERE, ".."))
OUT = os.path.join(PROJ, "Assets", "_Project", "Resources", "Art", "Tiles")

# 主角 4 帧输出目录
PLAYER_OUT = os.path.join(PROJ, "Assets", "_Project", "Resources", "Art", "Player")

# Boss 输出目录
BOSS_OUT = os.path.join(PROJ, "Assets", "_Project", "Resources", "Art", "Boss")

# 每通道的仿射映射系数 (a, b)：out = a*in + b
# 目标：地面典型亮度 ≈56（v1.2 地板 #323846），墙体 ≈82（v1.2 墙体 #4E5564 ≈85），
# 并带一点蓝偏以延续工程原有的蓝灰基调。
FLOOR_MAP = ((1.75, 23.0), (1.78, 25.0), (1.85, 30.0))
WALL_MAP = ((0.95, 22.0), (0.97, 23.0), (1.00, 27.0))


def mean_rgb(im):
    data = im.convert("RGB").tobytes()
    n = len(data) // 3
    return (sum(data[0::3]) / n, sum(data[1::3]) / n, sum(data[2::3]) / n)


def level_map(src_path, channel_map, out_path):
    """按通道做仿射色阶映射，把素材的典型亮度对齐工程既有基调。"""
    im = Image.open(src_path).convert("RGB")
    before = mean_rgb(im)

    data = bytearray(im.tobytes())
    a = [channel_map[c][0] for c in range(3)]
    b = [channel_map[c][1] for c in range(3)]
    for i in range(0, len(data), 3):
        for c in range(3):
            data[i + c] = max(0, min(255, int(round(data[i + c] * a[c] + b[c]))))

    out = Image.frombytes("RGB", im.size, bytes(data)).convert("RGBA")
    out.save(out_path)
    after = mean_rgb(out)
    print(f"  {os.path.basename(out_path):12s} 平均 {tuple(round(v,1) for v in before)} "
          f"-> {tuple(round(v,1) for v in after)}")


def derive_corner(wall_path, out_path):
    """
    派生墙角块：DCSS 用整块墙贴图、没有墙角自动拼接图块，
    所以这里以 wall_2 为底做 1px 外描边 + 朝房间内侧的倒角 + 内侧高光，让房间四角有明确收口。
    """
    im = Image.open(wall_path).convert("RGBA")
    px = im.load()
    w, h = im.size
    for y in range(h):
        for x in range(w):
            r, g, b, a = px[x, y]
            if x < 1 or y < 1 or x > w - 2 or y > h - 2:
                r, g, b = int(r * 0.55), int(g * 0.55), int(b * 0.55)
            elif x > w - 4 or y > h - 4:
                r, g, b = int(r * 0.78), int(g * 0.78), int(b * 0.78)
            elif x == 1 or y == 1:
                r, g, b = min(255, int(r * 1.12)), min(255, int(g * 1.12)), min(255, int(b * 1.12))
            px[x, y] = (r, g, b, a)
    im.save(out_path)
    print(f"  {os.path.basename(out_path):12s} 由 wall_2 派生（描边+倒角）")


def main():
    if not os.path.isdir(SRC):
        sys.exit("找不到 DCSS 原始素材目录：" + SRC)
    os.makedirs(OUT, exist_ok=True)

    print("地面（典型亮度对齐 v1.2 地板 ≈56）：")
    for i in range(4):
        level_map(os.path.join(SRC, f"floor_{i}.png"), FLOOR_MAP,
                  os.path.join(OUT, f"floor_{i}.png"))

    print("墙体（典型亮度对齐 v1.2 墙体 ≈85）：")
    for i in range(4):
        level_map(os.path.join(SRC, f"wall_{i}.png"), WALL_MAP,
                  os.path.join(OUT, f"wall_{i}.png"))

    print("墙角：")
    derive_corner(os.path.join(OUT, "wall_2.png"), os.path.join(OUT, "corner.png"))

    print("主角 4 帧踏步：")
    build_player_frames(os.path.join(SRC, "player.png"), PLAYER_OUT)

    print("Boss：")
    build_boss(os.path.join(SRC, "boss.png"), BOSS_OUT)

    print("完成 ->", OUT)


def build_boss(src_path, out_dir):
    """
    把 32x48 的魔王图块按 2 倍整数放大成 64x96 作为 Boss。

    为什么放大：游戏里 Boss 要明显比小怪大才有压迫感，原图 32x48 在 PPU 32 下只有 1x1.5 单位，
    比现在 2x2 的 Boss 还小。用最近邻整数 2 倍放大到 64x96（渲染为 2x3 单位），
    像素是整块放大，不会糊。
    """
    os.makedirs(out_dir, exist_ok=True)
    im = Image.open(src_path).convert("RGBA")
    big = im.resize((im.width * 2, im.height * 2), Image.NEAREST)
    out = os.path.join(out_dir, "boss.png")
    big.save(out)
    print(f"  {im.size} -> {big.size} -> {out}")


def build_player_frames(src_path, out_dir):
    """
    从单张 32x32 主角贴图生成 4 帧踏步。

    为什么不用整体上下浮动：这张图的墨迹顶到 y=0、底到 y=31，上下位移会裁掉头发或脚。
    改用像素游戏常见的便宜做法——只把下半身（腿）左右错开 1px：
      帧0 = 原图，帧1 = 腿右移 1px，帧2 = 原图，帧3 = 腿左移 1px
    左右留白分别是 5px / 3px，±1px 不会出界。
    """
    os.makedirs(out_dir, exist_ok=True)
    base = Image.open(src_path).convert("RGBA")
    if base.size != (32, 32):
        raise ValueError(f"主角贴图必须是 32x32，实际 {base.size}")

    leg_y = 19                      # 腰部以下算腿
    upper = base.crop((0, 0, 32, leg_y))
    legs_src = base.crop((0, leg_y, 32, 32))

    frames = []
    # (上半身下沉量, 腿部左右偏移)：起伏 + 迈步，两者合起来才看得出在走
    steps = ((0, 0), (1, 1), (0, 0), (1, -1))
    for dy, dx in steps:
        frame = Image.new("RGBA", (32, 32), (0, 0, 0, 0))
        # 上半身整体下移 dy，与腿重叠而不是留缝；头顶本来就在 y=0，下移不会裁掉任何像素
        frame.paste(upper, (0, dy))
        frame.paste(legs_src, (dx, leg_y))
        frames.append(frame)

    for i, f in enumerate(frames):
        f.save(os.path.join(out_dir, f"player_{i}.png"))
    print(f"  已输出 player_0..3.png -> {out_dir}")


if __name__ == "__main__":
    main()
