#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""从 src/GhostOverlay/Assets/Atlas/field-notes.json 生成 docs/地图核对.md。

用法（仓库根目录）：
    python tools/generate_map_notes_doc.py
    python tools/generate_map_notes_doc.py --output docs/地图核对.md

唯一事实源是 src/GhostOverlay/Assets/Atlas/field-notes.json；不要手改生成结果。
只依赖 Python 3 标准库。
"""
from __future__ import annotations

import argparse
import json
import sys
from collections import Counter
from pathlib import Path
from urllib.parse import urlparse

ROOT = Path(__file__).resolve().parent.parent
DEFAULT_NOTES = ROOT / "src" / "GhostOverlay" / "Assets" / "Atlas" / "field-notes.json"
DEFAULT_MAPS = ROOT / "src" / "GhostOverlay" / "Data" / "maps.json"
DEFAULT_ATLAS = ROOT / "src" / "GhostOverlay" / "Assets" / "Atlas" / "atlas.json"
DEFAULT_OUTPUT = ROOT / "docs" / "地图核对.md"

DOMAIN_LABELS = {
    "phasmophobia.wattle.wiki": "Wattle Wiki",
    "www.douyin.com": "抖音",
    "douyin.com": "抖音",
    "dotesports.com": "dotesports",
    "www.youtube.com": "YouTube",
    "youtube.com": "YouTube",
    "www.destructoid.com": "destructoid",
    "destructoid.com": "destructoid",
}


def load_json(path: Path):
    with path.open("r", encoding="utf-8") as fh:
        return json.load(fh)


def cell(text) -> str:
    """让任意文本安全落入 GFM 表格单元格。"""
    s = "" if text is None else str(text)
    s = s.replace("\r\n", "\n").replace("\r", "\n")
    s = s.replace("|", "\\|")
    s = s.replace("\n", "<br>")
    return s


def floor_label(atlas: dict, map_key: str, floor_id: str, image_rel: str) -> str:
    """优先用 Atlas 中的中文楼层名；匹配不到时回退 floorId。"""
    wanted = "Assets/Atlas/" + image_rel.replace("\\", "/")
    for m in atlas.get("maps", []):
        if m.get("key") != map_key:
            continue
        candidates = list(m.get("floors", []))
        for layout in m.get("alternateLayouts", []) or []:
            candidates.extend(layout.get("floors", []) or [])
        for f in candidates:
            if f.get("id") != floor_id:
                continue
            f_img = "Assets/Atlas/" + str(f.get("image", "")).replace("\\", "/")
            if f_img.lower() == wanted.lower() or not f.get("image"):
                label = f.get("label") or floor_id
                return f"{label}（{floor_id}）" if floor_id not in str(label) else str(label)
    return floor_id


def build(notes_path: Path, maps_path: Path, atlas_path: Path) -> tuple[str, dict]:
    notes = load_json(notes_path)
    maps_doc = load_json(maps_path)
    atlas = load_json(atlas_path)
    map_names = {m.get("id"): m.get("nameZh") or m.get("id") for m in maps_doc.get("maps", [])}

    if not isinstance(notes, list):
        raise SystemExit("field-notes.json 必须是 JSON 数组")

    glyph_counts = Counter(str(n.get("glyph", "")) for n in notes)
    status_counts = Counter(str(n.get("status", "")) for n in notes)
    verified_false = sum(1 for n in notes if n.get("gameVerified") is False)
    checked = sorted({str(n.get("checkedThrough")) for n in notes if n.get("checkedThrough")})
    key_notes = [n for n in notes if n.get("glyph") == "钥"]
    pending_notes = [n for n in notes if n.get("glyph") != "钥"]
    pending_status = Counter(str(n.get("status", "")) for n in pending_notes)
    map_keys = sorted({str(n.get("mapKey", "")) for n in notes})

    domains = Counter()
    all_urls = []
    for n in notes:
        for url in n.get("sources", []) or []:
            all_urls.append(url)
            host = urlparse(url).netloc.lower()
            domains[DOMAIN_LABELS.get(host, host)] += 1

    lines: list[str] = []
    lines.append("<!-- 本文件由 tools/generate_map_notes_doc.py 从 src/GhostOverlay/Assets/Atlas/field-notes.json 自动生成，请勿手改。 -->")
    lines.append(f"# V1.2.3 地图笔记核对表（{len(notes)} 条）")
    lines.append("")
    lines.append("> **自动生成，请勿手改。** 唯一事实源：`src/GhostOverlay/Assets/Atlas/field-notes.json`；生成命令：`python tools/generate_map_notes_doc.py`。")
    lines.append("> 修改笔记后请重跑脚本覆盖本文件；本表字段（地图、楼层、类别、标题、说明、状态、checkedThrough、坐标、图层、底图 SHA-256、来源链接）全部来自 JSON 与 Atlas 元数据。")
    lines.append("> 旧 26 条“钥 / 躲 / 藏 / 险”（含柳树街画室、楼梯下方等）已废弃，不属于当前数据；详见 `docs/先读我.md`。")
    lines.append("")
    lines.append("## 一、计数摘要")
    lines.append("")
    lines.append("| 指标 | 数值 | 说明 |")
    lines.append("| --- | --- | --- |")
    lines.append(f"| 笔记总数 | {len(notes)} | 当前唯一一套数据集 |")
    lines.append(f"| 钥（钥匙/关键点位提示） | {glyph_counts.get('钥', 0)} | 无 `status`/`checkedThrough` 字段；功能/搜索区提示，`gameVerified=false` |")
    lines.append(
        f"| A–D 待验证（社区视频线索） | {sum(glyph_counts.get(g, 0) for g in ('A', 'B', 'C', 'D'))} | "
        f"A {glyph_counts.get('A', 0)} / B {glyph_counts.get('B', 0)} / C {glyph_counts.get('C', 0)} / D {glyph_counts.get('D', 0)}；"
        f"`status` = {', '.join(f'{k or '空'}({v})' for k, v in sorted(pending_status.items()))} |"
    )
    lines.append(f"| 覆盖地图 | {len(map_keys)} 个 mapKey | " + "、".join(f"`{k}`" for k in map_keys) + " |")
    lines.append(f"| `gameVerified=false` | {verified_false} / {len(notes)} | 全部为示意图坐标/线索，未实机复核，不得标为实机确认 |")
    lines.append(f"| `checkedThrough` | {', '.join(checked) if checked else '—'} | 仅 15 条 A–D 待验证笔记携带；表示核验参考至该游戏版本 |")
    lines.append(f"| 笔记来源 URL | {len(all_urls)} 条引用（按条计） | " + "、".join(f"{k} {v}" for k, v in sorted(domains.items())) + " |")
    lines.append("")
    lines.append("**版本双基线**：数据库与 Atlas 目标游戏版本 **0.21.0.1**（数据库版本 1.1.0）；地图笔记 `checkedThrough` 为 **0.21.1.0**（仅表示社区线索核验参考版本，15 条仍为 `status=待验证`、`gameVerified=false`，不代表官方确认或实机通过）。")
    lines.append("")
    lines.append("**验收口径**：A–D 笔记在界面中以“【A·待验证】/【B·待验证】/【C·待验证】/【D·待验证】”展示，`钥` 显示“【钥】”；笔记不计入 7 件诅咒物品计数；15 条 A–D 可能因 0.21.1.0 热修失效（部分备注已注明“评论有已修反馈”“作者反馈雾影仍能击杀”等），必须实机复核。")
    lines.append("")
    lines.append(f"## 二、逐条核对（{len(notes)} 条）")
    lines.append("")
    lines.append("| # | 地图 | 楼层 | 类别 | 标题 | 说明 | 状态 | checkedThrough | 坐标 (x, y) | 图层（image） | 底图 SHA-256 | 来源链接 |")
    lines.append("| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |")
    for i, n in enumerate(notes, 1):
        map_key = str(n.get("mapKey", ""))
        map_name = map_names.get(map_key, map_key)
        floor_id = str(n.get("floorId", ""))
        image_rel = str(n.get("image", ""))
        label = floor_label(atlas, map_key, floor_id, image_rel)
        glyph = str(n.get("glyph", ""))
        status = n.get("status")
        if status is None:
            status_text = "—（钥/功能提示，无 status）"
        else:
            status_text = str(status)
        checked_text = str(n.get("checkedThrough")) if n.get("checkedThrough") else "—"
        x = n.get("x")
        y = n.get("y")
        coord = f"{x}, {y}"
        sources = n.get("sources", []) or []
        links = " ".join(f"[来源{j}]({u})" for j, u in enumerate(sources, 1))
        lines.append(
            "| "
            + " | ".join(
                [
                    str(i),
                    cell(f"{map_name}（`{map_key}`）"),
                    cell(label),
                    cell(glyph),
                    cell(n.get("title", "")),
                    cell(n.get("detail", "")),
                    cell(status_text),
                    cell(checked_text),
                    cell(coord),
                    cell(f"`{image_rel}`"),
                    cell(f"`{n.get('sha256', '')}`"),
                    cell(links) if links else "—",
                ]
            )
            + " |"
        )
    lines.append("")
    lines.append("## 三、字段与维护说明")
    lines.append("")
    lines.append("- 字段：`mapKey`、`image`（相对 `Assets/Atlas/`，运行时与 `floor.Image` 及 `sha256` 匹配）、`floorId`、`sha256`（对应底图 SHA-256）、`glyph`、`title`、`detail`、`x`/`y`（0–1 归一化坐标）、`accuracy`（全部为“区域示意”）、`gameVerified`、`sources`；A–D 另带 `status`、`episode`、`timestamp`、`checkedThrough`。")
    lines.append("- 嵌入方式：`src/GhostOverlay/Assets/Atlas/field-notes.json` 在 `src/GhostOverlay/GhostOverlay.csproj` 以 `<EmbeddedResource Include=\"Assets\\Atlas\\field-notes.json\" LogicalName=\"GhostOverlay.FieldNotes.json\" />` 编译进 `GhostOverlay.dll`，不单独复制到运行包。")
    lines.append("- 维护流程：先改 `src/GhostOverlay/Assets/Atlas/field-notes.json`（同步 `tests/GhostOverlay.SmokeTests/Program.cs` 中 22 条 / 7 钥 / 15 条 A–D 断言与 `docs/DATA_SCHEMA.md`），再运行 `python tools/generate_map_notes_doc.py` 覆盖本文件；禁止只改本表。")
    lines.append("- 已知验证边界：15 条 A–D 来源为抖音视频（集数与时间点见“说明”列括注），均 `status=待验证`、`checkedThrough=0.21.1.0`、`gameVerified=false`；7 条钥来源为 Wattle Wiki / dotesports / YouTube / destructoid，同样未实机验证。")
    lines.append("")
    text = "\n".join(lines)
    stats = {
        "total": len(notes),
        "glyph": dict(glyph_counts),
        "status": dict(status_counts),
        "domains": dict(domains),
        "urls": len(all_urls),
        "map_keys": len(map_keys),
    }
    return text, stats


def main(argv: list[str]) -> int:
    parser = argparse.ArgumentParser(description="Generate docs/地图核对.md from src/GhostOverlay/Assets/Atlas/field-notes.json")
    parser.add_argument("--notes", type=Path, default=DEFAULT_NOTES)
    parser.add_argument("--maps", type=Path, default=DEFAULT_MAPS)
    parser.add_argument("--atlas", type=Path, default=DEFAULT_ATLAS)
    parser.add_argument("--output", type=Path, default=DEFAULT_OUTPUT)
    args = parser.parse_args(argv)

    text, stats = build(args.notes, args.maps, args.atlas)
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(text + "\n", encoding="utf-8", newline="\n")

    # 写入后回读校验数据行数，避免静默写出坏表。
    data_rows = [
        ln for ln in args.output.read_text(encoding="utf-8").splitlines()
        if ln.startswith("| ") and ln.split("|")[1].strip().isdigit()
    ]
    if len(data_rows) != stats["total"]:
        raise SystemExit(f"生成校验失败：数据行 {len(data_rows)} != 笔记数 {stats['total']}")

    print(f"generated: {args.output}")
    print(f"notes: {stats['total']}  glyph: {stats['glyph']}  urls: {stats['urls']}  mapKeys: {stats['map_keys']}")
    print(f"rows: {len(data_rows)}")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
