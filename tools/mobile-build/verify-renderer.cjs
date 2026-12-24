/* 手机端 Markdown 渲染器自测（不依赖浏览器）：node tools/mobile-build/verify-renderer.cjs */
'use strict';

global.window = {};
require(require('path').resolve(__dirname, '..', '..', 'apps', 'mobile-web', 'markdown.js'));

const MD = global.window.HJMarkdown;
if (!MD) throw new Error('HJMarkdown 未导出');

let passed = 0;
function check(name, condition, detail) {
  if (!condition) {
    console.error('FAIL', name, detail || '');
    process.exitCode = 1;
  } else {
    passed++;
  }
}

const h = MD.render('# 大标题\n\n## 第一节\n\n正文 **粗体** 与 `代码`。\n\n## 第二节\n');
check('h1', h.includes('<h1>大标题</h1>'), h);
check('h2 id 1', h.includes('<h2 id="sec-1">第一节</h2>'), h);
check('h2 id 2', h.includes('<h2 id="sec-2">第二节</h2>'), h);
check('bold', h.includes('<strong>粗体</strong>'), h);
check('inline code', h.includes('<code>代码</code>'), h);

const callout = MD.render('::: warn 小心\n- 第一条\n- 第二条\n:::');
check('callout class', callout.includes('callout warn'), callout);
check('callout title', callout.includes('小心'), callout);
check('callout list', callout.includes('<li>第一条</li>'), callout);

const table = MD.render('| 名称 | 说明 |\n| --- | --- |\n| A | `b` |\n');
check('table wrap', table.includes('table-wrap') && table.includes('<table>'), table);
check('table th', table.includes('<th>名称</th>'), table);
check('table td code', table.includes('<td><code>b</code></td>'), table);

const nested = MD.render('- 外层\n  - 内层\n');
check('nested list', nested.includes('<li>外层<ul><li>内层</li></ul></li>'), nested);

const figure = MD.render('![客栈小剧场](course/c/01-overview.png)');
check('figure img', figure.includes('src="course/c/01-overview.png"'), figure);
check('figure caption', figure.includes('<figcaption>客栈小剧场</figcaption>'), figure);

const badImage = MD.render('![外链](https://example.com/x.png)');
check('external image blocked', badImage.includes('img-missing') && !badImage.includes('<img'), badImage);

const rawHtml = MD.render('<script>alert(1)</script>\n');
check('raw html escaped', !rawHtml.includes('<script>') && rawHtml.includes('&lt;script&gt;'), rawHtml);

const fenced = MD.render('```c "main.c"\n#include <stdio.h>\nint main(void) { return 0; }\n```\n');
check('code label', fenced.includes('C · main.c'), fenced);
check('code escaped', fenced.includes('&lt;stdio.h&gt;'), fenced);

const fenceHeading = MD.render('## 一\n\n```text\n## 不是标题\n```\n\n## 二\n');
check('fence heading skipped', fenceHeading.includes('id="sec-2"') && !fenceHeading.includes('id="sec-3"'), fenceHeading);

const quote = MD.render('> 第一行\n> 第二行\n');
check('blockquote merged', quote.includes('<blockquote><p>第一行 第二行</p></blockquote>'), quote);

const link = MD.render('[示例](https://example.com/a)\n');
check('external link', link.includes('target="_blank"') && link.includes('rel="noopener noreferrer"'), link);

const relative = MD.render('[章节](01-overview.md)\n');
check('relative link text only', relative.includes('章节') && !relative.includes('<a '), relative);

const ol = MD.render('1. 第一\n2. 第二\n');
check('ordered list', ol.includes('<ol><li>第一</li><li>第二</li></ol>'), ol);

const hr = MD.render('---\n');
check('hr', hr.includes('<hr>'), hr);

const plain = MD.plain('## 标题\n正文 `code` **粗**');
check('plain strips', plain === '标题 正文 code 粗', plain);

console.log('renderer checks passed:', passed);
