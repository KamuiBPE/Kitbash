#!/usr/bin/env python
# -*- coding: utf-8 -*-
"""
import_tmp_essentials.py
作用：把 TMP 的 "Essential Resources" 解开进 Assets/，避免依赖 AssetDatabase.ImportPackage。

为什么要自己解包：
  TMP 的 Essential Resources（TMP Settings、默认字体、着色器等）是随 com.unity.ugui 包分发的 .unitypackage。
  正常做法是编辑器菜单 Window > TextMeshPro > Import TMP Essential Resources，
  但 `AssetDatabase.ImportPackage(..., interactive:false)` 在 batchmode 下不落盘（实测无异常但文件没写出来），
  CI/无头环境就补不齐。.unitypackage 本身是 gzip 压缩的 tar，
  每个资产一个以 GUID 命名的目录，内含 pathname / asset / asset.meta，直接解包最确定。

用法：
  python import_tmp_essentials.py [--force]

解出来的文件带原始 .meta（GUID 不变），所以不会打断已有引用。
"""

import argparse
import io
import os
import sys
import tarfile

HERE = os.path.dirname(os.path.abspath(__file__))
PROJ = os.path.abspath(os.path.join(HERE, ".."))
ASSETS = os.path.join(PROJ, "Assets")

# 解包完成的标志：TMP Settings 落到 Assets/TextMesh Pro/Resources/
MARKER = os.path.join(ASSETS, "TextMesh Pro", "Resources", "TMP Settings.asset")


def find_unitypackage():
    """在 Library/PackageCache 里找 com.unity.ugui 的 TMP Essential Resources。"""
    cache = os.path.join(PROJ, "Library", "PackageCache")
    if not os.path.isdir(cache):
        sys.exit("找不到 Library/PackageCache，先用 Unity 打开一次工程")

    candidates = []
    for name in os.listdir(cache):
        if not name.startswith("com.unity.ugui@"):
            continue
        p = os.path.join(cache, name, "Package Resources", "TMP Essential Resources.unitypackage")
        if os.path.isfile(p):
            candidates.append(p)

    if not candidates:
        sys.exit("在 PackageCache 里没找到 com.unity.ugui 的 TMP Essential Resources.unitypackage")
    return sorted(candidates)[-1]


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--force", action="store_true", help="即使已导入过也重新解包")
    args = ap.parse_args()

    if os.path.exists(MARKER) and not args.force:
        print("TMP Essential Resources 已存在，跳过：", MARKER)
        return

    pkg = find_unitypackage()
    print("解包：", pkg)

    written = 0
    skipped = 0

    # .unitypackage 是 gzip tar，条目形如 <guid>/pathname、<guid>/asset、<guid>/asset.meta
    with tarfile.open(pkg, "r:gz") as tar:
        bundles = {}
        for member in tar.getmembers():
            if not member.isfile():
                continue
            # 条目形如 "./<guid>/pathname"（带 ./ 前缀），取最后两段
            name = member.name.lstrip("./")
            parts = name.split("/")
            if len(parts) != 2:
                continue
            guid, kind = parts
            if kind not in ("pathname", "asset", "asset.meta"):
                continue
            raw = tar.extractfile(member).read()
            bundles.setdefault(guid, {})[kind] = raw

        for guid, files in bundles.items():
            if "pathname" not in files:
                continue
            rel = files["pathname"].decode("utf-8").strip()
            if not rel:
                continue
            # 只解 Assets/ 下的东西，包外的一律忽略
            if not rel.startswith("Assets/"):
                continue

            dest = os.path.join(PROJ, rel.replace("/", os.sep))
            meta = files.get("asset.meta", b"")

            # 目录条目在 unitypackage 里也带一个空壳 asset，靠 meta 里的 folderAsset 标记区分
            is_folder = b"folderAsset: yes" in meta or "asset" not in files

            if is_folder:
                os.makedirs(dest, exist_ok=True)
                if meta and not os.path.exists(dest + ".meta"):
                    with open(dest + ".meta", "wb") as f:
                        f.write(meta)
                continue

            os.makedirs(os.path.dirname(dest), exist_ok=True)

            if not args.force and os.path.exists(dest):
                skipped += 1
                continue

            with open(dest, "wb") as f:
                f.write(files["asset"])

            if meta:
                with open(dest + ".meta", "wb") as f:
                    f.write(meta)
            written += 1

    print(f"完成：写入 {written} 个文件，跳过已存在 {skipped} 个")
    if not os.path.exists(MARKER):
        print("警告：解包后仍未见 TMP Settings.asset，请检查 unitypackage 版本", file=sys.stderr)


if __name__ == "__main__":
    main()
