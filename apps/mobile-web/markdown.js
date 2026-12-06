/* 红极客栈 · 手机版 Markdown 渲染
   对齐桌面端 Views/MarkdownLite.cs 的子集：标题、段落、有序 / 无序与嵌套列表、引用、
   粗体 / 斜体 / 行内代码 / 链接、围栏代码块、表格、::: 提示框、本地图片。
   不引第三方库；先转义再加标记，正文里的 HTML 一律当文字显示。 */
(function (global) {
  'use strict';

  var ESC = { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' };
  function esc(value) {
    return String(value).replace(/[&<>"']/g, function (c) { return ESC[c]; });
  }

  var CALLOUT = {
    note: '说明',
    key: '关键',
    tip: '提示',
    warn: '注意',
    danger: '危险',
    ok: '结论'
  };

  function inline(text) {
    var out = '';
    var buf = '';
    var i = 0;
    function flush() {
      if (buf) { out += esc(buf); buf = ''; }
    }
    while (i < text.length) {
      var c = text.charAt(i);

      if (c === '`') {
        var codeEnd = text.indexOf('`', i + 1);
        if (codeEnd > i + 1) {
          flush();
          out += '<code>' + esc(text.slice(i + 1, codeEnd)) + '</code>';
          i = codeEnd + 1;
          continue;
        }
      }

      if (c === '*' && text.charAt(i + 1) === '*') {
        var boldEnd = text.indexOf('**', i + 2);
        if (boldEnd > i + 2) {
          flush();
          out += '<strong>' + inline(text.slice(i + 2, boldEnd)) + '</strong>';
          i = boldEnd + 2;
          continue;
        }
      }

      if (c === '*' && text.charAt(i + 1) !== '*') {
        var emEnd = text.indexOf('*', i + 1);
        if (emEnd > i + 1) {
          flush();
          out += '<em>' + inline(text.slice(i + 1, emEnd)) + '</em>';
          i = emEnd + 1;
          continue;
        }
      }

      if (c === '[') {
        var close = text.indexOf(']', i + 1);
        if (close > 0 && text.charAt(close + 1) === '(') {
          var closeParen = text.indexOf(')', close + 2);
          if (closeParen > close + 2) {
            var label = text.slice(i + 1, close);
            var url = text.slice(close + 2, closeParen).trim();
            flush();
            if (/^https?:\/\//i.test(url)) {
              out += '<a href="' + esc(url) + '" target="_blank" rel="noopener noreferrer">' +
                inline(label) + '</a>';
            } else {
              out += inline(label);
            }
            i = closeParen + 1;
            continue;
          }
        }
      }

      buf += c;
      i++;
    }
    flush();
    return out;
  }

  function isBullet(t) {
    return t.indexOf('- ') === 0 || t.indexOf('* ') === 0 || t.indexOf('+ ') === 0;
  }
  function isOrdered(t) {
    return /^\d{1,4}\. /.test(t);
  }
  function listText(t) {
    if (isBullet(t)) return t.slice(2);
    var m = /^\d{1,4}\. (.*)$/.exec(t);
    return m ? m[1] : t;
  }
  function countIndent(raw) {
    var n = 0;
    while (n < raw.length && raw.charAt(n) === ' ') n++;
    return Math.floor(n / 2);
  }
  function trimBlankEdges(lines) {
    var start = 0;
    var end = lines.length;
    while (start < end && !lines[start].trim()) start++;
    while (end > start && !lines[end - 1].trim()) end--;
    return lines.slice(start, end).join('\n');
  }
  function nextNonEmpty(lines, from) {
    for (var i = from; i < lines.length; i++) {
      var t = lines[i].trim();
      if (t) return t;
    }
    return '';
  }
  function isTableSeparator(t) {
    if (t.charAt(0) !== '|' || t.charAt(t.length - 1) !== '|') return false;
    var cells = splitRow(t);
    if (!cells.length) return false;
    for (var i = 0; i < cells.length; i++) {
      var c = cells[i].trim().replace(/^:/, '').replace(/:$/, '');
      if (c.length < 3 || !/^-+$/.test(c)) return false;
    }
    return true;
  }
  function splitRow(line) {
    var body = line.trim();
    if (body.charAt(0) === '|') body = body.slice(1);
    if (body.charAt(body.length - 1) === '|') body = body.slice(0, -1);
    var cells = [];
    var cur = '';
    for (var i = 0; i < body.length; i++) {
      var c = body.charAt(i);
      if (c === '\\' && body.charAt(i + 1) === '|') { cur += '|'; i++; continue; }
      if (c === '|') { cells.push(cur.trim()); cur = ''; continue; }
      cur += c;
    }
    cells.push(cur.trim());
    return cells;
  }

  function codeBlock(lines, info) {
    var lang = '';
    var title = '';
    var m = /^(\S*)\s*(?:"([^"]*)")?/.exec(info || '');
    if (m) {
      lang = m[1] || '';
      title = m[2] || '';
    }
    var label = (lang ? lang.toUpperCase() : 'TEXT') + (title ? ' · ' + title : '');
    var code = esc(trimBlankEdges(lines));
    return '<div class="code-block"><div class="code-lang"><span class="name">' + esc(label) +
      '</span></div><pre><code>' + code + '</code></pre></div>';
  }

  function table(rows) {
    var header = splitRow(rows[0]);
    var body = rows.slice(2).map(splitRow);
    var cols = header.length;
    var r, c;
    for (r = 0; r < body.length; r++) cols = Math.max(cols, body[r].length);
    var html = '<div class="table-wrap"><table><thead><tr>';
    for (c = 0; c < cols; c++) {
      html += '<th>' + inline(c < header.length ? header[c] : '') + '</th>';
    }
    html += '</tr></thead><tbody>';
    for (r = 0; r < body.length; r++) {
      html += '<tr>';
      for (c = 0; c < cols; c++) {
        html += '<td>' + inline(c < body[r].length ? body[r][c] : '') + '</td>';
      }
      html += '</tr>';
    }
    html += '</tbody></table></div>';
    return html;
  }

  function parseImage(t) {
    var m = /^!\[([^\]]*)\]\(\s*<?([^)\s>]+)>?(?:\s+"([^"]*)")?\s*\)\s*$/.exec(t);
    if (!m) return null;
    var src = m[2];
    if (/^(?:[a-z][a-z0-9+.-]*:|\/\/)/i.test(src)) return { alt: m[1], src: '', caption: m[3] || '' };
    return { alt: m[1], src: src, caption: m[3] || '' };
  }

  function figure(img) {
    if (!img.src) {
      return '<p class="img-missing">[图片不可用] ' + esc(img.alt || '') + '</p>';
    }
    var caption = img.caption || img.alt || '';
    return '<figure><img src="' + esc(img.src) + '" alt="' + esc(img.alt || caption) +
      '" loading="lazy" decoding="async">' +
      (caption ? '<figcaption>' + esc(caption) + '</figcaption>' : '') +
      '</figure>';
  }

  function callout(header, bodyLines) {
    var type = 'note';
    var title = header;
    var m = /^(\S*)\s*(.*)$/.exec(header);
    if (m) {
      var candidate = (m[1] || '').toLowerCase();
      if (CALLOUT[candidate]) {
        type = candidate;
        title = m[2] || '';
      }
    }
    if (!title) title = CALLOUT[type];
    var inner = blocks(bodyLines, false);
    return '<aside class="callout ' + type + '"><p class="callout-title">' + esc(title) +
      '</p><div class="callout-body">' + inner + '</div></aside>';
  }

  function listBlock(items) {
    // items: [{indent, ordered, text}]，按缩进还原嵌套层级
    function parse(start, indent) {
      var type = items[start].ordered ? 'ol' : 'ul';
      var html = '<' + type + '>';
      var i = start;
      while (i < items.length) {
        if (items[i].indent < indent) break;
        if (items[i].indent > indent) break; // 由上一层在 li 内消费
        html += '<li>' + inline(items[i].text);
        i++;
        if (i < items.length && items[i].indent > indent) {
          var nested = parse(i, items[i].indent);
          html += nested.html;
          i = nested.i;
        }
        html += '</li>';
      }
      html += '</' + type + '>';
      return { html: html, i: i };
    }
    return parse(0, items[0].indent).html;
  }

  function blocks(lines, topLevel) {
    var out = '';
    var i = 0;
    var h2 = 0;

    while (i < lines.length) {
      var raw = lines[i].replace(/\s+$/, '');
      var t = raw.trim();
      if (!t) { i++; continue; }

      // 围栏代码块
      if (t.indexOf('```') === 0) {
        var info = t.slice(3).trim();
        var code = [];
        i++;
        while (i < lines.length && lines[i].trim().indexOf('```') !== 0) {
          code.push(lines[i]);
          i++;
        }
        i++;
        out += codeBlock(code, info);
        continue;
      }

      // ::: 提示框
      if (t.indexOf(':::') === 0) {
        var header = t.slice(3).trim();
        var body = [];
        i++;
        while (i < lines.length && lines[i].trim() !== ':::') {
          body.push(lines[i]);
          i++;
        }
        i++;
        out += callout(header, body);
        continue;
      }

      // 独占一行的图片
      if (t.indexOf('![') === 0) {
        var img = parseImage(t);
        if (img) {
          out += figure(img);
          i++;
          continue;
        }
      }

      // 表格
      if (t.charAt(0) === '|' && isTableSeparator(nextNonEmpty(lines, i + 1))) {
        var rows = [];
        while (i < lines.length && lines[i].trim().charAt(0) === '|') {
          rows.push(lines[i].trim());
          i++;
        }
        out += table(rows);
        continue;
      }

      // 标题
      if (t.indexOf('#### ') === 0 || t.indexOf('##### ') === 0) {
        out += '<h4>' + inline(t.replace(/^#{4,6}\s+/, '')) + '</h4>';
        i++;
        continue;
      }
      if (t.indexOf('### ') === 0) {
        out += '<h3>' + inline(t.slice(4)) + '</h3>';
        i++;
        continue;
      }
      if (t.indexOf('## ') === 0) {
        h2++;
        out += '<h2' + (topLevel ? ' id="sec-' + h2 + '"' : '') + '>' +
          inline(t.slice(3)) + '</h2>';
        i++;
        continue;
      }
      if (t.indexOf('# ') === 0) {
        out += '<h1>' + inline(t.slice(2)) + '</h1>';
        i++;
        continue;
      }

      // 分隔线
      if (t === '---' || t === '***' || t === '___') {
        out += '<hr>';
        i++;
        continue;
      }

      // 引用
      if (t.charAt(0) === '>') {
        var quote = [];
        while (i < lines.length && lines[i].trim().charAt(0) === '>') {
          quote.push(lines[i].trim().slice(1).replace(/^\s+/, ''));
          i++;
        }
        out += '<blockquote><p>' + inline(quote.join(' ')) + '</p></blockquote>';
        continue;
      }

      // 列表（含嵌套）
      if (isBullet(t) || isOrdered(t)) {
        var items = [];
        while (i < lines.length) {
          var itemText = lines[i].trim();
          if (!isBullet(itemText) && !isOrdered(itemText)) break;
          items.push({
            indent: countIndent(lines[i]),
            ordered: isOrdered(itemText),
            text: listText(itemText)
          });
          i++;
        }
        out += listBlock(items);
        continue;
      }

      // 段落：合并连续普通行
      var para = [t];
      i++;
      while (i < lines.length) {
        var next = lines[i].trim();
        if (!next ||
            next.indexOf('```') === 0 ||
            next.indexOf(':::') === 0 ||
            next.charAt(0) === '#' ||
            next.charAt(0) === '>' ||
            next.charAt(0) === '|' ||
            next.indexOf('![') === 0 ||
            isBullet(next) || isOrdered(next) ||
            next === '---' || next === '***' || next === '___') {
          break;
        }
        para.push(next);
        i++;
      }
      out += '<p>' + inline(para.join(' ')) + '</p>';
    }

    return out;
  }

  function render(markdown) {
    if (!markdown || !String(markdown).trim()) {
      return '<p class="muted">（本关暂无正文）</p>';
    }
    var lines = String(markdown).replace(/\r\n?/g, '\n').split('\n');
    return '<div class="md">' + blocks(lines, true) + '</div>';
  }

  function plain(markdown) {
    return String(markdown || '')
      .replace(/```[\s\S]*?```/g, ' ')
      .replace(/:::[^\n]*/g, ' ')
      .replace(/!\[[^\]]*\]\([^)]*\)/g, ' ')
      .replace(/[#>*_`|-]/g, ' ')
      .replace(/\s+/g, ' ')
      .trim();
  }

  global.HJMarkdown = { render: render, inline: inline, escape: esc, plain: plain };
})(window);
