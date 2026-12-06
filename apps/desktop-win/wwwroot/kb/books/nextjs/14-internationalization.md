国际化（i18n）和 SEO 在 Next.js 里是同一件事的两面：**都要改 URL 结构、都要按语言或页面生成元数据**。这一章把两件事放在一起讲，因为实现上它们高度重合。

## 路由式 i18n

最主流的做法是把语言放进 URL：`/zh/about`、`/en/about`。好处是 SEO 友好（每种语言独立可索引）、可以分享、可以按语言做 CDN 缓存。

```text title="目录结构"
app/
└── [lang]/
    ├── layout.tsx      ← 按语言加载字典
    ├── page.tsx        →  /zh、/en
    └── about/page.tsx  →  /zh/about、/en/about
```

```tsx title="app/[lang]/layout.tsx"
import { notFound } from 'next/navigation';

const locales = ['zh', 'en'] as const;
export type Locale = (typeof locales)[number];

export function generateStaticParams() {
  return locales.map((lang) => ({ lang }));
}

export function isValidLocale(value: string): value is Locale {
  return (locales as readonly string[]).includes(value);
}

export default async function LangLayout({
  children,
  params,
}: {
  children: React.ReactNode;
  params: Promise<{ lang: string }>;
}) {
  const { lang } = await params;
  if (!isValidLocale(lang)) notFound();

  return <div lang={lang}>{children}</div>;
}
```

`:lang` 的取值必须校验，否则任意语言码都会命中这个路由。

## 词典：不要把所有语言打进一个 bundle

```json title="dictionaries/zh.json"
{
  "nav": { "home": "首页", "about": "关于" },
  "home": { "title": "欢迎", "cta": "开始使用" }
}
```

```json title="dictionaries/en.json"
{
  "nav": { "home": "Home", "about": "About" },
  "home": { "title": "Welcome", "cta": "Get started" }
}
```

```ts title="lib/i18n.ts"
import 'server-only';

const dictionaries = {
  zh: () => import('@/dictionaries/zh.json').then((m) => m.default),
  en: () => import('@/dictionaries/en.json').then((m) => m.default),
};

export async function getDictionary(lang: string) {
  const loader = dictionaries[lang as keyof typeof dictionaries];
  return loader ? loader() : dictionaries.zh();
}
```

`import()` 是按需加载，只有用户访问的语言才会被读取。`import 'server-only'` 保证这个文件不会被打进客户端包。

```tsx title="app/[lang]/page.tsx"
import { getDictionary } from '@/lib/i18n';

export default async function HomePage({
  params,
}: {
  params: Promise<{ lang: string }>;
}) {
  const { lang } = await params;
  const dict = await getDictionary(lang);

  return (
    <main>
      <h1>{dict.home.title}</h1>
      <a href={`/${lang}/about`}>{dict.home.cta}</a>
    </main>
  );
}
```

## 语言切换：保持当前路径

切换语言时最烦的是「跳回首页」。正确做法是只替换路径里的语言段：

```tsx title="components/locale-switcher.tsx"
'use client';

import Link from 'next/link';
import { usePathname } from 'next/navigation';

export function LocaleSwitcher({ current }: { current: string }) {
  const pathname = usePathname() ?? '/';
  const rest = pathname.split('/').slice(2).join('/');

  return (
    <nav>
      {['zh', 'en'].map((loc) => (
        <Link key={loc} href={`/${loc}/${rest}`} prefetch={false}>
          {loc === 'zh' ? '中文' : 'English'}
        </Link>
      ))}
    </nav>
  );
}
```

`usePathname` 只能在客户端组件里用。切换后用 `router.refresh()` 保证服务端内容也随之更新（如果页面数据依赖语言）。

## 用 next-intl

更完整的方案是 `next-intl`，它把词典、日期数字格式化、链接本地化、中间件一次包好：

```bash title="安装"
npm install next-intl
```

```json title="messages/zh.json"
{
  "HomePage": {
    "title": "欢迎",
    "count": "{count, plural, one {# 条} other {# 条}}"
  }
}
```

```ts title="next.config.ts"
import createNextIntlPlugin from 'next-intl/plugin';

const withNextIntl = createNextIntlPlugin();
export default withNextIntl({});
```

```tsx title="服务端组件里使用"
import { getTranslations } from 'next-intl/server';

export default async function Page() {
  const t = await getTranslations('HomePage');
  return <h1>{t('title')}</h1>;
}
```

语言切换器用 `next-intl` 的 `Link`：

```tsx title="切换语言"
import { Link } from '@/i18n/navigation';

<Link href="/about" locale="en">
  English
</Link>;
```

## SEO 的四个必备文件

### metadata

```tsx title="app/[lang]/about/page.tsx"
import type { Metadata } from 'next';

export const metadata: Metadata = {
  title: '关于我们',
  description: '团队的介绍与联系方式',
};

// 或者动态生成
export async function generateMetadata({
  params,
}: {
  params: Promise<{ lang: string }>;
}): Promise<Metadata> {
  const { lang } = await params;
  return {
    title: lang === 'zh' ? '关于我们' : 'About us',
    alternates: {
      canonical: `/${lang}/about`,
      languages: { zh: '/zh/about', en: '/en/about' },
    },
  };
}
```

`metadataBase` 在根布局设置，决定相对 URL 的基准：

```tsx title="app/layout.tsx"
export const metadata: Metadata = {
  metadataBase: new URL('https://example.com'),
  title: { default: 'My App', template: '%s · My App' },
  openGraph: {
    siteName: 'My App',
    type: 'website',
    locale: 'zh_CN',
  },
};
```

### sitemap.ts

```ts title="app/sitemap.ts"
import type { MetadataRoute } from 'next';

export default async function sitemap(): Promise<MetadataRoute.Sitemap> {
  const posts = await getPublishedPosts();

  return [
    { url: 'https://example.com/zh', changeFrequency: 'daily', priority: 1 },
    {
      url: 'https://example.com/zh/blog',
      changeFrequency: 'weekly',
      priority: 0.8,
    },
    ...posts.map((p) => ({
      url: `https://example.com/zh/blog/${p.slug}`,
      lastModified: p.updatedAt,
    })),
  ];
}
```

### robots.ts

```ts title="app/robots.ts"
import type { MetadataRoute } from 'next';

export default function robots(): MetadataRoute.Robots {
  return {
    rules: [{ userAgent: '*', allow: '/', disallow: ['/admin', '/api'] }],
    sitemap: 'https://example.com/sitemap.xml',
  };
}
```

### JSON-LD 结构化数据

```tsx title="app/[lang]/blog/[slug]/page.tsx"
export default async function PostPage({ params }: PageProps) {
  const { slug, lang } = await params;
  const post = await getPost(slug);

  const jsonLd = {
    '@context': 'https://schema.org',
    '@type': 'BlogPosting',
    headline: post.title,
    datePublished: post.createdAt,
    author: { '@type': 'Person', name: post.author },
  };

  return (
    <article>
      <h1>{post.title}</h1>
      <p>{post.summary}</p>
      <script
        type="application/ld+json"
        dangerouslySetInnerHTML={{ __html: JSON.stringify(jsonLd) }}
      />
    </article>
  );
}
```

JSON-LD 的内容来自数据库，必须确认是整个对象（不要直接拼字符串），避免注入。

## SEO 检查清单

| 项目 | 要求 |
| --- | --- |
| `title` | 每个页面唯一，含关键词，长度 50–60 字符 |
| `description` | 每个页面独立，140–160 字符 |
| canonical | 多语言、多路径都指向唯一的规范 URL |
| `hreflang` | 用 `alternates.languages` 生成 |
| 语义 HTML | 一个 `h1`，`header` / `main` / `nav` / `article` |
| 图片 `alt` | 有意义，不堆关键词 |
| 链接 | 用 `<Link>` 而不是 `onClick` 跳转 |
| sitemap | 动态生成，包含所有可索引页面 |
| robots | 屏蔽后台与 API |
| 性能 | 参考第 18 章，LCP / CLS 影响排名 |

::: warn 别对需要登录的页面做 SEO
后台、个人中心、订单页要 `noindex`，否则会把用户数据页收录。用 `export const metadata = { robots: { index: false } }` 或 robots.txt 屏蔽。
:::

## 小结

- 路由式 i18n（`/[lang]`）对 SEO 最友好，语言码必须校验；
- 词典按语言动态 `import`，不要一次打包所有语言；
- 语言切换只替换路径段，不要跳回首页；
- `generateMetadata` 按参数生成 title / description / canonical / hreflang；
- `sitemap.ts`、`robots.ts`、JSON-LD 一起用；
- 需要登录的页面要 `noindex`。

下一章讲状态管理：在 RSC 主导的应用里，客户端状态到底该放哪。
