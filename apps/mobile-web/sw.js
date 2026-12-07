/* 红极客栈 · 手机版 Service Worker
   预缓存外壳与索引；关卡正文 / 知识库章节 / 课程图片首次访问后缓存，之后离线可读。
   更新方式：改 VERSION 后重新访问，新 SW 会接管。 */
'use strict';

var VERSION = 'hongji-mobile-v1.4.0';
var CORE = [
  './',
  './index.html',
  './tokens.css',
  './app.css',
  './app.js',
  './markdown.js',
  './manifest.webmanifest',
  './icons/icon-180.png',
  './icons/icon-192.png',
  './icons/icon-512.png',
  './data/meta.json',
  './data/path.json',
  './data/kb.json',
  './data/problems.json',
  './data/offline-manifest.json'
];

function abs(rel) {
  return new URL(rel, self.location).href;
}

var INDEX = abs('./index.html');
var SCOPE = new URL(self.registration.scope).pathname;

self.addEventListener('install', function (event) {
  event.waitUntil(
    caches.open(VERSION).then(function (cache) {
      return Promise.all(CORE.map(function (rel) {
        return cache.add(new Request(abs(rel), { cache: 'reload' })).catch(function () { return null; });
      }));
    }).then(function () { return self.skipWaiting(); })
  );
});

self.addEventListener('activate', function (event) {
  event.waitUntil(
    caches.keys().then(function (keys) {
      return Promise.all(keys.filter(function (key) { return key !== VERSION; }).map(function (key) {
        return caches.delete(key);
      }));
    }).then(function () { return self.clients.claim(); })
  );
});

self.addEventListener('message', function (event) {
  if (event.data === 'SKIP_WAITING') self.skipWaiting();
});

function isDataAsset(url) {
  return url.pathname.indexOf(SCOPE + 'data/') === 0 ||
    url.pathname.indexOf(SCOPE + 'course/') === 0 ||
    url.pathname.indexOf(SCOPE + 'icons/') === 0;
}

self.addEventListener('fetch', function (event) {
  var request = event.request;
  if (request.method !== 'GET') return;
  var url = new URL(request.url);
  if (url.origin !== self.location.origin) return;

  // 页面导航：先网络（拿到新版本），断网回退到缓存的入口
  if (request.mode === 'navigate') {
    event.respondWith(
      fetch(request).then(function (response) {
        var copy = response.clone();
        caches.open(VERSION).then(function (cache) { cache.put(request, copy); });
        return response;
      }).catch(function () {
        return caches.match(INDEX).then(function (hit) {
          return hit || caches.match(abs('./'));
        });
      })
    );
    return;
  }

  // 数据 / 图片 / 图标：缓存优先，后台补新
  if (isDataAsset(url)) {
    event.respondWith(
      caches.match(request).then(function (hit) {
        if (hit) return hit;
        return fetch(request).then(function (response) {
          if (response && response.ok) {
            var copy = response.clone();
            caches.open(VERSION).then(function (cache) { cache.put(request, copy); });
          }
          return response;
        });
      })
    );
    return;
  }

  // 外壳静态资源：缓存优先，后台更新
  event.respondWith(
    caches.match(request).then(function (hit) {
      var network = fetch(request).then(function (response) {
        if (response && response.ok) {
          var copy = response.clone();
          caches.open(VERSION).then(function (cache) { cache.put(request, copy); });
        }
        return response;
      }).catch(function () { return hit; });
      return hit || network;
    })
  );
});
