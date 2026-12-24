# -*- coding: utf-8 -*-
"""红极客栈 · 手机端内容导出（v0.13.0 / 内容包 v1.5.0）。

内容源（只读）：
  apps/desktop-win/bin/.../publish/data/hongji.db   → 学习路径 / 关卡正文 / 题集 / 桌面端进度
  apps/desktop-win/wwwroot/kb/                      → 知识库 Markdown + index.json
  apps/desktop-win/wwwroot/course/                  → 课程配图

输出（提交）：
  apps/mobile-web/data/{meta,path,kb,problems}.json
  apps/mobile-web/data/levels/<level-id>.json
  apps/mobile-web/data/kb/books/<book>/<file>.md
  apps/mobile-web/course/**            （原样复制）
  apps/mobile-web/icons/icon-{180,192,512}.png

用法：python tools/mobile-build/export.py
依赖：Pillow（用于生成 PWA 图标）；桌面端 publish 数据与 wwwroot 内容源已就绪。
"""
import json
import re
import shutil
import sqlite3
from datetime import datetime, timezone
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2]
APP = ROOT / "apps/desktop-win"
DB = APP / "bin/Release/net8.0-windows10.0.19041.0/win-x64/publish/data/hongji.db"
KB_SRC = APP / "wwwroot/kb"
COURSE_SRC = APP / "wwwroot/course"
OUT = ROOT / "apps/mobile-web"

APP_VERSION = "0.13.0"
DESKTOP_VERSION = "v0.12.1"
LEVEL_STATUS = "approved"

LEVEL_FILE_ROLES = {
    "c": ("C 语言", "c"),
    "py": ("Python 语言", "python"),
    "js": ("JavaScript 语言", "javascript"),
    "v9.html": ("HTML", "html"),
    "v9.nodejs": ("Node.js", "nodejs"),
    "v9.react": ("React", "react"),
    "v9.vue": ("Vue", "vue"),
    "v9.nextjs": ("Next.js", "nextjs"),
    "v9.fastapi": ("FastAPI", "fastapi"),
    "v9.docker": ("Docker", "docker"),
    "v9.linux": ("Linux", "linux"),
    "v9.flutter": ("Flutter", "flutter"),
}

H2_RE = re.compile(r"^##\s+(.+?)\s*#*\s*$", re.M)


def dump(path: Path, obj):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(obj, ensure_ascii=False, separators=(",", ":")), encoding="utf-8")


def clean_heading(text: str) -> str:
    """目录里显示纯文本：去掉行内代码、粗体、链接语法。"""
    text = re.sub(r"!\[([^\]]*)\]\([^)]*\)", r"\1", text)
    text = re.sub(r"\[([^\]]*)\]\([^)]*\)", r"\1", text)
    text = text.replace("**", "").replace("__", "")
    text = re.sub(r"`([^`]*)`", r"\1", text)
    text = re.sub(r"\*([^*]+)\*", r"\1", text)
    return re.sub(r"\s+", " ", text).strip()


def h2_outline(md: str):
    """只统计代码围栏外的 H2，与手机端渲染器的 sec-N 编号严格一致。"""
    out = []
    in_fence = False
    for line in md.splitlines():
        if line.strip().startswith("```"):
            in_fence = not in_fence
            continue
        if in_fence:
            continue
        m = re.match(r"^##\s+(.+?)\s*#*\s*$", line)
        if m:
            out.append({"id": f"sec-{len(out) + 1}", "text": clean_heading(m.group(1))})
    return out


def read_minutes(body: str) -> int:
    """按中文阅读速度约 380 字/分钟估算，至少 4 分钟。"""
    chars = len(re.sub(r"\s+", "", body))
    return max(4, round(chars / 380))


def build_icons(icons_dir: Path):
    icons_dir.mkdir(parents=True, exist_ok=True)
    font_bold = r"C:\Windows\Fonts\msyhbd.ttc"
    bg = (250, 250, 249, 255)       # --bg
    accent = (37, 99, 235, 255)     # --accent
    paper = (255, 255, 255, 255)    # 蓝底白字

    def draw(size: int, maskable: bool):
        img = Image.new("RGBA", (size, size), bg)
        d = ImageDraw.Draw(img)
        pad = size * (0.22 if maskable else 0.14)
        box = [pad, pad, size - pad, size - pad]
        radius = size * 0.11
        d.rounded_rectangle(box, radius=radius, fill=accent)
        inset = size * 0.035
        d.rounded_rectangle(
            [box[0] + inset, box[1] + inset, box[2] - inset, box[3] - inset],
            radius=max(1, radius - inset * 0.6),
            outline=(255, 255, 255, int(255 * 0.55)),
            width=max(1, round(size * 0.012)),
        )
        glyph = "红"
        target = (box[2] - box[0]) * 0.52
        fsize = int(target)
        font = None
        while fsize > 8:
            try:
                font = ImageFont.truetype(font_bold, fsize, index=0)
            except Exception:
                font = None
            if font is None:
                break
            l, t, r, b = d.textbbox((0, 0), glyph, font=font)
            if r - l <= target and b - t <= target:
                break
            fsize -= 4
        if font is not None:
            l, t, r, b = d.textbbox((0, 0), glyph, font=font)
            d.text(
                (size / 2 - (l + r) / 2, size / 2 - (t + b) / 2),
                glyph,
                font=font,
                fill=paper,
            )
        return img

    draw(192, False).convert("RGB").save(icons_dir / "icon-192.png", optimize=True)
    draw(512, False).convert("RGB").save(icons_dir / "icon-512.png", optimize=True)
    draw(512, True).convert("RGB").save(icons_dir / "icon-maskable-512.png", optimize=True)
    draw(180, False).convert("RGB").save(icons_dir / "icon-180.png", optimize=True)


def main():
    if not DB.exists():
        raise SystemExit(f"找不到数据库：{DB}")
    if not KB_SRC.exists():
        raise SystemExit(f"找不到知识库：{KB_SRC}")

    # 清掉旧产物，避免 retired 关卡残留
    for sub in ("data", "course", "icons"):
        target = OUT / sub
        if target.exists():
            shutil.rmtree(target)
    (OUT / "data/levels").mkdir(parents=True, exist_ok=True)

    conn = sqlite3.connect(DB)
    conn.row_factory = sqlite3.Row
    settings = {r["key"]: r["value"] for r in conn.execute("select key,value from setting")}

    # ---------- 学习路径 ----------
    chapters = []
    level_files = 0
    runnable_count = 0
    reading_count = 0
    level_total_chars = 0
    quiz_count = 0

    for ch in conn.execute("select id,title,sort_order from chapter order by sort_order"):
        rows = list(
            conn.execute(
                """select id,title,body_md,runnable_json,lead_md,sort_order
                   from level where chapter_id=? and status=? order by sort_order, id""",
                (ch["id"], LEVEL_STATUS),
            )
        )
        if not rows:
            continue  # algo 章当前没有 approved 关卡，手机端不展示空章

        levels = []
        for r in rows:
            body = r["body_md"] or ""
            runnable = None
            kind = "reading"
            lang = ""
            if r["runnable_json"]:
                try:
                    obj = json.loads(r["runnable_json"])
                    if obj.get("code"):
                        runnable = {
                            "lang": obj.get("lang", ""),
                            "code": obj.get("code", ""),
                            "expected_output": obj.get("expected_output", ""),
                        }
                        kind = "runnable"
                        lang = obj.get("lang", "")
                except json.JSONDecodeError:
                    pass

            if kind == "runnable":
                runnable_count += 1
            else:
                reading_count += 1
            quizzes = []
            for q in conn.execute(
                """select id,question,options_json,answer,why
                   from level_quiz where level_id=? order by sort_order,id""",
                (r["id"],),
            ):
                try:
                    options = json.loads(q["options_json"] or "[]")
                except json.JSONDecodeError:
                    options = []
                # 源库 768 题中 94 题只有 3 个选项（其余 4 个）。按实际选项导出，
                # 不编造第 4 项，也不因源数据的三选一而让整包导出失败。
                if (
                    not isinstance(options, list)
                    or len(options) not in (3, 4)
                    or not all(isinstance(v, str) and v.strip() for v in options)
                ):
                    raise SystemExit(f"自测选项不是 3/4 个非空项：{r['id']} / quiz {q['id']}")
                if not 0 <= int(q["answer"]) < len(options):
                    raise SystemExit(f"自测答案越界：{r['id']} / quiz {q['id']}")
                if not q["question"] or not q["why"]:
                    raise SystemExit(f"自测缺题干或解析：{r['id']} / quiz {q['id']}")
                quizzes.append(
                    {
                        "id": q["id"],
                        "question": q["question"],
                        "options": options,
                        "answer": int(q["answer"]),
                        "why": q["why"],
                    }
                )
            if kind == "reading" and len(quizzes) != 3:
                raise SystemExit(f"阅读关应有 3 道自测：{r['id']} 实际 {len(quizzes)}")
            quiz_count += len(quizzes)
            level_total_chars += len(re.sub(r"\s+", "", body))

            dump(
                OUT / "data/levels" / f"{r['id']}.json",
                {
                    "id": r["id"],
                    "title": r["title"],
                    "chapterId": ch["id"],
                    "chapterTitle": ch["title"],
                    "kind": kind,
                    "lang": lang,
                    "mins": read_minutes(body),
                    "chars": len(re.sub(r"\s+", "", body)),
                    "body_md": body,
                    "lead_md": r["lead_md"] or "",
                    "runnable": runnable,
                    "quizzes": quizzes,
                },
            )
            level_files += 1
            levels.append(
                {
                    "id": r["id"],
                    "title": r["title"],
                    "kind": kind,
                    "lang": lang,
                    "mins": read_minutes(body),
                    "chars": len(re.sub(r"\s+", "", body)),
                    "quizCount": len(quizzes),
                }
            )
        chapters.append(
            {
                "id": ch["id"],
                "title": ch["title"],
                "index": ch["sort_order"],
                "levels": levels,
                "runnable": sum(1 for l in levels if l["kind"] == "runnable"),
                "reading": sum(1 for l in levels if l["kind"] == "reading"),
            }
        )

    path_doc = {
        "version": 1,
        "generatedAt": datetime.now(timezone.utc).isoformat(timespec="seconds"),
        "desktopVersion": DESKTOP_VERSION,
        "seedContentVersion": int(settings.get("seed_content_version", "0") or 0),
        "seedProblemVersion": int(settings.get("seed_problem_version", "0") or 0),
        "totals": {
            "chapters": len(chapters),
            "levels": level_files,
            "runnable": runnable_count,
            "reading": reading_count,
            "quizzes": quiz_count,
            "chars": level_total_chars,
        },
        "chapters": chapters,
    }
    dump(OUT / "data/path.json", path_doc)

    # ---------- 知识库 ----------
    kb_index = json.loads((KB_SRC / "index.json").read_text(encoding="utf-8"))
    kb_books = []
    kb_dir = OUT / "data/kb/books"
    kb_chapters = 0
    kb_chars = 0
    for book in kb_index["books"]:
        book_out_dir = kb_dir / book["id"]
        book_out_dir.mkdir(parents=True, exist_ok=True)
        chapters_out = []
        for c in book["chapters"]:
            src = KB_SRC / "books" / book["id"] / c["file"]
            if not src.exists():
                raise SystemExit(f"缺章节文件：{src}")
            md = src.read_text(encoding="utf-8")
            md_out = md.rstrip("\n") + "\n"
            (book_out_dir / c["file"]).write_text(md_out, encoding="utf-8", newline="\n")
            kb_chapters += 1
            kb_chars += len(re.sub(r"\s+", "", md))
            chapters_out.append(
                {
                    "id": c["id"],
                    "file": c["file"],
                    "title": c["title"],
                    "desc": c.get("desc", ""),
                    "level": c.get("level", ""),
                    "minutes": c.get("minutes", 0),
                    "tags": c.get("tags", []),
                    "h2": h2_outline(md),
                }
            )
        kb_books.append(
            {
                "id": book["id"],
                "mark": book.get("mark", ""),
                "title": book["title"],
                "subtitle": book.get("subtitle", ""),
                "version": book.get("version", ""),
                "updated": book.get("updated", ""),
                "category": book.get("category", ""),
                "categoryTitle": book.get("categoryTitle", ""),
                "groups": book.get("groups", []),
                "chapters": chapters_out,
            }
        )
    dump(
        OUT / "data/kb.json",
        {
            "version": 1,
            "generatedAt": kb_index.get("generatedAt", ""),
            "totals": {"books": len(kb_books), "chapters": kb_chapters, "chars": kb_chars},
            "books": kb_books,
        },
    )

    # ---------- 题集（只读） ----------
    problems = []
    variant_count = 0
    variant_langs = {"c": 0, "python": 0, "javascript": 0}
    kind_counts = {"algorithm": 0, "solution": 0}
    for r in conn.execute(
        "select id,title,difficulty,topics_json,statement_md,input_format,output_format,lang,kind,source_type,origin_url,origin_note from problem where status='published' order by lang, difficulty, id"
    ):
        try:
            topics = json.loads(r["topics_json"] or "[]")
        except json.JSONDecodeError:
            topics = []
        hints = [
            {"level": h["level"], "text": h["text"]}
            for h in conn.execute(
                "select level,text from problem_hint where problem_id=? order by level", (r["id"],)
            )
        ]
        variants = []
        for v in conn.execute(
            "select lang,starter_code,hints_json from problem_variant where problem_id=?",
            (r["id"],),
        ):
            try:
                vh = json.loads(v["hints_json"] or "[]")
            except json.JSONDecodeError:
                vh = []
            if not isinstance(vh, list) or not all(isinstance(x, str) and x for x in vh):
                raise SystemExit(f"变体提示格式不对：{r['id']} / {v['lang']}")
            if not v["starter_code"] or not v["starter_code"].strip():
                raise SystemExit(f"变体缺少起手代码：{r['id']} / {v['lang']}")
            variants.append(
                {
                    "lang": v["lang"],
                    "starter": v["starter_code"],
                    "hints": vh,
                }
            )
            variant_langs[v["lang"]] = variant_langs.get(v["lang"], 0) + 1
            variant_count += 1
        lang_order = {"c": 0, "python": 1, "javascript": 2}
        variants.sort(key=lambda v: (lang_order.get(v["lang"], 9), v["lang"]))
        if not any(v["lang"] == r["lang"] for v in variants):
            raise SystemExit(f"变体列表缺主语言：{r['id']} / {r['lang']}")
        kind = r["kind"] or "algorithm"
        kind_counts[kind] = kind_counts.get(kind, 0) + 1
        problems.append(
            {
                "id": r["id"],
                "title": r["title"],
                "difficulty": r["difficulty"],
                "topics": topics,
                "lang": r["lang"],
                "kind": kind,
                "statement_md": r["statement_md"] or "",
                "input_format": r["input_format"] or "",
                "output_format": r["output_format"] or "",
                "sourceType": r["source_type"] or "",
                "originUrl": r["origin_url"] or "",
                "originNote": r["origin_note"] or "",
                "hints": hints,
                "variants": variants,
            }
        )
    diff_order = {"easy": 0, "medium": 1, "hard": 2}
    problems.sort(key=lambda p: (p["lang"], diff_order.get(p["difficulty"], 9), p["id"]))
    dump(
        OUT / "data/problems.json",
        {
            "version": 1,
            "totals": {
                "problems": len(problems),
                "variants": variant_count,
                "kinds": kind_counts,
                "languages": variant_langs,
            },
            "problems": problems,
        },
    )

    # ---------- 桌面端错题（只读入口） ----------
    recent_wrong = []
    for r in conn.execute(
        """select pp.problem_id, pp.attempts, pp.last_result, pp.last_at,
                  p.title, p.difficulty, p.lang
           from progress_problem pp join problem p on p.id = pp.problem_id
           where pp.last_result='failed' and pp.status='attempted'
           order by pp.last_at desc limit 5"""
    ):
        recent_wrong.append(
            {
                "problemId": r["problem_id"],
                "title": r["title"],
                "difficulty": r["difficulty"],
                "lang": r["lang"],
                "attempts": r["attempts"],
                "lastResult": r["last_result"],
                "lastAt": r["last_at"],
            }
        )

    desktop_reading = [
        {"levelId": r["level_id"], "completedAt": r["completed_at"]}
        for r in conn.execute(
            "select level_id,completed_at from progress_level where status='reading' order by completed_at desc"
        )
    ]

    meta = {
        "version": 1,
        "appVersion": APP_VERSION,
        "desktopVersion": DESKTOP_VERSION,
        "seedContentVersion": int(settings.get("seed_content_version", "0") or 0),
        "seedProblemVersion": int(settings.get("seed_problem_version", "0") or 0),
        "generatedAt": datetime.now(timezone.utc).isoformat(timespec="seconds"),
        "counts": {
            "chapters": len(chapters),
            "levels": level_files,
            "runnable": runnable_count,
            "reading": reading_count,
            "quizzes": quiz_count,
            "books": len(kb_books),
            "kbChapters": kb_chapters,
            "problems": len(problems),
            "variants": variant_count,
            "algorithmProblems": kind_counts.get("algorithm", 0),
            "solutionProblems": kind_counts.get("solution", 0),
            "courseImages": sum(1 for p in COURSE_SRC.rglob("*") if p.is_file()),
        },
        "desktopActivity": {
            "recentWrong": recent_wrong,
            "reading": desktop_reading,
        },
    }
    dump(OUT / "data/meta.json", meta)

    # ---------- 课程图片 ----------
    shutil.copytree(COURSE_SRC, OUT / "course")

    # ---------- 离线清单：SW 安装时据此预缓存全部正文与图片 ----------
    offline_files = []
    for p in sorted((OUT / "data/levels").glob("*.json")):
        offline_files.append("data/levels/" + p.name)
    for p in sorted((OUT / "data/kb/books").rglob("*.md")):
        offline_files.append(p.relative_to(OUT).as_posix())
    for p in sorted((OUT / "course").rglob("*")):
        if p.is_file():
            offline_files.append(p.relative_to(OUT).as_posix())
    for name in ("data/meta.json", "data/path.json", "data/kb.json", "data/problems.json"):
        if name not in offline_files:
            offline_files.append(name)
    dump(
        OUT / "data/offline-manifest.json",
        {
            "version": 1,
            "generatedAt": meta["generatedAt"],
            "files": offline_files,
            "bytes": sum((OUT / rel).stat().st_size for rel in offline_files),
        },
    )

    # ---------- 图标 ----------
    build_icons(OUT / "icons")

    print("OK")
    print(json.dumps(meta["counts"], ensure_ascii=False))
    print("level json files:", level_files, "chars:", level_total_chars)
    print("quizzes:", quiz_count, "variants:", variant_count, "problem kinds:", kind_counts)
    print("kb chapters:", kb_chapters, "chars:", kb_chars)
    print("course bytes:", sum(p.stat().st_size for p in (OUT / "course").rglob("*") if p.is_file()))
    print("out bytes:", sum(p.stat().st_size for p in OUT.rglob("*") if p.is_file()))


if __name__ == "__main__":
    main()
