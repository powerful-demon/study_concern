import fs from "node:fs/promises";
const f = (await fs.readdir("out")).find(x => x.startsWith("post-"));
const html = await fs.readFile("out/" + f, "utf8");
const s = html.indexOf("markdown-body");
for (const marker of ["article-end", "article-end-container", "comment", "recommended", "相关推荐", "footer", "</article>"]) {
  console.log(marker.padEnd(22), html.indexOf(marker, s));
}
console.log("\n--- 正文末尾 400 字（去标签后）---");
const seg = html.slice(s, s + 120000);
const end = seg.search(/<(?:div|section)[^>]*class="[^"]*(?:article-end|comment|recommend)[^"]*"/);
const text = seg.slice(0, end > 0 ? end : 60000).replace(/<script[\s\S]*?<\/script>/gi," ").replace(/<[^>]+>/g," ").replace(/\s+/g," ");
console.log(text.slice(-400));
console.log("\n正文估算字数:", text.length);
