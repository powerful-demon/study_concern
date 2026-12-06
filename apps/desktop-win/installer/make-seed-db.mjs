// 生成「首启内容库」：从沙箱测试库复制一份，清掉开发/使用痕迹，只留内容与题目。
// 用法（安装包构建脚本调用）：
//   node make-seed-db.mjs <publish/data/hongji.db> <out/seed/hongji.db>
import { copyFileSync, existsSync, mkdirSync } from 'node:fs';
import { dirname } from 'node:path';
import { DatabaseSync } from 'node:sqlite';

const [src, dst] = process.argv.slice(2);
if (!src || !dst) {
  console.error('usage: node make-seed-db.mjs <source.db> <target.db>');
  process.exit(2);
}
if (!existsSync(src)) {
  console.error(`[x] source database not found: ${src}`);
  process.exit(1);
}

mkdirSync(dirname(dst), { recursive: true });
copyFileSync(src, dst);

const db = new DatabaseSync(dst);
// 只清「使用痕迹」与「内容生产工作台历史」，关卡/来源/随堂题、题目/用例/提示全部保留。
for (const table of [
  'content_draft',
  'content_review',
  'progress_level',
  'progress_problem',
  'submission',
  'daily_usage',
]) {
  db.exec(`DELETE FROM ${table};`);
}
db.exec('VACUUM;');

const stats = {
  levels: db.prepare("SELECT COUNT(*) AS n FROM level WHERE status IN ('approved','published')").get().n,
  problems: db.prepare("SELECT COUNT(*) AS n FROM problem WHERE status = 'published'").get().n,
  tests: db.prepare('SELECT COUNT(*) AS n FROM problem_test').get().n,
  hints: db.prepare('SELECT COUNT(*) AS n FROM problem_hint').get().n,
};
db.close();

console.log(
  `[ok] seed db: levels=${stats.levels} problems=${stats.problems} tests=${stats.tests} hints=${stats.hints} -> ${dst}`,
);
