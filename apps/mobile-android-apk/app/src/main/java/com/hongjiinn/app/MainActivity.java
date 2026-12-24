package com.hongjiinn.app;

import android.annotation.TargetApi;
import android.app.Activity;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.graphics.Color;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.provider.Settings;
import android.util.TypedValue;
import android.view.View;
import android.view.ViewGroup;
import android.view.ViewParent;
import android.webkit.RenderProcessGoneDetail;
import android.webkit.WebChromeClient;
import android.webkit.WebResourceRequest;
import android.webkit.WebResourceResponse;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;
import android.widget.Button;
import android.widget.FrameLayout;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.TextView;

import java.io.ByteArrayInputStream;
import java.io.IOException;
import java.io.InputStream;
import java.util.HashMap;
import java.util.Map;

/**
 * 红极客栈手机版 APK 壳。
 *
 * 资源全部在 assets/www 下，通过 https://appassets.androidplatform.net/ 这个虚拟域名
 * 由 shouldInterceptRequest 直接读 assets 返回，页面里的相对路径、fetch 与 localStorage
 * 都按同源 https 处理；运行时不访问网络。界面与数据来自 apps/mobile-web。
 *
 * 兼容性兜底（Android 6 / 旧 System WebView）：
 *  - WebView 创建失败（WebView 被停用、厂商 ROM 缺 WebView）时显示原生浅色说明，不闪退；
 *  - UA 里 Chrome < 49 时提示更新 Android System WebView（页面依赖 CSS 变量，49 起支持）；
 *  - API 26+ 处理 onRenderProcessGone，渲染进程被系统回收时给出重载入口，不崩溃；
 *  - API 30+ 显式 setDecorFitsSystemWindows(true)，避免新系统强制 edge-to-edge 压住顶栏。
 */
public class MainActivity extends Activity {
    private static final String HOST = "appassets.androidplatform.net";
    private static final String START_URL = "https://" + HOST + "/index.html";

    private static final int COLOR_BG = 0xfffafaf9;
    private static final int COLOR_SURFACE = 0xffffffff;
    private static final int COLOR_TEXT = 0xff243044;
    private static final int COLOR_STRONG = 0xff0f172a;
    private static final int COLOR_MUTED = 0xff64748b;
    private static final int COLOR_FAINT = 0xff94a3b8;
    private static final int COLOR_ACCENT = 0xff2563eb;
    private static final int COLOR_ACCENT_TEXT = 0xff1d4ed8;
    private static final int COLOR_LINE = 0xffd6dce5;

    /** 页面 CSS 变量从 Chrome 49 起支持，低于此版本只提示更新，不做假降级。 */
    private static final int MIN_CHROME_MAJOR = 49;

    private WebView web;

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        applySystemBars();

        WebView created;
        try {
            created = new WebView(this);
        } catch (Exception error) {
            showWebViewMissing(error);
            return;
        }
        web = created;
        configureWebView(web);

        int chromeMajor = chromeMajorOf(web.getSettings().getUserAgentString());
        if (chromeMajor > 0 && chromeMajor < MIN_CHROME_MAJOR) {
            showWebViewOutdated(chromeMajor, savedInstanceState);
            return;
        }
        attachWebView(savedInstanceState);
    }

    /** 状态栏 / 导航栏统一浅色底、深色图标；API 30+ 明确让内容避开系统栏。 */
    private void applySystemBars() {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.LOLLIPOP) {
            getWindow().setStatusBarColor(COLOR_BG);
            getWindow().setNavigationBarColor(COLOR_BG);
        }
        int flags = View.SYSTEM_UI_FLAG_LIGHT_STATUS_BAR;
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
            flags |= View.SYSTEM_UI_FLAG_LIGHT_NAVIGATION_BAR;
        }
        View decor = getWindow().getDecorView();
        decor.setSystemUiVisibility(decor.getSystemUiVisibility() | flags);
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.R) {
            // Android 11+ 默认可能按 edge-to-edge 布局；显式关闭，顶栏不会被状态栏压住。
            getWindow().setDecorFitsSystemWindows(true);
        }
    }

    private void configureWebView(WebView view) {
        view.setBackgroundColor(COLOR_BG);
        view.setOverScrollMode(View.OVER_SCROLL_NEVER);
        view.setVerticalScrollBarEnabled(false);
        view.setHorizontalScrollBarEnabled(false);

        WebSettings settings = view.getSettings();
        settings.setJavaScriptEnabled(true);
        settings.setDomStorageEnabled(true);
        settings.setJavaScriptCanOpenWindowsAutomatically(false);
        settings.setSupportMultipleWindows(false);
        settings.setAllowFileAccess(false);
        settings.setAllowContentAccess(false);
        settings.setAllowFileAccessFromFileURLs(false);
        settings.setAllowUniversalAccessFromFileURLs(false);
        settings.setSaveFormData(false);
        settings.setGeolocationEnabled(false);
        settings.setSupportZoom(false);
        settings.setBuiltInZoomControls(false);
        settings.setDisplayZoomControls(false);
        settings.setUseWideViewPort(true);
        settings.setLoadWithOverviewMode(true);
        settings.setDefaultTextEncodingName("UTF-8");
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.LOLLIPOP) {
            settings.setMixedContentMode(WebSettings.MIXED_CONTENT_NEVER_ALLOW);
        }
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.Q) {
            settings.setForceDark(WebSettings.FORCE_DARK_OFF);
        }
        if (Build.VERSION.SDK_INT >= 33) {
            settings.setAlgorithmicDarkeningAllowed(false);
        }

        view.setWebViewClient(createClient());
        view.setWebChromeClient(new WebChromeClient());
    }

    private WebViewClient createClient() {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
            return new ShellClient26();
        }
        return new ShellClient();
    }

    private void attachWebView(Bundle savedInstanceState) {
        if (web == null) return;
        setContentView(web);
        if (savedInstanceState != null) {
            web.restoreState(savedInstanceState);
        } else {
            web.loadUrl(START_URL);
        }
    }

    /**
     * API 21+ 的 WebViewClient。shouldInterceptRequest / shouldOverrideUrlLoading 的
     * 字符串重载只在极老 WebView 上被调用，一并保留，避免厂商 ROM 走错分支。
     */
    private class ShellClient extends WebViewClient {
        @Override
        public WebResourceResponse shouldInterceptRequest(WebView view, WebResourceRequest request) {
            return intercept(request == null ? null : request.getUrl());
        }

        @SuppressWarnings("deprecation")
        @Override
        public WebResourceResponse shouldInterceptRequest(WebView view, String url) {
            return intercept(Uri.parse(url));
        }

        @Override
        public boolean shouldOverrideUrlLoading(WebView view, WebResourceRequest request) {
            return handleUrl(request == null ? null : request.getUrl());
        }

        @SuppressWarnings("deprecation")
        @Override
        public boolean shouldOverrideUrlLoading(WebView view, String url) {
            return handleUrl(Uri.parse(url));
        }
    }

    /** API 26+ 才有 onRenderProcessGone；单独成类，旧系统不会加载该类型。 */
    @TargetApi(Build.VERSION_CODES.O)
    private class ShellClient26 extends ShellClient {
        @Override
        public boolean onRenderProcessGone(WebView view, RenderProcessGoneDetail detail) {
            handleRendererGone();
            return true; // 已接管：返回 false 会让应用直接崩溃
        }
    }

    private WebResourceResponse intercept(Uri uri) {
        if (uri == null) return null;
        if ("https".equals(uri.getScheme()) && HOST.equals(uri.getHost())) {
            return assetResponse(uri.getPath());
        }
        return null;
    }

    private boolean handleUrl(Uri uri) {
        if (uri == null) return false;
        if ("https".equals(uri.getScheme()) && HOST.equals(uri.getHost())) {
            return false;
        }
        openExternally(uri);
        return true;
    }

    private void openExternally(Uri uri) {
        if (uri == null) return;
        try {
            Intent intent = new Intent(Intent.ACTION_VIEW, uri);
            intent.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK);
            startActivity(intent);
        } catch (Exception ignored) {
            // 没有可处理该链接的应用：留在应用内，不崩溃
        }
    }

    private WebResourceResponse assetResponse(String rawPath) {
        String path = rawPath == null ? "" : rawPath;
        while (path.startsWith("/")) path = path.substring(1);
        if (path.isEmpty()) path = "index.html";
        if (path.contains("..") || path.contains("\\")) return notFound();

        try {
            InputStream stream = getAssets().open("www/" + path);
            Map<String, String> headers = new HashMap<String, String>();
            headers.put("Cache-Control", "no-cache");
            headers.put("X-Content-Type-Options", "nosniff");
            return new WebResourceResponse(mimeOf(path), isText(path) ? "UTF-8" : null,
                    200, "OK", headers, stream);
        } catch (IOException error) {
            return notFound();
        }
    }

    private WebResourceResponse notFound() {
        return new WebResourceResponse("text/plain", "UTF-8", 404, "Not Found",
                new HashMap<String, String>(), new ByteArrayInputStream("404".getBytes()));
    }

    private boolean isText(String path) {
        String lower = path.toLowerCase();
        return lower.endsWith(".html") || lower.endsWith(".css") || lower.endsWith(".js")
                || lower.endsWith(".json") || lower.endsWith(".webmanifest")
                || lower.endsWith(".md") || lower.endsWith(".txt") || lower.endsWith(".svg");
    }

    private String mimeOf(String path) {
        String lower = path.toLowerCase();
        if (lower.endsWith(".html")) return "text/html";
        if (lower.endsWith(".css")) return "text/css";
        if (lower.endsWith(".js")) return "text/javascript";
        if (lower.endsWith(".json") || lower.endsWith(".webmanifest")) return "application/json";
        if (lower.endsWith(".md") || lower.endsWith(".txt")) return "text/plain";
        if (lower.endsWith(".png")) return "image/png";
        if (lower.endsWith(".svg")) return "image/svg+xml";
        if (lower.endsWith(".woff2")) return "font/woff2";
        return "application/octet-stream";
    }

    /** 渲染进程被系统回收：移除死掉的 WebView，给用户一个重载入口，避免整应用崩溃。 */
    private void handleRendererGone() {
        if (isFinishing()) return;
        WebView dead = web;
        web = null;
        if (dead != null) {
            ViewParent parent = dead.getParent();
            if (parent instanceof ViewGroup) {
                ((ViewGroup) parent).removeView(dead);
            }
            try {
                dead.destroy();
            } catch (Exception ignored) {
                // 渲染进程已经没了，destroy 失败不影响后续提示
            }
        }
        showScreen("页面进程已被系统回收",
                "内置浏览器进程被系统回收了，通常是内存紧张。学习进度保存在本机，重新载入不会丢失。",
                null,
                "重新载入", new View.OnClickListener() {
                    @Override
                    public void onClick(View v) {
                        recreate();
                    }
                },
                "退出", new View.OnClickListener() {
                    @Override
                    public void onClick(View v) {
                        finish();
                    }
                });
    }

    private void showWebViewMissing(Exception error) {
        String extra = error == null ? "" : error.getClass().getSimpleName();
        showScreen("内置浏览器不可用",
                "这台设备没有可用的 Android System WebView（可能被停用或未安装）。"
                        + "请在系统设置 → 应用 → Android System WebView 中启用或更新，然后重新打开红极客栈。",
                extra.isEmpty() ? null : "技术信息：" + extra,
                "打开系统设置", new View.OnClickListener() {
                    @Override
                    public void onClick(View v) {
                        openWebViewSettings();
                    }
                },
                "退出", new View.OnClickListener() {
                    @Override
                    public void onClick(View v) {
                        finish();
                    }
                });
    }

    private void showWebViewOutdated(final int major, final Bundle savedInstanceState) {
        showScreen("系统 WebView 版本过旧",
                "这台手机的 Android System WebView 是 Chrome " + major + "，"
                        + "红极客栈的界面需要 Chrome " + MIN_CHROME_MAJOR + " 及以上。"
                        + "请更新「Android System WebView」或 Chrome 后重新打开；"
                        + "直接打开可能会出现排版错乱。",
                "检测到的内核：Chrome/" + major,
                "更新 WebView", new View.OnClickListener() {
                    @Override
                    public void onClick(View v) {
                        openWebViewSettings();
                    }
                },
                "仍然打开", new View.OnClickListener() {
                    @Override
                    public void onClick(View v) {
                        attachWebView(savedInstanceState);
                    }
                });
    }

    /** 打开 Android System WebView 的应用信息页；找不到就退回系统设置。 */
    private void openWebViewSettings() {
        String[] packages = {"com.google.android.webview", "com.android.webview"};
        PackageManager pm = getPackageManager();
        for (String pkg : packages) {
            try {
                pm.getPackageInfo(pkg, 0);
            } catch (Exception ignored) {
                continue;
            }
            try {
                Intent intent = new Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS);
                intent.setData(Uri.parse("package:" + pkg));
                startActivity(intent);
                return;
            } catch (Exception ignored) {
                // 继续尝试下一个入口
            }
        }
        try {
            startActivity(new Intent(Settings.ACTION_SETTINGS));
        } catch (Exception ignored) {
            // 系统设置都打不开：留在说明页
        }
    }

    /** 原生浅色说明页：WebView 不可用或需要用户处理时使用，不依赖网页资源。 */
    private void showScreen(String title, String body, String note,
                            String primaryLabel, View.OnClickListener primaryAction,
                            String secondaryLabel, View.OnClickListener secondaryAction) {
        ScrollView scroll = new ScrollView(this);
        scroll.setFillViewport(true);
        scroll.setBackgroundColor(COLOR_BG);

        LinearLayout root = new LinearLayout(this);
        root.setOrientation(LinearLayout.VERTICAL);
        root.setPadding(dp(28), dp(52), dp(28), dp(32));
        scroll.addView(root, new FrameLayout.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT));

        TextView brand = new TextView(this);
        brand.setText("红极客栈 · 手机版");
        brand.setTextSize(TypedValue.COMPLEX_UNIT_SP, 11);
        brand.setTypeface(Typeface.MONOSPACE);
        brand.setTextColor(COLOR_ACCENT_TEXT);
        brand.setLetterSpacing(0.07f);
        root.addView(brand);

        TextView titleView = new TextView(this);
        titleView.setText(title);
        titleView.setTextSize(TypedValue.COMPLEX_UNIT_SP, 22);
        titleView.setTypeface(Typeface.DEFAULT_BOLD);
        titleView.setTextColor(COLOR_STRONG);
        LinearLayout.LayoutParams titleParams = new LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT);
        titleParams.topMargin = dp(18);
        root.addView(titleView, titleParams);

        TextView bodyView = new TextView(this);
        bodyView.setText(body);
        bodyView.setTextSize(TypedValue.COMPLEX_UNIT_SP, 15);
        bodyView.setTextColor(COLOR_MUTED);
        bodyView.setLineSpacing(dp(4), 1.0f);
        LinearLayout.LayoutParams bodyParams = new LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT);
        bodyParams.topMargin = dp(12);
        root.addView(bodyView, bodyParams);

        if (note != null && !note.isEmpty()) {
            TextView noteView = new TextView(this);
            noteView.setText(note);
            noteView.setTextSize(TypedValue.COMPLEX_UNIT_SP, 12);
            noteView.setTypeface(Typeface.MONOSPACE);
            noteView.setTextColor(COLOR_FAINT);
            LinearLayout.LayoutParams noteParams = new LinearLayout.LayoutParams(
                    ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT);
            noteParams.topMargin = dp(16);
            root.addView(noteView, noteParams);
        }

        if (primaryLabel != null) {
            root.addView(makeButton(primaryLabel, true, primaryAction), buttonParams(24));
        }
        if (secondaryLabel != null) {
            root.addView(makeButton(secondaryLabel, false, secondaryAction), buttonParams(10));
        }
        setContentView(scroll);
    }

    private LinearLayout.LayoutParams buttonParams(int topDp) {
        LinearLayout.LayoutParams params = new LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT);
        params.topMargin = dp(topDp);
        return params;
    }

    private Button makeButton(String label, boolean primary, View.OnClickListener listener) {
        Button button = new Button(this);
        button.setText(label);
        button.setTextSize(TypedValue.COMPLEX_UNIT_SP, 15);
        button.setTextColor(primary ? Color.WHITE : COLOR_TEXT);
        button.setAllCaps(false);
        button.setMinHeight(dp(48));
        button.setMinimumHeight(dp(48));
        button.setPadding(dp(16), dp(12), dp(16), dp(12));

        GradientDrawable background = new GradientDrawable();
        background.setColor(primary ? COLOR_ACCENT : COLOR_SURFACE);
        if (!primary) background.setStroke(dp(1), COLOR_LINE);
        background.setCornerRadius(dp(12));
        button.setBackground(background);
        button.setOnClickListener(listener);
        return button;
    }

    private int dp(int value) {
        return Math.round(TypedValue.applyDimension(TypedValue.COMPLEX_UNIT_DIP, value,
                getResources().getDisplayMetrics()));
    }

    /** UA 形如 "… Version/4.0 Chrome/44.0.2403.119 Mobile Safari/537.36"。 */
    private int chromeMajorOf(String userAgent) {
        if (userAgent == null) return 0;
        int index = userAgent.indexOf("Chrome/");
        if (index < 0) return 0;
        int start = index + "Chrome/".length();
        int end = start;
        while (end < userAgent.length() && Character.isDigit(userAgent.charAt(end))) end++;
        if (end == start) return 0;
        try {
            return Integer.parseInt(userAgent.substring(start, end));
        } catch (NumberFormatException error) {
            return 0;
        }
    }

    @Override
    protected void onSaveInstanceState(Bundle outState) {
        super.onSaveInstanceState(outState);
        if (web != null) web.saveState(outState);
    }

    @Override
    public void onBackPressed() {
        if (web != null && web.canGoBack()) {
            web.goBack();
        } else {
            super.onBackPressed();
        }
    }

    @Override
    protected void onPause() {
        if (web != null) web.onPause();
        super.onPause();
    }

    @Override
    protected void onResume() {
        super.onResume();
        if (web != null) web.onResume();
    }

    @Override
    protected void onDestroy() {
        if (web != null) {
            web.loadUrl("about:blank");
            web.destroy();
            web = null;
        }
        super.onDestroy();
    }
}
