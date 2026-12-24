# -*- coding: utf-8 -*-
"""手机端数据完整性校验（只读）：结构、计数、引用、离线清单。"""
import json
import sys
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2] / "apps" / "mobile-web"
errors = []
checks = 0


def ok(name, cond, detail=""):
    global checks
    checks += 1
    if not cond:
        errors.append(f"{name}: {detail}")


def load(rel):
    return json.loads((ROOT / rel).read_text(encoding="utf-8"))


meta = load("data/meta.json")
path = load("data/path.json")
kb = load("data/kb.json")
problems = load("data/problems.json")
offline = load("data/offline-manifest.json")

ok("meta app version", meta["appVersion"] == "0.13.0" and meta["desktopVersion"] == "v0.12.1")
ok("meta counts", meta["counts"] == {
    "chapters": 16, "levels": 316, "runnable": 60, "reading": 256, "quizzes": 768,
    "books": 17, "kbChapters": 324, "problems": 60, "variants": 160,
    "algorithmProblems": 35, "solutionProblems": 25, "courseImages": 77,
}, str(meta["counts"]))
ok("path totals", path["totals"]["levels"] == 316 and path["totals"]["chapters"] == 16, str(path["totals"]))

level_ids = set()
chapter_ids = set()
level_files = set()
quiz_total = 0
n_runnable = n_reading = n_lead = 0
for ch in path["chapters"]:
    ok("chapter id unique", ch["id"] not in chapter_ids, ch["id"])
    chapter_ids.add(ch["id"])
    ok("chapter has levels", len(ch["levels"]) > 0, ch["id"])
    ok("chapter counts", ch["runnable"] + ch["reading"] == len(ch["levels"]), ch["id"])
    for lv in ch["levels"]:
        ok("level id unique", lv["id"] not in level_ids, lv["id"])
        level_ids.add(lv["id"])
        ok("level kind", lv["kind"] in ("runnable", "reading"), lv["id"])
        f = ROOT / "data/levels" / f"{lv['id']}.json"
        level_files.add(f)
        ok("level file exists", f.exists(), str(f))
        if not f.exists():
            continue
        body = json.loads(f.read_text(encoding="utf-8"))
        ok("level title match", body["title"] == lv["title"], lv["id"])
        ok("level chapter match", body["chapterId"] == ch["id"], lv["id"])
        ok("level body length", len(body["body_md"]) > 500, f"{lv['id']}:{len(body['body_md'])}")
        ok("level mins", body["mins"] >= 4, lv["id"])
        if body.get("lead_md"):
            n_lead += 1
        if lv["kind"] == "runnable":
            n_runnable += 1
            ok("runnable payload", bool(body["runnable"] and body["runnable"].get("code")), lv["id"])
            ok("runnable no quiz", body.get("quizzes") == [], lv["id"])
        else:
            n_reading += 1
            ok("reading no runnable", body["runnable"] is None, lv["id"])
            ok("reading has lead", bool(body.get("lead_md")), lv["id"])
            qs = body.get("quizzes", [])
            ok("reading quiz count", len(qs) == 3, lv["id"])
            quiz_total += len(qs)
            for q in qs:
                # 题库中单选题既有 4 选 1，也有 3 选 1（判断题，干扰项仅 2 个）
                ok("quiz options", len(q.get("options", [])) in (3, 4)
                   and len(q["options"]) == len(set(q["options"])), lv["id"])
                ok("quiz answer", isinstance(q.get("answer"), int) and 0 <= q["answer"] < len(q.get("options", [])), lv["id"])
                ok("quiz question", bool(q.get("question")), lv["id"])
                ok("quiz explanation", bool(q.get("why")), lv["id"])

ok("level files count", len(list((ROOT / "data/levels").glob("*.json"))) == 316)
ok("no extra level files", set((ROOT / "data/levels").glob("*.json")) == level_files)
ok("level counts", (n_runnable, n_reading, quiz_total, n_lead) == (60, 256, 768, 256),
   str((n_runnable, n_reading, quiz_total, n_lead)))

book_ids = set()
kb_chapters = 0
kb_files = set()
for book in kb["books"]:
    ok("book id unique", book["id"] not in book_ids, book["id"])
    book_ids.add(book["id"])
    ok("book chapters", len(book["chapters"]) > 0, book["id"])
    for ch in book["chapters"]:
        kb_chapters += 1
        md_path = ROOT / "data/kb/books" / book["id"] / ch["file"]
        kb_files.add(md_path)
        ok("kb file exists", md_path.exists(), str(md_path))
        if not md_path.exists():
            continue
        md = md_path.read_text(encoding="utf-8")
        ok("kb body length", len(md) > 300, f"{book['id']}/{ch['file']}")
        for i, sec in enumerate(ch["h2"], start=1):
            ok("h2 id", sec["id"] == f"sec-{i}", f"{book['id']}/{ch['file']}:{sec['id']}")
            ok("h2 clean", "`" not in sec["text"] and "**" not in sec["text"], sec["text"])
            ok("h2 text", bool(sec["text"]), sec["id"])
ok("kb books count", len(kb["books"]) == 17 and len(book_ids) == 17)
ok("kb chapters count", kb_chapters == 324, str(kb_chapters))
actual_kb = set((ROOT / "data/kb/books").rglob("*.md"))
ok("kb md count", len(actual_kb) == 324)
ok("no extra kb files", actual_kb == kb_files, str(sorted(str(x) for x in actual_kb - kb_files)[:5]))

ok("problems count", len(problems["problems"]) == 60, str(len(problems["problems"])))
ok("problem totals", problems["totals"] == {
    "problems": 60, "variants": 160,
    "kinds": {"algorithm": 35, "solution": 25},
    "languages": {"c": 51, "python": 59, "javascript": 50},
}, str(problems["totals"]))
kinds = Counter()
variants = Counter()
n_variants = 0
ids = set()
leaks = []
for p in problems["problems"]:
    ok("problem id unique", p["id"] not in ids, p["id"])
    ids.add(p["id"])
    ok("problem title", bool(p["title"]), p["id"])
    ok("problem statement", "##" in p["statement_md"], p["id"])
    ok("problem difficulty", p["difficulty"] in ("easy", "medium", "hard"), p["id"])
    ok("problem kind", p.get("kind") in ("algorithm", "solution"), p["id"])
    kinds[p.get("kind")] += 1
    ok("problem variants", isinstance(p.get("variants"), list) and len(p["variants"]) >= 1, p["id"])
    n_variants += len(p.get("variants", []))
    seen_langs = set()
    for v in p.get("variants", []):
        ok("variant lang", v["lang"] in ("c", "python", "javascript"), p["id"])
        ok("variant lang unique", v["lang"] not in seen_langs, p["id"])
        seen_langs.add(v["lang"])
        variants[v["lang"]] += 1
        ok("variant starter", isinstance(v.get("starter"), str) and len(v["starter"]) > 0, p["id"])
        hs = v.get("hints", [])
        ok("variant hints", isinstance(hs, list) and len(hs) >= 1, p["id"])
        for h in hs:
            ok("hint not empty", isinstance(h, str) and bool(h.strip()), p["id"])
    for key in ("reference_code", "wrong_code", "referenceCode", "wrongCode", "solution_code", "solutionCode", "cases"):
        if key in p:
            leaks.append((p["id"], key))
ok("problem kinds", dict(kinds) == {"algorithm": 35, "solution": 25}, str(kinds))
ok("problem variants", n_variants == 160 and dict(variants) == {"c": 51, "python": 59, "javascript": 50}, str(variants))
ok("no reference code exposed", not leaks, str(leaks[:5]))

wrong = meta["desktopActivity"]["recentWrong"]
ok("wrong references existing problem", all(w["problemId"] in ids for w in wrong), str(wrong))

files = offline["files"]
ok("offline manifest count", len(files) == 721, str(len(files)))
missing = [f for f in files if not (ROOT / f).exists()]
ok("offline files exist", not missing, str(missing[:5]))
ok("offline manifest complete", len(files) == len(set(files)) and all(f in files for f in [
    "data/meta.json", "data/path.json", "data/kb.json", "data/problems.json",
]), "index files or duplicates")
ok("offline manifest excludes app shell", not any(f in files for f in [
    "index.html", "app.js", "sw.js", "manifest.webmanifest", "data/offline-manifest.json",
]), "shell is precached separately in sw.js CORE")
course_images = list((ROOT / "course").rglob("*.png"))
course_files = [f for f in files if f.startswith("course/")]
ok("course images", len(course_images) == 77 and len(course_files) == 77, str((len(course_images), len(course_files))))
ok("offline bytes", offline["bytes"] == sum((ROOT / f).stat().st_size for f in files), str(offline["bytes"]))
ok("offline bytes size", offline["bytes"] > 13_000_000, str(offline["bytes"]))

if errors:
    print(f"FAIL: {len(errors)} / {checks} checks")
    for e in errors[:40]:
        print(" -", e)
    sys.exit(1)
print(f"OK: {checks} checks passed; levels={len(level_ids)} runnable={n_runnable} reading={n_reading} quizzes={quiz_total} books={len(book_ids)} kb={kb_chapters} problems={len(problems['problems'])} variants={n_variants} offline={len(files)} bytes={offline['bytes']}")
