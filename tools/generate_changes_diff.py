#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""从 V1.2.2 归档基线生成到当前工作树的可 git apply unified diff。

用法（仓库根目录）：
    python tools/generate_changes_diff.py
        # 默认只写到 %TEMP%\\GhostOverlay-v1.2.3-changes.diff，不动仓库文件
    python tools/generate_changes_diff.py --output docs/changes.diff
        # 仅由 lead 在代码/文档冻结后执行，覆盖正式补丁

基线：archive/GhostOverlay-v1.2.2（V1.2.2 源码归档；其内的旧 ZIP、Archive/、
CLEANUP_REPORT.md 属于发布/清理产物，不进入源码补丁视图）。
目标：当前工作树（E:\\GhostOverlay）按同一排除规则取“源码视图”。

补丁不包含：.git、archive/、docs/audit/（路径段 audit）、release/、bin/、obj/、samples/、.vs/、
        任意层级的 Archive/、*.zip、CLEANUP_REPORT.md、docs/changes.diff、
        portable-settings.json、*.tmp/*.log/*.user/*.suo。
补丁包含：src/（源码、Data、Assets）、tests、scripts、tools、docs（除 changes.diff/audit）、
        .github/workflows、README/CHANGELOG/LICENSE 等全部
        1.2.3 新增或修改的文本内容。

流程：临时目录建临时 git 仓库 -> 提交基线视图 -> 替换为目标视图 ->
git diff --cached --binary --find-renames=50% 生成补丁（目录整理产生的重命名不重复写入二进制内容）-> 在另一份基线视图上
git apply --check、git apply，并逐文件 SHA-256 对比应用结果与目标视图。
只依赖 Python 3 标准库与 git。
"""
from __future__ import annotations

import argparse
import hashlib
import os
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
DEFAULT_BASELINE = ROOT / "archive" / "GhostOverlay-v1.2.2"
DEFAULT_TARGET = ROOT
DEFAULT_OUTPUT = Path(tempfile.gettempdir()) / "GhostOverlay-v1.2.3-changes.diff"

# 目录按“路径段名”小写比较，任意层级生效（如 tests/.../bin 也不会进入补丁）。
EXCLUDED_DIRS = {
    ".git", ".vs", ".idea", "node_modules",
    "archive", "audit", "release", "bin", "obj", "samples",
}
# 文件按相对路径小写或文件名/后缀比较。
EXCLUDED_FILES = {
    "docs/changes.diff",
    "cleanup_report.md",
    "portable-settings.json",
}
EXCLUDED_SUFFIXES = {".zip", ".tmp", ".log", ".user", ".suo"}


def is_excluded(rel: Path) -> bool:
    parts = [p.lower() for p in rel.parts]
    if any(p in EXCLUDED_DIRS for p in parts[:-1]):
        return True
    name = parts[-1]
    if any(p in EXCLUDED_DIRS for p in parts):
        return True
    key = "/".join(parts)
    if key in EXCLUDED_FILES or name in EXCLUDED_FILES:
        return True
    if any(name.endswith(s) for s in EXCLUDED_SUFFIXES):
        return True
    return False


def iter_files(root: Path) -> list[tuple[Path, Path]]:
    """返回 (相对路径, 绝对路径) 的补丁视图文件清单。"""
    out: list[tuple[Path, Path]] = []
    for dirpath, dirnames, filenames in os.walk(root):
        dp = Path(dirpath)
        rel_dir = dp.relative_to(root) if dp != root else Path(".")
        kept: list[str] = []
        for d in sorted(dirnames):
            rel_d = rel_dir / d if str(rel_dir) != "." else Path(d)
            if is_excluded(rel_d):
                continue
            kept.append(d)
        dirnames[:] = kept
        for fn in sorted(filenames):
            rel = rel_dir / fn if str(rel_dir) != "." else Path(fn)
            if is_excluded(rel):
                continue
            out.append((rel, dp / fn))
    return out


def copy_view(src: Path, dst: Path) -> dict[str, str]:
    """复制补丁视图并返回 相对路径(posix) -> sha256。"""
    if dst.exists():
        # 保留临时仓库的 .git（对象文件在 Windows 上可能是只读的，不能整目录删除）；
        # 其余内容全部清空，保证 base/target 两个视图互不残留。
        for entry in dst.iterdir():
            if entry.name == ".git":
                continue
            if entry.is_dir() and not entry.is_symlink():
                shutil.rmtree(entry)
            else:
                entry.unlink()
    dst.mkdir(parents=True, exist_ok=True)
    hashes: dict[str, str] = {}
    for rel, path in iter_files(src):
        out = dst / rel
        out.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(path, out)
        hashes[rel.as_posix()] = sha256_file(out)
    return hashes


def sha256_file(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as fh:
        for chunk in iter(lambda: fh.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def git(repo: Path, *args: str, check: bool = True) -> subprocess.CompletedProcess:
    cmd = [
        "git", "-C", str(repo),
        "-c", "core.quotepath=false",
        "-c", "core.autocrlf=false",
        "-c", "core.safecrlf=false",
        *args,
    ]
    env = dict(os.environ)
    env["GIT_PAGER"] = "cat"
    env["GIT_TERMINAL_PROMPT"] = "0"
    proc = subprocess.run(cmd, capture_output=True, env=env)
    if check and proc.returncode != 0:
        raise RuntimeError(
            f"git {' '.join(args)} 失败 (exit {proc.returncode}):\n"
            + proc.stderr.decode("utf-8", "replace")
        )
    return proc


def clean_repo(repo: Path) -> None:
    for entry in repo.iterdir():
        if entry.name == ".git":
            continue
        if entry.is_dir() and not entry.is_symlink():
            shutil.rmtree(entry)
        else:
            entry.unlink()


def hash_tree(root: Path) -> dict[str, str]:
    out: dict[str, str] = {}
    for dirpath, dirnames, filenames in os.walk(root):
        if ".git" in dirnames:
            dirnames.remove(".git")
        dp = Path(dirpath)
        for fn in filenames:
            p = dp / fn
            out[p.relative_to(root).as_posix()] = sha256_file(p)
    return out


def diff_stat(diff_bytes: bytes) -> list[str]:
    names: list[str] = []
    for line in diff_bytes.decode("utf-8", "replace").splitlines():
        if line.startswith("diff --git "):
            # diff --git a/<path> b/<path>
            parts = line.split(" b/", 1)
            if len(parts) == 2:
                names.append(parts[1])
    return names


def main(argv: list[str]) -> int:
    parser = argparse.ArgumentParser(
        description="生成 V1.2.2 -> 当前工作树 可 git apply 的 unified diff（默认写临时文件）"
    )
    parser.add_argument("--baseline", type=Path, default=DEFAULT_BASELINE,
                        help="V1.2.2 归档基线目录（默认 archive/GhostOverlay-v1.2.2）")
    parser.add_argument("--target", type=Path, default=DEFAULT_TARGET,
                        help="目标工作树根（默认仓库根）")
    parser.add_argument("--output", type=Path, default=DEFAULT_OUTPUT,
                        help="输出补丁路径（默认 %%TEMP%%\\GhostOverlay-v1.2.3-changes.diff）")
    parser.add_argument("--keep-temp", action="store_true", help="保留临时目录便于排查")
    args = parser.parse_args(argv)

    baseline = args.baseline.resolve()
    target = args.target.resolve()
    output = args.output.resolve()
    if not baseline.is_dir():
        raise SystemExit(f"基线目录不存在：{baseline}")
    if not target.is_dir():
        raise SystemExit(f"目标目录不存在：{target}")
    if not shutil.which("git"):
        raise SystemExit("未找到 git，可执行文件必须在 PATH 中")

    tmp = Path(tempfile.mkdtemp(prefix="go-changes-diff-"))
    repo = tmp / "repo"
    verify = tmp / "verify"
    try:
        # 1) 临时 git 仓库：提交基线视图
        repo.mkdir(parents=True, exist_ok=True)
        baseline_hashes = copy_view(baseline, repo)
        git(repo, "init", "-q")
        git(repo, "config", "user.name", "GhostOverlay Diff Generator")
        git(repo, "config", "user.email", "diff-generator@localhost")
        git(repo, "add", "-A")
        git(repo, "commit", "-q", "-m", "baseline V1.2.2 (source view)")

        # 2) 清空工作区后复制目标视图
        clean_repo(repo)
        target_hashes = copy_view(target, repo)
        git(repo, "add", "-A")

        # 3) 生成 unified diff（含新增/修改/删除；识别目录整理产生的重命名，避免把
        #    50 张底图等未改内容以二进制形式重复写入补丁）
        proc = git(
            repo, "diff", "--cached", "--binary", "--find-renames=50%",
            "--full-index", "--no-ext-diff", "-U3",
        )
        diff_bytes = proc.stdout
        output.parent.mkdir(parents=True, exist_ok=True)
        output.write_bytes(diff_bytes)

        changed = set(diff_stat(diff_bytes))
        added = sorted(k for k in changed if k in target_hashes and k not in baseline_hashes)
        deleted = sorted(k for k in changed if k in baseline_hashes and k not in target_hashes)
        modified = sorted(
            k for k in changed
            if k in target_hashes and k in baseline_hashes
            and target_hashes[k] != baseline_hashes[k]
        )

        # 4) 独立验证：在另一份基线视图上 apply，并比对逐文件哈希
        copy_view(baseline, verify)
        apply_env = dict(os.environ)
        apply_env["GIT_PAGER"] = "cat"
        check = subprocess.run(
            ["git", "apply", "--check", "--whitespace=nowarn", str(output)],
            cwd=verify, capture_output=True, env=apply_env,
        )
        if check.returncode != 0:
            raise RuntimeError(
                "git apply --check 失败：\n" + check.stderr.decode("utf-8", "replace")
            )
        apply_proc = subprocess.run(
            ["git", "apply", "--whitespace=nowarn", str(output)],
            cwd=verify, capture_output=True, env=apply_env,
        )
        if apply_proc.returncode != 0:
            raise RuntimeError(
                "git apply 失败：\n" + apply_proc.stderr.decode("utf-8", "replace")
            )
        applied_hashes = hash_tree(verify)
        if applied_hashes != target_hashes:
            only_applied = sorted(set(applied_hashes) - set(target_hashes))
            only_target = sorted(set(target_hashes) - set(applied_hashes))
            diff_files = sorted(
                k for k in set(applied_hashes) & set(target_hashes)
                if applied_hashes[k] != target_hashes[k]
            )
            raise RuntimeError(
                "应用补丁后的文件树与目标视图不一致：\n"
                f"  仅应用结果有: {only_applied}\n"
                f"  仅目标有: {only_target}\n"
                f"  内容不同: {diff_files}"
            )

        print(f"baseline: {baseline}")
        print(f"target  : {target}")
        print(f"output  : {output}")
        print(f"bytes   : {len(diff_bytes)}  lines: {len(diff_bytes.splitlines())}")
        print(f"files   : {len(changed)} (added {len(added)}, modified {len(modified)}, deleted {len(deleted)})")
        print("added   :")
        for k in added:
            print(f"  + {k}")
        print("modified:")
        for k in modified:
            print(f"  M {k}")
        if deleted:
            print("deleted:")
            for k in deleted:
                print(f"  - {k}")
        print("verify  : git apply --check OK; git apply OK; tree equality OK "
              f"({len(target_hashes)} files, sha256 matched)")
        return 0
    finally:
        if args.keep_temp:
            print(f"temp kept: {tmp}")
        else:
            shutil.rmtree(tmp, ignore_errors=True)


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
